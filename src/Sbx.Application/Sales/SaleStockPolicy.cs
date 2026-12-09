using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Sales;

public sealed class SaleStockPolicy(
    IParametroRepository parametroRepository,
    ICurrentUser currentUser) : ISaleStockPolicy
{
    public const string ParameterName = "Validar stock para venta";

    public async Task<bool> ShouldValidateStockAsync(CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        var value = await parametroRepository.GetValueAsync(ParameterName, cancellationToken);
        return !string.Equals(value?.Trim(), "NO", StringComparison.OrdinalIgnoreCase);
    }
}
