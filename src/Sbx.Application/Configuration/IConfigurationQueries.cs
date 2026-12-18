namespace Sbx.Application.Configuration;

public interface IConfigurationQueries
{
    Task<IReadOnlyList<RangoNumeracionItem>> GetRangosAsync(CancellationToken cancellationToken);
    Task<string?> GetParametroValueAsync(string nombre, CancellationToken cancellationToken);
    Task<IReadOnlyList<ParametroItem>> GetParametrosAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentMethodSettingItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<UsuarioItem>> GetUsuariosAsync(CancellationToken cancellationToken);
    Task<ConfigurationFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MenuPermissionItem>> GetPermissionsAsync(int idUser, CancellationToken cancellationToken);
    Task<IReadOnlyList<RoleItem>> GetRolesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MenuPermissionItem>> GetRolePermissionsAsync(int idRole, CancellationToken cancellationToken);
}
