using Sbx.Application.Abstractions;
using Sbx.Application.Sales;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public sealed class SaleQueries(
    ISaleRepository repository,
    ICurrentUser currentUser) : ISaleQueries
{
    public Task<IReadOnlyList<SellerListItem>> GetSellersAsync(CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        return repository.GetSellersAsync(tenantId, cancellationToken);
    }

    public Task<ClientListItem?> GetDefaultClientAsync(CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        return repository.GetDefaultClientAsync(tenantId, cancellationToken);
    }

    public Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        return repository.SearchClientsAsync(
            tenantId,
            term?.Trim() ?? string.Empty,
            Math.Clamp(take, 1, 500),
            cancellationToken);
    }

    public Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken)
        => repository.GetPaymentMethodsAsync(cancellationToken);

    public Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken)
        => repository.GetBanksAsync(cancellationToken);

    public Task<IReadOnlyList<SaleListItem>> ListAsync(
        int idTienda,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "ventas-registradas", "read");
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

    public Task<SaleDetailDto?> GetByIdAsync(int idTienda, int idVenta, CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetByIdAsync(tenantId, idTienda, idVenta, UserFilter, cancellationToken);
    }

    public Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
        int idTienda,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "ventas-registradas", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetDetailsByIdsAsync(tenantId, idTienda, ids, UserFilter, cancellationToken);
    }

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
