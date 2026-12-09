using Sbx.Application.Abstractions;
using Sbx.Application.Auth;
using Sbx.Application.Services;
using Sbx.Domain.Identity;

namespace Sbx.UnitTests;

public class AuthServiceTests
{
    [Fact]
    public async Task LoginAsync_ReturnsPermissionsAndDisplayName()
    {
        var user = new User
        {
            Id = 7,
            TenantId = 1,
            IdTienda = 1,
            UserName = "admin",
            PasswordHash = "hash",
            IdRole = 1,
            IsAdmin = true,
            Active = true,
            FirstName = "Ana",
            LastName = "Pérez"
        };
        var permission = new Permission(5, "Ventas", "/ventas", true, true, false, false);
        var repository = new FakeUserRepository(user, [permission]);
        var service = new AuthService(repository, new FakePasswordHasher(true));

        var result = await service.LoginAsync(new LoginRequest(" admin ", "secret"), CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(7, result.UserId);
        Assert.Equal(1, result.TenantId);
        Assert.Equal(1, result.IdTienda);
        Assert.True(result.IsAdmin);
        Assert.Equal("Ana Pérez", result.DisplayName);
        Assert.Equal(new[] { "read", "create" }, result.Permissions[0].Actions);
    }

    [Fact]
    public async Task LoginAsync_OmitsMenusWithoutActions()
    {
        var user = new User
        {
            Id = 7,
            TenantId = 1,
            IdTienda = 1,
            UserName = "cajero1",
            PasswordHash = "hash",
            IdRole = 2,
            IsAdmin = false,
            Active = true
        };
        var repository = new FakeUserRepository(user, [
            new Permission(1, "Home", "home", false, false, false, false),
            new Permission(2, "Ventas", "ventas", true, true, false, false)
        ]);
        var service = new AuthService(repository, new FakePasswordHasher(true));

        var result = await service.LoginAsync(new LoginRequest("cajero1", "secret"), CancellationToken.None);

        Assert.NotNull(result);
        Assert.False(result.IsAdmin);
        var permission = Assert.Single(result.Permissions);
        Assert.Equal(2, permission.MenuId);
        Assert.Equal(new[] { "read", "create" }, permission.Actions);
    }

    [Fact]
    public async Task LoginAsync_ReturnsNullWhenPasswordIsInvalid()
    {
        var user = new User
        {
            Id = 7,
            TenantId = 1,
            IdTienda = 1,
            UserName = "admin",
            PasswordHash = "hash",
            Active = true
        };
        var service = new AuthService(
            new FakeUserRepository(user, []),
            new FakePasswordHasher(false));

        var result = await service.LoginAsync(new LoginRequest("admin", "bad"), CancellationToken.None);

        Assert.Null(result);
    }

    private sealed class FakeUserRepository(User? user, IReadOnlyList<Permission> permissions) : IUserRepository
    {
        public Task<User?> GetByUserNameAsync(string userName, CancellationToken cancellationToken)
            => Task.FromResult(user);

        public Task<IReadOnlyList<Permission>> GetPermissionsAsync(
            int userId,
            bool isAdmin,
            CancellationToken cancellationToken)
            => Task.FromResult(permissions);
    }

    private sealed class FakePasswordHasher(bool valid) : IPasswordHasher
    {
        public string Hash(string password) => "hash";

        public bool Verify(string encodedHash, string password) => valid;
    }
}
