using System.CommandLine;

namespace Valleysoft.Dredge.Commands.Image;

public class LsOptions : ImageOptionsBase
{
    private readonly Argument<string> imageArgument;
    private readonly Argument<string?> pathArgument;
    private readonly Option<bool> recursiveOption;
    private readonly Option<bool> showDeletedOption;
    private readonly Option<bool> longOption;
    private readonly Option<bool> provenanceOption;
    private readonly Option<int?> layerOption;
    private readonly CliOutputOption<LsOutput> outputOption;
    private readonly CliOutputDestinationOptions outputDestination;

    public string Image { get; set; } = string.Empty;
    public string? Path { get; set; }
    public bool Recursive { get; set; }
    public bool ShowDeleted { get; set; }
    public bool Long { get; set; }
    public bool ShowProvenance { get; set; }
    public int? Layer { get; set; }
    public LsOutput OutputFormat { get; set; }
    public string? OutputPath => outputDestination.OutputPath;
    public bool ForceOutput => outputDestination.Force;

    public LsOptions()
    {
        imageArgument = Add(ImageReferenceArgument.CreateImageSource("image"));
        pathArgument = Add(new Argument<string?>("path")
        {
            Description = "Image path to list",
            DefaultValueFactory = static _ => null
        });
        recursiveOption = Add(new Option<bool>("--recursive")
        {
            Description = "List all descendants recursively"
        });
        showDeletedOption = Add(new Option<bool>("--show-deleted")
        {
            Description = "Include paths removed by image whiteouts"
        });
        longOption = Add(new Option<bool>("--long")
        {
            Description = "Use a long listing format"
        });
        longOption.Aliases.Add("-l");
        provenanceOption = Add(new Option<bool>("--provenance")
        {
            Description = "Show layer provenance"
        });
        layerOption = Add(LayerIndexOption.Create(
            "--layer",
            "index of the image layer to inspect"));
        outputOption = new CliOutputOption<LsOutput>(
            "Output format",
            LsOutput.Text,
            ("text", LsOutput.Text),
            ("json", LsOutput.Json));
        Add(outputOption.Option);
        outputDestination = AddOutputOptions();
    }

    protected override void GetValues()
    {
        base.GetValues();
        Image = GetValue(imageArgument);
        Path = GetValue(pathArgument);
        Recursive = GetValue(recursiveOption);
        ShowDeleted = GetValue(showDeletedOption);
        Long = GetValue(longOption);
        ShowProvenance = GetValue(provenanceOption);
        Layer = GetValue(layerOption);
        OutputFormat = outputOption.GetValue(GetValue(outputOption.Option));
        BindOutputOptions(outputDestination);
    }
}
