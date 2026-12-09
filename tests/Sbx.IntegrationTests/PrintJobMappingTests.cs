using System.Data;
using Dapper;
using Sbx.Application.Printing;

namespace Sbx.IntegrationTests;

public class PrintJobMappingTests
{
    [Fact]
    public void PrintJobLease_MapsClaimOutputInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(long));
        table.Columns.Add("DocumentType", typeof(string));
        table.Columns.Add("Title", typeof(string));
        table.Columns.Add("Payload", typeof(string));
        table.Rows.Add(15L, "Receipt", "FV1", "AAEC");

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<PrintJobLease>();

        Assert.True(reader.Read());
        var job = parser(reader);

        Assert.Equal(15, job.Id);
        Assert.Equal("Receipt", job.DocumentType);
        Assert.Equal("FV1", job.Title);
        Assert.Equal("AAEC", job.Payload);
    }

    [Fact]
    public void PrintTerminalInfo_MapsListColumnsInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Code", typeof(string));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("IdTienda", typeof(int));
        table.Columns.Add("Active", typeof(bool));
        table.Columns.Add("LastSeenAt", typeof(DateTime));
        table.Columns.Add("PendingJobs", typeof(int));
        table.Rows.Add(7, "CAJA-01", "Caja principal", 1, true, new DateTime(2026, 12, 8), 3);

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<PrintTerminalInfo>();

        Assert.True(reader.Read());
        var terminal = parser(reader);

        Assert.Equal(7, terminal.Id);
        Assert.Equal("CAJA-01", terminal.Code);
        Assert.Equal("Caja principal", terminal.Name);
        Assert.Equal(1, terminal.IdTienda);
        Assert.True(terminal.Active);
        Assert.Equal(new DateTime(2026, 12, 8), terminal.LastSeenAt);
        Assert.Equal(3, terminal.PendingJobs);
    }

    [Fact]
    public void PrintJobStatus_MapsStatusColumnsInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(long));
        table.Columns.Add("State", typeof(string));
        table.Columns.Add("Attempts", typeof(int));
        table.Columns.Add("Error", typeof(string));
        table.Rows.Add(20L, "Failed", 3, "sin papel");

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<PrintJobStatus>();

        Assert.True(reader.Read());
        var status = parser(reader);

        Assert.Equal(20, status.Id);
        Assert.Equal("Failed", status.State);
        Assert.Equal(3, status.Attempts);
        Assert.Equal("sin papel", status.Error);
    }
}
