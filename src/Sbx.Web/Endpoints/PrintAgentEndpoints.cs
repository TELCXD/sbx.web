using Sbx.Application.Printing;

namespace Sbx.Web.Endpoints;

public sealed record PrintJobResultRequest(bool Ok, string? Error);

public static class PrintAgentEndpoints
{
    private const string ApiKeyHeader = "X-Sbx-Key";

    public static void MapPrintAgentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/print/agent").DisableAntiforgery();

        group.MapGet("/ping", async (
            HttpContext http,
            IPrintTerminalService terminals,
            IPrintQueueService queue,
            CancellationToken cancellationToken) =>
        {
            var (account, error) = await AuthenticateAsync(http, terminals, cancellationToken);
            if (error is not null || account is null)
            {
                return error ?? Unauthorized();
            }

            await terminals.TouchAsync(account.Identity.Id, cancellationToken);
            var pending = await queue.CountPendingAsync(account.Identity, cancellationToken);

            return Results.Ok(new
            {
                ok = true,
                serverTimeUtc = DateTimeOffset.UtcNow,
                terminal = account.Identity.Code,
                pending
            });
        });

        group.MapPost("/claim", async (
            HttpContext http,
            IPrintTerminalService terminals,
            IPrintQueueService queue,
            CancellationToken cancellationToken) =>
        {
            var (account, error) = await AuthenticateAsync(http, terminals, cancellationToken);
            if (error is not null || account is null)
            {
                return error ?? Unauthorized();
            }

            try
            {
                var jobs = await queue.ClaimAsync(account.Identity, 5, cancellationToken);
                await terminals.TouchAsync(account.Identity.Id, cancellationToken);

                return Results.Ok(new
                {
                    jobs = jobs.Select(job => new
                    {
                        id = job.Id,
                        tipo = job.DocumentType,
                        titulo = job.Title,
                        payload = job.Payload
                    })
                });
            }
            catch (Exception exception)
            {
                return Results.Json(
                    new { ok = false, error = exception.Message },
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        });

        group.MapPost("/jobs/{id:long}/result", async (
            long id,
            PrintJobResultRequest request,
            HttpContext http,
            IPrintTerminalService terminals,
            IPrintQueueService queue,
            CancellationToken cancellationToken) =>
        {
            var (account, error) = await AuthenticateAsync(http, terminals, cancellationToken);
            if (error is not null || account is null)
            {
                return error ?? Unauthorized();
            }

            await terminals.TouchAsync(account.Identity.Id, cancellationToken);
            await queue.CompleteAsync(
                account.Identity,
                id,
                request.Ok,
                request.Error,
                cancellationToken);

            return Results.NoContent();
        });
    }

    private static async Task<(PrintTerminalAccount? Account, IResult? Error)> AuthenticateAsync(
        HttpContext http,
        IPrintTerminalService terminals,
        CancellationToken cancellationToken)
    {
        var apiKey = http.Request.Headers[ApiKeyHeader].ToString();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return (null, Unauthorized());
        }

        var account = await terminals.AuthenticateAsync(apiKey, cancellationToken);
        if (account is null)
        {
            return (null, Unauthorized());
        }

        if (!account.Active)
        {
            return (null, Results.Json(
                new { ok = false, error = "La caja de impresión está inactiva." },
                statusCode: StatusCodes.Status403Forbidden));
        }

        return (account, null);
    }

    private static IResult Unauthorized()
        => Results.Json(
            new { ok = false, error = "Credenciales de impresión no válidas." },
            statusCode: StatusCodes.Status401Unauthorized);
}
