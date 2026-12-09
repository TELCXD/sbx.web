namespace Sbx.Application.Sales;

public interface ISaleHistoryExcelExporter
{
    byte[] Generate(SaleHistoryExportModel model);
}
