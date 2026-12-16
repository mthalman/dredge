using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Image;

public class DockerfileOptions : ImageOptionsBase
{
    private readonly Argument<string> imageArg;
    private readonly Option<bool> noColorOption;
    private readonly Option<bool> noFormatOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public bool NoColor { get; set; }
    public bool NoFormat { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public DockerfileOptions()
    {
        imageArg = Add(ImageReferenceArgument.CreateImageSource("image"));
        noColorOption = Add(new Option<bool>("--no-color") { Description = "Disables use of syntax color in the output" });
        noFormatOption = Add(new Option<bool>("--no-format") { Description = "Disables use of heuristics to format the layer history for better readability" });
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        base.GetValues();
        Image = GetValue(imageArg);
        NoColor = GetValue(noColorOption);
        NoFormat = GetValue(noFormatOption);
        BindOutputOptions(outputDestination);
    }
}
