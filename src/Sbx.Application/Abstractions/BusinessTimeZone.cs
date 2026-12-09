namespace Sbx.Application.Abstractions;

public static class BusinessTimeZone
{
    public const string ParameterName = "Zona horaria";
    public const string DefaultId = "America/Bogota";

    public static TimeZoneInfo Resolve(string? id)
    {
        var value = string.IsNullOrWhiteSpace(id) ? DefaultId : id.Trim();

        if (TryFind(value, out var zone))
        {
            return zone;
        }

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(value, out var windowsId)
            && TryFind(windowsId, out zone))
        {
            return zone;
        }

        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(value, out var ianaId)
            && TryFind(ianaId, out zone))
        {
            return zone;
        }

        throw new InvalidOperationException($"La zona horaria '{value}' no es válida.");
    }

    public static bool IsValid(string? id)
    {
        try
        {
            _ = Resolve(id);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool TryFind(string id, out TimeZoneInfo zone)
    {
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            zone = null!;
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            zone = null!;
            return false;
        }
    }
}
