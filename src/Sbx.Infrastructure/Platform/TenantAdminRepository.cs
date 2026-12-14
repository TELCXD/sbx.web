using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Platform;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Platform;

public sealed class TenantAdminRepository(IDbSession session) : ITenantAdminRepository
{
    public async Task<IReadOnlyList<TenantAdminListItem>> ListAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                t.TenantId,
                ISNULL(t.Nombre, N'') AS Nombre,
                ISNULL(t.Activo, 1) AS Activo,
                t.CorreoContacto,
                t.Telefono,
                t.[Plan],
                (
                    SELECT COUNT(*)
                    FROM dbo.T_Tienda s
                    WHERE s.TenantId = t.TenantId
                ) AS StoreCount,
                (
                    SELECT COUNT(*)
                    FROM dbo.T_User u
                    WHERE u.TenantId = t.TenantId
                      AND ISNULL(u.Active, 0) = 1
                ) AS UserCount,
                t.CreationDate,
                t.BloqueadoAt
            FROM dbo.T_Tenant t
            ORDER BY ISNULL(t.Activo, 1) DESC, t.Nombre, t.TenantId;
            """;

        var rows = await session.Connection.QueryAsync<TenantListRow>(
            session.Command(sql, null, cancellationToken));
        return rows
            .Select(row => new TenantAdminListItem(
                row.TenantId,
                row.Nombre,
                row.Activo,
                row.CorreoContacto,
                row.Telefono,
                row.Plan,
                row.StoreCount,
                row.UserCount,
                row.CreationDate,
                row.BloqueadoAt))
            .ToList();
    }

    public async Task<TenantAdminDetailsDto?> GetByIdAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                t.TenantId,
                ISNULL(t.Nombre, N'') AS Nombre,
                ISNULL(t.Activo, 1) AS Activo,
                t.CorreoContacto,
                t.Telefono,
                t.[Plan],
                t.Notas,
                (
                    SELECT COUNT(*)
                    FROM dbo.T_Tienda s
                    WHERE s.TenantId = t.TenantId
                ) AS StoreCount,
                (
                    SELECT COUNT(*)
                    FROM dbo.T_User u
                    WHERE u.TenantId = t.TenantId
                      AND ISNULL(u.Active, 0) = 1
                ) AS UserCount,
                t.CreationDate,
                t.BloqueadoAt
            FROM dbo.T_Tenant t
            WHERE t.TenantId = @tenantId;
            """;

        var row = await session.Connection.QuerySingleOrDefaultAsync<TenantDetailsRow>(
            session.Command(sql, new { tenantId }, cancellationToken));
        return row is null
            ? null
            : new TenantAdminDetailsDto(
                row.TenantId,
                row.Nombre,
                row.Activo,
                row.CorreoContacto,
                row.Telefono,
                row.Plan,
                row.Notas,
                row.StoreCount,
                row.UserCount,
                row.CreationDate,
                row.BloqueadoAt);
    }

    public async Task<TenantAdminRecordDto?> GetRecordAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string tenantSql = """
            SELECT
                t.TenantId,
                ISNULL(t.Nombre, N'') AS Nombre,
                ISNULL(t.Activo, 0) AS Activo,
                t.CorreoContacto,
                t.Telefono,
                t.[Plan],
                t.Notas,
                t.CreationDate,
                t.UpdateDate,
                t.BloqueadoAt,
                blocked.UserName AS BloqueadoPorNombre,
                creator.UserName AS CreadoPorNombre
            FROM dbo.T_Tenant t
            LEFT JOIN dbo.T_User blocked
                ON blocked.IdUser = t.BloqueadoPor
            LEFT JOIN dbo.T_User creator
                ON creator.IdUser = t.IdUserAction
            WHERE t.TenantId = @TenantId;
            """;

        var tenant = await session.Connection.QuerySingleOrDefaultAsync<TenantRecordRow>(
            session.Command(tenantSql, new { TenantId = tenantId }, cancellationToken));
        if (tenant is null)
        {
            return null;
        }

        const string storesSql = """
            SELECT
                s.IdTienda,
                ISNULL(s.NombreRazonSocial, N'') AS NombreRazonSocial,
                s.NumeroDocumento,
                s.Telefono,
                s.CorreoDistribucion,
                s.Direccion
            FROM dbo.T_Tienda s
            WHERE s.TenantId = @TenantId
            ORDER BY s.IdTienda;
            """;
        var stores = (await session.Connection.QueryAsync<TenantStoreRow>(
            session.Command(storesSql, new { TenantId = tenantId }, cancellationToken))).ToList();

        const string usersSql = """
            SELECT
                u.IdUser,
                ISNULL(u.UserName, N'') AS UserName,
                LTRIM(RTRIM(ISNULL(u.Name, N'') + N' ' + ISNULL(u.LastName, N''))) AS NombreCompleto,
                u.Email,
                r.NameRole AS RoleName,
                ISNULL(u.Active, 0) AS Active
            FROM dbo.T_User u
            LEFT JOIN dbo.T_Role r
                ON r.IdRole = u.IdRole
               AND r.TenantId = u.TenantId
            WHERE u.TenantId = @TenantId
            ORDER BY u.IdUser;
            """;
        var users = (await session.Connection.QueryAsync<TenantUserRow>(
            session.Command(usersSql, new { TenantId = tenantId }, cancellationToken))).ToList();

        return new TenantAdminRecordDto(
            tenant.TenantId,
            tenant.Nombre,
            tenant.Activo,
            tenant.CorreoContacto,
            tenant.Telefono,
            tenant.Plan,
            tenant.Notas,
            tenant.CreationDate,
            tenant.UpdateDate,
            tenant.BloqueadoAt,
            tenant.BloqueadoPorNombre,
            tenant.CreadoPorNombre,
            stores.Select(store => new TenantAdminStoreDto(
                store.IdTienda,
                store.NombreRazonSocial,
                store.NumeroDocumento,
                store.Telefono,
                store.CorreoDistribucion,
                store.Direccion)).ToList(),
            users.Select(user => new TenantAdminUserDto(
                user.IdUser,
                user.UserName,
                user.NombreCompleto,
                user.Email,
                user.RoleName,
                user.Active)).ToList());
    }

    public async Task<int> CreateAsync(
        TenantProvisionRequest request,
        string passwordHash,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            const string conflictSql = """
                SELECT
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.T_User WHERE UserName = @UserName
                    ) THEN 1 ELSE 0 END AS BIT) AS UserNameExists,
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.T_User WHERE Email = @Email
                    ) THEN 1 ELSE 0 END AS BIT) AS EmailExists,
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.T_User WHERE UserName = @Email
                    ) THEN 1 ELSE 0 END AS BIT) AS EmailMatchesUserName,
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.T_User WHERE Email = @UserName
                    ) THEN 1 ELSE 0 END AS BIT) AS UserNameMatchesEmail;
                """;
            var conflict = await session.Connection.QuerySingleAsync<ProvisionConflictRow>(
                session.Command(conflictSql, new
                {
                    UserName = request.AdminUserName,
                    Email = request.AdminEmail
                }, cancellationToken));

            if (conflict.UserNameExists)
            {
                throw new TenantAdminConflictException(
                    TenantAdminConflictField.UserName,
                    "El nombre de usuario ya existe. Genere uno nuevo o elija otro.");
            }

            if (conflict.EmailExists)
            {
                throw new TenantAdminConflictException(
                    TenantAdminConflictField.Email,
                    "El correo del administrador ya está registrado. Use otro correo.");
            }

            if (conflict.UserNameMatchesEmail)
            {
                throw new TenantAdminConflictException(
                    TenantAdminConflictField.UserName,
                    "El nombre de usuario no se puede usar porque coincide con el correo de otro usuario. Elija otro.");
            }

            if (conflict.EmailMatchesUserName)
            {
                throw new TenantAdminConflictException(
                    TenantAdminConflictField.Email,
                    "El correo no se puede usar porque coincide con el nombre de usuario de otro usuario. Elija otro.");
            }

            const string tenantSql = """
                INSERT INTO dbo.T_Tenant
                    (Nombre, Activo, CorreoContacto, Telefono, [Plan], Notas,
                     CreationDate, IdUserAction)
                VALUES
                    (@Nombre, 1, @CorreoContacto, @Telefono, @Plan, @Notas,
                     @Now, @IdUserAction);

                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;
            var tenantId = await session.Connection.QuerySingleAsync<int>(
                session.Command(tenantSql, new
                {
                    request.Nombre,
                    request.CorreoContacto,
                    request.Telefono,
                    request.Plan,
                    request.Notas,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));

            const string storeIdSql = """
                SELECT ISNULL(MAX(IdTienda), 0) + 1
                FROM dbo.T_Tienda WITH (UPDLOCK, HOLDLOCK);
                """;
            var idTienda = await session.Connection.QuerySingleAsync<int>(
                session.Command(storeIdSql, null, cancellationToken));

            const string storeSql = """
                INSERT INTO dbo.T_Tienda
                    (IdTienda, TenantId, NombreRazonSocial, NumeroDocumento,
                     CorreoDistribucion, Telefono, Direccion, CreationDate, IdUserAction)
                VALUES
                    (@IdTienda, @TenantId, @NombreRazonSocial, @NumeroDocumento,
                     @CorreoDistribucion, @Telefono, @Direccion, @Now, @IdUserAction);
                """;
            await session.Connection.ExecuteAsync(
                session.Command(storeSql, new
                {
                    IdTienda = idTienda,
                    TenantId = tenantId,
                    NombreRazonSocial = request.StoreName,
                    NumeroDocumento = request.StoreDocument,
                    CorreoDistribucion = request.StoreEmail,
                    Telefono = request.StorePhone,
                    Direccion = request.StoreAddress,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));

            const string roleSql = """
                INSERT INTO dbo.T_Role
                    (TenantId, NameRole, IdProfile, Active, CreationDate, IdUserAction)
                VALUES
                    (@TenantId, N'Administrador', 1, 1, @Now, NULL);

                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;
            var idRole = await session.Connection.QuerySingleAsync<int>(
                session.Command(roleSql, new
                {
                    TenantId = tenantId,
                    Now = now
                }, cancellationToken));

            const string userSql = """
                INSERT INTO dbo.T_User
                    (TenantId, IdTienda, Name, LastName, Email, IdRole,
                     UserName, Password, CreationDate, Active, IsPlatformAdmin)
                VALUES
                    (@TenantId, @IdTienda, @FirstName, @LastName, @Email, @IdRole,
                     @UserName, @PasswordHash, @Now, 1, 0);
                """;
            await session.Connection.ExecuteAsync(
                session.Command(userSql, new
                {
                    TenantId = tenantId,
                    IdTienda = idTienda,
                    FirstName = request.AdminFirstName,
                    LastName = request.AdminLastName,
                    Email = request.AdminEmail,
                    IdRole = idRole,
                    UserName = request.AdminUserName,
                    PasswordHash = passwordHash,
                    Now = now
                }, cancellationToken));

            const string copyParametersSql = """
                INSERT INTO dbo.T_Parametros (TenantId, Nombre, Value)
                SELECT @TenantId, p.Nombre, p.Value
                FROM dbo.T_Parametros p
                WHERE p.TenantId = @TemplateTenant
                  AND NOT EXISTS
                  (
                      SELECT 1
                      FROM dbo.T_Parametros np
                      WHERE np.TenantId = @TenantId
                        AND np.Nombre = p.Nombre
                  );
                """;
            await session.Connection.ExecuteAsync(
                session.Command(copyParametersSql, new
                {
                    TenantId = tenantId,
                    TemplateTenant = 1
                }, cancellationToken));

            const string copyRangesSql = """
                INSERT INTO dbo.T_RangoNumeracion
                    (TenantId, IdTienda, Id_TipoDocumentoRangoNumeracion, Prefijo,
                     NumeroDesde, NumeroHasta, Consecutivo, NumeroResolucion, ClaveTecnica,
                     FechaExpedicion, FechaVencimiento, Vencido, Active, EnUso,
                     DocElectronico, CreationDate, IdUserAction)
                SELECT
                    @TenantId, @IdTienda, r.Id_TipoDocumentoRangoNumeracion, r.Prefijo,
                    r.NumeroDesde, r.NumeroHasta, r.NumeroDesde - 1, r.NumeroResolucion,
                    r.ClaveTecnica, r.FechaExpedicion, r.FechaVencimiento, r.Vencido,
                    r.Active, 0, r.DocElectronico, @Now, NULL
                FROM dbo.T_RangoNumeracion r
                WHERE r.TenantId = @TemplateTenant
                  AND r.IdTienda = @TemplateStore;
                """;
            await session.Connection.ExecuteAsync(
                session.Command(copyRangesSql, new
                {
                    TenantId = tenantId,
                    IdTienda = idTienda,
                    TemplateTenant = 1,
                    TemplateStore = 1,
                    Now = now
                }, cancellationToken));

            await session.CommitAsync(cancellationToken);
            return tenantId;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            await session.RollbackAsync(cancellationToken);
            throw new InvalidOperationException(
                "Ya existe una empresa, tienda o usuario con los mismos datos únicos.",
                exception);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> UpdateAsync(
        int tenantId,
        TenantUpdateRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Tenant
            SET Nombre = @Nombre,
                CorreoContacto = @CorreoContacto,
                Telefono = @Telefono,
                [Plan] = @Plan,
                Notas = @Notas,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId;
            """;

        try
        {
            var affected = await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    TenantId = tenantId,
                    request.Nombre,
                    request.CorreoContacto,
                    request.Telefono,
                    request.Plan,
                    request.Notas,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));
            return affected == 1;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException("Ya existe una empresa con ese nombre.", exception);
        }
    }

    public async Task<bool> SetActiveAsync(
        int tenantId,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Tenant
            SET Activo = @Active,
                BloqueadoAt = CASE WHEN @Active = 1 THEN NULL ELSE @Now END,
                BloqueadoPor = CASE WHEN @Active = 1 THEN NULL ELSE @IdUserAction END,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                TenantId = tenantId,
                Active = active,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));
        return affected == 1;
    }

    public async Task ResetDataAsync(
        int tenantId,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            const string tenantSql = """
                UPDATE dbo.T_Tenant
                SET UpdateDate = @Now,
                    IdUserAction = @IdUserAction
                WHERE TenantId = @TenantId;

                SELECT CAST(@@ROWCOUNT AS INT);
                """;
            var updated = await session.Connection.QuerySingleAsync<int>(
                session.Command(tenantSql, new
                {
                    TenantId = tenantId,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));
            if (updated == 0)
            {
                throw new InvalidOperationException("El tenant no existe.");
            }

            const string adminSql = """
                SELECT COUNT(*)
                FROM dbo.T_User u
                LEFT JOIN dbo.T_Role r
                    ON r.IdRole = u.IdRole
                   AND r.TenantId = u.TenantId
                WHERE u.TenantId = @TenantId
                  AND (u.IsPlatformAdmin = 1 OR r.IdProfile = 1);
                """;
            var adminCount = await session.Connection.QuerySingleAsync<int>(
                session.Command(adminSql, new { TenantId = tenantId }, cancellationToken));
            if (adminCount == 0)
            {
                throw new InvalidOperationException(
                    "La empresa no tiene un usuario administrador; no se puede restablecer.");
            }

            const string clearReferencesSql = """
                UPDATE dbo.T_Tienda SET IdUserAction = NULL WHERE TenantId = @TenantId;
                UPDATE dbo.T_Role SET IdUserAction = NULL WHERE TenantId = @TenantId;
                UPDATE dbo.T_RangoNumeracion SET IdUserAction = NULL WHERE TenantId = @TenantId;
                UPDATE dbo.TR_Role_Menu SET IdUserAction = NULL WHERE TenantId = @TenantId;
                UPDATE dbo.T_CredencialesApi SET IdUserAction = NULL WHERE TenantId = @TenantId;
                UPDATE dbo.T_User SET IdUserAction = NULL WHERE TenantId = @TenantId;
                UPDATE dbo.T_Cliente SET IdUserAction = NULL
                WHERE TenantId = @TenantId
                  AND (NombreRazonSocial = N'Consumidor final' OR NumeroDocumento = N'222222222222');
                UPDATE dbo.T_Vendedor SET IdUserAction = NULL
                WHERE TenantId = @TenantId
                  AND (NumeroDocumento = N'333' OR Nombre = N'Usuario Pos');
                """;
            await session.Connection.ExecuteAsync(
                session.Command(clearReferencesSql, new { TenantId = tenantId }, cancellationToken));

            const string deleteDataSql = """
                SET XACT_ABORT ON;

                -- Rompe el ciclo cotización ↔ venta ↔ venta suspendida antes de borrar:
                -- T_Cotizacion.IdVenta -> T_Ventas y T_Ventas_Suspendidas.IdCotizacion -> T_Cotizacion.
                UPDATE dbo.T_Cotizacion
                SET IdVenta = NULL
                WHERE TenantId = @TenantId
                  AND IdVenta IS NOT NULL;

                UPDATE dbo.T_Ventas_Suspendidas
                SET IdCotizacion = NULL,
                    IdVenta = NULL
                WHERE TenantId = @TenantId
                  AND (IdCotizacion IS NOT NULL OR IdVenta IS NOT NULL);

                DELETE FROM dbo.T_NotaCreditoDetalle WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_NotaCredito WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_DetalleVenta_Suspendidas WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_PagosVenta_Suspendidas WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Ventas_Suspendidas WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_DetalleCotizacion WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Cotizacion WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_DetalleVenta WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_PagosVenta WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Ventas WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_InvoiceOutbox WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_ArmadoPaqueteDetalle WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_ArmadoPaquete WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_DetalleEntradasInventario WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_EntradasInventario WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_DetalleSalidasInventario WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_SalidasInventario WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Pagos WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Gastos WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_AperturaCierreCaja WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_StockActual WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_ProductoPaqueteComponentes WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Producto_grupo_detalle WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_CodigosBarras WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_ConversionesProducto WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_PromocionesProductos WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Promociones WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_PreciosProducto WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_PreciosCliente WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_ProductoPresentaciones WHERE TenantId = @TenantId AND IdPresentacionPadre IS NOT NULL;
                DELETE FROM dbo.T_ProductoPresentaciones WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Productos WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Proveedores WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Cliente
                WHERE TenantId = @TenantId
                  AND ISNULL(NombreRazonSocial, N'') <> N'Consumidor final'
                  AND ISNULL(NumeroDocumento, N'') <> N'222222222222';
                DELETE FROM dbo.T_Vendedor
                WHERE TenantId = @TenantId
                  AND ISNULL(NumeroDocumento, N'') <> N'333'
                  AND ISNULL(Nombre, N'') <> N'Usuario Pos';
                DELETE FROM dbo.T_Categorias WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_Marcas WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_ListasPrecios WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_PrintJob WHERE TenantId = @TenantId;
                DELETE FROM dbo.T_AuditLog WHERE TenantId = @TenantId;
                DELETE FROM dbo.TR_User_Menu WHERE TenantId = @TenantId;
                """;
            await session.Connection.ExecuteAsync(
                session.Command(deleteDataSql, new { TenantId = tenantId }, cancellationToken));

            const string deleteUsersSql = """
                DELETE u
                FROM dbo.T_User u
                LEFT JOIN dbo.T_Role r
                    ON r.IdRole = u.IdRole
                   AND r.TenantId = u.TenantId
                WHERE u.TenantId = @TenantId
                  AND u.IsPlatformAdmin = 0
                  AND (r.IdProfile IS NULL OR r.IdProfile <> 1);
                """;
            await session.Connection.ExecuteAsync(
                session.Command(deleteUsersSql, new { TenantId = tenantId }, cancellationToken));

            if (tenantId != TemplateTenantId)
            {
                const string resetParametersSql = """
                    DELETE FROM dbo.T_Parametros WHERE TenantId = @TenantId;
                    INSERT INTO dbo.T_Parametros (TenantId, Nombre, Value)
                    SELECT @TenantId, p.Nombre, p.Value
                    FROM dbo.T_Parametros p
                    WHERE p.TenantId = @TemplateTenant;
                    """;
                await session.Connection.ExecuteAsync(
                    session.Command(resetParametersSql, new
                    {
                        TenantId = tenantId,
                        TemplateTenant = TemplateTenantId
                    }, cancellationToken));
            }

            const string resetRangesSql = """
                UPDATE dbo.T_RangoNumeracion
                SET Consecutivo = NumeroDesde - 1,
                    EnUso = 0
                WHERE TenantId = @TenantId;

                SET XACT_ABORT OFF;
                """;
            await session.Connection.ExecuteAsync(
                session.Command(resetRangesSql, new { TenantId = tenantId }, cancellationToken));

            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private const int TemplateTenantId = 1;

    public async Task<bool> IsTenantActiveAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ISNULL(Activo, 0)
            FROM dbo.T_Tenant
            WHERE TenantId = @tenantId;
            """;

        var active = await session.Connection.QuerySingleOrDefaultAsync<bool?>(
            new CommandDefinition(
                sql,
                new { tenantId },
                session.Transaction,
                cancellationToken: cancellationToken));
        return active == true;
    }

    private sealed class TenantRecordRow
    {
        public int TenantId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public string? CorreoContacto { get; set; }
        public string? Telefono { get; set; }
        public string? Plan { get; set; }
        public string? Notas { get; set; }
        public DateTime? CreationDate { get; set; }
        public DateTime? UpdateDate { get; set; }
        public DateTime? BloqueadoAt { get; set; }
        public string? BloqueadoPorNombre { get; set; }
        public string? CreadoPorNombre { get; set; }
    }

    private sealed class TenantStoreRow
    {
        public int IdTienda { get; set; }
        public string NombreRazonSocial { get; set; } = string.Empty;
        public string? NumeroDocumento { get; set; }
        public string? Telefono { get; set; }
        public string? CorreoDistribucion { get; set; }
        public string? Direccion { get; set; }
    }

    private sealed class TenantUserRow
    {
        public int IdUser { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string NombreCompleto { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? RoleName { get; set; }
        public bool Active { get; set; }
    }

    private sealed class ProvisionConflictRow
    {
        public bool UserNameExists { get; set; }
        public bool EmailExists { get; set; }
        public bool EmailMatchesUserName { get; set; }
        public bool UserNameMatchesEmail { get; set; }
    }

    private sealed class TenantListRow
    {
        public int TenantId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public string? CorreoContacto { get; set; }
        public string? Telefono { get; set; }
        public string? Plan { get; set; }
        public int StoreCount { get; set; }
        public int UserCount { get; set; }
        public DateTime? CreationDate { get; set; }
        public DateTime? BloqueadoAt { get; set; }
    }

    private sealed class TenantDetailsRow
    {
        public int TenantId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public string? CorreoContacto { get; set; }
        public string? Telefono { get; set; }
        public string? Plan { get; set; }
        public string? Notas { get; set; }
        public int StoreCount { get; set; }
        public int UserCount { get; set; }
        public DateTime? CreationDate { get; set; }
        public DateTime? BloqueadoAt { get; set; }
    }
}
