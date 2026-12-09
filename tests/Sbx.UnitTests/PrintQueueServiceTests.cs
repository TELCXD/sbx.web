using Sbx.Application.Abstractions;
using Sbx.Application.Printing;
using Sbx.Application.Receipts;

namespace Sbx.UnitTests;

public class PrintQueueServiceTests
{
    [Fact]
    public async Task EnqueueAsync_UsesCurrentTenantStoreAndTerminal()
    {
        var repository = new FakeQueueRepository();
        var service = new PrintQueueService(repository, new FakeCurrentUser(), Settings());

        var id = await service.EnqueueAsync(
            new PrintJobRequest("Receipt", 5, "FV1", [1, 2, 3], 7),
            CancellationToken.None);

        Assert.Equal(42, id);
        Assert.Equal(1, repository.TenantId);
        Assert.Equal(2, repository.IdTienda);
        Assert.Equal(7, repository.IdTerminal);
        Assert.Equal("Receipt", repository.DocumentType);
        Assert.Equal(5, repository.ReferenceId);
        Assert.Equal(Convert.ToBase64String([1, 2, 3]), repository.Payload);
    }

    [Fact]
    public async Task ClaimAsync_PassesConfiguredLimits()
    {
        var repository = new FakeQueueRepository();
        var service = new PrintQueueService(repository, new FakeCurrentUser(), Settings());

        await service.ClaimAsync(
            new PrintTerminalIdentity(7, 3, null, "CAJA-01"),
            4,
            CancellationToken.None);

        Assert.Equal(3, repository.TenantId);
        Assert.Equal(7, repository.TerminalId);
        Assert.Equal(4, repository.Max);
        Assert.Equal(10, repository.ExpirationMinutes);
        Assert.Equal(4, repository.MaxAttempts);
    }

    [Fact]
    public async Task CompleteAsync_PassesFailureAttempts()
    {
        var repository = new FakeQueueRepository();
        var service = new PrintQueueService(repository, new FakeCurrentUser(), Settings());

        await service.CompleteAsync(
            new PrintTerminalIdentity(7, 3, null, "CAJA-01"),
            15,
            false,
            "sin papel",
            CancellationToken.None);

        Assert.Equal(15, repository.JobId);
        Assert.False(repository.Ok);
        Assert.Equal("sin papel", repository.Error);
        Assert.Equal(4, repository.MaxAttempts);
    }

    [Fact]
    public async Task CreateAsync_GeneratesApiKeyAndStoresHash()
    {
        var terminals = new FakeTerminalRepository();
        var service = new PrintTerminalService(
            terminals,
            new PrintQueueService(new FakeQueueRepository(), new FakeCurrentUser(), Settings()),
            Settings(),
            new FakeCurrentUser());

        var created = await service.CreateAsync(
            " caja-01 ",
            "Caja principal",
            null,
            CancellationToken.None);

        Assert.Equal("CAJA-01", created.Terminal.Code);
        Assert.Equal(48, created.ApiKey.Length);
        Assert.Equal(PrintTerminalKey.Hash(created.ApiKey), terminals.LastHash);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCode_Throws()
    {
        var terminals = new FakeTerminalRepository();
        var service = new PrintTerminalService(
            terminals,
            new PrintQueueService(new FakeQueueRepository(), new FakeCurrentUser(), Settings()),
            Settings(),
            new FakeCurrentUser());

        await service.CreateAsync("CAJA-01", "Uno", null, CancellationToken.None);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateAsync("caja-01", "Dos", null, CancellationToken.None));
        Assert.Contains("CAJA-01", exception.Message);
    }

    [Fact]
    public async Task AuthenticateAsync_BlankKey_ReturnsNull()
    {
        var service = new PrintTerminalService(
            new FakeTerminalRepository(),
            new PrintQueueService(new FakeQueueRepository(), new FakeCurrentUser(), Settings()),
            Settings(),
            new FakeCurrentUser());

        Assert.Null(await service.AuthenticateAsync("  ", CancellationToken.None));
    }

    [Fact]
    public void Hash_IsDeterministicAndCaseSensitive()
    {
        Assert.Equal(PrintTerminalKey.Hash("abc"), PrintTerminalKey.Hash(" abc "));
        Assert.NotEqual(PrintTerminalKey.Hash("abc"), PrintTerminalKey.Hash("ABC"));
    }

    private static FakePrintingSettings Settings() => new()
    {
        Mode = PrintingMode.Queue,
        JobExpirationMinutes = 10,
        MaxAttempts = 4
    };

    private sealed class FakePrintingSettings : IPrintingSettings
    {
        public PrintingMode Mode { get; init; } = PrintingMode.Queue;
        public int JobExpirationMinutes { get; init; } = 15;
        public int MaxAttempts { get; init; } = 3;
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId { get; set; } = 1;
        public string UserName => "test";
        public int? IdTienda { get; set; } = 2;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;
        public void Set(int userId, int tenantId, string userName, int idTienda) { }
        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions) { }
        public void Clear() { }
    }

    private sealed class FakeQueueRepository : IPrintQueueRepository
    {
        public int TenantId { get; private set; }
        public int? IdTienda { get; private set; }
        public int? IdTerminal { get; private set; }
        public string DocumentType { get; private set; } = string.Empty;
        public int? ReferenceId { get; private set; }
        public string Payload { get; private set; } = string.Empty;
        public int TerminalId { get; private set; }
        public int Max { get; private set; }
        public int ExpirationMinutes { get; private set; }
        public int MaxAttempts { get; private set; }
        public long JobId { get; private set; }
        public bool Ok { get; private set; }
        public string? Error { get; private set; }

        public Task<long> EnqueueAsync(
            int tenantId,
            int? idTienda,
            int? idTerminal,
            string documentType,
            int? referenceId,
            string? title,
            string payload,
            CancellationToken cancellationToken)
        {
            TenantId = tenantId;
            IdTienda = idTienda;
            IdTerminal = idTerminal;
            DocumentType = documentType;
            ReferenceId = referenceId;
            Payload = payload;
            return Task.FromResult(42L);
        }

        public Task<IReadOnlyList<PrintJobLease>> ClaimAsync(
            int tenantId,
            int? idTienda,
            int terminalId,
            int max,
            int expirationMinutes,
            int maxAttempts,
            CancellationToken cancellationToken)
        {
            TenantId = tenantId;
            TerminalId = terminalId;
            Max = max;
            ExpirationMinutes = expirationMinutes;
            MaxAttempts = maxAttempts;
            return Task.FromResult<IReadOnlyList<PrintJobLease>>([]);
        }

        public Task CompleteAsync(
            int tenantId,
            int terminalId,
            long jobId,
            bool ok,
            string? error,
            int maxAttempts,
            CancellationToken cancellationToken)
        {
            TenantId = tenantId;
            JobId = jobId;
            Ok = ok;
            Error = error;
            MaxAttempts = maxAttempts;
            return Task.CompletedTask;
        }

        public Task<PrintJobStatus?> GetStatusAsync(
            int tenantId,
            long jobId,
            CancellationToken cancellationToken)
            => Task.FromResult<PrintJobStatus?>(null);

        public Task<int> CountPendingAsync(int tenantId, CancellationToken cancellationToken)
            => Task.FromResult(0);
    }

    private sealed class FakeTerminalRepository : IPrintTerminalRepository
    {
        private readonly List<Row> _rows = [];
        private int _nextId = 1;

        public string? LastHash { get; private set; }

        public Task<IReadOnlyList<PrintTerminalInfo>> ListAsync(
            int tenantId,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<PrintTerminalInfo>>(
                _rows.Where(row => row.TenantId == tenantId).Select(ToInfo).ToList());

        public Task<PrintTerminalInfo?> GetAsync(
            int tenantId,
            int id,
            CancellationToken cancellationToken)
            => Task.FromResult(
                _rows.Where(row => row.TenantId == tenantId && row.Id == id)
                    .Select(ToInfo)
                    .FirstOrDefault());

        public Task<int> CreateAsync(
            int tenantId,
            string code,
            string name,
            int? idTienda,
            string apiKeyHash,
            CancellationToken cancellationToken)
        {
            var row = new Row(_nextId++, tenantId, idTienda, code, name, apiKeyHash, true);
            _rows.Add(row);
            LastHash = apiKeyHash;
            return Task.FromResult(row.Id);
        }

        public Task<bool> UpdateAsync(
            int tenantId,
            int id,
            PrintTerminalUpdate update,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<bool> UpdateKeyAsync(
            int tenantId,
            int id,
            string apiKeyHash,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<bool> DeleteAsync(
            int tenantId,
            int id,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<PrintTerminalIdentity?> FindByCodeAsync(
            int tenantId,
            string code,
            CancellationToken cancellationToken)
            => Task.FromResult(
                _rows.Where(row => row.TenantId == tenantId && row.Code == code && row.Active)
                    .Select(row => new PrintTerminalIdentity(row.Id, row.TenantId, row.IdTienda, row.Code))
                    .FirstOrDefault());

        public Task<PrintTerminalAccount?> FindByKeyHashAsync(
            string apiKeyHash,
            CancellationToken cancellationToken)
        {
            var row = _rows.FirstOrDefault(item => item.ApiKeyHash == apiKeyHash);
            return Task.FromResult(row is null
                ? null
                : new PrintTerminalAccount(
                    new PrintTerminalIdentity(row.Id, row.TenantId, row.IdTienda, row.Code),
                    row.Active));
        }

        public Task TouchAsync(int terminalId, CancellationToken cancellationToken)
            => Task.CompletedTask;

        private static PrintTerminalInfo ToInfo(Row row)
            => new(row.Id, row.Code, row.Name, row.IdTienda, row.Active, null, 0);

        private sealed record Row(
            int Id,
            int TenantId,
            int? IdTienda,
            string Code,
            string Name,
            string ApiKeyHash,
            bool Active);
    }
}
