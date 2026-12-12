using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Services;

namespace Sbx.Application.Catalog;

public sealed class ProductImportService(
    IProductQueries productQueries,
    IProductSaveUseCase productSave) : IProductImportService
{
    private const int MaxLookupProducts = 500;
    private const string ProductsSheet = "Productos";
    private const string PresentationsSheet = "Presentaciones";
    private const string InstructionsSheet = "Instrucciones";
    private const string HeaderColor = "#EEEEEE";

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public byte[] GenerateTemplate()
    {
        using var workbook = new XLWorkbook();

        var products = workbook.Worksheets.Add(ProductsSheet);
        WriteHeaders(
            products,
            [
                "SKU",
                "Código de barras",
                "Nombre",
                "Tipo",
                "Venta",
                "Categoría",
                "Marca",
                "Unidad",
                "Tributo",
                "Costo",
                "Precio",
                "Impuesto %",
                "Inventariable",
                "Stock mínimo",
                "Stock máximo",
                "Stock inicial",
                "Lote",
                "Vencimiento"
            ]);

        var presentations = workbook.Worksheets.Add(PresentationsSheet);
        WriteHeaders(
            presentations,
            [
                "SKU",
                "Presentación",
                "Presentación padre",
                "Contiene",
                "Precio",
                "Código de barras",
                "Permite decimal",
                "Es base",
                "Es principal"
            ]);

        var instructions = workbook.Worksheets.Add(InstructionsSheet);
        instructions.Cell(1, 1).Value = "Cómo cargar productos";
        instructions.Cell(1, 1).Style.Font.Bold = true;
        instructions.Cell(1, 1).Style.Font.FontSize = 14;
        instructions.Cell(3, 1).Value = "1. Use la hoja 'Productos' con una fila por producto.";
        instructions.Cell(4, 1).Value = "2. Las columnas Categoría, Marca, Unidad y Tributo se buscan por nombre en el catálogo.";
        instructions.Cell(5, 1).Value = "3. Tipo: Individual. Venta: Unidad o Peso. Inventariable: Sí o No.";
        instructions.Cell(6, 1).Value = "4. Stock inicial registra una entrada de inventario con lote y vencimiento opcionales.";
        instructions.Cell(7, 1).Value = "5. Para presentaciones jerárquicas (Caja, Docena, etc.) use la hoja 'Presentaciones'.";
        instructions.Cell(8, 1).Value = "   El SKU debe coincidir con el de la hoja 'Productos'.";
        instructions.Cell(9, 1).Value = "   Deje 'Presentación padre' vacío en la unidad base; escriba el nombre del padre en las demás.";
        instructions.Cell(10, 1).Value = "   Marque exactamente una fila como base y una como principal.";
        instructions.Cell(11, 1).Value = "6. Si un producto no tiene filas en 'Presentaciones', se crea la unidad base.";
        instructions.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<ProductImportPreview> ValidateAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var workbook = new XLWorkbook(stream);
        var productsSheet = FindSheet(workbook, ProductsSheet)
            ?? throw new InvalidOperationException("El archivo no contiene la hoja 'Productos'.");
        var presentationsSheet = FindSheet(workbook, PresentationsSheet);

        var options = await productQueries.GetFormOptionsAsync(cancellationToken);
        var existing = await productQueries.SearchAsync(
            null,
            MaxLookupProducts,
            cancellationToken,
            includeInactive: true);

        var existingSkus = new HashSet<string>(
            existing
                .Where(product => !string.IsNullOrWhiteSpace(product.Sku))
                .Select(product => product.Sku!.Trim()),
            StringComparer.OrdinalIgnoreCase);
        var existingBarcodes = new HashSet<string>(
            existing
                .Where(product => !string.IsNullOrWhiteSpace(product.Barcode))
                .Select(product => product.Barcode!.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var errors = new List<ProductImportError>();
        var presentationRows = ReadPresentationRows(presentationsSheet, errors);
        var usedPresentationSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var headers = ReadHeaders(productsSheet);
        if (!headers.ContainsKey("nombre"))
        {
            throw new InvalidOperationException(
                "La hoja 'Productos' debe tener al menos la columna 'Nombre'.");
        }

        var rows = new List<ProductImportRow>();
        var fileSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fileBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var lastRow = productsSheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var name = GetString(productsSheet, headers, rowNumber, "nombre")?.Trim();
            if (string.IsNullOrWhiteSpace(name)
                && string.IsNullOrWhiteSpace(GetString(productsSheet, headers, rowNumber, "sku"))
                && string.IsNullOrWhiteSpace(GetString(productsSheet, headers, rowNumber, "codigo de barras")))
            {
                continue;
            }

            try
            {
                var row = BuildRow(
                    productsSheet,
                    headers,
                    rowNumber,
                    options,
                    presentationRows,
                    usedPresentationSkus,
                    existingSkus,
                    existingBarcodes,
                    fileSkus,
                    fileBarcodes);
                rows.Add(row);
            }
            catch (Exception exception)
            {
                errors.Add(new ProductImportError(rowNumber, exception.Message));
            }
        }

        foreach (var sku in presentationRows.Keys)
        {
            if (!usedPresentationSkus.Contains(sku))
            {
                errors.Add(new ProductImportError(
                    0,
                    $"La hoja '{PresentationsSheet}' tiene presentaciones para el SKU '{sku}' que no existe en '{ProductsSheet}'."));
            }
        }

        if (rows.Count == 0 && errors.Count == 0)
        {
            errors.Add(new ProductImportError(0, "El archivo no contiene productos para importar."));
        }

        return new ProductImportPreview(rows, errors);
    }

    public async Task<ProductImportResult> ImportAsync(
        ProductImportPreview preview,
        int idTienda,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.HasErrors)
        {
            throw new InvalidOperationException("Corrija los errores del archivo antes de importar.");
        }

        var lines = new List<ProductImportResultLine>();
        foreach (var row in preview.Rows)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                var drafts = ToNodeDrafts(row);
                var tree = ProductPresentationTreeCalculator.Calculate(drafts);
                var baseIndex = FindBaseIndex(tree);

                ProductInitialStockDraft? initialStock = row.InitialStock > 0m
                    ? new ProductInitialStockDraft(
                        baseIndex,
                        row.InitialStock,
                        string.IsNullOrWhiteSpace(row.Lot) ? null : row.Lot.Trim(),
                        row.Expiration)
                    : null;

                var request = new CreateProductRequest(
                    row.Sku,
                    row.Barcode,
                    row.Name,
                    row.TipoProducto ?? ProductTypes.Individual,
                    row.BaseCost,
                    row.BasePrice,
                    row.TaxRate,
                    row.IsInventoryTracked,
                    row.IdCategory,
                    row.IdBrand,
                    row.IdUnit,
                    row.IdTribute,
                    row.SaleType,
                    row.StockMinimo,
                    row.StockMaximo);

                await productSave.CreateAsync(
                    request,
                    movement: null,
                    idTienda,
                    cancellationToken,
                    presentations: drafts,
                    initialStock: initialStock);

                lines.Add(new ProductImportResultLine(row.RowNumber, row.Name, true, null));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                lines.Add(new ProductImportResultLine(
                    row.RowNumber,
                    row.Name,
                    false,
                    exception.Message));
            }
        }

        return new ProductImportResult(lines);
    }

    private static ProductImportRow BuildRow(
        IXLWorksheet sheet,
        IReadOnlyDictionary<string, int> headers,
        int rowNumber,
        ProductFormOptions options,
        IReadOnlyDictionary<string, List<RawPresentationRow>> presentationRows,
        ISet<string> usedPresentationSkus,
        IReadOnlySet<string> existingSkus,
        IReadOnlySet<string> existingBarcodes,
        ISet<string> fileSkus,
        ISet<string> fileBarcodes)
    {
        var name = Clean(GetString(sheet, headers, rowNumber, "nombre"))
            ?? throw new InvalidOperationException("El nombre es obligatorio.");
        var sku = Clean(GetString(sheet, headers, rowNumber, "sku"));
        var barcode = Clean(GetString(sheet, headers, rowNumber, "codigo de barras"));

        if (sku is not null)
        {
            if (!fileSkus.Add(sku))
            {
                throw new InvalidOperationException($"El SKU '{sku}' está repetido en el archivo.");
            }

            if (existingSkus.Contains(sku))
            {
                throw new InvalidOperationException($"El SKU '{sku}' ya existe en el catálogo.");
            }
        }

        if (barcode is not null)
        {
            if (!fileBarcodes.Add(barcode))
            {
                throw new InvalidOperationException($"El código de barras '{barcode}' está repetido en el archivo.");
            }

            if (existingBarcodes.Contains(barcode))
            {
                throw new InvalidOperationException($"El código de barras '{barcode}' ya existe en el catálogo.");
            }
        }

        var tipoProducto = MapProductType(GetString(sheet, headers, rowNumber, "tipo"));
        var saleType = MapSaleType(GetString(sheet, headers, rowNumber, "venta"));
        var idCategory = ResolveId(options.Categories, GetString(sheet, headers, rowNumber, "categoria"), "categoría");
        var idBrand = ResolveId(options.Brands, GetString(sheet, headers, rowNumber, "marca"), "marca");
        var idTribute = ResolveId(options.Tributes, GetString(sheet, headers, rowNumber, "tributo"), "tributo");
        var unitName = Clean(GetString(sheet, headers, rowNumber, "unidad"));
        var idUnit = ResolveId(
            options.Units.Select(unit => new ProductLookupOption(unit.Id, unit.Name)),
            unitName,
            "unidad");

        var baseCost = ReadDecimal(sheet, headers, rowNumber, "costo");
        var basePrice = ReadDecimal(sheet, headers, rowNumber, "precio");
        var taxRate = ReadDecimal(sheet, headers, rowNumber, "impuesto");
        if (baseCost < 0m || basePrice < 0m || taxRate < 0m)
        {
            throw new InvalidOperationException("Costo, precio e impuesto no pueden ser negativos.");
        }

        var tracked = ReadBool(sheet, headers, rowNumber, "inventariable", defaultValue: true);
        var stockMinimo = ReadDecimal(sheet, headers, rowNumber, "stock minimo");
        var stockMaximo = ReadDecimal(sheet, headers, rowNumber, "stock maximo");
        var initialStock = ReadDecimal(sheet, headers, rowNumber, "stock inicial");
        if (initialStock < 0m)
        {
            throw new InvalidOperationException("El stock inicial no puede ser negativo.");
        }

        if (initialStock > 0m && !tracked)
        {
            throw new InvalidOperationException(
                "El stock inicial requiere un producto inventariable (Inventariable = Sí).");
        }

        var lot = Clean(GetString(sheet, headers, rowNumber, "lote"));
        var expiration = ReadDate(sheet, headers, rowNumber, "vencimiento");

        IReadOnlyList<RawPresentationRow>? rawPresentations = null;
        if (sku is not null
            && presentationRows.TryGetValue(sku, out var found))
        {
            rawPresentations = found;
            usedPresentationSkus.Add(sku);
        }

        var presentations = BuildPresentationDrafts(
            rawPresentations,
            unitName,
            basePrice,
            string.Equals(saleType, "PESO", StringComparison.Ordinal));
        if (initialStock > 0m)
        {
            var baseDraft = presentations.FirstOrDefault(p => p.IsBase);
            if (baseDraft is null || string.IsNullOrWhiteSpace(baseDraft.Name))
            {
                throw new InvalidOperationException(
                    "No se pudo determinar la presentación base para el stock inicial.");
            }
        }

        return new ProductImportRow(
            rowNumber,
            sku,
            barcode,
            name,
            tipoProducto,
            saleType,
            idCategory,
            idBrand,
            idUnit,
            idTribute,
            baseCost,
            basePrice,
            taxRate,
            tracked,
            stockMinimo,
            stockMaximo,
            initialStock,
            lot,
            expiration,
            presentations);
    }

    private static IReadOnlyList<ProductImportPresentationDraft> BuildPresentationDrafts(
        IReadOnlyList<RawPresentationRow>? rows,
        string? unitName,
        decimal basePrice,
        bool baseAllowsDecimal)
    {
        if (rows is null || rows.Count == 0)
        {
            return
            [
                new ProductImportPresentationDraft(
                    string.IsNullOrWhiteSpace(unitName) ? "Unidad" : unitName.Trim(),
                    null,
                    null,
                    basePrice,
                    null,
                    baseAllowsDecimal,
                    IsBase: true,
                    IsPrincipal: true)
            ];
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Name))
            {
                throw new InvalidOperationException("Cada presentación debe tener nombre.");
            }

            if (!names.Add(row.Name.Trim()))
            {
                throw new InvalidOperationException($"La presentación '{row.Name}' está repetida.");
            }
        }

        var byName = rows.ToDictionary(
            row => row.Name.Trim(),
            StringComparer.OrdinalIgnoreCase);
        var roots = rows
            .Where(row => string.IsNullOrWhiteSpace(row.ParentName))
            .ToList();
        if (roots.Count != 1)
        {
            throw new InvalidOperationException(
                "Debe existir exactamente una presentación de primer nivel (sin padre).");
        }

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.ParentName))
            {
                continue;
            }

            if (!byName.ContainsKey(row.ParentName.Trim()))
            {
                throw new InvalidOperationException(
                    $"La presentación '{row.Name}' referencia un padre inexistente '{row.ParentName}'.");
            }

            if (row.QuantityInParent is null or <= 0m)
            {
                throw new InvalidOperationException(
                    $"La presentación '{row.Name}' debe indicar cuánto contiene (mayor que cero).");
            }
        }

        foreach (var row in rows)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var current = row;
            while (!string.IsNullOrWhiteSpace(current.ParentName))
            {
                if (!visited.Add(current.Name.Trim()))
                {
                    throw new InvalidOperationException(
                        $"La jerarquía de presentaciones tiene un ciclo en '{row.Name}'.");
                }

                current = byName[current.ParentName.Trim()];
            }
        }

        var bases = rows.Where(row => row.IsBase).ToList();
        if (bases.Count > 1)
        {
            throw new InvalidOperationException("Solo una presentación puede marcarse como base.");
        }

        var children = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.ParentName))
            .GroupBy(row => row.ParentName!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        RawPresentationRow baseRow;
        if (bases.Count == 1)
        {
            baseRow = bases[0];
            if (children.ContainsKey(baseRow.Name.Trim()))
            {
                throw new InvalidOperationException(
                    "La presentación base no puede contener otras presentaciones.");
            }
        }
        else
        {
            var leaves = rows
                .Where(row => !children.ContainsKey(row.Name.Trim()))
                .ToList();
            if (leaves.Count != 1)
            {
                throw new InvalidOperationException(
                    "Seleccione una unidad base entre las presentaciones sin hijas.");
            }

            baseRow = leaves[0];
        }

        var principals = rows.Where(row => row.IsPrincipal).ToList();
        if (principals.Count > 1)
        {
            throw new InvalidOperationException("Solo una presentación puede marcarse como principal.");
        }

        if (principals.Count == 1
            && !string.IsNullOrWhiteSpace(principals[0].ParentName))
        {
            throw new InvalidOperationException(
                "La presentación principal debe ser la de primer nivel.");
        }

        var principalRow = roots[0];

        var drafts = new List<ProductImportPresentationDraft>(rows.Count);
        foreach (var row in rows)
        {
            var isBase = ReferenceEquals(row, baseRow);
            var isRoot = string.IsNullOrWhiteSpace(row.ParentName);
            var price = row.Price;
            if (isBase && price <= 0m)
            {
                price = basePrice;
            }

            drafts.Add(new ProductImportPresentationDraft(
                row.Name.Trim(),
                isRoot ? null : row.ParentName!.Trim(),
                isRoot ? null : row.QuantityInParent,
                price,
                Clean(row.Barcode),
                isBase ? baseAllowsDecimal : row.AllowsDecimal,
                isBase,
                ReferenceEquals(row, principalRow)));
        }

        return drafts;
    }

    private static IReadOnlyList<ProductPresentationNodeDraft> ToNodeDrafts(ProductImportRow row)
    {
        var drafts = new List<ProductPresentationNodeDraft>(row.Presentations.Count);
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < row.Presentations.Count; i++)
        {
            keys[row.Presentations[i].Name] = $"n{i}";
        }

        for (var i = 0; i < row.Presentations.Count; i++)
        {
            var presentation = row.Presentations[i];
            var parentKey = presentation.ParentName is null
                ? null
                : keys[presentation.ParentName];

            drafts.Add(new ProductPresentationNodeDraft(
                keys[presentation.Name],
                parentKey,
                Id: null,
                presentation.Name,
                presentation.QuantityInParent,
                presentation.Price,
                presentation.Barcode,
                presentation.AllowsDecimal,
                presentation.IsBase,
                presentation.IsPrincipal,
                Order: i));
        }

        return drafts;
    }

    private static int FindBaseIndex(ProductPresentationTreeResult tree)
    {
        for (var i = 0; i < tree.Nodes.Count; i++)
        {
            if (string.Equals(tree.Nodes[i].Draft.Key, tree.BaseKey, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return 0;
    }

    private static Dictionary<string, List<RawPresentationRow>> ReadPresentationRows(
        IXLWorksheet? sheet,
        List<ProductImportError> errors)
    {
        var result = new Dictionary<string, List<RawPresentationRow>>(StringComparer.OrdinalIgnoreCase);
        if (sheet is null)
        {
            return result;
        }

        var headers = ReadHeaders(sheet);
        if (!headers.ContainsKey("sku") || !headers.ContainsKey("presentacion"))
        {
            errors.Add(new ProductImportError(
                1,
                $"La hoja '{PresentationsSheet}' debe tener las columnas SKU y Presentación."));
            return result;
        }

        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var name = Clean(GetString(sheet, headers, rowNumber, "presentacion"));
            var sku = Clean(GetString(sheet, headers, rowNumber, "sku"));
            if (name is null && sku is null)
            {
                continue;
            }

            try
            {
                if (sku is null)
                {
                    throw new InvalidOperationException("La presentación no tiene SKU de producto.");
                }

                if (name is null)
                {
                    throw new InvalidOperationException("La presentación no tiene nombre.");
                }

                var row = new RawPresentationRow(
                    name,
                    Clean(GetString(sheet, headers, rowNumber, "presentacion padre")),
                    ReadNullableDecimal(sheet, headers, rowNumber, "contiene"),
                    ReadDecimal(sheet, headers, rowNumber, "precio"),
                    Clean(GetString(sheet, headers, rowNumber, "codigo de barras")),
                    ReadBool(sheet, headers, rowNumber, "permite decimal"),
                    ReadBool(sheet, headers, rowNumber, "es base"),
                    ReadBool(sheet, headers, rowNumber, "es principal"));

                if (!result.TryGetValue(sku, out var list))
                {
                    list = [];
                    result[sku] = list;
                }

                list.Add(row);
            }
            catch (Exception exception)
            {
                errors.Add(new ProductImportError(rowNumber, exception.Message));
            }
        }

        return result;
    }

    private static string MapProductType(string? value)
    {
        var text = NormalizeText(value);
        return text switch
        {
            "" or "individual" => ProductTypes.Individual,
            "grupo" or "paquete" => throw new InvalidOperationException(
                "En esta versión solo se importan productos de tipo Individual."),
            _ => throw new InvalidOperationException($"Tipo de producto inválido: {value}.")
        };
    }

    private static string MapSaleType(string? value)
    {
        var text = NormalizeText(value);
        return text switch
        {
            "" or "unidad" => "UNIDAD",
            "peso" => "PESO",
            _ => throw new InvalidOperationException($"Tipo de venta inválido: {value}.")
        };
    }

    private static int? ResolveId(
        IEnumerable<ProductLookupOption> options,
        string? name,
        string label)
    {
        var value = Clean(name);
        if (value is null)
        {
            return null;
        }

        var match = options.FirstOrDefault(
            option => string.Equals(option.Name.Trim(), value, StringComparison.OrdinalIgnoreCase));
        return match?.Id
            ?? throw new InvalidOperationException($"No existe la {label} '{value}' en el catálogo.");
    }

    private static IXLWorksheet? FindSheet(XLWorkbook workbook, string name)
        => workbook.Worksheets.FirstOrDefault(
            sheet => string.Equals(sheet.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));

    private static Dictionary<string, int> ReadHeaders(IXLWorksheet sheet)
    {
        var headers = new Dictionary<string, int>(StringComparer.Ordinal);
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (var column = 1; column <= lastColumn; column++)
        {
            var text = sheet.Cell(1, column).GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            headers[NormalizeHeader(text)] = column;
        }

        return headers;
    }

    private static void WriteHeaders(IXLWorksheet sheet, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(HeaderColor);
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

    private static string? GetString(
        IXLWorksheet sheet,
        IReadOnlyDictionary<string, int> headers,
        int row,
        string header)
        => headers.TryGetValue(header, out var column)
            ? sheet.Cell(row, column).GetString()
            : null;

    private static decimal ReadDecimal(
        IXLWorksheet sheet,
        IReadOnlyDictionary<string, int> headers,
        int row,
        string header)
        => ReadNullableDecimal(sheet, headers, row, header) ?? 0m;

    private static decimal? ReadNullableDecimal(
        IXLWorksheet sheet,
        IReadOnlyDictionary<string, int> headers,
        int row,
        string header)
    {
        if (!headers.TryGetValue(header, out var column))
        {
            return null;
        }

        var cell = sheet.Cell(row, column);
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.DataType == XLDataType.Number)
        {
            return (decimal)cell.GetDouble();
        }

        var text = cell.GetString().Trim()
            .Replace("%", string.Empty)
            .Replace("$", string.Empty)
            .Replace(" ", string.Empty);
        if (text.Length == 0)
        {
            return null;
        }

        if (decimal.TryParse(text, NumberStyles.Any, Culture, out var value)
            || decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
        {
            return value;
        }

        throw new InvalidOperationException(
            $"Valor numérico inválido en la columna '{header}': '{cell.GetString()}'.");
    }

    private static bool ReadBool(
        IXLWorksheet sheet,
        IReadOnlyDictionary<string, int> headers,
        int row,
        string header,
        bool defaultValue = false)
    {
        if (!headers.TryGetValue(header, out var column))
        {
            return defaultValue;
        }

        var cell = sheet.Cell(row, column);
        if (cell.IsEmpty())
        {
            return defaultValue;
        }

        if (cell.DataType == XLDataType.Boolean)
        {
            return cell.GetBoolean();
        }

        var text = NormalizeText(cell.GetString());
        return text is "si" or "s" or "1" or "x" or "true" or "verdadero";
    }

    private static DateOnly? ReadDate(
        IXLWorksheet sheet,
        IReadOnlyDictionary<string, int> headers,
        int row,
        string header)
    {
        if (!headers.TryGetValue(header, out var column))
        {
            return null;
        }

        var cell = sheet.Cell(row, column);
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.DataType == XLDataType.DateTime)
        {
            return DateOnly.FromDateTime(cell.GetDateTime());
        }

        var text = cell.GetString().Trim();
        if (text.Length == 0)
        {
            return null;
        }

        if (DateTime.TryParse(text, Culture, DateTimeStyles.None, out var date)
            || DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return DateOnly.FromDateTime(date);
        }

        throw new InvalidOperationException(
            $"Fecha inválida en la columna '{header}': '{cell.GetString()}'.");
    }

    private static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    private static string NormalizeHeader(string value)
    {
        var normalized = NormalizeText(value);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (char.IsLetterOrDigit(character) || character == ' ')
            {
                builder.Append(character);
            }
        }

        return string.Join(
            ' ',
            builder.ToString()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed record RawPresentationRow(
        string Name,
        string? ParentName,
        decimal? QuantityInParent,
        decimal Price,
        string? Barcode,
        bool AllowsDecimal,
        bool IsBase,
        bool IsPrincipal);
}
