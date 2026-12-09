using Sbx.Domain.Tenancy;

namespace Sbx.Application.Tenancy;

public interface ITiendaRepository
{
    Task<Tienda?> GetAsync(int idTienda, CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idTienda,
        TiendaWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
}
