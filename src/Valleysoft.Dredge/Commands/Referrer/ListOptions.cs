using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Referrer;

public class ListOptions : BoundedListOptionsBase
{
    private readonly Argument<string> imageArg;
    private readonly Option<string> artifactTypeArg;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string? ArtifactType { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public ListOptions()
    {
        imageArg = Add(ImageReferenceArgument.Create("image"));
        artifactTypeArg = Add(new Option<string>("--artifact-type") { Description = "Artifact media type to filter by" });
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        Image = GetValue(imageArg);
        ArtifactType = GetValue(artifactTypeArg);
        BindOutputOptions(outputDestination);
        GetBoundedListValues();
    }
}
