using Sbx.Application.Auth;

namespace Sbx.Application.Services;

public interface IAuthService
{
    Task<LoginResult?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
}
