using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Tag;

public class ListOptions : BoundedListOptionsBase
{
    private readonly Argument<string> repositoryArg;
    private readonly CliOutputOption<CliOutputFormat> outputOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Repo { get; set; } = string.Empty;
    public CliOutputFormat OutputFormat { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public ListOptions()
    {
        repositoryArg = Add(ImageReferenceArgument.CreateRepository());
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
        Repo = GetValue(repositoryArg);
        OutputFormat = outputOption.GetValue(GetValue(outputOption.Option));
        BindOutputOptions(outputDestination);
        GetBoundedListValues();
    }
}
