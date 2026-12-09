using System.Collections;
using System.Data;
using System.Reflection;
using Dapper;
using Sbx.Application.Abstractions;

namespace Sbx.Infrastructure.Data;

public static class SessionExtensions
{
    public static CommandDefinition Command(
        this IDbSession session,
        string sql,
        object? parameters,
        CancellationToken cancellationToken)
    {
        var sessionTenantId = session.TenantId;
        var explicitTenantId = GetExplicitTenantId(parameters);
        var contextTenantId = explicitTenantId ?? sessionTenantId;

        var merged = new DynamicParameters(parameters);

        // Dapper stores anonymous objects as templates and does not expose their
        // names through ParameterNames, so the explicit tenant must be detected
        // from the original parameter object.
        if (explicitTenantId is null)
        {
            merged.Add("TenantId", (object?)sessionTenantId ?? DBNull.Value, DbType.Int32, ParameterDirection.Input);
        }

        if (contextTenantId is null)
        {
            return new CommandDefinition(sql, merged, session.Transaction, cancellationToken: cancellationToken);
        }

        merged.Add("__sbxTenantId", contextTenantId.Value);
        merged.Add("__sbxIdTienda", session.IdTienda ?? 0);

        const string prefix = """
            DECLARE @__sbxContext VARBINARY(128) = CONVERT(VARBINARY(4), @__sbxTenantId)
                + CONVERT(VARBINARY(4), @__sbxIdTienda);
            SET CONTEXT_INFO @__sbxContext;
            """;
        return new CommandDefinition(
            prefix + Environment.NewLine + sql,
            merged,
            session.Transaction,
            cancellationToken: cancellationToken);
    }

    private static int? GetExplicitTenantId(object? parameters)
    {
        if (parameters is null)
        {
            return null;
        }

        if (parameters is IEnumerable<KeyValuePair<string, object?>> dictionary)
        {
            foreach (var pair in dictionary)
            {
                if (IsTenantName(pair.Key))
                {
                    return ToTenantId(pair.Value);
                }
            }
        }

        if (parameters is IDictionary map)
        {
            foreach (DictionaryEntry entry in map)
            {
                if (entry.Key is string key && IsTenantName(key))
                {
                    return ToTenantId(entry.Value);
                }
            }
        }

        if (parameters is DynamicParameters dynamicParameters)
        {
            foreach (var name in dynamicParameters.ParameterNames)
            {
                if (IsTenantName(name))
                {
                    return ToTenantId(dynamicParameters.Get<object?>(name));
                }
            }
        }

        foreach (var property in parameters.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!IsTenantName(property.Name) || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            return ToTenantId(property.GetValue(parameters));
        }

        return null;
    }

    private static bool IsTenantName(string name)
        => string.Equals(name, "TenantId", StringComparison.OrdinalIgnoreCase);

    private static int? ToTenantId(object? value)
    {
        if (value is null or DBNull)
        {
            return null;
        }

        if (value is int tenantId)
        {
            return tenantId;
        }

        try
        {
            return Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (InvalidCastException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
