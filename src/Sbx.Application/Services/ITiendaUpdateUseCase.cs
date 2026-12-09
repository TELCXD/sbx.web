using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface ITiendaUpdateUseCase
{
    Task UpdateAsync(
        TiendaWriteRequest request,
        int idTienda,
        CancellationToken cancellationToken);
}
