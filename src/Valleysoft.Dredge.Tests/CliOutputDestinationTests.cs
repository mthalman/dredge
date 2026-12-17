using Spectre.Console;
using Valleysoft.Dredge.Commands;

namespace Valleysoft.Dredge.Tests;

public sealed class CliOutputDestinationTests
{
    [Fact]
    public async Task TextOutputCommitsUtf8WithoutBomAndRefusesExistingFile()
    {
        string directory = CreateDirectory();
        string path = Path.Combine(directory, "report.md");
        try
        {
            await using (CliTextOutputDestination output =
                CliTextOutputDestination.Open(path, force: false, TextWriter.Null))
            {
                output.Writer.Write("report");
                await output.CommitAsync(TestContext.Current.CancellationToken);
            }

            Assert.Equal(
                System.Text.Encoding.UTF8.GetBytes("report"),
                await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.Throws<IOException>(() =>
                CliTextOutputDestination.Open(path, force: false, TextWriter.Null));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ForceReplacesExistingFileOnlyWhenCommitted()
    {
        string directory = CreateDirectory();
        string path = Path.Combine(directory, "report.txt");
        await File.WriteAllTextAsync(path, "old", TestContext.Current.CancellationToken);
        try
        {
            await using (CliTextOutputDestination output =
                CliTextOutputDestination.Open(path, force: true, TextWriter.Null))
            {
                output.Writer.Write("new");
                Assert.Equal("old", await File.ReadAllTextAsync(
                    path, TestContext.Current.CancellationToken));
            }

            Assert.Equal("old", await File.ReadAllTextAsync(
                path, TestContext.Current.CancellationToken));

            await using (CliTextOutputDestination output =
                CliTextOutputDestination.Open(path, force: true, TextWriter.Null))
            {
                output.Writer.Write("new");
                await output.CommitAsync(TestContext.Current.CancellationToken);
            }

            Assert.Equal("new", await File.ReadAllTextAsync(
                path, TestContext.Current.CancellationToken));
            Assert.Equal(["report.txt"], Directory.GetFiles(directory).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task BinaryOutputPreservesExactBytes()
    {
        string directory = CreateDirectory();
        string path = Path.Combine(directory, "payload.bin");
        byte[] expected = [0, 0xFF, 0x80, 0x0A];
        try
        {
            await using (CliBinaryOutputDestination output =
                CliBinaryOutputDestination.Open(path, force: false, Stream.Null))
            {
                await output.Stream.WriteAsync(expected, TestContext.Current.CancellationToken);
                await output.CommitAsync(TestContext.Current.CancellationToken);
            }

            Assert.Equal(
                expected,
                await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task TextOutputSupportsLongDestinationFileNames()
    {
        string directory = CreateDirectory();
        string path = Path.Combine(directory, $"{new string('a', 235)}.txt");
        try
        {
            await using (CliTextOutputDestination output =
                CliTextOutputDestination.Open(path, force: false, TextWriter.Null))
            {
                output.Writer.Write("report");
                await output.CommitAsync(TestContext.Current.CancellationToken);
            }

            Assert.Equal(
                "report",
                await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal([Path.GetFileName(path)], Directory.GetFiles(directory).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task TextDestinationSelectsConsoleFromActualDestination()
    {
        using StringWriter standardOutput = new();
        IAnsiConsole standardConsole = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Out = new AnsiConsoleOutput(standardOutput)
        });

        foreach (string? outputPath in new string?[] { null, "-" })
        {
            await using CliTextOutputDestination output =
                CliTextOutputDestination.Open(outputPath, force: false, standardOutput);

            Assert.True(output.IsStandardOutput);
            Assert.Same(standardConsole, output.CreateConsole(standardConsole));
        }

        string directory = CreateDirectory();
        try
        {
            await using CliTextOutputDestination output =
                CliTextOutputDestination.Open(
                    Path.Combine(directory, "report.txt"), force: false, standardOutput);
            IAnsiConsole fileConsole = output.CreateConsole(standardConsole);

            Assert.False(output.IsStandardOutput);
            Assert.NotSame(standardConsole, fileConsole);
            Assert.Same(output.Writer, fileConsole.Profile.Out.Writer);
            Assert.False(fileConsole.Profile.Capabilities.Ansi);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"dredge-output-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
