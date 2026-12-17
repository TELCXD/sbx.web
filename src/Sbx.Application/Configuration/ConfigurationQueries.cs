using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Configuration;

public sealed class ConfigurationQueries(
    IRangoNumeracionRepository rangos,
    IParametroRepository parametros,
    IUsuarioManagementRepository usuarios,
    IPermisosRepository permisos,
    IRoleManagementRepository roles,
    IRolePermissionsRepository rolePermissions,
    IConfigurationLookupRepository lookups,
    IPaymentMethodConfigRepository paymentMethodConfig,
    ICurrentUser currentUser) : IConfigurationQueries
{
    public async Task<IReadOnlyList<RangoNumeracionItem>> GetRangosAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        var options = await GetFormOptionsAsync(cancellationToken);
        var items = await rangos.ListAsync(cancellationToken);
        return items.Select(item => new RangoNumeracionItem(
            item.Id,
            item.IdTienda,
            LookupName(options.Tiendas, item.IdTienda),
            item.IdTipoDocumento,
            LookupName(options.TiposDocumento, item.IdTipoDocumento),
            item.Prefijo,
            item.NumeroDesde,
            item.NumeroHasta,
            item.Consecutivo,
            item.NumeroResolucion,
            item.ClaveTecnica,
            item.FechaExpedicion,
            item.FechaVencimiento,
            item.Vencido,
            item.Active,
            item.EnUso,
            item.DocElectronico)).ToList();
    }

    public async Task<string?> GetParametroValueAsync(string nombre, CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        return await parametros.GetValueAsync(nombre, cancellationToken);
    }

    public async Task<IReadOnlyList<ParametroItem>> GetParametrosAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        var items = await parametros.ListAsync(cancellationToken);
        return items.Select(item => new ParametroItem(item.Id, item.Nombre, item.Value)).ToList();
    }

    public async Task<IReadOnlyList<PaymentMethodSettingItem>> GetPaymentMethodsAsync(
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        return await paymentMethodConfig.ListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UsuarioItem>> GetUsuariosAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        var options = await GetFormOptionsAsync(cancellationToken);
        var items = await usuarios.ListAsync(cancellationToken);
        return items.Select(item => new UsuarioItem(
            item.Id,
            item.UserName,
            item.FirstName,
            item.LastName,
            item.Email,
            item.IdRole,
            item.IdRole is null ? null : LookupName(options.Roles, item.IdRole.Value),
            item.IdTienda,
            LookupName(options.Tiendas, item.IdTienda),
            item.Active)).ToList();
    }

    public async Task<ConfigurationFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        return await lookups.GetFormOptionsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MenuPermissionItem>> GetPermissionsAsync(
        int idUser,
        CancellationToken cancellationToken)
    {
        if (idUser <= 0)
        {
            throw new ArgumentException("El id del usuario debe ser mayor que cero.", nameof(idUser));
        }

        _ = TenantScope.GetTenantId(currentUser);
        return await permisos.GetMenusAsync(idUser, cancellationToken);
    }

    public async Task<IReadOnlyList<RoleItem>> GetRolesAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        return await roles.ListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MenuPermissionItem>> GetRolePermissionsAsync(
        int idRole,
        CancellationToken cancellationToken)
    {
        if (idRole <= 0)
        {
            throw new ArgumentException("El id del rol debe ser mayor que cero.", nameof(idRole));
        }

        _ = TenantScope.GetTenantId(currentUser);
        return await rolePermissions.GetMenusAsync(idRole, cancellationToken);
    }

    private static string LookupName(IReadOnlyList<LookupOption> options, int id)
        => options.FirstOrDefault(option => option.Id == id)?.Name ?? string.Empty;
}
