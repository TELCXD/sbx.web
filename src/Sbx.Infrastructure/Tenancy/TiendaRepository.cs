using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;
using Sbx.Domain.Tenancy;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Tenancy;

public sealed class TiendaRepository(IDbSession session) : ITiendaRepository
{
    public async Task<Tienda?> GetAsync(int idTienda, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdTienda,
                   TenantId,
                   IdIdentificationType,
                   NumeroDocumento,
                   NombreRazonSocial,
                   IdTipoResponsabilidad,
                   IdResponsabilidadTributaria,
                   IdTipoContribuyente,
                   CorreoDistribucion,
                   Telefono,
                   Direccion,
                   IdCountry,
                   IdDepartament,
                   IdCity,
                   IdCodigoPostal,
                   IdActividadEconomica,
                   Logo,
                   CreationDate,
                   UpdateDate,
                   IdUserAction
            FROM dbo.T_Tienda
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<Tienda>(
            session.Command(sql, new { idTienda }, cancellationToken));
    }

    public async Task<bool> UpdateAsync(
        int idTienda,
        TiendaWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Tienda
            SET IdIdentificationType = @IdIdentificationType,
                NumeroDocumento = @NumeroDocumento,
                NombreRazonSocial = @NombreRazonSocial,
                IdTipoResponsabilidad = @IdTipoResponsabilidad,
                IdResponsabilidadTributaria = @IdResponsabilidadTributaria,
                IdTipoContribuyente = @IdTipoContribuyente,
                CorreoDistribucion = @CorreoDistribucion,
                Telefono = @Telefono,
                Direccion = @Direccion,
                IdCountry = @IdCountry,
                IdDepartament = @IdDepartament,
                IdCity = @IdCity,
                IdCodigoPostal = @IdCodigoPostal,
                IdActividadEconomica = @IdActividadEconomica,
                Logo = @Logo,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda;
            """;

        var parameters = new DynamicParameters();
        parameters.Add("idTienda", idTienda);
        parameters.Add("IdIdentificationType", request.IdIdentificationType);
        parameters.Add("NumeroDocumento", request.NumeroDocumento);
        parameters.Add("NombreRazonSocial", request.NombreRazonSocial);
        parameters.Add("IdTipoResponsabilidad", request.IdTipoResponsabilidad);
        parameters.Add("IdResponsabilidadTributaria", request.IdResponsabilidadTributaria);
        parameters.Add("IdTipoContribuyente", request.IdTipoContribuyente);
        parameters.Add("CorreoDistribucion", request.CorreoDistribucion);
        parameters.Add("Telefono", request.Telefono);
        parameters.Add("Direccion", request.Direccion);
        parameters.Add("IdCountry", request.IdCountry);
        parameters.Add("IdDepartament", request.IdDepartament);
        parameters.Add("IdCity", request.IdCity);
        parameters.Add("IdCodigoPostal", request.IdCodigoPostal);
        parameters.Add("IdActividadEconomica", request.IdActividadEconomica);
        parameters.Add(
            "Logo",
            (object?)request.Logo ?? DBNull.Value,
            DbType.Binary,
            ParameterDirection.Input,
            request.Logo is { Length: > 0 } ? request.Logo.Length : -1);
        parameters.Add("Now", now);
        parameters.Add("IdUserAction", idUserAction);

        await session.OpenAsync(cancellationToken);
        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, parameters, cancellationToken)) == 1;
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe una tienda con ese documento, razón social, correo o teléfono.",
                exception);
        }
    }

    public async Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdIdentificationType AS Id,
                   ISNULL(IdentificationType, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_IdentificationType
            ORDER BY IdentificationType, IdIdentificationType;

            SELECT IdTipoResponsabilidad AS Id,
                   ISNULL(Nombre, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_TipoResponsabilidad
            ORDER BY Nombre, IdTipoResponsabilidad;

            SELECT IdResponsabilidadTributaria AS Id,
                   ISNULL(Nombre, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_ResponsabilidadTributaria
            ORDER BY Nombre, IdResponsabilidadTributaria;

            SELECT IdTipoContribuyente AS Id,
                   ISNULL(Nombre, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_TipoContribuyente
            ORDER BY Nombre, IdTipoContribuyente;

            SELECT IdCountry AS Id,
                   ISNULL(CountryName, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_Country
            ORDER BY CountryName, IdCountry;

            SELECT IdDepartament AS Id,
                   ISNULL(DepartmentName, N'') AS Name,
                   IdCountry AS ParentId
            FROM dbo.T_Departament
            ORDER BY DepartmentName, IdDepartament;

            SELECT IdCity AS Id,
                   ISNULL(CityName, N'') AS Name,
                   IdDepartment AS ParentId
            FROM dbo.T_City
            ORDER BY CityName, IdCity;

            SELECT IdCodigoPostal AS Id,
                   ISNULL(Code, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_CodigoPostal
            ORDER BY Code, IdCodigoPostal;

            SELECT IdActividadEconomica AS Id,
                   ISNULL(Nombre, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_ActividadEconomica
            ORDER BY Nombre, IdActividadEconomica;
            """;

        await session.OpenAsync(cancellationToken);
        using var multi = await session.Connection.QueryMultipleAsync(
            session.Command(sql, null, cancellationToken));

        var identificationTypes = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var tipoResponsabilidades = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var responsabilidadesTributarias = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var tipoContribuyentes = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var countries = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var departments = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var cities = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var postalCodes = (await multi.ReadAsync<TiendaLookupOption>()).ToList();
        var actividadesEconomicas = (await multi.ReadAsync<TiendaLookupOption>()).ToList();

        return new TiendaFormOptions(
            identificationTypes,
            tipoResponsabilidades,
            responsabilidadesTributarias,
            tipoContribuyentes,
            countries,
            departments,
            cities,
            postalCodes,
            actividadesEconomicas);
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;
}
