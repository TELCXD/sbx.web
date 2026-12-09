using Sbx.Domain.Configuration;

namespace Sbx.Application.Configuration;

public interface IParametroRepository
{
    Task<IReadOnlyList<Parametro>> ListAsync(CancellationToken cancellationToken);
    Task<string?> GetValueAsync(string nombre, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(string nombre, int? exceptId, CancellationToken cancellationToken);
    Task<int> CreateAsync(ParametroWriteRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateAsync(int id, ParametroWriteRequest request, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
