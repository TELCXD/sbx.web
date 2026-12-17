using Microsoft.Extensions.DependencyInjection;
using Sbx.Application.Abstractions;
using Sbx.Application.Auth;
using Sbx.Application.Cash;
using Sbx.Application.Catalog;
using Sbx.Application.Clients;
using Sbx.Application.Configuration;
using Sbx.Application.CreditNotes;
using Sbx.Application.Gastos;
using Sbx.Application.Integrations;
using Sbx.Application.Inventory;
using Sbx.Application.Platform;
using Sbx.Application.Printing;
using Sbx.Application.Promotions;
using Sbx.Application.Quotations;
using Sbx.Application.Reports;
using Sbx.Application.Sales;
using Sbx.Application.Separados;
using Sbx.Application.Suppliers;
using Sbx.Application.Tenancy;
using Sbx.Infrastructure.Cash;
using Sbx.Infrastructure.Catalog;
using Sbx.Infrastructure.Clients;
using Sbx.Infrastructure.Configuration;
using Sbx.Infrastructure.CreditNotes;
using Sbx.Infrastructure.Data;
using Sbx.Infrastructure.Gastos;
using Sbx.Infrastructure.Identity;
using Sbx.Infrastructure.Integrations;
using Sbx.Infrastructure.Inventory;
using Sbx.Infrastructure.Platform;
using Sbx.Infrastructure.Printing;
using Sbx.Infrastructure.Promotions;
using Sbx.Infrastructure.Quotations;
using Sbx.Infrastructure.Sales;
using Sbx.Infrastructure.Separados;
using Sbx.Infrastructure.Suppliers;
using Sbx.Infrastructure.Tenancy;
using Sbx.Infrastructure.Time;

namespace Sbx.Infrastructure;

public sealed record SbxDatabaseOptions(
    string ConnectionString,
    string MasterConnectionString,
    string ScriptsDirectory,
    string DatabaseName);

public static class DependencyInjection
{
    public static IServiceCollection AddSbxInfrastructure(
        this IServiceCollection services,
        SbxDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        services.AddSingleton(options);
        services.AddSingleton<DatabaseInitializer>(_ => new DatabaseInitializer(options.MasterConnectionString));
        services.AddSingleton<MigrationRunner>(_ => new MigrationRunner(
            options.ConnectionString,
            options.MasterConnectionString,
            options.ScriptsDirectory,
            options.DatabaseName));

        services.AddScoped<IDbSession>(sp => new DbSession(
            options.ConnectionString,
            sp.GetRequiredService<ICurrentUser>()));
        services.AddScoped<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICatalogAdminRepository, CatalogAdminRepository>();
        services.AddScoped<IProductPresentationRepository, ProductPresentationRepository>();
        services.AddScoped<IProductPackageRepository, ProductPackageRepository>();
        services.AddScoped<IPackageAssemblyRepository, PackageAssemblyRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<ITenantAdminRepository, TenantAdminRepository>();
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<ISupplierRepository, SupplierRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<IKardexRepository, KardexRepository>();
        services.AddScoped<ISaleRepository, SaleRepository>();
        services.AddScoped<ISuspendedSaleRepository, SuspendedSaleRepository>();
        services.AddScoped<ISeparadoRepository, SeparadoRepository>();
        services.AddScoped<ICreditNoteRepository, CreditNoteRepository>();
        services.AddScoped<IQuotationRepository, QuotationRepository>();
        services.AddScoped<ICashRepository, CashRepository>();
        services.AddScoped<ICashPaymentRepository, CashPaymentRepository>();
        services.AddScoped<IGastoRepository, GastoRepository>();
        services.AddScoped<IGastoCatalogoRepository, GastoCatalogoRepository>();
        services.AddScoped<IGastoReportRepository, Reports.GastoReportRepository>();
        services.AddScoped<INumberingRepository, NumberingRepository>();
        services.AddScoped<IInvoiceOutboxRepository, InvoiceOutboxRepository>();
        services.AddScoped<ITiendaRepository, TiendaRepository>();
        services.AddScoped<IRangoNumeracionRepository, RangoNumeracionRepository>();
        services.AddScoped<IParametroRepository, ParametroRepository>();
        services.AddScoped<IUsuarioManagementRepository, UsuarioManagementRepository>();
        services.AddScoped<IPermisosRepository, PermisosRepository>();
        services.AddScoped<IRoleManagementRepository, RoleManagementRepository>();
        services.AddScoped<IRolePermissionsRepository, RolePermissionsRepository>();
        services.AddScoped<IConfigurationLookupRepository, ConfigurationLookupRepository>();
        services.AddScoped<IPaymentMethodConfigRepository, PaymentMethodConfigRepository>();
        services.AddScoped<IPrintTerminalRepository, PrintTerminalRepository>();
        services.AddScoped<IPrintQueueRepository, PrintQueueRepository>();

        return services;
    }
}
