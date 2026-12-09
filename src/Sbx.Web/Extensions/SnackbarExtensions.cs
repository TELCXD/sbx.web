using MudBlazor;

namespace Sbx.Web.Extensions;

public static class SnackbarExtensions
{
    public const int SuccessDurationMilliseconds = 1500;

    public static void AddSuccess(this ISnackbar snackbar, string message)
        => snackbar.Add(
            message,
            Severity.Success,
            options => options.VisibleStateDuration = SuccessDurationMilliseconds);
}
