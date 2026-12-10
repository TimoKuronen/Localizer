using Localizer.Infrastructure.Export;

namespace Localizer.Infrastructure.Tests;

public sealed class LayerDependencyTests
{
    [Test]
    public void Infrastructure_DoesNotReferenceDesktopOrAvalonia()
    {
        var references = typeof(CompactLocaleJsonExporter).Assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("Avalonia", StringComparison.Ordinal)
                || name.StartsWith("Localizer.Desktop", StringComparison.Ordinal))
            .ToList();

        Assert.That(references, Is.Empty);
    }
}
