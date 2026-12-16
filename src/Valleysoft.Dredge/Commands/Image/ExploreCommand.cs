using Valleysoft.DockerRegistryClient;
using Valleysoft.Dredge.Explorer;
using Valleysoft.Dredge.Explorer.Tui;

namespace Valleysoft.Dredge.Commands.Image;

public sealed class ExploreCommand : RegistryCommandBase<ExploreOptions>
{
    public ExploreCommand(IDockerRegistryClientFactory dockerRegistryClientFactory, TextWriter? output = null)
        : base("explore", "Interactively explore image layers, files, and insights",
            dockerRegistryClientFactory, output)
    {
    }

    protected override Task ExecuteAsync(CancellationToken cancellationToken)
    {
        ImageSourceReference image = ImageSourceReference.Parse(Options.Image);
        return ExecuteCommandAsync(image.Registry, cancellationToken, async ct =>
        {
            if (Options.OutputFormat == ExploreOutput.Tui && Options.OutputPath is not null)
            {
                throw new InvalidOperationException("--output-file can only be used with '--format html'.");
            }

            if (Options.OutputFormat == ExploreOutput.Html)
            {
                await using CliTextOutputDestination output = CliTextOutputDestination.Open(
                    Options.OutputPath, Options.ForceOutput, Output);
                string report = await HtmlImageReport.CreateAsync(
                    ImageSourceFactory ?? new ImageSourceFactory(DockerRegistryClientFactory),
                    DockerRegistryClientFactory, Options, Error, ct);
                await output.Writer.WriteAsync(report.AsMemory(), ct);
                await output.CommitAsync(ct);
                return;
            }

            if (Console.IsInputRedirected || Console.IsOutputRedirected)
            {
                throw new InvalidOperationException(
                    "Image exploration requires an interactive terminal. Use 'dredge image ls' " +
                    "or 'dredge image compare semantic' for redirected output.");
            }

            ExploreSettings settings = AppSettings.Load().Explore;
            ThemeKind theme = Theme.Parse(settings.Theme,
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")));
            ExplorerOptions explorerOptions = CreateExplorerOptions(Options, settings);

            await using LayerStore store = LayerStore.Create();
            Theme.Apply(theme);
            IImageSourceFactory sourceFactory = ImageSourceFactory ??
                new ImageSourceFactory(DockerRegistryClientFactory);
            await using ExplorerSource source = await ExplorerSource.OpenAsync(
                sourceFactory, DockerRegistryClientFactory, Options.Image, Options, Options.BaseImages, ct,
                choosePlatform: platforms => PlatformPicker.ShowInitial(platforms, explorerOptions.Mouse, ct),
                store: store);
            source.Source?.Report(Error);
            LayerIndexOption.ValidateLayer(Options.Layer, source.LayerCount);

            await using ExplorerApp app = new(source.RegistryClient, DockerRegistryClientFactory, source, store, explorerOptions, ct);
            app.Run();
        }, operationTimeout: Timeout.InfiniteTimeSpan);
    }

    // Command-line flags win over settings: --no-mouse turns the mouse off even
    // when explore.mouse is on.
    internal static ExplorerOptions CreateExplorerOptions(ExploreOptions options, ExploreSettings settings) => new(
        options.Layer, options.Compare,
        Mouse: !options.NoMouse && settings.IsMouseEnabled(),
        Clipboard: Explorer.Tui.Clipboard.Resolve(OperatingSystem.IsWindows(),
            Explorer.Tui.Clipboard.IsRemoteSession(Environment.GetEnvironmentVariable)),
        ViewerExePath: string.IsNullOrWhiteSpace(settings.Viewer.ExePath)
            ? OperatingSystem.IsWindows() ? "cmd.exe" : "less"
            : settings.Viewer.ExePath,
        ViewerArgs: string.IsNullOrWhiteSpace(settings.Viewer.ExePath)
            ? OperatingSystem.IsWindows() ? "/d /s /c \"more < \"{0}\"\"" : "-X \"{0}\""
            : settings.Viewer.Args,
        ViewerUsesTerminal: settings.Viewer.UsesTerminal() || string.IsNullOrWhiteSpace(settings.Viewer.ExePath),
        PauseAfterViewer: string.IsNullOrWhiteSpace(settings.Viewer.ExePath));

    internal static ImageName ResolveCompareImage(ImageName baseline, string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Compare image or tag cannot be empty.", nameof(input));
        }
        if (!input.Contains('/') && !input.Contains(':') && !input.Contains('@'))
        {
            string registry = baseline.Registry is null ? string.Empty : baseline.Registry + "/";
            return ImageName.Parse($"{registry}{baseline.Repo}:{input}");
        }
        return ImageName.Parse(input);
    }

    internal static string ResolveCompareReference(string baseline, string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Compare image or tag cannot be empty.", nameof(input));
        }
        ImageSourceReference source = ImageSourceReference.Parse(baseline);
        if (!input.Contains('/') && !input.Contains(':') && !input.Contains('@'))
        {
            if (source.IsDaemon)
            {
                if (source.IsImageId)
                {
                    throw new ArgumentException("An image ID has no repository for tag shorthand. Enter a full docker:// reference.", nameof(input));
                }
                return $"docker://{source.GetImageName().Repo}:{input}";
            }
            return (baseline.StartsWith("registry://", StringComparison.Ordinal)
                ? "registry://" : "") + ResolveCompareImage(source.GetImageName(), input);
        }
        ImageSourceReference.Parse(input);
        return input;
    }
}