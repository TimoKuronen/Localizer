using Localizer.Core.Errors;
using Localizer.Core.Fingerprints;

namespace Localizer.Core.Tests;

public sealed class FingerprintTests
{
    [Test]
    public void Create_ProducesDeterministicSha256Fingerprint()
    {
        var first = Fingerprint.Create("canonical-input");
        var second = Fingerprint.Create("canonical-input");

        Assert.That(first.Value, Does.StartWith("sha256:"));
        Assert.That(first, Is.EqualTo(second));
    }

    [Test]
    public void Parse_RejectsInvalidFingerprint()
    {
        Assert.Throws<DomainValidationException>(() => Fingerprint.Parse("md5:deadbeef"));
    }
}
