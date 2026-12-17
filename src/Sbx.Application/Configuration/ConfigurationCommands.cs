using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Configuration;

public sealed class ConfigurationCommands(
    IRangoNumeracionRepository rangos,
    IParametroRepository parametros,
    IUsuarioManagementRepository usuarios,
    IPermisosRepository permisos,
    IRoleManagementRepository roles,
    IRolePermissionsRepository rolePermissions,
    IPaymentMethodConfigRepository paymentMethodConfig,
    IPasswordHasher passwordHasher,
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser) : IConfigurationCommands
{
    public async Task<int> CreateRangoAsync(
        RangoNumeracionWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "create");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);
        ValidateRango(request);

        return await rangos.CreateAsync(
            Normalize(request),
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
    }

    public async Task UpdateRangoAsync(
        int id,
        RangoNumeracionWriteRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id, "rango");
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);
        ValidateRango(request);

        var updated = await rangos.UpdateAsync(
            id,
            Normalize(request),
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El rango de numeración no existe o ya fue eliminado.");
        }
    }

    public async Task DeleteRangoAsync(int id, CancellationToken cancellationToken)
    {
        ValidateId(id, "rango");
        PermissionGuard.Ensure(currentUser, "configuracion", "delete");
        _ = TenantScope.GetTenantId(currentUser);

        var deleted = await rangos.SoftDeleteAsync(id, GetUserId(), await clock.NowAsync(cancellationToken), cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("El rango de numeración no existe o ya fue eliminado.");
        }
    }

    public async Task<int> CreateParametroAsync(
        ParametroWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "create");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = Normalize(request);

        if (await parametros.ExistsAsync(normalized.Nombre, null, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un parámetro con ese nombre.");
        }

        return await parametros.CreateAsync(normalized, cancellationToken);
    }

    public async Task UpdateParametroAsync(
        int id,
        ParametroWriteRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id, "parámetro");
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = Normalize(request);

        if (await parametros.ExistsAsync(normalized.Nombre, id, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un parámetro con ese nombre.");
        }

        var updated = await parametros.UpdateAsync(id, normalized, cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El parámetro no existe.");
        }
    }

    public async Task DeleteParametroAsync(int id, CancellationToken cancellationToken)
    {
        ValidateId(id, "parámetro");
        PermissionGuard.Ensure(currentUser, "configuracion", "delete");
        _ = TenantScope.GetTenantId(currentUser);

        var deleted = await parametros.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("El parámetro no existe.");
        }
    }

    public async Task SetPaymentMethodActiveAsync(
        int idMetodoPago,
        bool active,
        CancellationToken cancellationToken)
    {
        ValidateId(idMetodoPago, "método de pago");
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);

        var methods = await paymentMethodConfig.ListAsync(cancellationToken);
        var target = methods.FirstOrDefault(method => method.IdMetodoPago == idMetodoPago)
            ?? throw new InvalidOperationException("El método de pago no existe o no está disponible.");

        if (!active && target.Active && methods.Count(method => method.Active) <= 1)
        {
            throw new InvalidOperationException(
                "Debe quedar al menos un método de pago activo.");
        }

        if (target.Active == active)
        {
            return;
        }

        var updated = await paymentMethodConfig.SetActiveAsync(
            idMetodoPago,
            active,
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("No se pudo actualizar el método de pago.");
        }
    }

    public async Task<int> CreateUsuarioAsync(
        UsuarioWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "create");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = ValidateUsuario(request, requirePassword: true);

        return await usuarios.CreateAsync(
            normalized,
            passwordHasher.Hash(normalized.Password!),
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
    }

    public async Task UpdateUsuarioAsync(
        int id,
        UsuarioWriteRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id, "usuario");
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);

        if (id == currentUser.UserId && !request.Active)
        {
            throw new InvalidOperationException("No puede desactivar su propio usuario.");
        }

        var normalized = ValidateUsuario(request, requirePassword: false);
        var hash = string.IsNullOrEmpty(normalized.Password)
            ? null
            : passwordHasher.Hash(normalized.Password);

        var updated = await usuarios.UpdateAsync(
            id,
            normalized,
            hash,
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El usuario no existe.");
        }
    }

    public async Task DeleteUsuarioAsync(int id, CancellationToken cancellationToken)
    {
        ValidateId(id, "usuario");
        PermissionGuard.Ensure(currentUser, "configuracion", "delete");
        _ = TenantScope.GetTenantId(currentUser);

        if (id == currentUser.UserId)
        {
            throw new InvalidOperationException("No puede desactivar su propio usuario.");
        }

        var deleted = await usuarios.DeactivateAsync(id, GetUserId(), await clock.NowAsync(cancellationToken), cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("El usuario no existe.");
        }
    }

    public async Task SavePermissionsAsync(
        PermissionWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);
        ValidateId(request.IdUser, "usuario");

        if (request.Permissions is null || request.Permissions.Count == 0)
        {
            throw new ArgumentException("Debe enviar al menos un menú.", nameof(request));
        }

        if (request.Permissions.Select(item => item.MenuId).Distinct().Count() != request.Permissions.Count)
        {
            throw new ArgumentException("Hay menús repetidos en la solicitud.", nameof(request));
        }

        if (request.Permissions.Any(item => item.MenuId <= 0))
        {
            throw new ArgumentException("El id del menú debe ser mayor que cero.", nameof(request));
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            if (!await permisos.UserExistsAsync(request.IdUser, cancellationToken))
            {
                throw new InvalidOperationException("El usuario no existe o no pertenece al tenant.");
            }

            await permisos.SaveAsync(request, GetUserId(), await clock.NowAsync(cancellationToken), cancellationToken);
            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<int> CreateRoleAsync(
        RoleWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "create");
        _ = TenantScope.GetTenantId(currentUser);
        var normalized = ValidateRole(request);

        var profileAdministrator = await roles.GetProfileAdministratorAsync(
            normalized.IdProfile,
            cancellationToken);
        if (profileAdministrator is null)
        {
            throw new ArgumentException("El perfil seleccionado no existe o está inactivo.", nameof(request));
        }

        if (await roles.ExistsAsync(normalized.Name, null, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un rol con ese nombre.");
        }

        return await roles.CreateAsync(
            normalized,
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
    }

    public async Task UpdateRoleAsync(
        int id,
        RoleWriteRequest request,
        CancellationToken cancellationToken)
    {
        ValidateId(id, "rol");
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);

        var current = await roles.GetAsync(id, cancellationToken)
            ?? throw new InvalidOperationException("El rol no existe.");

        var normalized = ValidateRole(request);
        var profileAdministrator = await roles.GetProfileAdministratorAsync(
            normalized.IdProfile,
            cancellationToken);
        if (profileAdministrator is null)
        {
            throw new ArgumentException("El perfil seleccionado no existe o está inactivo.", nameof(request));
        }

        if (await roles.ExistsAsync(normalized.Name, id, cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un rol con ese nombre.");
        }

        var userCount = await roles.CountUsersAsync(id, cancellationToken);
        if (!normalized.Active && userCount > 0)
        {
            throw new InvalidOperationException("No se puede desactivar un rol que tiene usuarios asignados.");
        }

        if (current.IsAdministrator
            && profileAdministrator == false
            && await roles.CountActiveUsersAsync(id, cancellationToken) > 0
            && await roles.CountOtherAdministratorRolesAsync(id, cancellationToken) == 0)
        {
            throw new InvalidOperationException(
                "No se puede quitar el último rol administrador que tiene usuarios activos.");
        }

        var updated = await roles.UpdateAsync(
            id,
            normalized,
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El rol no existe.");
        }
    }

    public async Task DeleteRoleAsync(int id, CancellationToken cancellationToken)
    {
        ValidateId(id, "rol");
        PermissionGuard.Ensure(currentUser, "configuracion", "delete");
        _ = TenantScope.GetTenantId(currentUser);

        if (await roles.CountUsersAsync(id, cancellationToken) > 0)
        {
            throw new InvalidOperationException("No se puede desactivar un rol que tiene usuarios asignados.");
        }

        var deactivated = await roles.DeactivateAsync(
            id,
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!deactivated)
        {
            throw new InvalidOperationException("El rol no existe o ya está inactivo.");
        }
    }

    public async Task SaveRolePermissionsAsync(
        RolePermissionWriteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "configuracion", "update");
        _ = TenantScope.GetTenantId(currentUser);
        ValidateId(request.IdRole, "rol");

        if (request.Permissions is null || request.Permissions.Count == 0)
        {
            throw new ArgumentException("Debe enviar al menos un menú.", nameof(request));
        }

        if (request.Permissions.Select(item => item.MenuId).Distinct().Count() != request.Permissions.Count)
        {
            throw new ArgumentException("Hay menús repetidos en la solicitud.", nameof(request));
        }

        if (request.Permissions.Any(item => item.MenuId <= 0))
        {
            throw new ArgumentException("El id del menú debe ser mayor que cero.", nameof(request));
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            if (!await rolePermissions.RoleExistsAsync(request.IdRole, cancellationToken))
            {
                throw new InvalidOperationException("El rol no existe o no pertenece al tenant.");
            }

            await rolePermissions.SaveAsync(
                request,
                GetUserId(),
                await clock.NowAsync(cancellationToken),
                cancellationToken);
            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    private static void ValidateId(int id, string name)
    {
        if (id <= 0)
        {
            throw new ArgumentException($"El id del {name} debe ser mayor que cero.", nameof(id));
        }
    }

    private static RoleWriteRequest ValidateRole(RoleWriteRequest request)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del rol es obligatorio.", nameof(request));
        }

        if (name.Length > 60)
        {
            throw new ArgumentException("El nombre del rol no puede superar 60 caracteres.", nameof(request));
        }

        if (request.IdProfile <= 0)
        {
            throw new ArgumentException("El perfil del rol es obligatorio.", nameof(request));
        }

        return request with { Name = name };
    }

    private static void ValidateRango(RangoNumeracionWriteRequest request)
    {
        var prefijo = request.Prefijo?.Trim();
        if (string.IsNullOrWhiteSpace(prefijo))
        {
            throw new ArgumentException("El prefijo es obligatorio.", nameof(request));
        }

        if (prefijo.Length > 10)
        {
            throw new ArgumentException("El prefijo no puede superar 10 caracteres.", nameof(request));
        }

        if (request.IdTipoDocumento <= 0)
        {
            throw new ArgumentException("El tipo de documento es obligatorio.", nameof(request));
        }

        if (request.NumeroDesde < 1)
        {
            throw new ArgumentException("El número desde debe ser mayor que cero.", nameof(request));
        }

        if (request.NumeroHasta <= request.NumeroDesde)
        {
            throw new ArgumentException("El número hasta debe ser mayor que el número desde.", nameof(request));
        }

        if (request.FechaExpedicion is { } desde
            && request.FechaVencimiento is { } hasta
            && hasta < desde)
        {
            throw new ArgumentException("La fecha de vencimiento no puede ser anterior a la expedición.", nameof(request));
        }
    }

    private static RangoNumeracionWriteRequest Normalize(RangoNumeracionWriteRequest request)
        => request with
        {
            Prefijo = request.Prefijo.Trim().ToUpperInvariant(),
            NumeroResolucion = request.NumeroResolucion?.Trim() ?? string.Empty,
            ClaveTecnica = request.ClaveTecnica?.Trim() ?? string.Empty
        };

    private static ParametroWriteRequest Normalize(ParametroWriteRequest request)
    {
        var nombre = request.Nombre?.Trim();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre del parámetro es obligatorio.", nameof(request));
        }

        if (nombre.Length > 100)
        {
            throw new ArgumentException("El nombre no puede superar 100 caracteres.", nameof(request));
        }

        if (request.Value is null)
        {
            throw new ArgumentException("El valor del parámetro es obligatorio.", nameof(request));
        }

        if (string.Equals(nombre, BusinessTimeZone.ParameterName, StringComparison.OrdinalIgnoreCase))
        {
            var value = request.Value.Trim();
            if (!BusinessTimeZone.IsValid(value))
            {
                throw new ArgumentException(
                    $"La zona horaria '{value}' no es válida. Use por ejemplo '{BusinessTimeZone.DefaultId}'.",
                    nameof(request));
            }

            return new ParametroWriteRequest(nombre, value);
        }

        return new ParametroWriteRequest(nombre, request.Value);
    }

    private static UsuarioWriteRequest ValidateUsuario(
        UsuarioWriteRequest request,
        bool requirePassword)
    {
        var userName = request.UserName?.Trim();
        if (string.IsNullOrWhiteSpace(userName))
        {
            throw new ArgumentException("El usuario es obligatorio.");
        }

        if (userName.Length > 50)
        {
            throw new ArgumentException("El usuario no puede superar 50 caracteres.");
        }

        var password = string.IsNullOrWhiteSpace(request.Password) ? null : request.Password.Trim();
        if (requirePassword && password is null)
        {
            throw new ArgumentException("La contraseña es obligatoria.");
        }

        if (password is { Length: < 6 })
        {
            throw new ArgumentException("La contraseña debe tener al menos 6 caracteres.");
        }

        var firstName = request.FirstName?.Trim();
        if (string.IsNullOrWhiteSpace(firstName) || firstName.Length > 50)
        {
            throw new ArgumentException("El nombre es obligatorio y no puede superar 50 caracteres.");
        }

        var lastName = request.LastName?.Trim();
        if (string.IsNullOrWhiteSpace(lastName) || lastName.Length > 50)
        {
            throw new ArgumentException("El apellido es obligatorio y no puede superar 50 caracteres.");
        }

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (email is { Length: > 50 })
        {
            throw new ArgumentException("El correo no puede superar 50 caracteres.");
        }

        if (request.IdTienda <= 0)
        {
            throw new ArgumentException("La tienda es obligatoria.");
        }

        if (request.IdRole is <= 0)
        {
            throw new ArgumentException("El rol es inválido.");
        }

        return request with
        {
            UserName = userName,
            Password = password,
            FirstName = firstName,
            LastName = lastName,
            Email = email
        };
    }
}
