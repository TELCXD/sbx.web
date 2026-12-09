using Sbx.Application.Cash;

namespace Sbx.Application.Cash;

public interface ICashRepository
{
    Task<CashSessionDto?> GetOpenAsync(int idTienda, int idUser, CancellationToken cancellationToken);
    Task<int> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken);
    Task CloseAsync(
        CloseCashCommand command,
        int sessionId,
        CashTotals totals,
        decimal difference,
        CancellationToken cancellationToken);
    Task<CashTotals> GetTotalsAsync(int idTienda, int sessionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CashSessionListItem>> ListAsync(
        int idTienda,
        int? idUser,
        int take,
        CancellationToken cancellationToken);
    Task<CashSessionDetailDto?> GetByIdAsync(
        int idTienda,
        int sessionId,
        int? idUser,
        CancellationToken cancellationToken);
}
