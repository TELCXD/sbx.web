using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Cash;

public interface ICashPaymentService
{
    Task<CashPaymentDto> CreateAsync(
        CreateCashPaymentCommand command,
        CancellationToken cancellationToken);

    Task VoidAsync(
        VoidCashPaymentCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CashPaymentDto>> ListBySessionAsync(
        int idTienda,
        int sessionId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CashPaymentDto>> ListAsync(
        int idTienda,
        CashPaymentFilter filter,
        CancellationToken cancellationToken);

    Task<CashAvailabilityDto?> GetAvailabilityAsync(
        int idTienda,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SupplierLookupItem>> SearchSuppliersAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken);
}

public sealed class CashPaymentService(
    ICashRepository cashRepository,
    ICashPaymentRepository paymentRepository,
    IClock clock,
    ICurrentUser currentUser) : ICashPaymentService
{
    private const decimal MaxAmount = 99_999_999.99m;

    public async Task<CashPaymentDto> CreateAsync(
        CreateCashPaymentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "caja", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);

        if (command.IdTienda <= 0)
        {
            throw new ArgumentException("La tienda es obligatoria.", nameof(command));
        }

        if (command.Amount <= 0 || command.Amount > MaxAmount)
        {
            throw new ArgumentException("El valor del pago debe ser mayor que cero.", nameof(command));
        }

        var description = (command.Description ?? string.Empty).Trim();
        if (description.Length == 0)
        {
            throw new ArgumentException("La descripción del pago es obligatoria.", nameof(command));
        }

        if (description.Length > 100)
        {
            throw new ArgumentException("La descripción no puede superar 100 caracteres.", nameof(command));
        }

        var reference = string.IsNullOrWhiteSpace(command.Reference)
            ? null
            : command.Reference.Trim();
        if (reference is { Length: > 50 })
        {
            throw new ArgumentException("La referencia no puede superar 50 caracteres.", nameof(command));
        }

        if (!CashPaymentCategories.IsValid(command.Category))
        {
            throw new ArgumentException("La categoría del pago no es válida.", nameof(command));
        }

        if (string.Equals(command.Category, CashPaymentCategories.SupplierPayment, StringComparison.Ordinal)
            && command.IdProveedor is null or <= 0)
        {
            throw new ArgumentException("Seleccione el proveedor para un pago a proveedor.", nameof(command));
        }

        if (command.IdProveedor is <= 0)
        {
            throw new ArgumentException("El proveedor seleccionado no es válido.", nameof(command));
        }

        var idUser = GetUserId();
        var open = await cashRepository.GetOpenAsync(command.IdTienda, idUser, cancellationToken)
                   ?? throw new InvalidOperationException("No hay una caja abierta para el usuario.");

        var normalized = command with
        {
            Description = description,
            Reference = reference
        };

        var now = await clock.NowAsync(cancellationToken);
        var id = await paymentRepository.CreateAsync(
            command.IdTienda,
            open.Id,
            idUser,
            normalized,
            now,
            cancellationToken);

        if (id <= 0)
        {
            throw new InvalidOperationException(
                "No se pudo registrar el pago. Verifique que la caja siga abierta y que el proveedor esté activo.");
        }

        return await paymentRepository.GetByIdAsync(command.IdTienda, id, cancellationToken)
               ?? throw new InvalidOperationException("No se pudo obtener el pago registrado.");
    }

    public async Task VoidAsync(
        VoidCashPaymentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "caja", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);

        var payment = await paymentRepository.GetByIdAsync(
            command.IdTienda,
            command.PaymentId,
            cancellationToken)
            ?? throw new InvalidOperationException("El pago no existe.");

        if (!string.Equals(payment.State, "REGISTRADO", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("El pago ya está anulado.");
        }

        var open = await cashRepository.GetOpenAsync(command.IdTienda, GetUserId(), cancellationToken)
                   ?? throw new InvalidOperationException("No hay una caja abierta para el usuario.");

        if (payment.SessionId != open.Id)
        {
            throw new InvalidOperationException("Solo puede anular pagos de su caja abierta.");
        }

        var reason = string.IsNullOrWhiteSpace(command.Reason) ? null : command.Reason.Trim();
        if (reason is { Length: > 200 })
        {
            throw new ArgumentException("El motivo de anulación no puede superar 200 caracteres.", nameof(command));
        }

        var now = await clock.NowAsync(cancellationToken);
        var voided = await paymentRepository.VoidAsync(
            command.IdTienda,
            command.PaymentId,
            GetUserId(),
            reason,
            now,
            cancellationToken);

        if (!voided)
        {
            throw new InvalidOperationException("Solo se pueden anular pagos de una caja abierta.");
        }
    }

    public Task<IReadOnlyList<CashPaymentDto>> ListBySessionAsync(
        int idTienda,
        int sessionId,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "caja", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return paymentRepository.ListBySessionAsync(idTienda, UserFilter, sessionId, cancellationToken);
    }

    public Task<IReadOnlyList<CashPaymentDto>> ListAsync(
        int idTienda,
        CashPaymentFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        PermissionGuard.Ensure(currentUser, "caja", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var normalized = filter with
        {
            Term = string.IsNullOrWhiteSpace(filter.Term) ? null : filter.Term.Trim(),
            Category = CashPaymentCategories.IsValid(filter.Category) ? filter.Category : null,
            State = string.Equals(filter.State, "REGISTRADO", StringComparison.Ordinal)
                    || string.Equals(filter.State, "ANULADO", StringComparison.Ordinal)
                ? filter.State
                : null,
            Take = Math.Clamp(filter.Take, 1, 500)
        };

        return paymentRepository.ListAsync(idTienda, UserFilter, normalized, cancellationToken);
    }

    public async Task<CashAvailabilityDto?> GetAvailabilityAsync(
        int idTienda,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "caja", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var open = await cashRepository.GetOpenAsync(idTienda, GetUserId(), cancellationToken);
        if (open is null)
        {
            return null;
        }

        var totals = await cashRepository.GetTotalsAsync(idTienda, open.Id, cancellationToken);
        return new CashAvailabilityDto(
            open.DeclaredOpeningAmount,
            totals.Cash,
            totals.CashOut,
            open.DeclaredOpeningAmount + totals.Cash - totals.CashOut);
    }

    public Task<IReadOnlyList<SupplierLookupItem>> SearchSuppliersAsync(
        int idTienda,
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "caja", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return paymentRepository.SearchSuppliersAsync(
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            Math.Clamp(take, 1, 50),
            cancellationToken);
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
