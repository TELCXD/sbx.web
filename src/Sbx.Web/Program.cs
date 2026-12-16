using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using MudBlazor.Services;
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
using Sbx.Application.Receipts;
using Sbx.Application.Reports;
using Sbx.Application.Sellers;
using Sbx.Application.Services;
using Sbx.Application.Sales;
using Sbx.Application.Separados;
using Sbx.Application.Suppliers;
using Sbx.Infrastructure;
using Sbx.Infrastructure.Data;
using Sbx.Infrastructure.Inventory;
using Sbx.Infrastructure.Reports;
using Sbx.Infrastructure.Sellers;
using Sbx.Printing;
using Sbx.Web.Authentication;
using Sbx.Web.Components;
using Sbx.Web.Endpoints;
using Sbx.Web.Security;
using Sbx.Web.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SbxConnectionString")
                       ?? throw new InvalidOperationException("Falta ConnectionStrings:SbxConnectionString.");
var masterConnectionString = ToMasterConnectionString(connectionString);
var databaseName = builder.Configuration["Sbx:DatabaseName"]
                   ?? new SqlConnectionStringBuilder(connectionString).InitialCatalog;
var scriptsDirectory = builder.Configuration["Sbx:ScriptsDirectory"] is { Length: > 0 } configuredScripts
    ? Path.GetFullPath(configuredScripts, builder.Environment.ContentRootPath)
    : Path.Combine(AppContext.BaseDirectory, "db", "migrations");

// Claves de Data Protection persistentes y compartidas en SQL Server.
// Esto mantiene válidas las cookies de autenticación después de reinicios,
// reciclajes del pool o cambios de instancia.
builder.Services
    .AddDataProtection()
    .SetApplicationName("Sbx");

builder.Services.AddSingleton<IXmlRepository>(sp =>
    new SqlDataProtectionKeyRepository(
        connectionString,
        sp.GetRequiredService<ILogger<SqlDataProtectionKeyRepository>>()));

builder.Services.AddOptions<KeyManagementOptions>()
    .Configure<IXmlRepository>((options, repository) =>
    {
        options.XmlRepository = repository;
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddResponseCompression(options =>
{
    // Los archivos estáticos ya se sirven precomprimidos desde MapStaticAssets.
    // Esto cubre el HTML dinámico del prerender y las respuestas JSON.
    options.EnableForHttps = true;
});
builder.Services.AddMudServices();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(10);
        options.DisconnectedCircuitMaxRetained = 100;
    });

builder.Services.Configure<HubOptions>(options =>
{
    options.MaximumReceiveMessageSize = 1024 * 1024;
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.HandshakeTimeout = TimeSpan.FromSeconds(30);
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            var tenantClaim = context.Principal?.FindFirst(SbxClaims.TenantId)?.Value;
            if (!int.TryParse(tenantClaim, out var tenantId))
            {
                return;
            }

            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("Sbx.Auth");

            try
            {
                var cache = context.HttpContext.RequestServices
                    .GetRequiredService<IMemoryCache>();
                var cacheKey = $"tenant-active:{tenantId}";

                if (!cache.TryGetValue(cacheKey, out bool tenantActive))
                {
                    var repository = context.HttpContext.RequestServices
                        .GetRequiredService<ITenantAdminRepository>();
                    tenantActive = await repository.IsTenantActiveAsync(
                        tenantId,
                        context.HttpContext.RequestAborted);
                    cache.Set(cacheKey, tenantActive, TimeSpan.FromSeconds(30));
                }

                if (tenantActive)
                {
                    return;
                }

                logger.LogWarning(
                    "Cookie rechazada: el tenant {TenantId} está inactivo o no existe.",
                    tenantId);
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "No se pudo validar el tenant {TenantId}; se conserva la sesión.",
                    tenantId);
                return;
            }

            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);
        };
    });

builder.Services.AddAuthorizationCore(options =>
{
    MenuPolicies.Register(options);
    options.AddPolicy("Tenant.Active", policy => policy.RequireClaim(SbxClaims.TenantId));
});

builder.Services.AddScoped<SbxAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp =>
    sp.GetRequiredService<SbxAuthenticationStateProvider>());
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddSbxInfrastructure(new SbxDatabaseOptions(
    connectionString,
    masterConnectionString,
    scriptsDirectory,
    databaseName));

builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUser>());
builder.Services.AddScoped<IPlatformAdminContext>(sp => sp.GetRequiredService<CurrentUser>());
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IProductQueries, ProductQueries>();
builder.Services.AddScoped<ICatalogAdminQueries, CatalogAdminQueries>();
builder.Services.AddScoped<ICatalogAdminCommands, CatalogAdminCommands>();
builder.Services.AddScoped<IProductCommands, ProductCommands>();
builder.Services.AddScoped<IAssemblePackageUseCase, AssemblePackageHandler>();
builder.Services.AddScoped<IPromotionQueries, PromotionQueries>();
builder.Services.AddScoped<IPromotionPricingService, PromotionPricingService>();
builder.Services.AddScoped<ITenantAdminQueries, TenantAdminQueries>();
builder.Services.AddScoped<ICreateTenantAdminUseCase, CreateTenantAdminHandler>();
builder.Services.AddScoped<IUpdateTenantAdminUseCase, UpdateTenantAdminHandler>();
builder.Services.AddScoped<ISetTenantAdminActiveUseCase, SetTenantAdminActiveHandler>();
builder.Services.AddScoped<ITenantResetUseCase, TenantResetHandler>();
builder.Services.AddScoped<ICreatePromotionUseCase, CreatePromotionHandler>();
builder.Services.AddScoped<IUpdatePromotionUseCase, UpdatePromotionHandler>();
builder.Services.AddScoped<ISetPromotionActiveUseCase, SetPromotionActiveHandler>();
builder.Services.AddScoped<IDeletePromotionUseCase, DeletePromotionHandler>();
builder.Services.AddScoped<IProductPresentationService, ProductPresentationService>();
builder.Services.AddScoped<IClientQueries, ClientQueries>();
builder.Services.AddScoped<ICreateClientUseCase, CreateClientHandler>();
builder.Services.AddScoped<IUpdateClientUseCase, UpdateClientHandler>();
builder.Services.AddScoped<ISetClientActiveUseCase, SetClientActiveHandler>();
builder.Services.AddScoped<ISellerRepository, SellerRepository>();
builder.Services.AddScoped<ISellerQueries, SellerQueries>();
builder.Services.AddScoped<ICreateSellerUseCase, CreateSellerHandler>();
builder.Services.AddScoped<IUpdateSellerUseCase, UpdateSellerHandler>();
builder.Services.AddScoped<ISetSellerActiveUseCase, SetSellerActiveHandler>();
builder.Services.AddScoped<ISupplierQueries, SupplierQueries>();
builder.Services.AddScoped<ICreateSupplierUseCase, CreateSupplierHandler>();
builder.Services.AddScoped<IUpdateSupplierUseCase, UpdateSupplierHandler>();
builder.Services.AddScoped<ISetSupplierActiveUseCase, SetSupplierActiveHandler>();
builder.Services.AddScoped<ICreateSaleUseCase, CreateSaleHandler>();
builder.Services.AddScoped<ISuspendedSaleService, SuspendedSaleService>();
builder.Services.AddScoped<ISeparadoService, SeparadoService>();
builder.Services.AddScoped<ISaleStockPolicy, SaleStockPolicy>();
builder.Services.AddScoped<ISaleQueries, SaleQueries>();
builder.Services.AddScoped<ISalesReportRepository, SalesReportRepository>();
builder.Services.AddScoped<ISalesReportQueries, SalesReportQueries>();
builder.Services.AddScoped<IGastoReportQueries, GastoReportQueries>();
builder.Services.AddScoped<IProfitLossQueries, ProfitLossQueries>();
builder.Services.AddScoped<ICreditNoteQueries, CreditNoteQueries>();
builder.Services.AddScoped<ICreateCreditNoteUseCase, CreateCreditNoteHandler>();
builder.Services.AddScoped<IQuotationQueries, QuotationQueries>();
builder.Services.AddScoped<ICreateQuotationUseCase, CreateQuotationHandler>();
builder.Services.AddScoped<IUpdateQuotationUseCase, UpdateQuotationHandler>();
builder.Services.AddScoped<ICancelQuotationUseCase, CancelQuotationHandler>();
builder.Services.AddScoped<IReceiveInventoryUseCase, ReceiveInventoryHandler>();
builder.Services.AddScoped<IInventoryMovementUseCase, InventoryMovementHandler>();
builder.Services.AddScoped<IInventoryQueries, InventoryQueries>();
builder.Services.AddScoped<IInventoryStockRepository, InventoryStockRepository>();
builder.Services.AddScoped<IInventoryStockQueries, InventoryStockQueries>();
builder.Services.AddScoped<IInventoryStockExcelExporter, ClosedXmlInventoryStockExporter>();
builder.Services.AddScoped<IInventoryStockPdfExporter, QuestPdfInventoryStockGenerator>();
builder.Services.AddScoped<IInventoryMovementExcelExporter, ClosedXmlInventoryMovementExporter>();
builder.Services.AddScoped<IInventoryMovementPdfExporter, QuestPdfInventoryMovementGenerator>();
builder.Services.AddScoped<IKardexQueries, KardexQueries>();
builder.Services.AddScoped<IKardexExcelExporter, ClosedXmlKardexExporter>();
builder.Services.AddScoped<IKardexPdfExporter, QuestPdfKardexGenerator>();
builder.Services.AddScoped<IInventoryAlertExcelExporter, ClosedXmlInventoryAlertExporter>();
builder.Services.AddScoped<IInventoryAlertPdfExporter, QuestPdfInventoryAlertGenerator>();
builder.Services.AddScoped<ISaleHistoryExcelExporter, ClosedXmlSaleHistoryExporter>();
builder.Services.AddScoped<ISaleHistoryPdfExporter, QuestPdfSaleHistoryGenerator>();
builder.Services.AddScoped<ISaleHistoryDetailExcelExporter, ClosedXmlSaleHistoryDetailExporter>();
builder.Services.AddScoped<IProductExcelExporter, ClosedXmlProductExporter>();
builder.Services.AddScoped<IProductPdfExporter, QuestPdfProductGenerator>();
builder.Services.AddScoped<IClientExcelExporter, ClosedXmlClientExporter>();
builder.Services.AddScoped<IClientPdfExporter, QuestPdfClientGenerator>();
builder.Services.AddScoped<ISupplierExcelExporter, ClosedXmlSupplierExporter>();
builder.Services.AddScoped<ISupplierPdfExporter, QuestPdfSupplierGenerator>();
builder.Services.AddScoped<IInventoryAlertRepository, InventoryAlertRepository>();
builder.Services.AddScoped<IInventoryAlertQueries, InventoryAlertQueries>();
builder.Services.AddScoped<IProductSaveUseCase, ProductSaveHandler>();
builder.Services.AddScoped<IProductImportService, ProductImportService>();
builder.Services.AddScoped<IProductStockImportService, ProductStockImportService>();
builder.Services.AddScoped<ITiendaQueries, TiendaQueries>();
builder.Services.AddScoped<ITiendaUpdateUseCase, TiendaUpdateHandler>();
builder.Services.AddScoped<ICashSessionService, CashSessionService>();
builder.Services.AddScoped<ICashPaymentService, CashPaymentService>();
builder.Services.AddScoped<IGastoService, GastoService>();
builder.Services.AddScoped<IGastoCatalogoService, GastoCatalogoService>();
builder.Services.AddScoped<IConfigurationQueries, ConfigurationQueries>();
builder.Services.AddScoped<IConfigurationCommands, ConfigurationCommands>();
builder.Services.AddScoped<IPosReceiptRenderer, PosReceiptRenderer>();
builder.Services.AddScoped<IPosReceiptService, PosReceiptService>();
builder.Services.AddScoped<IInvoicePdfGenerator, QuestPdfInvoiceGenerator>();
builder.Services.AddScoped<IQuotationPdfGenerator, QuestPdfQuotationGenerator>();
builder.Services.AddScoped<ICashClosureTicketRenderer, CashClosureTicketRenderer>();
builder.Services.AddScoped<ICashClosureReceiptService, CashClosureReceiptService>();
builder.Services.AddScoped<ISalesReportExcelExporter, ClosedXmlSalesReportExporter>();
builder.Services.AddScoped<ISalesReportPdfExporter, QuestPdfSalesReportGenerator>();
builder.Services.AddScoped<IGastoReportExcelExporter, ClosedXmlGastoReportExporter>();
builder.Services.AddScoped<IGastoReportPdfExporter, QuestPdfGastoReportGenerator>();
builder.Services.AddScoped<IProfitLossExcelExporter, ClosedXmlProfitLossExporter>();
builder.Services.AddScoped<IProfitLossPdfExporter, QuestPdfProfitLossGenerator>();
builder.Services.AddScoped<IInvoiceTxtWriter, InvoiceTxtWriter>();
builder.Services.AddSingleton<IPrintingSettings, PrintingSettings>();
builder.Services.AddScoped<IThermalPrinter, WindowsRawThermalPrinter>();
builder.Services.AddScoped<IPrintQueueService, PrintQueueService>();
builder.Services.AddScoped<IPrintTerminalService, PrintTerminalService>();
builder.Services.AddScoped<CajaSelection>();
builder.Services.AddScoped<PrintStatusWaiter>();
builder.Services.AddSingleton<DatabaseMigrationState>();
builder.Services.AddHostedService<DatabaseMigrationHostedService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseResponseCompression();
app.Use(async (context, next) =>
{
    var migrationState = context.RequestServices.GetRequiredService<DatabaseMigrationState>();
    if (migrationState.IsReady || IsStaticAsset(context.Request.Path))
    {
        await next();
        return;
    }

    if (await migrationState.WaitForReadyAsync(TimeSpan.FromSeconds(20), context.RequestAborted))
    {
        await next();
        return;
    }

    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers.RetryAfter = "2";
    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync("""
        <!doctype html>
        <html lang="es">
        <head>
            <meta charset="utf-8" />
            <meta http-equiv="refresh" content="2" />
            <title>Iniciando SBX</title>
        </head>
        <body style="font-family:Segoe UI,Arial,sans-serif;padding:2rem">
            <h1>Iniciando la aplicación…</h1>
            <p>La base de datos se está preparando. Esta página se recargará automáticamente.</p>
        </body>
        </html>
        """);
});
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapPrintAgentEndpoints();
app.MapGet("/health", () => Results.Ok("OK"));

app.MapPost("/auth/signout", async (HttpContext context) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/");
}).DisableAntiforgery();

app.MapGet("/auth/signout", async (HttpContext context) =>
{
    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static bool IsStaticAsset(PathString path)
    => path.StartsWithSegments("/_framework")
       || path.StartsWithSegments("/_content")
       || path.StartsWithSegments("/fonts")
       || path.StartsWithSegments("/images")
       || path.StartsWithSegments("/js")
       || (path.Value is { } value && Path.HasExtension(value));

static string ToMasterConnectionString(string connectionString)
{
    var builder = new SqlConnectionStringBuilder(connectionString)
    {
        InitialCatalog = "master"
    };
    return builder.ConnectionString;
}

public partial class Program;

