using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class TenantScopeTests
{
    [Fact]
    public void GetTenantId_ReturnsCurrentTenant()
    {
        var user = new FakeCurrentUser();
        user.Set(7, 2, "admin", 3);

        Assert.Equal(2, TenantScope.GetTenantId(user));
    }

    [Fact]
    public void GetTenantId_ThrowsWhenTenantIsMissing()
    {
        Assert.Throws<InvalidOperationException>(() => TenantScope.GetTenantId(new FakeCurrentUser()));
    }

    [Fact]
    public void EnsureStore_AcceptsMatchingStore()
    {
        TenantScope.EnsureStore(3, 3);
    }

    [Fact]
    public void EnsureStore_ThrowsWhenStoreDoesNotMatch()
    {
        Assert.Throws<InvalidOperationException>(() => TenantScope.EnsureStore(4, 3));
        Assert.Throws<InvalidOperationException>(() => TenantScope.EnsureStore(3, null));
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId { get; private set; }
        public int? TenantId { get; private set; }
        public string UserName { get; private set; } = string.Empty;
        public int? IdTienda { get; private set; }
        public bool IsAdmin => false;

        public bool HasPermission(string menuUrl, string action) => false;

        public void Set(int userId, int tenantId, string userName, int idTienda)
        {
            UserId = userId;
            TenantId = tenantId;
            UserName = userName;
            IdTienda = idTienda;
        }

        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
        {
        }

        public void Clear()
        {
            UserId = null;
            TenantId = null;
            UserName = string.Empty;
            IdTienda = null;
        }
    }
}
