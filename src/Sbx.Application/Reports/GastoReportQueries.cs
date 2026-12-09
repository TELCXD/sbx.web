using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Reports;

public interface IGastoReportQueries
{
    Task<GastoReportResult> GetAsync(
        int idTienda,
        GastoReportFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoReportLookupOption>> GetCategoriesAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoReportLookupOption>> GetSubcategoriesAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoReportSupplierOption>> SearchSuppliersAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken);
}

public sealed class GastoReportQueries(
    IGastoReportRepository repository,
    ICurrentUser currentUser) : IGastoReportQueries
{
    public async Task<GastoReportResult> GetAsync(
        int idTienda,
        GastoReportFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        var normalized = Normalize(filter);
        var effectiveUser = currentUser.IsAdmin ? (int?)null : currentUser.UserId;
        return await repository.GetAsync(
            idTienda,
            effectiveUser,
            normalized,
            cancellationToken);
    }

    public async Task<IReadOnlyList<GastoReportLookupOption>> GetCategoriesAsync(
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return await repository.GetCategoriesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GastoReportLookupOption>> GetSubcategoriesAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        return await repository.GetSubcategoriesAsync(idCategoriaGasto, cancellationToken);
    }

    public async Task<IReadOnlyList<GastoReportSupplierOption>> SearchSuppliersAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return await repository.SearchSuppliersAsync(term, Math.Clamp(take, 1, 100), cancellationToken);
    }

    private static GastoReportFilter Normalize(GastoReportFilter filter)
    {
        var from = filter.From.Date;
        var to = filter.To.Date;
        if (from == default || to == default)
        {
            throw new ArgumentException("El rango de fechas es obligatorio.", nameof(filter));
        }

        if (from > to)
        {
            throw new ArgumentException(
                "La fecha inicial no puede ser posterior a la fecha final.",
                nameof(filter));
        }

        if ((to - from).TotalDays > 1830)
        {
            throw new ArgumentException(
                "El rango de fechas no puede superar 5 años.",
                nameof(filter));
        }

        var state = string.IsNullOrWhiteSpace(filter.Estado)
            || string.Equals(filter.Estado, "TODOS", StringComparison.OrdinalIgnoreCase)
                ? null
                : filter.Estado.Trim().ToUpperInvariant();

        return filter with
        {
            From = from,
            To = to,
            Estado = state,
            Term = string.IsNullOrWhiteSpace(filter.Term) ? null : filter.Term.Trim()
        };
    }
}
