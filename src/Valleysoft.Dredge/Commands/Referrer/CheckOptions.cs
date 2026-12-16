using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Referrer;

public class CheckOptions : OptionsBase
{
    private readonly Argument<string> imageArgument;
    private readonly Option<string[]> artifactTypeOption;
    private readonly CliOutputOption<CheckOutput> outputOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string[] ArtifactTypes { get; set; } = [];
    public CheckOutput OutputFormat { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public CheckOptions()
    {
        imageArgument = Add(ImageReferenceArgument.Create("image"));
        artifactTypeOption = Add(new Option<string[]>("--artifact-type")
        {
            Description = "Required artifact media type; may be specified multiple times",
            Required = true,
            AllowMultipleArgumentsPerToken = false
        });
        artifactTypeOption.Validators.Add(static result =>
        {
            if (result.GetValueOrDefault<string[]>().Any(string.IsNullOrWhiteSpace))
            {
                result.AddError("Artifact types cannot be empty or whitespace.");
            }
        });
        outputOption = new CliOutputOption<CheckOutput>(
            "Output format",
            CheckOutput.Summary,
            ("summary", CheckOutput.Summary),
            ("json", CheckOutput.Json));
        Add(outputOption.Option);
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        Image = GetValue(imageArgument);
        ArtifactTypes = GetValue(artifactTypeOption) ?? [];
        OutputFormat = outputOption.GetValue(GetValue(outputOption.Option));
        BindOutputOptions(outputDestination);
    }
}
