namespace Sbx.Application.Catalog;

internal static class ProductBarcodeGuard
{
    public static async Task EnsureAvailableAsync(
        string? barcode,
        int? excludeProductId,
        int tenantId,
        IProductRepository productRepository,
        IProductPresentationRepository presentationRepository,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return;
        }

        var code = barcode.Trim();
        if (code.Length > 50)
        {
            throw new ArgumentException("El código de barras no puede superar 50 caracteres.");
        }

        var product = await productRepository.GetByBarcodeAsync(code, cancellationToken);
        if (product is not null && product.Id != excludeProductId)
        {
            throw new ArgumentException(
                $"El código de barras {code} ya está asignado al producto {product.Name}.");
        }

        var presentations = await presentationRepository.GetByBarcodeAsync(
            tenantId,
            code,
            cancellationToken);
        if (presentations.Any(item => item.IdProducto != excludeProductId))
        {
            throw new ArgumentException(
                $"El código de barras {code} ya está asignado a otra presentación.");
        }
    }
}
