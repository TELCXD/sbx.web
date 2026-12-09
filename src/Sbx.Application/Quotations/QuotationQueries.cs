using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Quotations;

public sealed class QuotationQueries(
    IQuotationRepository repository,
    ICurrentUser currentUser) : IQuotationQueries
{
    public Task<QuotationSaleDto?> GetForSaleAsync(
        int idTienda,
        int idCotizacion,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "cotizacion", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetForSaleAsync(tenantId, idTienda, idCotizacion, UserFilter, cancellationToken);
    }

    public Task<IReadOnlyList<QuotationListItem>> ListAsync(
        int idTienda,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "cotizacion", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.ListAsync(
            tenantId,
            idTienda,
            UserFilter,
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            from?.Date,
            to?.Date,
            Math.Clamp(take, 1, 200),
            cancellationToken);
    }

    public Task<QuotationDetailDto?> GetByIdAsync(
        int idTienda,
        int idCotizacion,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "cotizacion", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetDetailAsync(tenantId, idTienda, idCotizacion, UserFilter, cancellationToken);
    }

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
