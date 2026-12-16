using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Repo;

public class ListOptions : BoundedListOptionsBase
{
    private readonly Argument<string> registryArg;
    private readonly CliOutputOption<CliOutputFormat> outputOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Registry { get; set; } = string.Empty;
    public CliOutputFormat OutputFormat { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public ListOptions()
    {
        registryArg = Add(new Argument<string>("registry") { Description = "Container registry host" });
        outputOption = new CliOutputOption<CliOutputFormat>(
            "Output format",
            CliOutputFormat.Json,
            ("json", CliOutputFormat.Json),
            ("text", CliOutputFormat.Text));
        Add(outputOption.Option);
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        Registry = GetValue(registryArg);
        OutputFormat = outputOption.GetValue(GetValue(outputOption.Option));
        BindOutputOptions(outputDestination);
        GetBoundedListValues();
    }
}
