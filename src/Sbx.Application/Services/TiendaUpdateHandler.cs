using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public sealed class TiendaUpdateHandler(
    ITiendaRepository repository,
    IClock clock,
    ICurrentUser currentUser) : ITiendaUpdateUseCase
{
    public async Task UpdateAsync(
        TiendaWriteRequest request,
        int idTienda,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "tienda", "update");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        Validate(request, idTienda);

        var idUserAction = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var normalized = request with
        {
            NumeroDocumento = Normalize(request.NumeroDocumento),
            NombreRazonSocial = Normalize(request.NombreRazonSocial),
            CorreoDistribucion = Normalize(request.CorreoDistribucion),
            Telefono = Normalize(request.Telefono),
            Direccion = Normalize(request.Direccion)
        };

        var updated = await repository.UpdateAsync(
            idTienda,
            normalized,
            idUserAction,
            await clock.NowAsync(cancellationToken),
            cancellationToken);

        if (!updated)
        {
            throw new InvalidOperationException("No se encontró la tienda.");
        }
    }

    private static void Validate(TiendaWriteRequest request, int idTienda)
    {
        if (idTienda <= 0)
        {
            throw new ArgumentException("La tienda es inválida.", nameof(idTienda));
        }

        if (string.IsNullOrWhiteSpace(request.NombreRazonSocial))
        {
            throw new ArgumentException("La razón social es obligatoria.", nameof(request));
        }

        ValidateLength(request.NumeroDocumento, 11, "El número de documento");
        ValidateLength(request.NombreRazonSocial, 100, "La razón social");
        ValidateLength(request.CorreoDistribucion, 100, "El correo de distribución");
        ValidateLength(request.Telefono, 10, "El teléfono");
        ValidateLength(request.Direccion, 200, "La dirección");
    }

    private static void ValidateLength(string? value, int maxLength, string field)
    {
        if (value is not null && value.Trim().Length > maxLength)
        {
            throw new ArgumentException($"{field} no puede superar {maxLength} caracteres.", "request");
        }
    }

    private static string? Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
