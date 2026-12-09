namespace Sbx.Application.Integrations;

public sealed record InvoiceOutboxMessage(
    int IdTienda,
    string DocumentType,
    int EntityId,
    Guid RequestId,
    string Payload,
    DateTime CreationDate);

public sealed record DocumentNumber(string Prefijo, long Consecutivo)
{
    public override string ToString() => $"{Prefijo}{Consecutivo}";
}
