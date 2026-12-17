namespace Sbx.Application.Configuration;

public interface IPaymentMethodConfigRepository
{
    Task<IReadOnlyList<PaymentMethodSettingItem>> ListAsync(CancellationToken cancellationToken);

    Task<bool> SetActiveAsync(
        int idMetodoPago,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
