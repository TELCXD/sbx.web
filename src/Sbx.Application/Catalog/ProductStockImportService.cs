using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Services;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Catalog;

public sealed class ProductStockImportService(
    IProductQueries productQueries,
    IStockRepository stockRepository,
    IInventoryMovementUseCase inventoryMovement,
    ICurrentUser currentUser) : IProductStockImportService
{
    private const int MaxLookupProducts = 5000;
    private const string StocksSheet = "Stocks";
    private const string ProductsSheet = "Productos";
    private const string InstructionsSheet = "Instrucciones";
    private const string HeaderColor = "#EEEEEE";

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public byte[] GenerateTemplate()
    {
        using var workbook = new XLWorkbook();

        var stocks = workbook.Worksheets.Add(StocksSheet);
        WriteHeaders(stocks, ["SKU", "Stock"]);

        var instructions = workbook.Worksheets.Add(InstructionsSheet);
        instructions.Cell(1, 1).Value = "Cómo actualizar stocks";
        instructions.Cell(1, 1).Style.Font.Bold = true;
        instructions.Cell(1, 1).Style.Font.FontSize = 14;
        instructions.Cell(3, 1).Value = "1. Escriba una fila por producto en la hoja 'Stocks'.";
        instructions.Cell(4, 1).Value = "2. El SKU debe existir en el catálogo y el producto debe estar activo e inventariable.";
        instructions.Cell(5, 1).Value = "3. Indique el stock objetivo en unidades base (no puede ser negativo).";
        instructions.Cell(6, 1).Value = "4. Solo se registran las diferencias como ajustes de inventario.";
        instructions.Cell(7, 1).Value = "5. También puede usar la hoja 'Productos' de la plantilla de productos, columnas SKU y Stock inicial.";
        instructions.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<ProductStockImportPreview> ValidateAsync(
        Stream stream,
        int idTienda,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        using var workbook = new XLWorkbook(stream);
        var (sheet, headers, stockHeader) = ResolveSheet(workbook);
        var products = await productQueries.SearchAsync(
            null,
            MaxLookupProducts,
            cancellationToken,
            includeInactive: true);
        var productsBySku = products
            .Where(product => !string.IsNullOrWhiteSpace(product.Sku))
            .GroupBy(product => product.Sku!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(product => product.Activo).First(),
                StringComparer.OrdinalIgnoreCase);

        var errors = new List<ProductStockImportError>();
        var rows = new List<ProductStockImportRow>();
        var fileSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var skuText = GetString(sheet, headers, rowNumber, "sku");
            var stockText = GetString(sheet, headers, rowNumber, stockHeader);
            if (string.IsNullOrWhiteSpace(skuText) && string.IsNullOrWhiteSpace(stockText))
            {
                continue;
            }

            try
            {
                var sku = Clean(skuText)
                    ?? throw new InvalidOperationException("El SKU es obligatorio.");
                if (!fileSkus.Add(sku))
                {
                    throw new InvalidOperationException($"El SKU '{sku}' está repetido en el archivo.");
                }

                var targetStock = ReadDecimal(sheet, headers, rowNumber, stockHeader);
                if (targetStock < 0m)
                {
                    throw new InvalidOperationException(
                        $"El stock del SKU '{sku}' no puede ser negativo.");
                }

                if (!productsBySku.TryGetValue(sku, out var product))
                {
                    throw new InvalidOperationException($"El SKU '{sku}' no existe en el catálogo.");
                }

                if (!product.Activo)
                {
                    throw new InvalidOperationException(
                        $"El producto con SKU '{sku}' está eliminado o inactivo.");
                }

                if (!product.IsInventoryTracked)
                {
                    throw new InvalidOperationException(
                        $"El producto con SKU '{sku}' no es inventariable.");
                }

                var target = decimal.Round(targetStock, 4, MidpointRounding.AwayFromZero);
                var current = decimal.Round(product.Stock, 4, MidpointRounding.AwayFromZero);
                rows.Add(new ProductStockImportRow(
                    rowNumber,
                    product.Id,
                    sku,
                    product.Name,
                    product.BaseCost,
                    current,
                    target,
                    target - current));
            }
            catch (Exception exception)
            {
                errors.Add(new ProductStockImportError(rowNumber, exception.Message));
            }
        }

        if (rows.Count == 0 && errors.Count == 0)
        {
            errors.Add(new ProductStockImportError(0, "El archivo no contiene stocks para actualizar."));
        }

        return new ProductStockImportPreview(rows, errors);
    }

    public async Task<ProductStockImportResult> ImportAsync(
        ProductStockImportPreview preview,
        int idTienda,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.HasErrors)
        {
            throw new InvalidOperationException("Corrija los errores del archivo antes de actualizar.");
        }

        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var lines = new List<ProductStockImportResultLine>();
        foreach (var row in preview.Rows)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var current = await stockRepository.GetStockAsync(
                    idTienda,
                    row.IdProducto,
                    cancellationToken);
                var difference = decimal.Round(
                    row.TargetStock - current,
                    4,
                    MidpointRounding.AwayFromZero);
                if (difference == 0m)
                {
                    lines.Add(new ProductStockImportResultLine(
                        row.RowNumber,
                        row.Sku,
                        row.ProductName,
                        true,
                        false,
                        null));
                    continue;
                }

                var movementType = difference > 0m
                    ? StockMovementType.Entrada
                    : StockMovementType.Salida;
                var quantity = Math.Abs(difference);
                await inventoryMovement.ExecuteAsync(
                    new StockMovementRequest(
                        idTienda,
                        row.IdProducto,
                        movementType,
                        quantity,
                        row.BaseCost,
                        $"Actualización de stock desde importación ({row.Sku})",
                        Lot: movementType == StockMovementType.Entrada ? "SIN-LOTE" : null),
                    cancellationToken);
                lines.Add(new ProductStockImportResultLine(
                    row.RowNumber,
                    row.Sku,
                    row.ProductName,
                    true,
                    true,
                    null));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                lines.Add(new ProductStockImportResultLine(
                    row.RowNumber,
                    row.Sku,
                    row.ProductName,
                    false,
                    false,
                    exception.Message));
            }
        }

        return new ProductStockImportResult(lines);
    }

    private static (IXLWorksheet Sheet, Dictionary<string, int> Headers, string StockHeader) ResolveSheet(
        XLWorkbook workbook)
    {
        var stocksSheet = FindSheet(workbook, StocksSheet);
        if (stocksSheet is not null)
        {
            var headers = ReadHeaders(stocksSheet);
            if (!headers.ContainsKey("sku") || !headers.ContainsKey("stock"))
            {
                throw new InvalidOperationException(
                    $"La hoja '{StocksSheet}' debe tener las columnas SKU y Stock.");
            }

            return (stocksSheet, headers, "stock");
        }

        var productsSheet = FindSheet(workbook, ProductsSheet);
        if (productsSheet is null)
        {
            throw new InvalidOperationException(
                $"El archivo debe contener la hoja '{StocksSheet}' o la hoja '{ProductsSheet}'.");
        }

        var productHeaders = ReadHeaders(productsSheet);
        var stockHeader = productHeaders.ContainsKey("stock inicial")
            ? "stock inicial"
            : productHeaders.ContainsKey("stock")
                ? "stock"
                : null;
        if (!productHeaders.ContainsKey("sku") || stockHeader is null)
        {
            throw new InvalidOperationException(
                $"La hoja '{ProductsSheet}' debe tener las columnas SKU y Stock inicial.");
        }

        return (productsSheet, productHeaders, stockHeader);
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
    {
        if (!headers.TryGetValue(header, out var column))
        {
            return 0m;
        }

        var cell = sheet.Cell(row, column);
        if (cell.IsEmpty())
        {
            return 0m;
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
            return 0m;
        }

        if (decimal.TryParse(text, NumberStyles.Any, Culture, out var value)
            || decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
        {
            return value;
        }

        throw new InvalidOperationException(
            $"Valor numérico inválido en la columna '{header}': '{cell.GetString()}'.");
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
}
