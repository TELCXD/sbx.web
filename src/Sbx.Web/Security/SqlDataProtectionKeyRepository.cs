using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Sbx.Web.Security;

public sealed class SqlDataProtectionKeyRepository(
    string connectionString,
    ILogger<SqlDataProtectionKeyRepository> logger) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var elements = new List<XElement>();

        using var connection = new SqlConnection(connectionString);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Xml
            FROM dbo.T_DataProtectionKeys
            ORDER BY FriendlyName;
            """;

        connection.Open();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var xml = reader.GetString(0);
            try
            {
                elements.Add(XElement.Parse(xml));
            }
            catch (XmlException exception)
            {
                logger.LogWarning(
                    exception,
                    "Se ignoró una clave de Data Protection corrupta en T_DataProtectionKeys.");
            }
        }

        return elements;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);

        var rawId = element.Attribute("id")?.Value;
        if (!Guid.TryParse(rawId, out var id))
        {
            throw new InvalidOperationException(
                "La clave de Data Protection no tiene un identificador válido.");
        }

        using var connection = new SqlConnection(connectionString);
        using var command = connection.CreateCommand();
        command.CommandText = """
            MERGE dbo.T_DataProtectionKeys WITH (HOLDLOCK) AS target
            USING (SELECT @Id AS Id) AS source
            ON target.Id = source.Id
            WHEN MATCHED THEN
                UPDATE SET
                    FriendlyName = @FriendlyName,
                    Xml = @Xml,
                    UpdateDate = SYSUTCDATETIME()
            WHEN NOT MATCHED THEN
                INSERT (Id, FriendlyName, Xml)
                VALUES (@Id, @FriendlyName, @Xml);
            """;

        command.Parameters.AddWithValue("@Id", id);
        command.Parameters.AddWithValue(
            "@FriendlyName",
            (object?)friendlyName ?? DBNull.Value);
        command.Parameters.AddWithValue(
            "@Xml",
            element.ToString(SaveOptions.DisableFormatting));

        connection.Open();
        command.ExecuteNonQuery();
    }
}
