namespace Sbx.Application.Configuration;

public interface IConfigurationLookupRepository
{
    Task<ConfigurationFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
}
