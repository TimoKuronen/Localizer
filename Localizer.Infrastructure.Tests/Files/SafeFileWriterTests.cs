using Localizer.Infrastructure.Files;

namespace Localizer.Infrastructure.Tests.Files;

public sealed class SafeFileWriterTests
{
    [Test]
    public async Task WriteTextAsync_ReplacesExistingFileAndLeavesNoTemporaryFile()
    {
        var path = Path.Combine(TempDirectory.Create("localizer-tests"), "out.json");
        await File.WriteAllTextAsync(path, "old");

        await SafeFileWriter.WriteTextAsync(path, "new\n", CancellationToken.None);

        Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("new\n"));
        Assert.That(File.Exists(path + ".tmp"), Is.False);
    }

    [Test]
    public async Task WriteTextAsync_WhenCancelled_KeepsTheOldFileAndLeavesNoTemporaryFile()
    {
        var path = Path.Combine(TempDirectory.Create("localizer-tests"), "out.json");
        await File.WriteAllTextAsync(path, "old");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Assert.CatchAsync<OperationCanceledException>(
            () => SafeFileWriter.WriteTextAsync(path, "new", cancellation.Token));

        Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("old"));
        Assert.That(File.Exists(path + ".tmp"), Is.False);
    }
}
