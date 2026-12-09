namespace Sbx.Application.Reports;

public interface IProfitLossExcelExporter
{
    byte[] Generate(ProfitLossExportModel model);
}

public interface IProfitLossPdfExporter
{
    byte[] Generate(ProfitLossExportModel model);
}
