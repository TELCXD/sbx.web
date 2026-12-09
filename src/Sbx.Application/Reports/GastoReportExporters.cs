namespace Sbx.Application.Reports;

public interface IGastoReportExcelExporter
{
    byte[] Generate(GastoReportExportModel model);
}

public interface IGastoReportPdfExporter
{
    byte[] Generate(GastoReportExportModel model);
}
