using Sbx.Application.Abstractions;

namespace Sbx.Application.Tenancy;

public static class TenantScope
{
    public static int GetTenantId(ICurrentUser currentUser)
        => currentUser.TenantId ?? throw new InvalidOperationException("No hay tenant activo.");

    public static void EnsureStore(int idTienda, int? idTiendaActual)
    {
        if (idTiendaActual is null || idTiendaActual.Value != idTienda)
        {
            throw new InvalidOperationException("La tienda no pertenece al usuario autenticado.");
        }
    }
}
