using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.CreditNotes;

public sealed class CreditNoteQueries(
    ICreditNoteRepository repository,
    ICurrentUser currentUser) : ICreditNoteQueries
{
    public Task<IReadOnlyList<CreditNoteSaleListItem>> SearchSalesAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.SearchSalesAsync(
            tenantId,
            idTienda,
            UserFilter,
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            Math.Clamp(take, 1, 50),
            cancellationToken);
    }

    public Task<CreditNoteSaleDto?> GetSaleAsync(
        int idTienda,
        int idVenta,
        CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetSaleAsync(
            tenantId,
            idTienda,
            idVenta,
            UserFilter,
            forUpdate: false,
            cancellationToken);
    }

    public Task<IReadOnlyList<CreditNoteListItem>> ListAsync(
        int idTienda,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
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

    public Task<CreditNoteDetailDto?> GetByIdAsync(
        int idTienda,
        int idNotaCredito,
        CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetByIdAsync(tenantId, idTienda, idNotaCredito, UserFilter, cancellationToken);
    }

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
