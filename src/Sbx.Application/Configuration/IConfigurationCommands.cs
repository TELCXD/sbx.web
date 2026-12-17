namespace Sbx.Application.Configuration;

public interface IConfigurationCommands
{
    Task<int> CreateRangoAsync(RangoNumeracionWriteRequest request, CancellationToken cancellationToken);
    Task UpdateRangoAsync(int id, RangoNumeracionWriteRequest request, CancellationToken cancellationToken);
    Task DeleteRangoAsync(int id, CancellationToken cancellationToken);

    Task<int> CreateParametroAsync(ParametroWriteRequest request, CancellationToken cancellationToken);
    Task UpdateParametroAsync(int id, ParametroWriteRequest request, CancellationToken cancellationToken);
    Task DeleteParametroAsync(int id, CancellationToken cancellationToken);
    Task SetPaymentMethodActiveAsync(
        int idMetodoPago,
        bool active,
        CancellationToken cancellationToken);

    Task<int> CreateUsuarioAsync(UsuarioWriteRequest request, CancellationToken cancellationToken);
    Task UpdateUsuarioAsync(int id, UsuarioWriteRequest request, CancellationToken cancellationToken);
    Task DeleteUsuarioAsync(int id, CancellationToken cancellationToken);

    Task SavePermissionsAsync(PermissionWriteRequest request, CancellationToken cancellationToken);

    Task<int> CreateRoleAsync(RoleWriteRequest request, CancellationToken cancellationToken);
    Task UpdateRoleAsync(int id, RoleWriteRequest request, CancellationToken cancellationToken);
    Task DeleteRoleAsync(int id, CancellationToken cancellationToken);
    Task SaveRolePermissionsAsync(RolePermissionWriteRequest request, CancellationToken cancellationToken);
}
