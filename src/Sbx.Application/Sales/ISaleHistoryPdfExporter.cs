namespace Sbx.Application.Sales;

public interface ISaleHistoryPdfExporter
{
    byte[] Generate(SaleHistoryExportModel model);
}
