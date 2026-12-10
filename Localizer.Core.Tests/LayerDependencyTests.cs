using Localizer.Core.Catalogs;

namespace Localizer.Core.Tests;

public sealed class LayerDependencyTests
{
    [Test]
    public void Core_ReferencesOnlyTheBaseClassLibrary()
    {
        var references = typeof(Catalog).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !name.StartsWith("System", StringComparison.Ordinal) && name != "netstandard" && name != "mscorlib")
            .ToList();

        Assert.That(references, Is.Empty);
    }
}
