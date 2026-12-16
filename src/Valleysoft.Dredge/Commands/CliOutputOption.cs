using System.CommandLine;
using System.CommandLine.Completions;
using Spectre.Console;

namespace Valleysoft.Dredge.Commands;

public enum CliOutputFormat
{
    Json,
    Text
}

internal interface ICliOutputFormatOption
{
}

internal sealed class CliOutputFormatOption : Option<string>, ICliOutputFormatOption
{
    public CliOutputFormatOption(string description, string defaultValue, params string[] values)
        : base("--format")
    {
        string expectedValues = string.Join(", ", values.Select(item => $"'{item}'"));

        Description = description;
        HelpName = string.Join('|', values);
        DefaultValueFactory = _ => defaultValue;
        CompletionSources.Add(
            _ => [.. values.Select(item => new CompletionItem(item))]);
        Validators.Add(result =>
        {
            string? value = result.GetValueOrDefault<string>();
            if (value is null || !values.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                result.AddError(
                    $"Invalid output value '{value}'. Expected one of: {expectedValues}.");
            }
        });
    }
}

internal sealed class CliOutputPathOption : Option<string>
{
    public CliOutputPathOption(string description)
        : base("--output-file")
    {
        Description = description;
    }
}

internal sealed class CliOutputDestinationOptions
{
    public Option<string> OutputOption { get; } = new CliOutputPathOption(
        "Write output to this file; use '-' for standard output");

    public Option<bool> ForceOption { get; } = new("--force")
    {
        Description = "Overwrite the output file if it already exists"
    };

    public string? OutputPath { get; set; }
    public bool Force { get; set; }
}

internal sealed class CliOutputOption<T>
    where T : struct, Enum
{
    private readonly Dictionary<string, T> values;

    public Option<string> Option { get; }

    public CliOutputOption(
        string description,
        T defaultValue,
        params (string Name, T Value)[] values)
    {
        this.values = values.ToDictionary(
            item => item.Name,
            item => item.Value,
            StringComparer.OrdinalIgnoreCase);

        string defaultName = values.Single(
            item => EqualityComparer<T>.Default.Equals(item.Value, defaultValue)).Name;

        Option = new CliOutputFormatOption(
            description,
            defaultName,
            values.Select(item => item.Name).ToArray());
    }

    public T GetValue(string? value) =>
        value is not null && values.TryGetValue(value, out T mappedValue)
            ? mappedValue
            : throw new NotSupportedException($"Unsupported output value '{value}'.");
}

internal sealed class CliTextOutputDestination : IAsyncDisposable
{
    private readonly string? targetPath;
    private readonly string? temporaryPath;
    private readonly bool force;
    private readonly bool ownsWriter;
    private bool committed;

    public TextWriter Writer { get; }

    private CliTextOutputDestination(TextWriter writer)
    {
        Writer = writer;
    }

    private CliTextOutputDestination(
        string targetPath,
        string temporaryPath,
        bool force,
        Stream stream)
    {
        this.targetPath = targetPath;
        this.temporaryPath = temporaryPath;
        this.force = force;
        ownsWriter = true;
        Writer = new StreamWriter(stream, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static CliTextOutputDestination Open(
        string? outputPath,
        bool force,
        TextWriter standardOutput)
    {
        if (outputPath is null || outputPath == "-")
        {
            return new(standardOutput);
        }
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path cannot be empty.", nameof(outputPath));
        }

        (string targetPath, string temporaryPath, FileStream stream) =
            CliOutputFile.CreateTemporary(outputPath, force);
        return new(targetPath, temporaryPath, force, stream);
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        await Writer.FlushAsync(cancellationToken);
        if (!ownsWriter)
        {
            committed = true;
            return;
        }

        await Writer.DisposeAsync();
        File.Move(temporaryPath!, targetPath!, force);
        committed = true;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (ownsWriter)
            {
                await Writer.DisposeAsync();
            }
        }
        finally
        {
            if (!committed && temporaryPath is not null)
            {
                File.Delete(temporaryPath);
            }
        }
    }
}

internal sealed class CliBinaryOutputDestination : IAsyncDisposable
{
    private readonly string? targetPath;
    private readonly string? temporaryPath;
    private readonly bool force;
    private readonly bool ownsStream;
    private bool committed;

    public Stream Stream { get; }

    private CliBinaryOutputDestination(Stream stream)
    {
        Stream = stream;
    }

    private CliBinaryOutputDestination(
        string targetPath,
        string temporaryPath,
        bool force,
        Stream stream)
    {
        this.targetPath = targetPath;
        this.temporaryPath = temporaryPath;
        this.force = force;
        ownsStream = true;
        Stream = stream;
    }

    public static CliBinaryOutputDestination Open(
        string? outputPath,
        bool force,
        Stream standardOutput)
    {
        if (outputPath is null || outputPath == "-")
        {
            return new(standardOutput);
        }
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path cannot be empty.", nameof(outputPath));
        }

        (string targetPath, string temporaryPath, FileStream stream) =
            CliOutputFile.CreateTemporary(outputPath, force);
        return new(targetPath, temporaryPath, force, stream);
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        await Stream.FlushAsync(cancellationToken);
        if (!ownsStream)
        {
            committed = true;
            return;
        }

        await Stream.DisposeAsync();
        File.Move(temporaryPath!, targetPath!, force);
        committed = true;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (ownsStream)
            {
                await Stream.DisposeAsync();
            }
        }
        finally
        {
            if (!committed && temporaryPath is not null)
            {
                File.Delete(temporaryPath);
            }
        }
    }
}

internal static class CliOutputFile
{
    public static IAnsiConsole CreatePlainConsole(TextWriter output) =>
        AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = AnsiSupport.No,
            ColorSystem = ColorSystemSupport.NoColors,
            Out = new AnsiConsoleOutput(output)
        });

    public static (string TargetPath, string TemporaryPath, FileStream Stream) CreateTemporary(
        string outputPath,
        bool force)
    {
        string targetPath = Path.GetFullPath(outputPath);
        if (Directory.Exists(targetPath))
        {
            throw new IOException($"Output path '{outputPath}' is an existing directory.");
        }
        if (File.Exists(targetPath) && !force)
        {
            throw new IOException($"Output file '{outputPath}' already exists. Use '--force' to overwrite it.");
        }

        string directory = Path.GetDirectoryName(targetPath)!;
        string temporaryPath = Path.Combine(directory, $".dredge-{Guid.NewGuid():N}.tmp");
        FileStream stream = new(
            temporaryPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);
        return (targetPath, temporaryPath, stream);
    }
}
