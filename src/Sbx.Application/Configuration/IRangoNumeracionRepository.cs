using Sbx.Domain.Configuration;

namespace Sbx.Application.Configuration;

public interface IRangoNumeracionRepository
{
    Task<IReadOnlyList<RangoNumeracion>> ListAsync(CancellationToken cancellationToken);
    Task<int> CreateAsync(
        RangoNumeracionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> UpdateAsync(
        int id,
        RangoNumeracionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> SoftDeleteAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
