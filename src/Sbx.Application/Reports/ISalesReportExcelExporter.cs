namespace Sbx.Application.Reports;

public interface ISalesReportExcelExporter
{
    byte[] Generate(SalesReportExportModel model);
}
