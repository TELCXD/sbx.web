using Xunit;

namespace Sbx.IntegrationTests.Fixtures;

/// <summary>
/// Comparte una única instancia de <see cref="SbxWebAppFactory"/> entre todas las
/// pruebas de integración. Así se inicia un solo host (y una sola migración) y las
/// pruebas que escriben en la base no compiten entre sí.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SbxWebCollection : ICollectionFixture<SbxWebAppFactory>
{
    public const string Name = "sbx-web";
}
