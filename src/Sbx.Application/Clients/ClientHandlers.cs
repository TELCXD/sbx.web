using System.Net.Mail;
using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Clients;

public interface ICreateClientUseCase
{
    Task<int> ExecuteAsync(
        ClientWriteRequest request,
        CancellationToken cancellationToken);
}

public interface IUpdateClientUseCase
{
    Task ExecuteAsync(
        int idCliente,
        ClientWriteRequest request,
        CancellationToken cancellationToken);
}

public interface ISetClientActiveUseCase
{
    Task ExecuteAsync(
        int idCliente,
        bool active,
        CancellationToken cancellationToken);
}

public sealed class CreateClientHandler(
    IClock clock,
    ICurrentUser currentUser,
    IClientRepository repository) : ICreateClientUseCase
{
    public async Task<int> ExecuteAsync(
        ClientWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "clientes", "create");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = ClientValidator.Normalize(request);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        return await repository.CreateAsync(normalized, userId, now, cancellationToken);
    }
}

public sealed class UpdateClientHandler(
    IClock clock,
    ICurrentUser currentUser,
    IClientRepository repository) : IUpdateClientUseCase
{
    public async Task ExecuteAsync(
        int idCliente,
        ClientWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "clientes", "update");
        _ = TenantScope.GetTenantId(currentUser);
        if (idCliente <= 0)
        {
            throw new ArgumentException("El id del cliente debe ser mayor que cero.", nameof(idCliente));
        }

        var existing = await repository.GetByIdAsync(idCliente, cancellationToken)
            ?? throw new InvalidOperationException("El cliente no existe.");
        var normalized = ClientValidator.Normalize(request);
        if (existing.IsDefault)
        {
            if (!string.Equals(normalized.NombreRazonSocial, "Consumidor final", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "No se puede cambiar el nombre del cliente Consumidor final.");
            }

            if (!normalized.Estado)
            {
                throw new InvalidOperationException(
                    "No se puede desactivar el cliente Consumidor final.");
            }
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateAsync(
            idCliente,
            normalized,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El cliente no existe.");
        }
    }
}

public sealed class SetClientActiveHandler(
    IClock clock,
    ICurrentUser currentUser,
    IClientRepository repository) : ISetClientActiveUseCase
{
    public async Task ExecuteAsync(
        int idCliente,
        bool active,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "clientes", "delete");
        _ = TenantScope.GetTenantId(currentUser);
        if (idCliente <= 0)
        {
            throw new ArgumentException("El id del cliente debe ser mayor que cero.", nameof(idCliente));
        }

        if (!active && await repository.IsDefaultClientAsync(idCliente, cancellationToken))
        {
            throw new InvalidOperationException(
                "No se puede desactivar el cliente Consumidor final.");
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.SetActiveAsync(
            idCliente,
            active,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El cliente no existe.");
        }
    }
}

internal static class ClientValidator
{
    public static ClientWriteRequest Normalize(ClientWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var document = request.NumeroDocumento?.Trim();
        if (string.IsNullOrWhiteSpace(document))
        {
            throw new ArgumentException("El número de documento es obligatorio.", nameof(request));
        }

        if (document.Length > 20)
        {
            throw new ArgumentException("El documento no puede superar 20 caracteres.", nameof(request));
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

        if (request.IdTipoCliente is null or <= 0)
        {
            throw new ArgumentException("El tipo de cliente es obligatorio.", nameof(request));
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
            IdIdentificationType = request.IdIdentificationType,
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
