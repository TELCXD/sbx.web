using MudBlazor;
using Sbx.Application.Printing;
using Sbx.Web.Extensions;

namespace Sbx.Web.Services;

public static class PrintFeedback
{
    public static void Show(
        ISnackbar snackbar,
        PrintJobStatus? status,
        string successMessage = "Ticket impreso.")
    {
        switch (status?.State)
        {
            case "Done":
                snackbar.AddSuccess(successMessage);
                break;
            case "Failed":
                snackbar.Add(
                    $"No se pudo imprimir: {status.Error ?? "revise la impresora."}",
                    Severity.Warning);
                break;
            case "Expired":
                snackbar.Add(
                    "El ticket expiró en la cola de impresión. Puede reimprimirlo.",
                    Severity.Warning);
                break;
            default:
                snackbar.Add(
                    "Ticket en cola. Se imprimirá cuando el agente de impresión esté disponible.",
                    Severity.Info);
                break;
        }
    }
}
