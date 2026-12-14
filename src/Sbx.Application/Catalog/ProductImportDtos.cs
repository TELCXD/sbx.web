namespace Sbx.Application.Catalog;

public sealed record ProductImportPresentationDraft(
    string Name,
    string? ParentName,
    decimal? QuantityInParent,
    decimal Price,
    string? Barcode,
    bool AllowsDecimal,
    bool IsBase,
    bool IsPrincipal);

public sealed record ProductImportRow(
    int RowNumber,
    string? Sku,
    string? Barcode,
    string Name,
    string? TipoProducto,
    string SaleType,
    int? IdCategory,
    int? IdBrand,
    int? IdUnit,
    int? IdTribute,
    decimal BaseCost,
    decimal BasePrice,
    decimal TaxRate,
    bool IsInventoryTracked,
    decimal StockMinimo,
    decimal StockMaximo,
    decimal InitialStock,
    string? Lot,
    DateOnly? Expiration,
    IReadOnlyList<ProductImportPresentationDraft> Presentations);

public sealed record ProductImportError(int RowNumber, string Message);

public sealed record ProductImportPreview(
    IReadOnlyList<ProductImportRow> Rows,
    IReadOnlyList<ProductImportError> Errors)
{
    public bool HasErrors => Errors.Count > 0;

    public int ProductCount => Rows.Count;

    public int PresentationCount => Rows.Sum(row => row.Presentations.Count);
}

public sealed record ProductImportResultLine(
    int RowNumber,
    string Name,
    bool Success,
    string? Error);

public sealed record ProductImportResult(
    IReadOnlyList<ProductImportResultLine> Lines)
{
    public int Imported => Lines.Count(line => line.Success);

    public int Failed => Lines.Count(line => !line.Success);
}
