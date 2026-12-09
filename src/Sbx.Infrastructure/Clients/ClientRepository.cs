using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Clients;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Clients;

public sealed class ClientRepository(IDbSession session) : IClientRepository
{
    public async Task<IReadOnlyList<ClientRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                c.IdCliente,
                ISNULL(c.NumeroDocumento, N'') AS Document,
                ISNULL(c.NombreRazonSocial, N'') AS Name,
                c.Email,
                c.Telefono AS Phone,
                ISNULL(city.CityName, N'-') AS CityName,
                ISNULL(tc.Nombre, N'-') AS TipoClienteName,
                CAST(ISNULL(c.Estado, 0) AS BIT) AS Active,
                CAST(CASE WHEN c.NombreRazonSocial = N'Consumidor final' THEN 1 ELSE 0 END AS BIT) AS IsDefault,
                c.CreationDate
            FROM dbo.T_Cliente c
            LEFT JOIN dbo.T_City city
                ON city.IdCity = c.IdCity
            LEFT JOIN dbo.T_TipoCliente tc
                ON tc.IdTipoCliente = c.IdTipoCliente
               AND tc.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND (@active IS NULL OR ISNULL(c.Estado, 0) = @active)
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR ISNULL(c.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(c.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(c.Email, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(c.Telefono, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY ISNULL(c.NombreRazonSocial, N''), c.IdCliente;
            """;

        var rows = await session.Connection.QueryAsync<ClientListRow>(
            session.Command(sql, new { term, active, take }, cancellationToken));
        return rows.Select(row => new ClientRecordListItem(
            row.IdCliente,
            row.Document,
            row.Name,
            row.Email,
            row.Phone,
            row.CityName,
            row.TipoClienteName,
            row.Active,
            row.IsDefault,
            row.CreationDate)).ToList();
    }

    public async Task<ClientDetailsDto?> GetByIdAsync(
        int idCliente,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                c.IdCliente,
                c.IdIdentificationType,
                ISNULL(c.NumeroDocumento, N'') AS Document,
                ISNULL(c.NombreRazonSocial, N'') AS Name,
                c.Direccion AS Address,
                c.Telefono AS Phone,
                c.Email,
                c.IdTipoCliente,
                CAST(ISNULL(c.Estado, 0) AS BIT) AS Active,
                c.IdTipoResponsabilidad,
                c.IdResponsabilidadTributaria,
                c.IdTipoContribuyente,
                c.IdCountry,
                c.IdDepartament,
                c.IdCity,
                c.CreationDate,
                c.UpdateDate,
                CAST(CASE WHEN c.NombreRazonSocial = N'Consumidor final' THEN 1 ELSE 0 END AS BIT) AS IsDefault
            FROM dbo.T_Cliente c
            WHERE c.TenantId = @TenantId
              AND c.IdCliente = @idCliente;
            """;

        var row = await session.Connection.QuerySingleOrDefaultAsync<ClientDetailsRow>(
            session.Command(sql, new { idCliente }, cancellationToken));
        return row is null
            ? null
            : new ClientDetailsDto(
                row.IdCliente,
                row.IdIdentificationType,
                row.Document,
                row.Name,
                row.Address,
                row.Phone,
                row.Email,
                row.IdTipoCliente,
                row.Active,
                row.IdTipoResponsabilidad,
                row.IdResponsabilidadTributaria,
                row.IdTipoContribuyente,
                row.IdCountry,
                row.IdDepartament,
                row.IdCity,
                row.CreationDate,
                row.UpdateDate,
                row.IsDefault);
    }

    public async Task<ClientFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdIdentificationType AS Id,
                   ISNULL(IdentificationType, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_IdentificationType
            ORDER BY IdentificationType, IdIdentificationType;

            SELECT IdTipoCliente AS Id,
                   ISNULL(Nombre, N'') AS Name,
                   CAST(NULL AS INT) AS ParentId
            FROM dbo.T_TipoCliente
            WHERE TenantId = @TenantId
            ORDER BY Nombre, IdTipoCliente;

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
            """;

        using var multi = await session.Connection.QueryMultipleAsync(
            session.Command(sql, null, cancellationToken));

        var identificationTypes = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var tipoClientes = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var tipoResponsabilidades = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var responsabilidadesTributarias = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var tipoContribuyentes = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var countries = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var departments = (await multi.ReadAsync<ClientLookupOption>()).ToList();
        var cities = (await multi.ReadAsync<ClientLookupOption>()).ToList();

        return new ClientFormOptions(
            identificationTypes,
            tipoClientes,
            tipoResponsabilidades,
            responsabilidadesTributarias,
            tipoContribuyentes,
            countries,
            departments,
            cities);
    }

    public async Task<int> CreateAsync(
        ClientWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Cliente
                (TenantId, IdIdentificationType, NumeroDocumento, NombreRazonSocial, Direccion,
                 Telefono, Email, IdTipoCliente, Estado, IdTipoResponsabilidad,
                 IdResponsabilidadTributaria, IdTipoContribuyente, IdCountry, IdDepartament,
                 IdCity, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdIdentificationType, @NumeroDocumento, @NombreRazonSocial, @Direccion,
                 @Telefono, @Email, @IdTipoCliente, @Estado, @IdTipoResponsabilidad,
                 @IdResponsabilidadTributaria, @IdTipoContribuyente, @IdCountry, @IdDepartament,
                 @IdCity, @Now, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new
                {
                    request.IdIdentificationType,
                    request.NumeroDocumento,
                    request.NombreRazonSocial,
                    request.Direccion,
                    request.Telefono,
                    request.Email,
                    request.IdTipoCliente,
                    request.Estado,
                    request.IdTipoResponsabilidad,
                    request.IdResponsabilidadTributaria,
                    request.IdTipoContribuyente,
                    request.IdCountry,
                    request.IdDepartament,
                    request.IdCity,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un cliente con ese documento, correo o teléfono.",
                exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int idCliente,
        ClientWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Cliente
            SET IdIdentificationType = @IdIdentificationType,
                NumeroDocumento = @NumeroDocumento,
                NombreRazonSocial = @NombreRazonSocial,
                Direccion = @Direccion,
                Telefono = @Telefono,
                Email = @Email,
                IdTipoCliente = @IdTipoCliente,
                Estado = @Estado,
                IdTipoResponsabilidad = @IdTipoResponsabilidad,
                IdResponsabilidadTributaria = @IdResponsabilidadTributaria,
                IdTipoContribuyente = @IdTipoContribuyente,
                IdCountry = @IdCountry,
                IdDepartament = @IdDepartament,
                IdCity = @IdCity,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdCliente = @idCliente;
            """;

        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    idCliente,
                    request.IdIdentificationType,
                    request.NumeroDocumento,
                    request.NombreRazonSocial,
                    request.Direccion,
                    request.Telefono,
                    request.Email,
                    request.IdTipoCliente,
                    request.Estado,
                    request.IdTipoResponsabilidad,
                    request.IdResponsabilidadTributaria,
                    request.IdTipoContribuyente,
                    request.IdCountry,
                    request.IdDepartament,
                    request.IdCity,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken)) == 1;
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un cliente con ese documento, correo o teléfono.",
                exception);
        }
    }

    public async Task<bool> SetActiveAsync(
        int idCliente,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Cliente
            SET Estado = @active,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdCliente = @idCliente;
            """;

        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { idCliente, active, now, idUserAction }, cancellationToken)) == 1;
    }

    public async Task<bool> IsDefaultClientAsync(
        int idCliente,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.T_Cliente
                WHERE TenantId = @TenantId
                  AND IdCliente = @idCliente
                  AND NombreRazonSocial = N'Consumidor final'
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idCliente }, cancellationToken));
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;

    private sealed record ClientListRow(
        int IdCliente,
        string Document,
        string Name,
        string? Email,
        string? Phone,
        string CityName,
        string TipoClienteName,
        bool Active,
        bool IsDefault,
        DateTime? CreationDate);

    private sealed record ClientDetailsRow(
        int IdCliente,
        int? IdIdentificationType,
        string Document,
        string Name,
        string? Address,
        string? Phone,
        string? Email,
        int? IdTipoCliente,
        bool Active,
        int? IdTipoResponsabilidad,
        int? IdResponsabilidadTributaria,
        int? IdTipoContribuyente,
        int? IdCountry,
        int? IdDepartament,
        int? IdCity,
        DateTime? CreationDate,
        DateTime? UpdateDate,
        bool IsDefault);
}
