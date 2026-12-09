namespace Sbx.Domain.Configuration;

public sealed class Parametro
{
    public int Id { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
}
