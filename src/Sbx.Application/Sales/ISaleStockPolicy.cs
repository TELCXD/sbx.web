namespace Sbx.Application.Sales;

public interface ISaleStockPolicy
{
    Task<bool> ShouldValidateStockAsync(CancellationToken cancellationToken);
}
