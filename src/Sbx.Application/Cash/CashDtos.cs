namespace Sbx.Application.Cash;

public sealed record CashMethodBreakdown(
    decimal Sales,
    decimal Separated,
    decimal Credited = 0m);

public sealed record CashTotals(
    decimal Sales,
    decimal Cash,
    decimal Nequi,
    decimal DaviPlata,
    decimal BancolombiaQr,
    decimal Transferencia,
    decimal TarjetaCredito,
    decimal TarjetaDebito,
    decimal CashOut = 0m,
    decimal Sistecredito = 0m)
{
    public IReadOnlyDictionary<string, CashMethodBreakdown> Breakdown { get; init; } =
        new Dictionary<string, CashMethodBreakdown>();
}

public sealed record CashSessionDto(
    int Id,
    int IdTienda,
    int IdUser,
    DateTime OpenedAt,
    decimal DeclaredOpeningAmount,
    DateTime? ClosedAt,
    decimal? DeclaredClosingAmount,
    string State);

public sealed record CashSessionListItem(
    int Id,
    int IdTienda,
    int IdUser,
    string UserName,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    decimal DeclaredOpeningAmount,
    decimal? DeclaredClosingAmount,
    decimal? Sales,
    decimal? Difference,
    decimal? CashOut,
    string State);

public sealed record CashSessionDetailDto(
    int Id,
    int IdTienda,
    int IdUser,
    string UserName,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    decimal DeclaredOpeningAmount,
    decimal? DeclaredClosingAmount,
    decimal? Sales,
    decimal? Difference,
    string State,
    CashTotals Totals);

public sealed record OpenCashCommand(int IdTienda, int IdUser, decimal InitialAmount);

public sealed record CloseCashCommand(int IdTienda, int IdUser, decimal FinalAmount);
