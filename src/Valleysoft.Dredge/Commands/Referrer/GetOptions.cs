using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Referrer;

public class GetOptions : OptionsBase
{
    private readonly Argument<string> imageArgument;
    private readonly Argument<string> artifactDigestArgument;
    private readonly Option<string> payloadOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string ArtifactDigest { get; set; } = string.Empty;
    public string? Payload { get; set; }
    public string? OutputPath
    {
        get => outputDestination.OutputPath;
        set => outputDestination.OutputPath = value;
    }
    public bool ForceOutput => outputDestination.Force;

    public GetOptions()
    {
        imageArgument = Add(ImageReferenceArgument.Create("image"));
        artifactDigestArgument = Add(new Argument<string>("artifact-digest")
        {
            Description = "Digest of the artifact manifest"
        });
        payloadOption = Add(new Option<string>("--payload")
        {
            Description = "Payload index or digest (required when the artifact has multiple payloads)"
        });
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        Image = GetValue(imageArgument);
        ArtifactDigest = GetValue(artifactDigestArgument);
        Payload = GetValue(payloadOption);
        BindOutputOptions(outputDestination);
    }
}
