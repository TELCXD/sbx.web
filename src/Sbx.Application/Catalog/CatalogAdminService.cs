using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Catalog;

public sealed class CatalogAdminQueries(ICatalogAdminRepository repository) : ICatalogAdminQueries
{
    public Task<IReadOnlyList<CatalogItem>> GetCategoriasAsync(CancellationToken cancellationToken)
        => repository.GetCategoriasAsync(cancellationToken);

    public Task<IReadOnlyList<CatalogItem>> GetMarcasAsync(CancellationToken cancellationToken)
        => repository.GetMarcasAsync(cancellationToken);
}

public sealed class CatalogAdminCommands(
    ICatalogAdminRepository repository,
    ICurrentUser currentUser) : ICatalogAdminCommands
{
    public async Task<int> CreateCategoriaAsync(
        CatalogWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "create");
        _ = TenantScope.GetTenantId(currentUser);
        return await repository.CreateCategoriaAsync(
            Normalize(request.Name),
            cancellationToken);
    }

    public async Task UpdateCategoriaAsync(
        int id,
        CatalogWriteRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);

        var updated = await repository.UpdateCategoriaAsync(
            id,
            Normalize(request.Name),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("La categoría no existe.");
        }
    }

    public async Task DeleteCategoriaAsync(int id, CancellationToken cancellationToken)
    {
        ValidateId(id);
        PermissionGuard.Ensure(currentUser, "configuracion", "delete");
        _ = TenantScope.GetTenantId(currentUser);

        var used = await repository.CountCategoriaProductsAsync(id, cancellationToken);
        if (used > 0)
        {
            throw new InvalidOperationException(
                $"No se puede eliminar la categoría: {used} producto(s) la usan.");
        }

        var deleted = await repository.DeleteCategoriaAsync(id, cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("La categoría no existe.");
        }
    }

    public async Task<int> CreateMarcaAsync(
        CatalogWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "create");
        _ = TenantScope.GetTenantId(currentUser);
        return await repository.CreateMarcaAsync(
            Normalize(request.Name),
            cancellationToken);
    }

    public async Task UpdateMarcaAsync(
        int id,
        CatalogWriteRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);

        var updated = await repository.UpdateMarcaAsync(
            id,
            Normalize(request.Name),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("La marca no existe.");
        }
    }

    public async Task DeleteMarcaAsync(int id, CancellationToken cancellationToken)
    {
        ValidateId(id);
        PermissionGuard.Ensure(currentUser, "configuracion", "delete");
        _ = TenantScope.GetTenantId(currentUser);

        var used = await repository.CountMarcaProductsAsync(id, cancellationToken);
        if (used > 0)
        {
            throw new InvalidOperationException(
                $"No se puede eliminar la marca: {used} producto(s) la usan.");
        }

        var deleted = await repository.DeleteMarcaAsync(id, cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("La marca no existe.");
        }
    }

    private static void ValidateId(int id)
    {
        if (id <= 0)
        {
            throw new ArgumentException("El id debe ser mayor que cero.", nameof(id));
        }
    }

    private static string Normalize(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new ArgumentException("El nombre es obligatorio.");
        }

        if (trimmed.Length > 100)
        {
            throw new ArgumentException("El nombre no puede superar 100 caracteres.");
        }

        return trimmed;
    }
}
