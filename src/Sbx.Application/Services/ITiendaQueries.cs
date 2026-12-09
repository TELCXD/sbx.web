using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface ITiendaQueries
{
    Task<TiendaDetailsDto?> GetCurrentAsync(CancellationToken cancellationToken);
    Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
}
