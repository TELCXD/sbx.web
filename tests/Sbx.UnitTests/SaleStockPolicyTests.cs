using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Application.Sales;
using Sbx.Domain.Configuration;

namespace Sbx.UnitTests;

public class SaleStockPolicyTests
{
    [Theory]
    [InlineData("NO", false)]
    [InlineData(" no ", false)]
    [InlineData("SI", true)]
    [InlineData("otro", true)]
    [InlineData(null, true)]
    public async Task ShouldValidateStockAsync_UsesConfiguredParameter(string? value, bool expected)
    {
        var repository = new FakeParametroRepository(value);
        var policy = new SaleStockPolicy(repository, new FakeCurrentUser());

        var result = await policy.ShouldValidateStockAsync(CancellationToken.None);

        Assert.Equal(expected, result);
        Assert.Equal(SaleStockPolicy.ParameterName, repository.LastName);
    }

    private sealed class FakeParametroRepository(string? value) : IParametroRepository
    {
        public string? LastName { get; private set; }

        public Task<string?> GetValueAsync(string nombre, CancellationToken cancellationToken)
        {
            LastName = nombre;
            return Task.FromResult(value);
        }

        public Task<IReadOnlyList<Parametro>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Parametro>>([]);

        public Task<bool> ExistsAsync(string nombre, int? exceptId, CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<int> CreateAsync(ParametroWriteRequest request, CancellationToken cancellationToken)
            => Task.FromResult(1);

        public Task<bool> UpdateAsync(int id, ParametroWriteRequest request, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(true);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda)
        {
        }

        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
        {
        }

        public void Clear()
        {
        }
    }
}
