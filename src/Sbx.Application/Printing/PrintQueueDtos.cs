namespace Sbx.Application.Printing;

public sealed record PrintJobRequest(
    string DocumentType,
    int? ReferenceId,
    string? Title,
    byte[] Payload,
    int? TerminalId = null);

public sealed record PrintJobLease(
    long Id,
    string DocumentType,
    string? Title,
    string Payload);

public sealed record PrintJobStatus(
    long Id,
    string State,
    int Attempts,
    string? Error);

public sealed record PrintTerminalIdentity(
    int Id,
    int TenantId,
    int? IdTienda,
    string Code);

public sealed record PrintTerminalInfo(
    int Id,
    string Code,
    string Name,
    int? IdTienda,
    bool Active,
    DateTime? LastSeenAt,
    int PendingJobs);

public sealed record PrintTerminalCreated(
    PrintTerminalInfo Terminal,
    string ApiKey);

public sealed record PrintTerminalUpdate(
    string Name,
    int? IdTienda,
    bool Active);
