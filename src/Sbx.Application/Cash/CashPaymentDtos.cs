namespace Sbx.Application.Cash;

public static class CashPaymentCategories
{
    public const string SupplierPayment = "PAGO_PROVEEDOR";
    public const string OperationalExpense = "GASTO_OPERATIVO";
    public const string Refund = "DEVOLUCION";
    public const string Other = "OTRO";

    public static IReadOnlyList<CashPaymentCategoryOption> All { get; } =
    [
        new(SupplierPayment, "Pago a proveedor"),
        new(OperationalExpense, "Gasto operativo"),
        new(Refund, "Devolución a cliente"),
        new(Other, "Otro")
    ];

    public static bool IsValid(string? code)
        => All.Any(option => string.Equals(option.Code, code, StringComparison.Ordinal));

    public static string GetLabel(string? code)
        => All.FirstOrDefault(option => string.Equals(option.Code, code, StringComparison.Ordinal))?.Name
           ?? "Otro";
}

public sealed record CashPaymentCategoryOption(string Code, string Name);

public sealed record CashPaymentDto(
    int Id,
    int IdTienda,
    int? IdProveedor,
    string? SupplierName,
    int SessionId,
    decimal Amount,
    string Description,
    string Category,
    string? Reference,
    string State,
    DateTime CreatedAt,
    int IdUser,
    string UserName,
    DateTime? VoidedAt,
    int? VoidedBy,
    string? VoidedByName,
    string? VoidReason,
    string? SessionState,
    DateTime? SessionOpenedAt);

public sealed record SupplierLookupItem(
    int Id,
    string Document,
    string Name);

public sealed record CashPaymentFilter(
    DateOnly? From,
    DateOnly? To,
    int? SessionId,
    int? IdProveedor,
    string? Category,
    string? State,
    string? Term,
    int Take = 500);

public sealed record CashAvailabilityDto(
    decimal OpeningAmount,
    decimal CashSales,
    decimal CashOut,
    decimal ExpectedCash);

public sealed record CreateCashPaymentCommand(
    int IdTienda,
    decimal Amount,
    string Description,
    string Category,
    int? IdProveedor,
    string? Reference);

public sealed record VoidCashPaymentCommand(
    int IdTienda,
    int PaymentId,
    string? Reason);
