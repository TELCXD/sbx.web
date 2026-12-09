using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public sealed class TiendaQueries(
    ITiendaRepository repository,
    ICurrentUser currentUser) : ITiendaQueries
{
    public async Task<TiendaDetailsDto?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        var idTienda = currentUser.IdTienda
            ?? throw new InvalidOperationException("No hay tienda activa para el usuario.");
        var tienda = await repository.GetAsync(idTienda, cancellationToken);
        if (tienda is null)
        {
            return null;
        }

        return new TiendaDetailsDto(
            tienda.IdTienda,
            tienda.IdIdentificationType,
            tienda.NumeroDocumento,
            tienda.NombreRazonSocial,
            tienda.IdTipoResponsabilidad,
            tienda.IdResponsabilidadTributaria,
            tienda.IdTipoContribuyente,
            tienda.CorreoDistribucion,
            tienda.Telefono,
            tienda.Direccion,
            tienda.IdCountry,
            tienda.IdDepartament,
            tienda.IdCity,
            tienda.IdCodigoPostal,
            tienda.IdActividadEconomica,
            tienda.Logo,
            tienda.UpdateDate);
    }

    public async Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        return await repository.GetFormOptionsAsync(cancellationToken);
    }
}
