using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Catalog;

public interface IProductPresentationService
{
    Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
        int idProducto,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<ProductPresentationDto?> GetByIdAsync(
        int idPresentacion,
        CancellationToken cancellationToken);

    Task<ProductPresentationDto> CreateAsync(
        ProductPresentationWriteRequest request,
        CancellationToken cancellationToken);

    Task<ProductPresentationDto> UpdateAsync(
        int idPresentacion,
        ProductPresentationWriteRequest request,
        CancellationToken cancellationToken);
}

public sealed class ProductPresentationService(
    IProductPresentationRepository presentationRepository,
    IProductRepository productRepository,
    IClock clock,
    ICurrentUser currentUser) : IProductPresentationService
{
    public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
        int idProducto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "productos", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        return presentationRepository.GetByProductAsync(
            tenantId,
            idProducto,
            includeInactive,
            cancellationToken);
    }

    public Task<ProductPresentationDto?> GetByIdAsync(
        int idPresentacion,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "productos", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        return presentationRepository.GetByIdAsync(tenantId, idPresentacion, cancellationToken);
    }

    public async Task<ProductPresentationDto> CreateAsync(
        ProductPresentationWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "productos", "update");
        var tenantId = TenantScope.GetTenantId(currentUser);
        await ValidateAsync(tenantId, request, null, cancellationToken);
        var now = await clock.NowAsync(cancellationToken);
        var wantsPrincipal = request.EsPrincipal;
        var id = await presentationRepository.CreateAsync(
            tenantId,
            request with { EsPrincipal = false },
            GetUserId(),
            now,
            cancellationToken);

        if (wantsPrincipal)
        {
            await presentationRepository.ClearPrincipalExceptAsync(
                tenantId,
                request.IdProducto,
                id,
                GetUserId(),
                now,
                cancellationToken);
            await presentationRepository.SetPrincipalAsync(
                tenantId,
                id,
                GetUserId(),
                now,
                cancellationToken);
        }
        else
        {
            await presentationRepository.EnsurePrincipalAsync(
                tenantId,
                request.IdProducto,
                GetUserId(),
                now,
                cancellationToken);
        }

        return await presentationRepository.GetByIdAsync(tenantId, id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener la presentación creada.");
    }

    public async Task<ProductPresentationDto> UpdateAsync(
        int idPresentacion,
        ProductPresentationWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "productos", "update");
        var tenantId = TenantScope.GetTenantId(currentUser);
        var existing = await presentationRepository.GetByIdAsync(tenantId, idPresentacion, cancellationToken)
                       ?? throw new InvalidOperationException("La presentación no existe.");
        if (existing.EsBase)
        {
            throw new InvalidOperationException(
                "La unidad de inventario se actualiza desde los datos del producto.");
        }

        await ValidateAsync(tenantId, request, idPresentacion, cancellationToken);
        var now = await clock.NowAsync(cancellationToken);
        if (request.EsPrincipal)
        {
            await presentationRepository.ClearPrincipalExceptAsync(
                tenantId,
                request.IdProducto,
                idPresentacion,
                GetUserId(),
                now,
                cancellationToken);
        }

        var updated = await presentationRepository.UpdateAsync(
            tenantId,
            idPresentacion,
            request,
            GetUserId(),
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("No se pudo actualizar la presentación.");
        }

        if (!request.EsPrincipal)
        {
            await presentationRepository.EnsurePrincipalAsync(
                tenantId,
                request.IdProducto,
                GetUserId(),
                now,
                cancellationToken);
        }

        return await presentationRepository.GetByIdAsync(tenantId, idPresentacion, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener la presentación actualizada.");
    }

    private async Task ValidateAsync(
        int tenantId,
        ProductPresentationWriteRequest request,
        int? editingId,
        CancellationToken cancellationToken)
    {
        if (request.IdProducto <= 0)
        {
            throw new ArgumentException("El producto es obligatorio.", nameof(request));
        }

        var product = (await productRepository.GetByIdsAsync([request.IdProducto], cancellationToken))
            .FirstOrDefault();
        if (product is null || product.TenantId != tenantId)
        {
            throw new InvalidOperationException("El producto no existe o no está disponible.");
        }

        var nombre = request.Nombre?.Trim();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre de la presentación es obligatorio.", nameof(request));
        }

        if (nombre.Length > 50)
        {
            throw new ArgumentException("El nombre no puede superar 50 caracteres.", nameof(request));
        }

        if (request.FactorBase <= 0)
        {
            throw new ArgumentException("El factor de unidades debe ser mayor que cero.", nameof(request));
        }

        if (request.PrecioVenta < 0)
        {
            throw new ArgumentException("El precio no puede ser negativo.", nameof(request));
        }

        if (request.PrecioPromocional is decimal promo && promo < 0)
        {
            throw new ArgumentException("El precio promocional no puede ser negativo.", nameof(request));
        }

        if (request.EsPrincipal && !request.Activo)
        {
            throw new ArgumentException(
                "La presentación principal debe estar activa.",
                nameof(request));
        }

        if (request.PromocionInicio is DateTime inicio
            && request.PromocionFin is DateTime fin
            && fin.Date < inicio.Date)
        {
            throw new ArgumentException(
                "La fecha final de la promoción no puede ser anterior a la inicial.",
                nameof(request));
        }

        var all = await presentationRepository.GetByProductAsync(
            tenantId,
            request.IdProducto,
            includeInactive: true,
            cancellationToken);

        if (request.IdPresentacionPadre is int parentId)
        {
            var parent = all.FirstOrDefault(item => item.Id == parentId)
                ?? throw new ArgumentException("La presentación padre no existe.", nameof(request));

            if (parent.IdProducto != request.IdProducto)
            {
                throw new ArgumentException("La presentación padre no pertenece al producto.", nameof(request));
            }

            if (editingId is int currentId)
            {
                var cursor = parent;
                while (cursor is not null)
                {
                    if (cursor.Id == currentId)
                    {
                        throw new ArgumentException("La jerarquía de presentaciones genera un ciclo.", nameof(request));
                    }

                    cursor = cursor.IdPresentacionPadre is int nextId
                        ? all.FirstOrDefault(item => item.Id == nextId)
                        : null;
                }
            }
        }

        if (all.Any(item => item.Id != editingId
                && string.Equals(item.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("Ya existe una presentación con ese nombre.", nameof(request));
        }

        var barcode = string.IsNullOrWhiteSpace(request.CodigoBarras) ? null : request.CodigoBarras.Trim();
        if (barcode is { Length: > 50 })
        {
            throw new ArgumentException("El código de barras no puede superar 50 caracteres.", nameof(request));
        }

        if (barcode is not null
            && all.Any(item => item.Id != editingId
                && string.Equals(item.CodigoBarras, barcode, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("Ya existe una presentación con ese código de barras.", nameof(request));
        }

        var internalCode = string.IsNullOrWhiteSpace(request.CodigoInterno)
            ? null
            : request.CodigoInterno.Trim();
        if (internalCode is { Length: > 50 })
        {
            throw new ArgumentException("El código interno no puede superar 50 caracteres.", nameof(request));
        }

        if (internalCode is not null
            && all.Any(item => item.Id != editingId
                && string.Equals(item.CodigoInterno, internalCode, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("Ya existe una presentación con ese código interno.", nameof(request));
        }

        await ProductBarcodeGuard.EnsureAvailableAsync(
            barcode,
            request.IdProducto,
            tenantId,
            productRepository,
            presentationRepository,
            cancellationToken);
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");
}
