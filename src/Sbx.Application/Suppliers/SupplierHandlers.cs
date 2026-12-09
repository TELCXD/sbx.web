using System.Net.Mail;
using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Suppliers;

public interface ICreateSupplierUseCase
{
    Task<int> ExecuteAsync(
        SupplierWriteRequest request,
        CancellationToken cancellationToken);
}

public interface IUpdateSupplierUseCase
{
    Task ExecuteAsync(
        int idProveedor,
        SupplierWriteRequest request,
        CancellationToken cancellationToken);
}

public interface ISetSupplierActiveUseCase
{
    Task ExecuteAsync(
        int idProveedor,
        bool active,
        CancellationToken cancellationToken);
}

public sealed class CreateSupplierHandler(
    IClock clock,
    ICurrentUser currentUser,
    ISupplierRepository repository) : ICreateSupplierUseCase
{
    public async Task<int> ExecuteAsync(
        SupplierWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "proveedor", "create");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = SupplierValidator.Normalize(request);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        return await repository.CreateAsync(normalized, userId, now, cancellationToken);
    }
}

public sealed class UpdateSupplierHandler(
    IClock clock,
    ICurrentUser currentUser,
    ISupplierRepository repository) : IUpdateSupplierUseCase
{
    public async Task ExecuteAsync(
        int idProveedor,
        SupplierWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "proveedor", "update");
        _ = TenantScope.GetTenantId(currentUser);
        if (idProveedor <= 0)
        {
            throw new ArgumentException("El id del proveedor debe ser mayor que cero.", nameof(idProveedor));
        }

        var existing = await repository.GetByIdAsync(idProveedor, cancellationToken)
            ?? throw new InvalidOperationException("El proveedor no existe.");
        var normalized = SupplierValidator.Normalize(request);
        if (existing.IsDefault)
        {
            if (!string.Equals(normalized.NombreRazonSocial, "N/A", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "No se puede cambiar el nombre del proveedor N/A.");
            }

            if (!normalized.Estado)
            {
                throw new InvalidOperationException(
                    "No se puede desactivar el proveedor N/A.");
            }
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateAsync(
            idProveedor,
            normalized,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El proveedor no existe.");
        }
    }
}

public sealed class SetSupplierActiveHandler(
    IClock clock,
    ICurrentUser currentUser,
    ISupplierRepository repository) : ISetSupplierActiveUseCase
{
    public async Task ExecuteAsync(
        int idProveedor,
        bool active,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "proveedor", "delete");
        _ = TenantScope.GetTenantId(currentUser);
        if (idProveedor <= 0)
        {
            throw new ArgumentException("El id del proveedor debe ser mayor que cero.", nameof(idProveedor));
        }

        if (!active && await repository.IsDefaultSupplierAsync(idProveedor, cancellationToken))
        {
            throw new InvalidOperationException(
                "No se puede desactivar el proveedor N/A.");
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.SetActiveAsync(
            idProveedor,
            active,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El proveedor no existe.");
        }
    }
}

internal static class SupplierValidator
{
    public static SupplierWriteRequest Normalize(SupplierWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var document = request.NumeroDocumento?.Trim();
        if (string.IsNullOrWhiteSpace(document))
        {
            throw new ArgumentException("El número de documento es obligatorio.", nameof(request));
        }

        if (document.Length > 11)
        {
            throw new ArgumentException("El documento no puede superar 11 caracteres.", nameof(request));
        }

        var name = request.NombreRazonSocial?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre o razón social es obligatorio.", nameof(request));
        }

        if (name.Length > 100)
        {
            throw new ArgumentException("El nombre no puede superar 100 caracteres.", nameof(request));
        }

        if (request.IdIdentificationType is null or <= 0)
        {
            throw new ArgumentException("El tipo de identificación es obligatorio.", nameof(request));
        }

        var address = NormalizeText(request.Direccion);
        if (address?.Length > 150)
        {
            throw new ArgumentException("La dirección no puede superar 150 caracteres.", nameof(request));
        }

        var phone = NormalizeText(request.Telefono);
        if (phone?.Length > 20)
        {
            throw new ArgumentException("El teléfono no puede superar 20 caracteres.", nameof(request));
        }

        var email = NormalizeText(request.Email);
        if (email is not null)
        {
            if (email.Length > 100)
            {
                throw new ArgumentException("El correo no puede superar 100 caracteres.", nameof(request));
            }

            if (!MailAddress.TryCreate(email, out _))
            {
                throw new ArgumentException("El correo electrónico no es válido.", nameof(request));
            }
        }

        return request with
        {
            NumeroDocumento = document,
            NombreRazonSocial = name,
            Direccion = address,
            Telefono = phone,
            Email = email,
            IdTipoResponsabilidad = NormalizeId(request.IdTipoResponsabilidad),
            IdResponsabilidadTributaria = NormalizeId(request.IdResponsabilidadTributaria),
            IdTipoContribuyente = NormalizeId(request.IdTipoContribuyente),
            IdCountry = NormalizeId(request.IdCountry),
            IdDepartament = NormalizeId(request.IdDepartament),
            IdCity = NormalizeId(request.IdCity)
        };
    }

    private static string? NormalizeText(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static int? NormalizeId(int? value)
        => value is > 0 ? value : null;
}
