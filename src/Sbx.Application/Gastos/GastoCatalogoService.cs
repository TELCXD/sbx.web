using Sbx.Application.Abstractions;

namespace Sbx.Application.Gastos;

public interface IGastoCatalogoService
{
    Task<IReadOnlyList<GastoCategoriaDto>> GetCategoriasAsync(
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoSubcategoriaDto>> GetSubcategoriasAsync(
        int idCategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoDetalleDto>> GetDetallesAsync(
        int idSubcategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<GastoCategoriaDto?> GetCategoriaAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken);

    Task<GastoSubcategoriaDto?> GetSubcategoriaAsync(
        int idSubcategoriaGasto,
        CancellationToken cancellationToken);

    Task<GastoDetalleDto?> GetDetalleAsync(
        int idDetalleGasto,
        CancellationToken cancellationToken);

    Task<GastoCategoriaDto> CreateCategoriaAsync(
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken);

    Task<GastoCategoriaDto> UpdateCategoriaAsync(
        int idCategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken);

    Task<GastoSubcategoriaDto> CreateSubcategoriaAsync(
        int idCategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken);

    Task<GastoSubcategoriaDto> UpdateSubcategoriaAsync(
        int idSubcategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken);

    Task<GastoDetalleDto> CreateDetalleAsync(
        int idSubcategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken);

    Task<GastoDetalleDto> UpdateDetalleAsync(
        int idDetalleGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken);
}

public sealed class GastoCatalogoService(
    IGastoCatalogoRepository repository,
    IClock clock,
    ICurrentUser currentUser) : IGastoCatalogoService
{
    public Task<IReadOnlyList<GastoCategoriaDto>> GetCategoriasAsync(
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        EnsureRead();
        return repository.GetCategoriasAsync(includeInactive, cancellationToken);
    }

    public Task<IReadOnlyList<GastoSubcategoriaDto>> GetSubcategoriasAsync(
        int idCategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        EnsureRead();
        if (idCategoriaGasto <= 0)
        {
            throw new ArgumentException("La categoría es obligatoria.", nameof(idCategoriaGasto));
        }

        return repository.GetSubcategoriasAsync(idCategoriaGasto, includeInactive, cancellationToken);
    }

    public Task<IReadOnlyList<GastoDetalleDto>> GetDetallesAsync(
        int idSubcategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        EnsureRead();
        if (idSubcategoriaGasto <= 0)
        {
            throw new ArgumentException("La subcategoría es obligatoria.", nameof(idSubcategoriaGasto));
        }

        return repository.GetDetallesAsync(idSubcategoriaGasto, includeInactive, cancellationToken);
    }

    public Task<GastoCategoriaDto?> GetCategoriaAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken)
    {
        EnsureRead();
        return repository.GetCategoriaAsync(idCategoriaGasto, cancellationToken);
    }

    public Task<GastoSubcategoriaDto?> GetSubcategoriaAsync(
        int idSubcategoriaGasto,
        CancellationToken cancellationToken)
    {
        EnsureRead();
        return repository.GetSubcategoriaAsync(idSubcategoriaGasto, cancellationToken);
    }

    public Task<GastoDetalleDto?> GetDetalleAsync(
        int idDetalleGasto,
        CancellationToken cancellationToken)
    {
        EnsureRead();
        return repository.GetDetalleAsync(idDetalleGasto, cancellationToken);
    }

    public async Task<GastoCategoriaDto> CreateCategoriaAsync(
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos-categorias", "create");
        var normalized = Normalize(request);

        if (await repository.CategoriaNombreExistsAsync(normalized.Nombre, null, cancellationToken))
        {
            throw new ArgumentException("Ya existe una categoría con ese nombre.", nameof(request));
        }

        var now = await clock.NowAsync(cancellationToken);
        var id = await repository.CreateCategoriaAsync(
            normalized.Nombre,
            normalized.Orden,
            normalized.Activo,
            GetUserId(),
            now,
            cancellationToken);

        return await repository.GetCategoriaAsync(id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener la categoría creada.");
    }

    public async Task<GastoCategoriaDto> UpdateCategoriaAsync(
        int idCategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos-categorias", "update");
        var existing = await repository.GetCategoriaAsync(idCategoriaGasto, cancellationToken)
                       ?? throw new InvalidOperationException("La categoría no existe.");

        var normalized = Normalize(request);
        if (await repository.CategoriaNombreExistsAsync(
                normalized.Nombre,
                existing.Id,
                cancellationToken))
        {
            throw new ArgumentException("Ya existe una categoría con ese nombre.", nameof(request));
        }

        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateCategoriaAsync(
            existing.Id,
            normalized.Nombre,
            normalized.Orden,
            normalized.Activo,
            GetUserId(),
            now,
            cancellationToken);

        if (!updated)
        {
            throw new InvalidOperationException("No se pudo actualizar la categoría.");
        }

        return await repository.GetCategoriaAsync(existing.Id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener la categoría actualizada.");
    }

    public async Task<GastoSubcategoriaDto> CreateSubcategoriaAsync(
        int idCategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos-categorias", "create");
        _ = await repository.GetCategoriaAsync(idCategoriaGasto, cancellationToken)
            ?? throw new InvalidOperationException("La categoría seleccionada no existe.");

        var normalized = Normalize(request);
        if (await repository.SubcategoriaNombreExistsAsync(
                idCategoriaGasto,
                normalized.Nombre,
                null,
                cancellationToken))
        {
            throw new ArgumentException("Ya existe una subcategoría con ese nombre en la categoría.", nameof(request));
        }

        var now = await clock.NowAsync(cancellationToken);
        var id = await repository.CreateSubcategoriaAsync(
            idCategoriaGasto,
            normalized.Nombre,
            normalized.Orden,
            normalized.Activo,
            GetUserId(),
            now,
            cancellationToken);

        return await repository.GetSubcategoriaAsync(id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener la subcategoría creada.");
    }

    public async Task<GastoSubcategoriaDto> UpdateSubcategoriaAsync(
        int idSubcategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos-categorias", "update");
        var existing = await repository.GetSubcategoriaAsync(idSubcategoriaGasto, cancellationToken)
                       ?? throw new InvalidOperationException("La subcategoría no existe.");

        var normalized = Normalize(request);
        if (await repository.SubcategoriaNombreExistsAsync(
                existing.IdCategoriaGasto,
                normalized.Nombre,
                existing.Id,
                cancellationToken))
        {
            throw new ArgumentException("Ya existe una subcategoría con ese nombre en la categoría.", nameof(request));
        }

        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateSubcategoriaAsync(
            existing.Id,
            normalized.Nombre,
            normalized.Orden,
            normalized.Activo,
            GetUserId(),
            now,
            cancellationToken);

        if (!updated)
        {
            throw new InvalidOperationException("No se pudo actualizar la subcategoría.");
        }

        return await repository.GetSubcategoriaAsync(existing.Id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener la subcategoría actualizada.");
    }

    public async Task<GastoDetalleDto> CreateDetalleAsync(
        int idSubcategoriaGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos-categorias", "create");
        _ = await repository.GetSubcategoriaAsync(idSubcategoriaGasto, cancellationToken)
            ?? throw new InvalidOperationException("La subcategoría seleccionada no existe.");

        var normalized = Normalize(request);
        if (await repository.DetalleNombreExistsAsync(
                idSubcategoriaGasto,
                normalized.Nombre,
                null,
                cancellationToken))
        {
            throw new ArgumentException("Ya existe un detalle con ese nombre en la subcategoría.", nameof(request));
        }

        var now = await clock.NowAsync(cancellationToken);
        var id = await repository.CreateDetalleAsync(
            idSubcategoriaGasto,
            normalized.Nombre,
            normalized.Orden,
            normalized.Activo,
            GetUserId(),
            now,
            cancellationToken);

        return await repository.GetDetalleAsync(id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener el detalle creado.");
    }

    public async Task<GastoDetalleDto> UpdateDetalleAsync(
        int idDetalleGasto,
        GastoCatalogoWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "gastos-categorias", "update");
        var existing = await repository.GetDetalleAsync(idDetalleGasto, cancellationToken)
                       ?? throw new InvalidOperationException("El detalle no existe.");

        var normalized = Normalize(request);
        if (await repository.DetalleNombreExistsAsync(
                existing.IdSubcategoriaGasto,
                normalized.Nombre,
                existing.Id,
                cancellationToken))
        {
            throw new ArgumentException("Ya existe un detalle con ese nombre en la subcategoría.", nameof(request));
        }

        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateDetalleAsync(
            existing.Id,
            normalized.Nombre,
            normalized.Orden,
            normalized.Activo,
            GetUserId(),
            now,
            cancellationToken);

        if (!updated)
        {
            throw new InvalidOperationException("No se pudo actualizar el detalle.");
        }

        return await repository.GetDetalleAsync(existing.Id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener el detalle actualizado.");
    }

    private static GastoCatalogoWriteRequest Normalize(GastoCatalogoWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var nombre = string.IsNullOrWhiteSpace(request.Nombre)
            ? null
            : request.Nombre.Trim();

        if (nombre is null)
        {
            throw new ArgumentException("El nombre es obligatorio.", nameof(request));
        }

        if (nombre.Length > 100)
        {
            throw new ArgumentException("El nombre no puede superar 100 caracteres.", nameof(request));
        }

        return request with { Nombre = nombre };
    }

    private void EnsureRead()
    {
        if (!currentUser.HasPermission("gastos", "read")
            && !currentUser.HasPermission("gastos-categorias", "read"))
        {
            throw new UnauthorizedAccessException("No tiene permiso para consultar el catálogo de gastos.");
        }
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");
}
