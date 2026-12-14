using System.Net.Mail;
using Sbx.Application.Abstractions;

namespace Sbx.Application.Platform;

public interface ICreateTenantAdminUseCase
{
    Task<int> ExecuteAsync(
        TenantProvisionRequest request,
        CancellationToken cancellationToken);
}

public interface IUpdateTenantAdminUseCase
{
    Task ExecuteAsync(
        int tenantId,
        TenantUpdateRequest request,
        CancellationToken cancellationToken);
}

public interface ISetTenantAdminActiveUseCase
{
    Task ExecuteAsync(
        int tenantId,
        bool active,
        CancellationToken cancellationToken);
}

public interface ITenantResetUseCase
{
    Task ExecuteAsync(
        int tenantId,
        CancellationToken cancellationToken);
}

public sealed class CreateTenantAdminHandler(
    IClock clock,
    ICurrentUser currentUser,
    IPlatformAdminContext platformAdmin,
    IPasswordHasher passwordHasher,
    ITenantAdminRepository repository) : ICreateTenantAdminUseCase
{
    public async Task<int> ExecuteAsync(
        TenantProvisionRequest request,
        CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        ArgumentNullException.ThrowIfNull(request);
        var normalized = TenantAdminValidator.Normalize(request);

        if (normalized.AdminPassword.Length < 6)
        {
            throw new ArgumentException(
                "La contraseña del administrador debe tener al menos 6 caracteres.",
                nameof(request));
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        return await repository.CreateAsync(
            normalized,
            passwordHasher.Hash(normalized.AdminPassword),
            userId,
            now,
            cancellationToken);
    }

    private void EnsurePlatformAdmin()
    {
        if (!platformAdmin.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("No tiene permiso de administración de plataforma.");
        }
    }
}

public sealed class UpdateTenantAdminHandler(
    IClock clock,
    ICurrentUser currentUser,
    IPlatformAdminContext platformAdmin,
    ITenantAdminRepository repository) : IUpdateTenantAdminUseCase
{
    public async Task ExecuteAsync(
        int tenantId,
        TenantUpdateRequest request,
        CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        ArgumentNullException.ThrowIfNull(request);
        if (tenantId <= 0)
        {
            throw new ArgumentException("El tenant es inválido.", nameof(tenantId));
        }

        var normalized = TenantAdminValidator.Normalize(request);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.UpdateAsync(
            tenantId,
            normalized,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El tenant no existe.");
        }
    }

    private void EnsurePlatformAdmin()
    {
        if (!platformAdmin.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("No tiene permiso de administración de plataforma.");
        }
    }
}

public sealed class SetTenantAdminActiveHandler(
    IClock clock,
    ICurrentUser currentUser,
    IPlatformAdminContext platformAdmin,
    ITenantAdminRepository repository) : ISetTenantAdminActiveUseCase
{
    public async Task ExecuteAsync(
        int tenantId,
        bool active,
        CancellationToken cancellationToken)
    {
        EnsurePlatformAdmin();
        if (tenantId <= 0)
        {
            throw new ArgumentException("El tenant es inválido.", nameof(tenantId));
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var updated = await repository.SetActiveAsync(
            tenantId,
            active,
            userId,
            now,
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El tenant no existe.");
        }
    }

    private void EnsurePlatformAdmin()
    {
        if (!platformAdmin.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("No tiene permiso de administración de plataforma.");
        }
    }
}

public sealed class TenantResetHandler(
    IClock clock,
    ICurrentUser currentUser,
    IPlatformAdminContext platformAdmin,
    ITenantAdminRepository repository) : ITenantResetUseCase
{
    public async Task ExecuteAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        if (!platformAdmin.IsPlatformAdmin)
        {
            throw new UnauthorizedAccessException("No tiene permiso de administración de plataforma.");
        }

        if (tenantId <= 0)
        {
            throw new ArgumentException("El tenant es inválido.", nameof(tenantId));
        }

        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        await repository.ResetDataAsync(
            tenantId,
            userId,
            now,
            cancellationToken);
    }
}

internal static class TenantAdminValidator
{
    public static TenantProvisionRequest Normalize(TenantProvisionRequest request)
    {
        var name = Required(request.Nombre, "El nombre del tenant", 100);
        var storeName = Required(request.StoreName, "El nombre de la tienda", 100);
        var userName = Required(request.AdminUserName, "El usuario administrador", 50);
        var email = Required(request.AdminEmail, "El correo del administrador", 50);
        try
        {
            _ = new MailAddress(email);
        }
        catch (FormatException)
        {
            throw new ArgumentException("El correo del administrador no es válido.", nameof(request));
        }

        var password = Required(request.AdminPassword, "La contraseña", 200);
        return request with
        {
            Nombre = name,
            CorreoContacto = Optional(request.CorreoContacto, 100),
            Telefono = Optional(request.Telefono, 20),
            Plan = Optional(request.Plan, 50),
            Notas = Optional(request.Notas, 500),
            StoreName = storeName,
            StoreDocument = Optional(request.StoreDocument, 11),
            StorePhone = Optional(request.StorePhone, 10),
            StoreEmail = Optional(request.StoreEmail, 100),
            StoreAddress = Optional(request.StoreAddress, 200),
            AdminUserName = userName,
            AdminEmail = email,
            AdminFirstName = Optional(request.AdminFirstName, 50) ?? string.Empty,
            AdminLastName = Optional(request.AdminLastName, 50) ?? string.Empty,
            AdminPassword = password
        };
    }

    public static TenantUpdateRequest Normalize(TenantUpdateRequest request)
        => new(
            Required(request.Nombre, "El nombre del tenant", 100),
            Optional(request.CorreoContacto, 100),
            Optional(request.Telefono, 20),
            Optional(request.Plan, 50),
            Optional(request.Notas, 500));

    private static string Required(string? value, string label, int maxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ArgumentException($"{label} es obligatorio.");
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"{label} no puede superar {maxLength} caracteres.");
        }

        return trimmed;
    }

    private static string? Optional(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"El valor no puede superar {maxLength} caracteres.");
        }

        return trimmed;
    }
}
