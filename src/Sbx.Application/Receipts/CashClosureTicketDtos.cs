using Sbx.Application.Cash;

namespace Sbx.Application.Receipts;

public sealed record CashClosureTicketData(
    string StoreName,
    string? StoreDocument,
    string? StoreAddress,
    string? StorePhone,
    int SessionId,
    string UserName,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    decimal DeclaredOpeningAmount,
    decimal DeclaredClosingAmount,
    CashTotals Totals,
    decimal ExpectedCash,
    decimal Difference,
    int Width,
    string Footer,
    int BottomLines,
    string PrinterName);
