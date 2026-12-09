using Sbx.Domain.Identity;

namespace Sbx.Application.Auth;

public interface IUserRepository
{
    Task<User?> GetByUserNameAsync(string userName, CancellationToken cancellationToken);
    Task<IReadOnlyList<Permission>> GetPermissionsAsync(
        int userId,
        bool isAdmin,
        CancellationToken cancellationToken);
}
