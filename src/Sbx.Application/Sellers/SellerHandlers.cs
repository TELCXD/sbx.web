using System.Net.Mail;
using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Sellers;

public interface ICreateSellerUseCase
{
    Task<int> ExecuteAsync(
        SellerWriteRequest request,
        CancellationToken cancellationToken);
}

public interface IUpdateSellerUseCase
{
    Task ExecuteAsync(
        int idVendedor,
        SellerWriteRequest request,
        CancellationToken cancellationToken);
}

public interface ISetSellerActiveUseCase
{
    Task ExecuteAsync(
        int idVendedor,
        bool active,
        CancellationToken cancellationToken);
}

public sealed class CreateSellerHandler(
    IClock clock,
    ICurrentUser currentUser,
    ISellerRepository repository) : ICreateSellerUseCase
{
    public async Task<int> ExecuteAsync(
        SellerWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "vendedores", "create");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = SellerValidator.Normalize(request);
        if (await repository.IsDocumentInUseAsync(null, normalized.NumeroDocumento, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un vendedor con ese documento.");
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        return await repository.CreateAsync(normalized, userId, now, cancellationToken);
    }
}

public sealed class UpdateSellerHandler(
    IClock clock,
    ICurrentUser currentUser,
    ISellerRepository repository) : IUpdateSellerUseCase
{
    public async Task ExecuteAsync(
        int idVendedor,
        SellerWriteRequest request,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "vendedores", "update");
        _ = TenantScope.GetTenantId(currentUser);
        if (idVendedor <= 0)
        {
            throw new ArgumentException(
                "El id del vendedor debe ser mayor que cero.",
                nameof(idVendedor));
        }

        var existing = await repository.GetByIdAsync(idVendedor, cancellationToken)
            ?? throw new InvalidOperationException("El vendedor no existe.");
        var normalized = SellerValidator.Normalize(request);
        if (await repository.IsDocumentInUseAsync(
                existing.IdVendedor,
                normalized.NumeroDocumento,
                cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un vendedor con ese documento.");
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateAsync(
            idVendedor,
            normalized,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El vendedor no existe.");
        }
    }
}

public sealed class SetSellerActiveHandler(
    IClock clock,
    ICurrentUser currentUser,
    ISellerRepository repository) : ISetSellerActiveUseCase
{
    public async Task ExecuteAsync(
        int idVendedor,
        bool active,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "vendedores", "delete");
        _ = TenantScope.GetTenantId(currentUser);
        if (idVendedor <= 0)
        {
            throw new ArgumentException(
                "El id del vendedor debe ser mayor que cero.",
                nameof(idVendedor));
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.SetActiveAsync(
            idVendedor,
            active,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El vendedor no existe.");
        }
    }
}

internal static class SellerValidator
{
    public static SellerWriteRequest Normalize(SellerWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IdIdentificationType is null or <= 0)
        {
            throw new ArgumentException(
                "El tipo de identificación es obligatorio.",
                nameof(request));
        }

        var document = request.NumeroDocumento?.Trim();
        if (string.IsNullOrWhiteSpace(document))
        {
            throw new ArgumentException(
                "El número de documento es obligatorio.",
                nameof(request));
        }

        if (document.Length > 20)
        {
            throw new ArgumentException(
                "El documento no puede superar 20 caracteres.",
                nameof(request));
        }

        var name = request.Nombre?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre es obligatorio.", nameof(request));
        }

        if (name.Length > 100)
        {
            throw new ArgumentException(
                "El nombre no puede superar 100 caracteres.",
                nameof(request));
        }

        var surname = NormalizeText(request.Apellido);
        if (surname?.Length > 100)
        {
            throw new ArgumentException(
                "El apellido no puede superar 100 caracteres.",
                nameof(request));
        }

        var address = NormalizeText(request.Direccion);
        if (address?.Length > 150)
        {
            throw new ArgumentException(
                "La dirección no puede superar 150 caracteres.",
                nameof(request));
        }

        var phone = NormalizeText(request.Telefono);
        if (phone?.Length > 20)
        {
            throw new ArgumentException(
                "El teléfono no puede superar 20 caracteres.",
                nameof(request));
        }

        var email = NormalizeText(request.Email);
        if (email is not null)
        {
            if (email.Length > 100)
            {
                throw new ArgumentException(
                    "El correo no puede superar 100 caracteres.",
                    nameof(request));
            }

            if (!MailAddress.TryCreate(email, out _))
            {
                throw new ArgumentException(
                    "El correo electrónico no es válido.",
                    nameof(request));
            }
        }

        return request with
        {
            NumeroDocumento = document,
            Nombre = name,
            Apellido = surname,
            Direccion = address,
            Telefono = phone,
            Email = email
        };
    }

    private static string? NormalizeText(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}
