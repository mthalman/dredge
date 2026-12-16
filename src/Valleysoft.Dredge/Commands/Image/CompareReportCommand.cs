using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text.Json;
using Valleysoft.Dredge.Commands;

namespace Valleysoft.Dredge.Commands.Image;

public sealed class CompareReportOptions : OptionsBase
{
    private readonly Argument<string> input;
    private readonly Option<int> limit;
    private readonly Option<string> incomplete;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Input { get; set; } = string.Empty;
    public int Limit { get; set; } = 50;
    public bool FailOnIncomplete { get; set; } = true;
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public CompareReportOptions()
    {
        input = Add(new Argument<string>("input") { Description = "Semantic comparison JSON file, or - to read standard input" });
        limit = Add(new Option<int>("--limit") { Description = "Maximum change details in the Markdown report; -1 shows all changes", DefaultValueFactory = _ => 50 });
        incomplete = Add(new Option<string>("--incomplete")
        {
            Description = "How to handle partial coverage: fail or warn",
            DefaultValueFactory = _ => "fail"
        });
        outputDestination = AddOutputOptions();
    }

    public override void SetCommandOptions(Command cmd)
    {
        base.SetCommandOptions(cmd);
        cmd.Validators.Add(result =>
        {
            if (result.GetValue(limit) < -1)
            {
                result.AddError("--limit must be -1 (all changes) or nonnegative.");
            }
            string policy = result.GetValue(incomplete) ?? "fail";
            if (policy is not ("fail" or "warn"))
            {
                result.AddError("--incomplete must be 'fail' or 'warn'.");
            }
        });
    }

    protected override void GetValues()
    {
        Input = GetValue(input);
        Limit = GetValue(limit);
        FailOnIncomplete = GetValue(incomplete) != "warn";
        BindOutputOptions(outputDestination);
    }
}

public sealed class CompareReportCommand : Command
{
    private readonly TextWriter output;
    private readonly TextWriter error;
    private readonly CompareReportOptions reportOptions = new();

    public CompareReportCommand(TextWriter? output = null, TextWriter? error = null)
        : base("report", "Render a Markdown report from semantic comparison JSON")
    {
        this.output = output ?? Console.Out;
        this.error = error ?? Console.Error;
        reportOptions.SetCommandOptions(this);
        SetAction((parseResult, cancellationToken) =>
        {
            reportOptions.SetParseResult(parseResult);
            return ExecuteAsync(cancellationToken);
        });
    }

    private async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        int exitCode = 0;
        bool incomplete = false;
        await CommandHelper.ExecuteCommandAsync(
            null,
            cancellationToken,
            async ct =>
            {
                string json = reportOptions.Input == "-"
                    ? await Console.In.ReadToEndAsync(ct)
                    : await File.ReadAllTextAsync(reportOptions.Input, ct);
                CompareResult result = ReadResult(json);
                await using CliTextOutputDestination destination = CliTextOutputDestination.Open(
                    reportOptions.OutputPath, reportOptions.ForceOutput, output);
                await destination.Writer.WriteAsync(
                    CompareMarkdownRenderer.Render(result, reportOptions.Limit).AsMemory(), ct);
                await destination.CommitAsync(ct);
                incomplete = !result.Complete;
            },
            error,
            code => exitCode = code);
        return incomplete && reportOptions.FailOnIncomplete ? 1 : exitCode;
    }

    internal static CompareResult ReadResult(string json)
    {
        CompareResult? result;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schemaVersion", out JsonElement schemaVersion) ||
                !schemaVersion.TryGetInt32(out int version) ||
                version != 1)
            {
                throw new InvalidDataException("The semantic comparison input must use schema version 1.");
            }
            result = JsonHelper.Deserialize<CompareResult>(root);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The semantic comparison input is not valid JSON.", exception);
        }

        if (result is null)
        {
            throw new InvalidDataException("The semantic comparison input must be a JSON object.");
        }
        if (result.Base is null || result.Target is null || result.Options is null ||
            result.Sections is null || result.Diagnostics is null || result.Files is null ||
            result.Packages is null || result.Config is null || result.Layers is null || result.Sizes is null)
        {
            throw new InvalidDataException("The semantic comparison input is missing required report data.");
        }
        if (result.Complete
            ? result.AreEqual is null || result.ExitCode != (result.AreEqual.Value ? 0 : 2)
            : result.AreEqual is not null || result.ExitCode != 1)
        {
            throw new InvalidDataException("The semantic comparison status fields are inconsistent.");
        }
        if (CompareOptions.AllScopes.Any(scope => !result.Sections.ContainsKey(scope)))
        {
            throw new InvalidDataException("The semantic comparison input is missing one or more scope summaries.");
        }
        bool sectionsComplete = result.Sections.Values.All(static section =>
            section.Coverage is "available" or "notRequested" or "notDetected");
        if (result.Complete != sectionsComplete)
        {
            throw new InvalidDataException("The semantic comparison status fields are inconsistent with section coverage.");
        }
        return result;
    }
}
