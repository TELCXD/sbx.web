using Sbx.Application.Integrations;

namespace Sbx.Application.Integrations;

public interface INumberingRepository
{
    Task<DocumentNumber> ReserveAsync(
        int idTienda,
        int idTipoDocumento,
        string prefijo,
        CancellationToken cancellationToken);

    Task<DocumentNumber> ReserveAsync(
        int idTienda,
        int idTipoDocumento,
        CancellationToken cancellationToken);
}

public interface IInvoiceOutboxRepository
{
    Task EnqueueAsync(InvoiceOutboxMessage message, CancellationToken cancellationToken);
}
