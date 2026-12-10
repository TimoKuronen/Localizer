using Localizer.Application.UseCases;

namespace Localizer.Application.Tests;

public sealed class LayerDependencyTests
{
    [Test]
    public void Application_ReferencesOnlyCoreAndTheBaseClassLibrary()
    {
        var references = typeof(CreateCatalogUseCase).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !name.StartsWith("System", StringComparison.Ordinal)
                && name != "netstandard"
                && name != "mscorlib"
                && name != "Localizer.Core")
            .ToList();

        Assert.That(references, Is.Empty);
    }
}
