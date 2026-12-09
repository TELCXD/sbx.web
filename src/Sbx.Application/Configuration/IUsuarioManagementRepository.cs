using Sbx.Domain.Identity;

namespace Sbx.Application.Configuration;

public interface IUsuarioManagementRepository
{
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken);
    Task<int> CreateAsync(
        UsuarioWriteRequest request,
        string passwordHash,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> UpdateAsync(
        int id,
        UsuarioWriteRequest request,
        string? passwordHash,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> DeactivateAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
