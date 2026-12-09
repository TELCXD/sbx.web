namespace Sbx.Application.Sales;

public interface ISaleHistoryDetailExcelExporter
{
    byte[] Generate(SaleHistoryDetailExportModel model);
}
