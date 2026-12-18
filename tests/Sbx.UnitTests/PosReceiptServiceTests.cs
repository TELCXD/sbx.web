using Sbx.Application.Configuration;
using Sbx.Application.Printing;
using Sbx.Application.Quotations;
using Sbx.Application.Receipts;
using Sbx.Application.Sales;
using Sbx.Application.Separados;
using Sbx.Application.Services;
using Sbx.Application.Tenancy;
using Sbx.Domain.Configuration;
using Sbx.Printing;

namespace Sbx.UnitTests;

public class PosReceiptServiceTests
{
    [Fact]
    public async Task GenerateAndPrintAsync_WritesTxtBeforePrinting()
    {
        var events = new List<string>();
        var writer = new FakeInvoiceTxtWriter(events);
        var printer = new FakeThermalPrinter(events);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80",
            ["Mensaje final tirilla"] = "Gracias",
            ["lineas abajo de la tirilla"] = "2"
        });

        var result = await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.True(result.TxtGenerated);
        Assert.True(result.Printed);
        Assert.Equal("factura/FV1-10.txt", result.TxtPath);
        Assert.Equal(new[] { "txt", "print" }, events);
        Assert.Contains("Gracias", writer.Content);
        Assert.Contains("RECIBIDO", writer.Content);
        Assert.Contains("250,00", writer.Content);
        Assert.Contains("CAMBIO", writer.Content);
        Assert.Contains("50,00", writer.Content);
        Assert.Contains("RECIBIDO (Efectivo)", writer.Content);
        Assert.DoesNotContain("PAGOS", writer.Content);
        Assert.DoesNotContain("Pago #", writer.Content);
        Assert.Contains("SKU - Producto", writer.Content);
        Assert.Equal("Generic", result.PrinterName);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WithoutSku_PrintsProductId()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var saleQueries = new FakeSaleQueries(
            lines:
            [
                new SaleDetailLineDto(
                    7,
                    "",
                    "",
                    "Producto sin SKU",
                    1m,
                    200m,
                    100m,
                    0m,
                    0m,
                    "No aplica",
                    null,
                    "N/A")
            ]);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80"
        }, saleQueries: saleQueries);

        await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.Contains("7 - Producto sin SKU", writer.Content);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WithMixedPayments_PrintsEachPaymentMethod()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var saleQueries = new FakeSaleQueries(
            [
                new SaleDetailPaymentDto(1, "Efectivo", 1, "N/A", 120m, 150m, null, "EF"),
                new SaleDetailPaymentDto(2, "Nequi", 1, "Nequi", 80m, 80m, "REF-1", "TR")
            ]);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80"
        }, saleQueries: saleQueries);

        await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.Contains("RECIBIDO (Efectivo)", writer.Content);
        Assert.Contains("150,00", writer.Content);
        Assert.Contains("RECIBIDO (Nequi)", writer.Content);
        Assert.Contains("80,00", writer.Content);
        Assert.Contains("CAMBIO", writer.Content);
        Assert.Contains("30,00", writer.Content);
        Assert.DoesNotContain("PAGOS", writer.Content);
        Assert.DoesNotContain("Pago #", writer.Content);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WithoutPaymentRows_UsesSalePaymentMethodName()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var saleQueries = new FakeSaleQueries([], paymentMethodName: "Nequi");
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80"
        }, saleQueries: saleQueries);

        await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.Contains("RECIBIDO (Nequi)", writer.Content);
        Assert.DoesNotContain("PAGOS", writer.Content);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WhenPrintFails_StillGeneratesTxt()
    {
        var printer = new FakeThermalPrinter([]) { Failure = "impresora ocupada" };
        var writer = new FakeInvoiceTxtWriter([]);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic"
        });

        var result = await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.True(result.TxtGenerated);
        Assert.False(result.Printed);
        Assert.Equal("impresora ocupada", result.PrintError);
        Assert.Equal(1, writer.WriteCount);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WithoutPrinter_GeneratesTxtAndReportsError()
    {
        var printer = new FakeThermalPrinter([]);
        var writer = new FakeInvoiceTxtWriter([]);
        var service = CreateService(writer, printer, new Dictionary<string, string>());

        var result = await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.True(result.TxtGenerated);
        Assert.False(result.Printed);
        Assert.Contains("Impresora", result.PrintError);
        Assert.Equal(0, printer.PrintCount);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_InQueueMode_EnqueuesWithoutServerPrint()
    {
        var events = new List<string>();
        var writer = new FakeInvoiceTxtWriter(events);
        var printer = new FakeThermalPrinter(events);
        var settings = new FakePrintingSettings { Mode = PrintingMode.Queue };
        var queue = new FakePrintQueueService();
        var terminals = new FakePrintTerminalService
        {
            Terminal = new PrintTerminalIdentity(7, 1, 1, "CAJA-01")
        };
        var service = CreateService(
            writer,
            printer,
            new Dictionary<string, string>
            {
                ["Ancho tirilla"] = "80",
                ["Mensaje final tirilla"] = "Gracias",
                ["lineas abajo de la tirilla"] = "0"
            },
            settings,
            queue,
            terminals);

        var result = await service.GenerateAndPrintAsync(10, "caja-01", CancellationToken.None);

        Assert.True(result.TxtGenerated);
        Assert.False(result.Printed);
        Assert.True(result.Queued);
        Assert.Equal(99, result.PrintJobId);
        Assert.Equal("CAJA-01", terminals.RequestedCode);
        var job = Assert.Single(queue.Jobs);
        Assert.Equal("Receipt", job.DocumentType);
        Assert.Equal(10, job.ReferenceId);
        Assert.Equal(7, job.TerminalId);
        Assert.Equal(0, printer.PrintCount);
        Assert.Equal(new[] { "txt" }, events);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_InQueueMode_WithUnknownCaja_EnqueuesForStore()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var settings = new FakePrintingSettings { Mode = PrintingMode.Queue };
        var queue = new FakePrintQueueService();
        var service = CreateService(
            writer,
            printer,
            new Dictionary<string, string> { ["Ancho tirilla"] = "80" },
            settings,
            queue,
            new FakePrintTerminalService());

        var result = await service.GenerateAndPrintAsync(10, "NO-EXISTE", CancellationToken.None);

        Assert.True(result.Queued);
        var job = Assert.Single(queue.Jobs);
        Assert.Null(job.TerminalId);
    }

    private static bool ContainsSequence(byte[] data, byte[] sequence)
        => data.AsSpan().IndexOf(sequence) >= 0;

    private static PosReceiptService CreateService(
        IInvoiceTxtWriter writer,
        IThermalPrinter printer,
        IReadOnlyDictionary<string, string> parameters,
        IPrintingSettings? printingSettings = null,
        IPrintQueueService? printQueue = null,
        IPrintTerminalService? printTerminals = null,
        ISaleQueries? saleQueries = null)
        => new(
            new FakeParametroRepository(parameters),
            saleQueries ?? new FakeSaleQueries(),
            new FakeQuotationQueries(),
            new FakeTiendaQueries(),
            new PosReceiptRenderer(),
            writer,
            printer,
            printingSettings ?? new FakePrintingSettings(),
            printQueue ?? new FakePrintQueueService(),
            printTerminals ?? new FakePrintTerminalService(),
            new FakeSeparadoRepository());

    [Fact]
    public async Task GenerateAndPrintQuotationAsync_WritesTxtWithoutPayments()
    {
        var events = new List<string>();
        var writer = new FakeInvoiceTxtWriter(events);
        var printer = new FakeThermalPrinter(events);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80",
            ["Mensaje final tirilla"] = "Gracias",
            ["lineas abajo de la tirilla"] = "0"
        });

        var result = await service.GenerateAndPrintQuotationAsync(10, null, CancellationToken.None);

        Assert.True(result.TxtGenerated);
        Assert.True(result.Printed);
        Assert.Equal("factura/COT1-10.txt", result.TxtPath);
        Assert.Contains("Cotización", writer.Content);
        Assert.Contains("Vence", writer.Content);
        Assert.Contains("Documento no válido como factura", writer.Content);
        Assert.Contains("SKU - Producto", writer.Content);
        Assert.DoesNotContain("PAGOS", writer.Content);
        Assert.Equal(new[] { "txt", "print" }, events);
        Assert.False(ContainsSequence(
            printer.LastData!,
            new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA }));
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WithCashPayment_OpensCashDrawer()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80"
        });

        await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.Equal(
            new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA },
            printer.LastData![^5..]);
    }

    [Fact]
    public async Task GenerateAndPrintAsync_WithoutCashPayment_DoesNotOpenCashDrawer()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var saleQueries = new FakeSaleQueries(
            [new SaleDetailPaymentDto(2, "Tarjeta crédito", 1, "N/A", 200m, 200m, null, "TC")]);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80"
        }, saleQueries: saleQueries);

        await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        Assert.False(ContainsSequence(
            printer.LastData!,
            new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA }));
    }

    [Fact]
    public async Task GenerateAndPrintAsync_GroupsSameProductLinesFromDifferentLots()
    {
        var writer = new FakeInvoiceTxtWriter([]);
        var printer = new FakeThermalPrinter([]);
        var saleQueries = new FakeSaleQueries(
            lines:
            [
                new SaleDetailLineDto(1, "SKU", "", "Panal de Huevo AAA", 0.47m, 16000m, 1000m, 0m, 0m, "No aplica", null, "LOTE-1"),
                new SaleDetailLineDto(1, "SKU", "", "Panal de Huevo AAA", 0.53m, 16000m, 1000m, 0m, 0m, "No aplica", null, "LOTE-2")
            ]);
        var service = CreateService(writer, printer, new Dictionary<string, string>
        {
            ["Impresora"] = "Generic",
            ["Ancho tirilla"] = "80"
        }, saleQueries: saleQueries);

        await service.GenerateAndPrintAsync(10, null, CancellationToken.None);

        var occurrences = writer.Content!.Split("Panal de Huevo AAA").Length - 1;
        Assert.Equal(1, occurrences);
        Assert.Contains("1,00 x 16.000,00", writer.Content);
        Assert.Contains("16.000,00", writer.Content);
    }

    private sealed class FakeParametroRepository(IReadOnlyDictionary<string, string> parameters)
        : IParametroRepository
    {
        public Task<string?> GetValueAsync(string nombre, CancellationToken cancellationToken)
            => Task.FromResult(parameters.TryGetValue(nombre, out var value) ? value : null);

        public Task<IReadOnlyList<Parametro>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Parametro>>([]);

        public Task<bool> ExistsAsync(string nombre, int? exceptId, CancellationToken cancellationToken)
            => Task.FromResult(parameters.ContainsKey(nombre));

        public Task<int> CreateAsync(ParametroWriteRequest request, CancellationToken cancellationToken)
            => Task.FromResult(1);

        public Task<bool> UpdateAsync(int id, ParametroWriteRequest request, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(true);
    }

    private sealed class FakeTiendaQueries : ITiendaQueries
    {
        public Task<TiendaDetailsDto?> GetCurrentAsync(CancellationToken cancellationToken)
            => Task.FromResult<TiendaDetailsDto?>(
                new TiendaDetailsDto(
                    1,
                    null,
                    "123456789",
                    "Tienda PR",
                    null,
                    null,
                    null,
                    null,
                    "555-1234",
                    "Calle 1",
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null));

        public Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeSaleQueries(
        IReadOnlyList<SaleDetailPaymentDto>? payments = null,
        IReadOnlyList<SaleDetailLineDto>? lines = null,
        string paymentMethodName = "Efectivo") : ISaleQueries
    {
        public Task<SaleDetailDto?> GetByIdAsync(
            int idTienda,
            int idVenta,
            CancellationToken cancellationToken)
            => Task.FromResult<SaleDetailDto?>(
                new SaleDetailDto(
                    idVenta,
                    "FV1",
                    new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc),
                    "Juan",
                    "Ana",
                    paymentMethodName,
                    "FACTURADA",
                    200m,
                    200m,
                    lines ?? [new SaleDetailLineDto(1, "SKU", "", "Producto", 2m, 100m, 10m, 0m, 0m, "No aplica", null, "N/A")],
                    payments ?? [new SaleDetailPaymentDto(1, "Efectivo", 1, "N/A", 200m, 250m, null, "EF")],
                    "admin"));

        public Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<SaleHistoryDetailDto>>([]);

        public Task<IReadOnlyList<SellerListItem>> GetSellersAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ClientListItem?> GetDefaultClientAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
            string? term,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<SaleListItem>> ListAsync(
            int idTienda,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeSeparadoRepository : ISeparadoRepository
    {
        public Task<SeparadoCreated> CreateAsync(int idTienda, int idCliente, int idVendedor, int idMetodoPago, DateOnly? fechaVencimiento, decimal total, int userId, DateTime now, IReadOnlyList<SuspendedSaleLineInput> lines, IReadOnlyList<SeparadoStockReservation> reservations, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<SeparadoListItem>> ListAsync(int idTienda, string? term, string? estado, DateTime? from, DateTime? to, int take, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<SeparadoDto?> GetByIdAsync(int idTienda, int idSeparado, CancellationToken cancellationToken)
            => Task.FromResult<SeparadoDto?>(null);

        public Task<IReadOnlyList<SeparadoStockReservation>> GetReservationsAsync(int idTienda, int idSeparado, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> AddAbonoAsync(int idTienda, int idSeparado, int idMetodoPago, int idBanco, decimal amount, decimal received, decimal change, string? reference, int? sessionId, int userId, DateTime now, bool updateTotals, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task MarkInvoicedAsync(int idTienda, int idSeparado, int idVenta, int userId, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task MarkCancelledAsync(int idTienda, int idSeparado, int userId, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeQuotationQueries : IQuotationQueries
    {
        public Task<QuotationDetailDto?> GetByIdAsync(
            int idTienda,
            int idCotizacion,
            CancellationToken cancellationToken)
            => Task.FromResult<QuotationDetailDto?>(
                new QuotationDetailDto(
                    idCotizacion,
                    "COT1",
                    idTienda,
                    1,
                    "Juan",
                    1,
                    "Ana",
                    "PENDIENTE",
                    null,
                    null,
                    15,
                    new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc),
                    new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc),
                    "Admin",
                    200m,
                    [new QuotationDetailLineDto(1, 1, "SKU", "", "Producto", 2m, "UND", 100m, 10m, 0m, "No aplica", 0m, 200m)]));

        public Task<QuotationSaleDto?> GetForSaleAsync(
            int idTienda,
            int idCotizacion,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<QuotationListItem>> ListAsync(
            int idTienda,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeInvoiceTxtWriter(List<string> events) : IInvoiceTxtWriter
    {
        public int WriteCount { get; private set; }
        public string? Content { get; private set; }

        public Task<string> WriteAsync(
            string fileName,
            string content,
            CancellationToken cancellationToken)
        {
            WriteCount++;
            Content = content;
            events.Add("txt");
            return Task.FromResult($"factura/{fileName}");
        }
    }

    private sealed class FakePrintingSettings : IPrintingSettings
    {
        public PrintingMode Mode { get; init; } = PrintingMode.Server;
        public int JobExpirationMinutes { get; init; } = 15;
        public int MaxAttempts { get; init; } = 3;
    }

    private sealed class FakePrintQueueService : IPrintQueueService
    {
        public List<PrintJobRequest> Jobs { get; } = [];

        public Task<long> EnqueueAsync(
            PrintJobRequest request,
            CancellationToken cancellationToken)
        {
            Jobs.Add(request);
            return Task.FromResult(99L);
        }

        public Task<IReadOnlyList<PrintJobLease>> ClaimAsync(
            PrintTerminalIdentity terminal,
            int max,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CompleteAsync(
            PrintTerminalIdentity terminal,
            long jobId,
            bool ok,
            string? error,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PrintJobStatus?> GetStatusAsync(
            long jobId,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CountPendingAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CountPendingAsync(
            PrintTerminalIdentity terminal,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakePrintTerminalService : IPrintTerminalService
    {
        public PrintTerminalIdentity? Terminal { get; init; }
        public string? RequestedCode { get; private set; }

        public Task<PrintTerminalIdentity?> FindByCodeAsync(
            string? code,
            CancellationToken cancellationToken)
        {
            RequestedCode = code?.Trim().ToUpperInvariant();
            return Task.FromResult(Terminal);
        }

        public Task<IReadOnlyList<PrintTerminalInfo>> ListAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PrintTerminalCreated> CreateAsync(
            string code,
            string name,
            int? idTienda,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int id,
            PrintTerminalUpdate update,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<string?> RegenerateKeyAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PrintTerminalAccount?> AuthenticateAsync(
            string? apiKey,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task TouchAsync(int terminalId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PrintTerminalInfo?> GetAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<long?> EnqueueTestAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeThermalPrinter(List<string> events) : IThermalPrinter
    {
        public int PrintCount { get; private set; }
        public string? Failure { get; init; }
        public byte[]? LastData { get; private set; }

        public Task PrintAsync(string printerName, byte[] data, CancellationToken cancellationToken)
        {
            PrintCount++;
            LastData = data;
            events.Add("print");
            if (Failure is not null)
            {
                throw new InvalidOperationException(Failure);
            }

            return Task.CompletedTask;
        }
    }
}
