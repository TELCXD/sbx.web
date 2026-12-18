using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface ICashSessionService
{
    Task<CashSessionDto> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken);
    Task<CashSessionDto> CloseAsync(CloseCashCommand command, CancellationToken cancellationToken);
    Task<CashSessionDto?> GetOpenAsync(int idTienda, CancellationToken cancellationToken);
    Task<CashTotals> GetTotalsAsync(int idTienda, int sessionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CashSessionListItem>> ListAsync(int idTienda, int take, CancellationToken cancellationToken);
    Task<CashSessionDetailDto?> GetByIdAsync(int idTienda, int sessionId, CancellationToken cancellationToken);
}

public sealed class CashSessionService(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    ICashRepository repository) : ICashSessionService
{
    public async Task<CashSessionDto> OpenAsync(
        OpenCashCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "caja", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        command = command with { IdUser = GetUserId() };

        if (command.InitialAmount < 0)
        {
            throw new ArgumentException("El monto inicial no puede ser negativo.", nameof(command));
        }

        var existing = await repository.GetOpenAsync(command.IdTienda, command.IdUser, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var id = await repository.OpenAsync(command, cancellationToken);
            await session.CommitAsync(cancellationToken);
            return new CashSessionDto(
                id,
                command.IdTienda,
                command.IdUser,
                await clock.NowAsync(cancellationToken),
                command.InitialAmount,
                null,
                null,
                "ABIERTA");
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<CashSessionDto> CloseAsync(
        CloseCashCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "caja", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        command = command with { IdUser = GetUserId() };

        var open = await repository.GetOpenAsync(command.IdTienda, command.IdUser, cancellationToken)
                   ?? throw new InvalidOperationException("No hay una caja abierta para el usuario.");

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var totals = await repository.GetTotalsAsync(command.IdTienda, open.Id, cancellationToken);
            var expectedCashAmount = open.DeclaredOpeningAmount + totals.Cash - totals.CashOut;
            var difference = command.FinalAmount - expectedCashAmount;

            await repository.CloseAsync(command, open.Id, totals, difference, cancellationToken);
            await session.CommitAsync(cancellationToken);
            return open with
            {
                ClosedAt = await clock.NowAsync(cancellationToken),
                DeclaredClosingAmount = command.FinalAmount,
                State = "CERRADA"
            };
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<CashSessionDto?> GetOpenAsync(
        int idTienda,
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetOpenAsync(idTienda, GetUserId(), cancellationToken);
    }

    public Task<CashTotals> GetTotalsAsync(
        int idTienda,
        int sessionId,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "caja-totales", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetTotalsAsync(idTienda, sessionId, cancellationToken);
    }

    public Task<IReadOnlyList<CashSessionListItem>> ListAsync(
        int idTienda,
        int take,
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.ListAsync(
            idTienda,
            UserFilter,
            Math.Clamp(take, 1, 200),
            cancellationToken);
    }

    public Task<CashSessionDetailDto?> GetByIdAsync(
        int idTienda,
        int sessionId,
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetByIdAsync(idTienda, sessionId, UserFilter, cancellationToken);
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
