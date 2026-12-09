using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Sellers;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Sellers;

public sealed class SellerRepository(IDbSession session) : ISellerRepository
{
    public async Task<IReadOnlyList<SellerRecordListItem>> ListAsync(
        string? term,
        bool? active,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                v.IdVendedor,
                ISNULL(v.NumeroDocumento, N'') AS Document,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(v.Nombre, N'') + N' ' + COALESCE(v.Apellido, N''))), N''),
                    v.NumeroDocumento,
                    N'-') AS Name,
                v.Telefono AS Phone,
                v.Email,
                CAST(ISNULL(v.Estado, 1) AS BIT) AS Active,
                v.CreationDate
            FROM dbo.T_Vendedor v
            WHERE v.TenantId = @TenantId
              AND (@active IS NULL OR ISNULL(v.Estado, 1) = @active)
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR ISNULL(v.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(v.Nombre, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(v.Apellido, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(v.Telefono, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(v.Email, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY ISNULL(v.Nombre, N''), ISNULL(v.Apellido, N''), v.IdVendedor;
            """;

        var rows = await session.Connection.QueryAsync<SellerListRow>(
            session.Command(sql, new { term, active, take }, cancellationToken));
        return rows
            .Select(row => new SellerRecordListItem(
                row.IdVendedor,
                row.Document,
                row.Name,
                row.Phone,
                row.Email,
                row.Active,
                row.CreationDate))
            .ToList();
    }

    public async Task<SellerDetailsDto?> GetByIdAsync(
        int idVendedor,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                v.IdVendedor,
                v.IdIdentificationType,
                ISNULL(v.NumeroDocumento, N'') AS Document,
                ISNULL(v.Nombre, N'') AS Name,
                v.Apellido AS Surname,
                v.Direccion AS Address,
                v.Telefono AS Phone,
                v.Email,
                CAST(ISNULL(v.Estado, 1) AS BIT) AS Active,
                v.CreationDate,
                v.UpdateDate
            FROM dbo.T_Vendedor v
            WHERE v.TenantId = @TenantId
              AND v.IdVendedor = @idVendedor;
            """;

        var row = await session.Connection.QuerySingleOrDefaultAsync<SellerDetailsRow>(
            session.Command(sql, new { idVendedor }, cancellationToken));
        return row is null
            ? null
            : new SellerDetailsDto(
                row.IdVendedor,
                row.IdIdentificationType,
                row.Document,
                row.Name,
                row.Surname,
                row.Address,
                row.Phone,
                row.Email,
                row.Active,
                row.CreationDate,
                row.UpdateDate);
    }

    public async Task<SellerFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdIdentificationType AS Id,
                ISNULL(IdentificationType, N'') AS Name
            FROM dbo.T_IdentificationType
            ORDER BY IdentificationType, IdIdentificationType;
            """;

        var identificationTypes = (await session.Connection.QueryAsync<SellerLookupOption>(
            session.Command(sql, null, cancellationToken))).ToList();
        return new SellerFormOptions(identificationTypes);
    }

    public async Task<int> CreateAsync(
        SellerWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Vendedor
                (TenantId, IdIdentificationType, NumeroDocumento, Nombre, Apellido,
                 Direccion, Telefono, Email, Estado, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdIdentificationType, @NumeroDocumento, @Nombre, @Apellido,
                 @Direccion, @Telefono, @Email, @Estado, @Now, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new
                {
                    request.IdIdentificationType,
                    request.NumeroDocumento,
                    request.Nombre,
                    request.Apellido,
                    request.Direccion,
                    request.Telefono,
                    request.Email,
                    request.Estado,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un vendedor con ese documento o teléfono.",
                exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int idVendedor,
        SellerWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Vendedor
            SET IdIdentificationType = @IdIdentificationType,
                NumeroDocumento = @NumeroDocumento,
                Nombre = @Nombre,
                Apellido = @Apellido,
                Direccion = @Direccion,
                Telefono = @Telefono,
                Email = @Email,
                Estado = @Estado,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdVendedor = @idVendedor;
            """;

        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    idVendedor,
                    request.IdIdentificationType,
                    request.NumeroDocumento,
                    request.Nombre,
                    request.Apellido,
                    request.Direccion,
                    request.Telefono,
                    request.Email,
                    request.Estado,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken)) == 1;
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un vendedor con ese documento o teléfono.",
                exception);
        }
    }

    public async Task<bool> SetActiveAsync(
        int idVendedor,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Vendedor
            SET Estado = @active,
                UpdateDate = @now,
                IdUserAction = @idUserAction
            WHERE TenantId = @TenantId
              AND IdVendedor = @idVendedor;
            """;

        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { idVendedor, active, now, idUserAction }, cancellationToken)) == 1;
    }

    public async Task<bool> IsDocumentInUseAsync(
        int? excludeId,
        string document,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.T_Vendedor
                WHERE TenantId = @TenantId
                  AND NumeroDocumento = @document
                  AND (@excludeId IS NULL OR IdVendedor <> @excludeId)
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { excludeId, document }, cancellationToken));
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;

    private sealed record SellerListRow(
        int IdVendedor,
        string Document,
        string Name,
        string? Phone,
        string? Email,
        bool Active,
        DateTime? CreationDate);

    private sealed record SellerDetailsRow(
        int IdVendedor,
        int? IdIdentificationType,
        string Document,
        string Name,
        string? Surname,
        string? Address,
        string? Phone,
        string? Email,
        bool Active,
        DateTime? CreationDate,
        DateTime? UpdateDate);
}
