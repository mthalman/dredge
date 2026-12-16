using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Image;

public class CatOptions : ImageOptionsBase
{
    private readonly Argument<string> imageArgument;
    private readonly Argument<string> pathArgument;
    private readonly Option<int?> layerOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public int? Layer { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public CatOptions()
    {
        imageArgument = Add(ImageReferenceArgument.CreateImageSource("image"));
        pathArgument = Add(new Argument<string>("path")
        {
            Description = "Image file path to write to standard output"
        });
        layerOption = Add(LayerIndexOption.Create(
            "--layer",
            "index of the image layer to inspect"));
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        base.GetValues();
        Image = GetValue(imageArgument);
        Path = GetValue(pathArgument);
        Layer = GetValue(layerOption);
        BindOutputOptions(outputDestination);
    }
}
