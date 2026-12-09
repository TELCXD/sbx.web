using System.Text;
using ClosedXML.Excel;
using Sbx.Application.Clients;
using Sbx.Application.Suppliers;
using Sbx.Application.Tenancy;

namespace Sbx.UnitTests;

public class ClientSupplierExporterTests
{
    [Fact]
    public void ClientExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlClientExporter().Generate(CreateClientModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Clientes", names);
        Assert.Contains("Resumen", names);
    }

    [Fact]
    public void ClientPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfClientGenerator().Generate(CreateClientModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void SupplierExcel_GeneratesWorkbookWithExpectedSheets()
    {
        var bytes = new ClosedXmlSupplierExporter().Generate(CreateSupplierModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);

        using var stream = new MemoryStream(bytes);
        using var workbook = new XLWorkbook(stream);
        var names = workbook.Worksheets.Select(sheet => sheet.Name).ToList();

        Assert.Contains("Proveedores", names);
        Assert.Contains("Resumen", names);
    }

    [Fact]
    public void SupplierPdf_GeneratesPdf()
    {
        var bytes = new QuestPdfSupplierGenerator().Generate(CreateSupplierModel());

        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    private static ClientExportModel CreateClientModel()
    {
        var clients = new List<ClientRecordListItem>
        {
            new(1, "123", "Cliente A", "a@x.com", "555-1", "Ciudad A", "Persona", true, false, new DateTime(2026, 12, 1)),
            new(2, "456", "Cliente B", null, null, "Ciudad B", "Empresa", false, true, null)
        };

        return new ClientExportModel(
            clients,
            CreateTienda(),
            [new ClientExportFilter("Estado", "Todos")]);
    }

    private static SupplierExportModel CreateSupplierModel()
    {
        var suppliers = new List<SupplierRecordListItem>
        {
            new(1, "789", "Proveedor A", "p@x.com", "555-2", "Ciudad A", true, false, new DateTime(2026, 12, 1)),
            new(2, "012", "Proveedor B", null, null, "Ciudad B", false, true, null)
        };

        return new SupplierExportModel(
            suppliers,
            CreateTienda(),
            [new SupplierExportFilter("Estado", "Todos")]);
    }

    private static TiendaDetailsDto CreateTienda()
        => new(
            1,
            null,
            "123456789",
            "Tienda PR",
            null,
            null,
            null,
            null,
            "555-1234",
            "Calle 1",
            null,
            null,
            null,
            null,
            null,
            null,
            null);
}
