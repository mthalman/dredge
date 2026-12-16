using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Image;

public class InspectOptions : ImageOptionsBase
{
    private readonly Argument<string> imageArg;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public InspectOptions()
    {
        imageArg = Add(ImageReferenceArgument.CreateImageSource("image"));
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        base.GetValues();
        Image = GetValue(imageArg);
        BindOutputOptions(outputDestination);
    }
}
