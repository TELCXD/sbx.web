using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class ConfigurationLookupRepository(IDbSession session) : IConfigurationLookupRepository
{
    public async Task<ConfigurationFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdRole AS Id, ISNULL(NameRole, N'') AS Name
            FROM dbo.T_Role
            WHERE TenantId = @TenantId AND Active = 1
            ORDER BY NameRole, IdRole;

            SELECT IdProfile AS Id, ISNULL(NameProfile, N'') AS Name
            FROM dbo.T_Profile
            WHERE Active = 1
            ORDER BY NameProfile, IdProfile;

            SELECT IdTienda AS Id, ISNULL(NombreRazonSocial, N'') AS Name
            FROM dbo.T_Tienda
            WHERE TenantId = @TenantId
            ORDER BY IdTienda;

            SELECT Id_TipoDocumentoRangoNumeracion AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_TipoDocumentoRangoNumeracion
            ORDER BY Id_TipoDocumentoRangoNumeracion;

            SELECT TOP (1) r.IdRole
            FROM dbo.T_Role r
            LEFT JOIN dbo.T_Profile p
                ON p.IdProfile = r.IdProfile
            WHERE r.TenantId = @TenantId
              AND r.Active = 1
            ORDER BY
                CASE WHEN ISNULL(p.Administrador, 0) = 1 THEN 1 ELSE 0 END,
                r.NameRole,
                r.IdRole;

            SELECT TOP (1) IdProfile
            FROM dbo.T_Profile
            WHERE Active = 1
            ORDER BY
                CASE WHEN ISNULL(Administrador, 0) = 1 THEN 1 ELSE 0 END,
                NameProfile,
                IdProfile;
            """;

        await session.OpenAsync(cancellationToken);
        using var multi = await session.Connection.QueryMultipleAsync(
            session.Command(sql, null, cancellationToken));

        var roles = (await multi.ReadAsync<LookupOption>()).ToList();
        var profiles = (await multi.ReadAsync<LookupOption>()).ToList();
        var tiendas = (await multi.ReadAsync<LookupOption>()).ToList();
        var tiposDocumento = (await multi.ReadAsync<LookupOption>()).ToList();
        var defaultRoleId = await multi.ReadSingleOrDefaultAsync<int?>();
        var defaultProfileId = await multi.ReadSingleOrDefaultAsync<int?>();
        var defaultStoreId = tiendas.FirstOrDefault()?.Id;
        return new ConfigurationFormOptions(
            roles,
            profiles,
            tiendas,
            tiposDocumento,
            defaultRoleId,
            defaultProfileId,
            defaultStoreId);
    }
}
