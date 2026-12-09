namespace Sbx.Application.Reports;

public interface ISalesReportPdfExporter
{
    byte[] Generate(SalesReportExportModel model);
}
