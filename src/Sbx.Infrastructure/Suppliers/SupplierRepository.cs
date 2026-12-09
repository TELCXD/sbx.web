using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Suppliers;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Suppliers;

public sealed class SupplierRepository(IDbSession session) : ISupplierRepository
{
    public async Task<IReadOnlyList<SupplierRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                p.IdProveedor,
                ISNULL(p.NumeroDocumento, N'') AS Document,
                ISNULL(p.NombreRazonSocial, N'') AS Name,
                p.Email,
                p.Telefono AS Phone,
                ISNULL(city.CityName, N'-') AS CityName,
                CAST(ISNULL(p.Estado, 0) AS BIT) AS Active,
                CAST(CASE WHEN p.NombreRazonSocial = N'N/A' THEN 1 ELSE 0 END AS BIT) AS IsDefault,
                p.CreationDate
            FROM dbo.T_Proveedores p
            LEFT JOIN dbo.T_City city
                ON city.IdCity = p.IdCity
            WHERE p.TenantId = @TenantId
              AND (@active IS NULL OR ISNULL(p.Estado, 0) = @active)
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR ISNULL(p.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.Email, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.Telefono, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY ISNULL(p.NombreRazonSocial, N''), p.IdProveedor;
            """;

        var rows = await session.Connection.QueryAsync<SupplierListRow>(
            session.Command(sql, new { term, active, take }, cancellationToken));
        return rows.Select(row => new SupplierRecordListItem(
            row.IdProveedor,
            row.Document,
            row.Name,
            row.Email,
            row.Phone,
            row.CityName,
            row.Active,
            row.IsDefault,
            row.CreationDate)).ToList();
    }

    public async Task<SupplierDetailsDto?> GetByIdAsync(
        int idProveedor,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                p.IdProveedor,
                p.IdIdentificationType,
                ISNULL(p.NumeroDocumento, N'') AS Document,
                ISNULL(p.NombreRazonSocial, N'') AS Name,
                p.Direccion AS Address,
                p.Telefono AS Phone,
                p.Email,
                CAST(ISNULL(p.Estado, 0) AS BIT) AS Active,
                p.IdTipoResponsabilidad,
                p.IdResponsabilidadTributaria,
                p.IdTipoContribuyente,
                p.IdCountry,
                p.IdDepartament,
                p.IdCity,
                p.CreationDate,
                p.UpdateDate,
                CAST(CASE WHEN p.NombreRazonSocial = N'N/A' THEN 1 ELSE 0 END AS BIT) AS IsDefault
            FROM dbo.T_Proveedores p
            WHERE p.TenantId = @TenantId
              AND p.IdProveedor = @idProveedor;
            """;

        var row = await session.Connection.QuerySingleOrDefaultAsync<SupplierDetailsRow>(
            session.Command(sql, new { idProveedor }, cancellationToken));
        return row is null
            ? null
            : new SupplierDetailsDto(
                row.IdProveedor,
                row.IdIdentificationType,
                row.Document,
                row.Name,
                row.Address,
                row.Phone,
                row.Email,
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

    public async Task<SupplierFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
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
            """;

        using var multi = await session.Connection.QueryMultipleAsync(
            session.Command(sql, null, cancellationToken));

        var identificationTypes = (await multi.ReadAsync<SupplierLookupOption>()).ToList();
        var tipoResponsabilidades = (await multi.ReadAsync<SupplierLookupOption>()).ToList();
        var responsabilidadesTributarias = (await multi.ReadAsync<SupplierLookupOption>()).ToList();
        var tipoContribuyentes = (await multi.ReadAsync<SupplierLookupOption>()).ToList();
        var countries = (await multi.ReadAsync<SupplierLookupOption>()).ToList();
        var departments = (await multi.ReadAsync<SupplierLookupOption>()).ToList();
        var cities = (await multi.ReadAsync<SupplierLookupOption>()).ToList();

        return new SupplierFormOptions(
            identificationTypes,
            tipoResponsabilidades,
            responsabilidadesTributarias,
            tipoContribuyentes,
            countries,
            departments,
            cities);
    }

    public async Task<int> CreateAsync(
        SupplierWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Proveedores
                (TenantId, IdIdentificationType, NumeroDocumento, NombreRazonSocial, Direccion,
                 Telefono, Email, Estado, IdTipoResponsabilidad, IdResponsabilidadTributaria,
                 IdTipoContribuyente, IdCountry, IdDepartament, IdCity, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdIdentificationType, @NumeroDocumento, @NombreRazonSocial, @Direccion,
                 @Telefono, @Email, @Estado, @IdTipoResponsabilidad, @IdResponsabilidadTributaria,
                 @IdTipoContribuyente, @IdCountry, @IdDepartament, @IdCity, @Now, @IdUserAction);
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
                "Ya existe un proveedor con ese documento, razón social, correo o teléfono.",
                exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int idProveedor,
        SupplierWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Proveedores
            SET IdIdentificationType = @IdIdentificationType,
                NumeroDocumento = @NumeroDocumento,
                NombreRazonSocial = @NombreRazonSocial,
                Direccion = @Direccion,
                Telefono = @Telefono,
                Email = @Email,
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
              AND IdProveedor = @idProveedor;
            """;

        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    idProveedor,
                    request.IdIdentificationType,
                    request.NumeroDocumento,
                    request.NombreRazonSocial,
                    request.Direccion,
                    request.Telefono,
                    request.Email,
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
                "Ya existe un proveedor con ese documento, razón social, correo o teléfono.",
                exception);
        }
    }

    public async Task<bool> SetActiveAsync(
        int idProveedor,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Proveedores
            SET Estado = @active,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdProveedor = @idProveedor;
            """;

        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { idProveedor, active, now, idUserAction }, cancellationToken)) == 1;
    }

    public async Task<bool> IsDefaultSupplierAsync(
        int idProveedor,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.T_Proveedores
                WHERE TenantId = @TenantId
                  AND IdProveedor = @idProveedor
                  AND NombreRazonSocial = N'N/A'
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idProveedor }, cancellationToken));
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;

    private sealed record SupplierListRow(
        int IdProveedor,
        string Document,
        string Name,
        string? Email,
        string? Phone,
        string CityName,
        bool Active,
        bool IsDefault,
        DateTime? CreationDate);

    private sealed record SupplierDetailsRow(
        int IdProveedor,
        int? IdIdentificationType,
        string Document,
        string Name,
        string? Address,
        string? Phone,
        string? Email,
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
