namespace Sbx.Application.Catalog;

public enum ProductStockImportAction
{
    NoChange,
    PositiveAdjustment,
    NegativeAdjustment
}

public sealed record ProductStockImportRow(
    int RowNumber,
    int IdProducto,
    string Sku,
    string ProductName,
    decimal BaseCost,
    decimal CurrentStock,
    decimal TargetStock,
    decimal Difference)
{
    public ProductStockImportAction Action
        => Difference > 0m
            ? ProductStockImportAction.PositiveAdjustment
            : Difference < 0m
                ? ProductStockImportAction.NegativeAdjustment
                : ProductStockImportAction.NoChange;
}

public sealed record ProductStockImportError(int RowNumber, string Message);

public sealed record ProductStockImportPreview(
    IReadOnlyList<ProductStockImportRow> Rows,
    IReadOnlyList<ProductStockImportError> Errors)
{
    public bool HasErrors => Errors.Count > 0;

    public int ProductCount => Rows.Count;

    public int ChangedCount => Rows.Count(row => row.Difference != 0m);

    public int PositiveCount => Rows.Count(row => row.Action == ProductStockImportAction.PositiveAdjustment);

    public int NegativeCount => Rows.Count(row => row.Action == ProductStockImportAction.NegativeAdjustment);

    public int UnchangedCount => Rows.Count(row => row.Action == ProductStockImportAction.NoChange);
}

public sealed record ProductStockImportResultLine(
    int RowNumber,
    string Sku,
    string ProductName,
    bool Success,
    bool Adjusted,
    string? Error);

public sealed record ProductStockImportResult(
    IReadOnlyList<ProductStockImportResultLine> Lines)
{
    public int Updated => Lines.Count(line => line.Success && line.Adjusted);

    public int Unchanged => Lines.Count(line => line.Success && !line.Adjusted);

    public int Failed => Lines.Count(line => !line.Success);
}
