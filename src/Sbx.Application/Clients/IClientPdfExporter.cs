namespace Sbx.Application.Clients;

public interface IClientPdfExporter
{
    byte[] Generate(ClientExportModel model);
}
