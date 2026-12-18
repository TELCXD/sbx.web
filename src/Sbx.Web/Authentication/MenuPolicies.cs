using Microsoft.AspNetCore.Authorization;
using Sbx.Application.Auth;

namespace Sbx.Web.Authentication;

public static class MenuPolicies
{
    public const string VentasRead = "Menu.Ventas.Read";
    public const string VentasCreate = "Menu.Ventas.Create";
    public const string VentasRegistradasRead = "Menu.VentasRegistradas.Read";
    public const string NotasCreditoRead = "Menu.NotasCredito.Read";
    public const string NotasCreditoCreate = "Menu.NotasCredito.Create";
    public const string CotizacionesRead = "Menu.Cotizaciones.Read";
    public const string CotizacionesCreate = "Menu.Cotizaciones.Create";
    public const string CotizacionesUpdate = "Menu.Cotizaciones.Update";
    public const string CotizacionesDelete = "Menu.Cotizaciones.Delete";
    public const string SeparadosRead = "Menu.Separados.Read";
    public const string SeparadosCreate = "Menu.Separados.Create";
    public const string SeparadosUpdate = "Menu.Separados.Update";
    public const string SeparadosDelete = "Menu.Separados.Delete";
    public const string CajaRead = "Menu.Caja.Read";
    public const string CajaCreate = "Menu.Caja.Create";
    public const string CajaTotalesRead = "Menu.CajaTotales.Read";
    public const string ProductosRead = "Menu.Productos.Read";
    public const string ProductosCreate = "Menu.Productos.Create";
    public const string ProductosUpdate = "Menu.Productos.Update";
    public const string ProductosDelete = "Menu.Productos.Delete";
    public const string ClientesRead = "Menu.Clientes.Read";
    public const string ClientesCreate = "Menu.Clientes.Create";
    public const string ClientesUpdate = "Menu.Clientes.Update";
    public const string ClientesDelete = "Menu.Clientes.Delete";
    public const string ProveedoresRead = "Menu.Proveedores.Read";
    public const string ProveedoresCreate = "Menu.Proveedores.Create";
    public const string ProveedoresUpdate = "Menu.Proveedores.Update";
    public const string ProveedoresDelete = "Menu.Proveedores.Delete";
    public const string GastosRead = "Menu.Gastos.Read";
    public const string GastosCreate = "Menu.Gastos.Create";
    public const string GastosUpdate = "Menu.Gastos.Update";
    public const string GastosDelete = "Menu.Gastos.Delete";
    public const string GastosCategoriasRead = "Menu.GastosCategorias.Read";
    public const string GastosCategoriasCreate = "Menu.GastosCategorias.Create";
    public const string GastosCategoriasUpdate = "Menu.GastosCategorias.Update";
    public const string GastosCategoriasDelete = "Menu.GastosCategorias.Delete";
    public const string InventarioRead = "Menu.Inventario.Read";
    public const string InventarioCreate = "Menu.Inventario.Create";
    public const string TiendaRead = "Menu.Tienda.Read";
    public const string TiendaUpdate = "Menu.Tienda.Update";
    public const string ConfiguracionRead = "Menu.Configuracion.Read";
    public const string ConfiguracionCreate = "Menu.Configuracion.Create";
    public const string ConfiguracionUpdate = "Menu.Configuracion.Update";
    public const string ConfiguracionDelete = "Menu.Configuracion.Delete";
    public const string ReportesRead = "Menu.Reportes.Read";
    public const string PromocionesRead = "Menu.Promociones.Read";
    public const string PromocionesCreate = "Menu.Promociones.Create";
    public const string PromocionesUpdate = "Menu.Promociones.Update";
    public const string PromocionesDelete = "Menu.Promociones.Delete";
    public const string PlatformTenantsRead = "Platform.Tenants.Read";
    public const string PlatformTenantsCreate = "Platform.Tenants.Create";
    public const string PlatformTenantsUpdate = "Platform.Tenants.Update";
    public const string PlatformTenantsBlock = "Platform.Tenants.Block";
    public const string VendedoresRead = "Menu.Vendedores.Read";
    public const string VendedoresCreate = "Menu.Vendedores.Create";
    public const string VendedoresUpdate = "Menu.Vendedores.Update";
    public const string VendedoresDelete = "Menu.Vendedores.Delete";

    public static void Register(AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        Add(options, VentasRead, "ventas", "read");
        Add(options, VentasCreate, "ventas", "create");
        Add(options, VentasRegistradasRead, "ventas-registradas", "read");
        Add(options, NotasCreditoRead, "notacredito", "read");
        Add(options, NotasCreditoCreate, "notacredito", "create");
        Add(options, CotizacionesRead, "cotizacion", "read");
        Add(options, CotizacionesCreate, "cotizacion", "create");
        Add(options, CotizacionesUpdate, "cotizacion", "update");
        Add(options, CotizacionesDelete, "cotizacion", "delete");
        Add(options, SeparadosRead, "separados", "read");
        Add(options, SeparadosCreate, "separados", "create");
        Add(options, SeparadosUpdate, "separados", "update");
        Add(options, SeparadosDelete, "separados", "delete");
        Add(options, CajaRead, "caja", "read");
        Add(options, CajaCreate, "caja", "create");
        Add(options, CajaTotalesRead, "caja-totales", "read");
        Add(options, ProductosRead, "productos", "read");
        Add(options, ProductosCreate, "productos", "create");
        Add(options, ProductosUpdate, "productos", "update");
        Add(options, ProductosDelete, "productos", "delete");
        Add(options, ClientesRead, "clientes", "read");
        Add(options, ClientesCreate, "clientes", "create");
        Add(options, ClientesUpdate, "clientes", "update");
        Add(options, ClientesDelete, "clientes", "delete");
        Add(options, ProveedoresRead, "proveedor", "read");
        Add(options, ProveedoresCreate, "proveedor", "create");
        Add(options, ProveedoresUpdate, "proveedor", "update");
        Add(options, ProveedoresDelete, "proveedor", "delete");
        Add(options, GastosRead, "gastos", "read");
        Add(options, GastosCreate, "gastos", "create");
        Add(options, GastosUpdate, "gastos", "update");
        Add(options, GastosDelete, "gastos", "delete");
        Add(options, GastosCategoriasRead, "gastos-categorias", "read");
        Add(options, GastosCategoriasCreate, "gastos-categorias", "create");
        Add(options, GastosCategoriasUpdate, "gastos-categorias", "update");
        Add(options, GastosCategoriasDelete, "gastos-categorias", "delete");
        Add(options, InventarioRead, "inventario", "read");
        Add(options, InventarioCreate, "inventario", "create");
        Add(options, TiendaRead, "tienda", "read");
        Add(options, TiendaUpdate, "tienda", "update");
        Add(options, ConfiguracionRead, "configuracion", "read");
        Add(options, ConfiguracionCreate, "configuracion", "create");
        Add(options, ConfiguracionUpdate, "configuracion", "update");
        Add(options, ConfiguracionDelete, "configuracion", "delete");
        Add(options, ReportesRead, "reportes", "read");
        Add(options, PromocionesRead, "promociones", "read");
        Add(options, PromocionesCreate, "promociones", "create");
        Add(options, PromocionesUpdate, "promociones", "update");
        Add(options, PromocionesDelete, "promociones", "delete");
        AddPlatform(options, PlatformTenantsRead);
        AddPlatform(options, PlatformTenantsCreate);
        AddPlatform(options, PlatformTenantsUpdate);
        AddPlatform(options, PlatformTenantsBlock);
        Add(options, VendedoresRead, "vendedores", "read");
        Add(options, VendedoresCreate, "vendedores", "create");
        Add(options, VendedoresUpdate, "vendedores", "update");
        Add(options, VendedoresDelete, "vendedores", "delete");
    }

    private static void Add(
        AuthorizationOptions options,
        string policyName,
        string menuUrl,
        string action)
        => options.AddPolicy(policyName, policy => policy.RequireAssertion(context =>
            IsAdmin(context.User)
            || context.User.HasClaim(SbxClaims.MenuPermission(menuUrl, action), "1")));

    private static void AddPlatform(AuthorizationOptions options, string policyName)
        => options.AddPolicy(policyName, policy => policy.RequireClaim(SbxClaims.IsPlatformAdmin, "1"));

    private static bool IsAdmin(System.Security.Claims.ClaimsPrincipal user)
        => string.Equals(
            user.FindFirst(SbxClaims.IsAdmin)?.Value,
            "1",
            StringComparison.Ordinal);
}
