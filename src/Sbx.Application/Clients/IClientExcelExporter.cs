namespace Sbx.Application.Clients;

public interface IClientExcelExporter
{
    byte[] Generate(ClientExportModel model);
}
