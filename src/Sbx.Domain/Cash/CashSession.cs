namespace Sbx.Domain.Cash;

public sealed class CashSession
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public int IdTienda { get; init; }
    public int IdUser { get; init; }
    public DateTime OpenedAt { get; init; }
    public decimal DeclaredOpeningAmount { get; init; }
    public DateTime? ClosedAt { get; init; }
    public decimal? DeclaredClosingAmount { get; init; }
    public string State { get; init; } = "ABIERTA";
}
