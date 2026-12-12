using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;

namespace Sbx.IntegrationTests.Fixtures;

public sealed class SbxWebAppFactory : WebApplicationFactory<Program>
{
    public const string DatabaseName = "sbx_qa";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("SBX_QA_CONNECTION")
        ?? throw new InvalidOperationException(
            "Configure SBX_QA_CONNECTION apuntando a la base de pruebas sbx_qa.");

    public SbxWebAppFactory()
    {
        var builder = new SqlConnectionStringBuilder(ConnectionString);
        if (!string.Equals(builder.InitialCatalog, DatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"La base de pruebas debe ser {DatabaseName}; se recibió '{builder.InitialCatalog}'.");
        }

        Environment.SetEnvironmentVariable("ConnectionStrings__SbxConnectionString", ConnectionString);
        Environment.SetEnvironmentVariable("Sbx__DatabaseName", DatabaseName);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:SbxConnectionString", ConnectionString);
        builder.UseSetting("Sbx:DatabaseName", DatabaseName);
    }
}
