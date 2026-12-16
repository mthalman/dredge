using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Manifest;

public class SetOptions : PlatformOptionsBase
{
    private readonly Argument<string> imageArg;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public SetOptions()
    {
        imageArg = Add(ImageReferenceArgument.Create("image"));
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        base.GetValues();
        Image = GetValue(imageArg);
        BindOutputOptions(outputDestination);
    }
}
