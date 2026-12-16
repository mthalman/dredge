using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Rendering;
using Valleysoft.DockerRegistryClient;
using Valleysoft.DockerRegistryClient.Models.Images;
using Valleysoft.DockerRegistryClient.Models.Manifests;
using ImageConfig = Valleysoft.DockerRegistryClient.Models.Images.Image;

namespace Valleysoft.Dredge.Commands.Image;

public class CompareLayersCommand : RegistryCommandBase<CompareLayersOptions>
{
    private static readonly string[] SizeSuffixes =
        ["bytes", "KB", "MB", "GB", "TB", "PB", "EB", "ZB", "YB"];
    private readonly IAnsiConsole ansiConsole;
    private readonly IDredgePathProvider? pathProvider;

    public CompareLayersCommand(
        IDockerRegistryClientFactory dockerRegistryClientFactory,
        IAnsiConsole? ansiConsole = null)
        : this(dockerRegistryClientFactory, ansiConsole, null)
    {
    }

    internal CompareLayersCommand(
        IDockerRegistryClientFactory dockerRegistryClientFactory,
        IAnsiConsole? ansiConsole,
        IDredgePathProvider? pathProvider)
        : base(
            "layers",
            "Compares two images by layers. Exit code 2 means layer differences were found, not a command failure.",
            dockerRegistryClientFactory)
    {
        this.ansiConsole = ansiConsole ?? AnsiConsole.Console;
        this.pathProvider = pathProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        bool areEqual = true;
        await ExecuteCommandAsync(registry: null, cancellationToken, async ct =>
        {
            await using CliTextOutputDestination output = CliTextOutputDestination.Open(
                Options.OutputPath, Options.ForceOutput, ansiConsole.Profile.Out.Writer);
            IAnsiConsole outputConsole = Options.OutputPath is null or "-"
                ? ansiConsole
                : CliOutputFile.CreatePlainConsole(output.Writer);
            CompareLayersResult result = await GetCompareLayersResult(ct);
            if (Options.OutputFormat == CompareOutput.Json)
            {
                output.Writer.WriteLine(
                    JsonHelper.Serialize(result));
            }
            else
            {
                outputConsole.Write(GetOutput(result, outputConsole));
            }
            await output.CommitAsync(ct);

            areEqual = result.Summary.AreEqual;
        });

        if (!areEqual)
        {
            Exit(2);
        }
    }

    public async Task<IRenderable> GetOutputAsync(CancellationToken cancellationToken = default)
    {
        CompareLayersResult result = await GetCompareLayersResult(cancellationToken);
        return GetOutput(result);
    }

    private IRenderable GetOutput(CompareLayersResult result, IAnsiConsole? outputConsole = null)
    {
        outputConsole ??= ansiConsole;
        bool isColorDisabled =
            Options.IsColorDisabled ||
            !outputConsole.Profile.Capabilities.Ansi ||
            outputConsole.Profile.Capabilities.ColorSystem == ColorSystem.NoColors;
        return CompareLayersRenderer.GetOutput(Options, result, isColorDisabled);
    }

    private async Task<CompareLayersResult> GetCompareLayersResult(CancellationToken cancellationToken)
    {
        var sources = await OpenComparisonAsync(
            Options.BaseImage, Options.TargetImage, Options, cancellationToken);
        await using ResolvedImage baseSource = sources.Base;
        await using ResolvedImage targetSource = sources.Target;
        ReportComparison(baseSource, targetSource);
        bool contentIdentities = baseSource.IsDaemon || targetSource.IsDaemon;
        string[]? baseDigests = null;
        string[]? targetDigests = null;
        if (contentIdentities)
        {
            baseDigests = ExplorerSession.ContentDigests(baseSource.Configuration, baseSource.Resolved.Manifest.Layers.Length);
            targetDigests = ExplorerSession.ContentDigests(targetSource.Configuration, targetSource.Resolved.Manifest.Layers.Length);
            if (!baseSource.IsDaemon || !targetSource.IsDaemon ||
                !baseDigests.All(DockerImageArchive.IsSha256) || !targetDigests.All(DockerImageArchive.IsSha256))
            {
                await using LayerStore store = LayerStore.Create(pathProvider);
                baseDigests = await ExplorerContentIdentity.GetVerifiedDigestsAsync(baseSource, store, cancellationToken);
                targetDigests = await ExplorerContentIdentity.GetVerifiedDigestsAsync(targetSource, store, cancellationToken);
            }
            Error.WriteLine("Layer identities: uncompressed content digests (diff IDs). Original compressed sizes are unavailable for Docker daemon layers.");
        }
        IList<LayerInfo> baseLayers = GetLayers(baseSource, baseDigests, cancellationToken);
        IList<LayerInfo> targetLayers = GetLayers(targetSource, targetDigests, cancellationToken);
        List<LayerComparison> layerComparisons = GetLayerComparisons(baseLayers, targetLayers);
        CompareLayersSummary summary = GetSummary(layerComparisons);

        return new CompareLayersResult(
            summary,
            layerComparisons);
    }

    private static CompareLayersSummary GetSummary(List<LayerComparison> layerComparisons)
    {
        bool areEqual = layerComparisons.All(static comparison => comparison.LayerDiff == CompareDiff.Equal);
        bool targetIncludesAllBaseLayers =
            areEqual ||
            !layerComparisons
                .Any(static comparison => comparison.LayerDiff == CompareDiff.NotEqual || comparison.LayerDiff == CompareDiff.Removed);
        int lastCommonLayerIndex = -1;
        if (areEqual)
        {
            lastCommonLayerIndex = layerComparisons.Count - 1;
        }
        else
        {
            int equalLayerCount = layerComparisons
                .TakeWhile(static comparison => comparison.LayerDiff == CompareDiff.Equal)
                .Count();
            if (equalLayerCount >= 0)
            {
                lastCommonLayerIndex = equalLayerCount - 1;
            }
        }

        CompareLayersSummary summary = new(areEqual, targetIncludesAllBaseLayers, lastCommonLayerIndex);
        return summary;
    }

    private static List<LayerComparison> GetLayerComparisons(IList<LayerInfo> baseLayers, IList<LayerInfo> targetLayers)
    {
        List<LayerComparison> layerComparisons = [];
        int max = Math.Max(baseLayers.Count, targetLayers.Count);
        for (int i = 0; i < max; i++)
        {
            LayerInfo? baseLayer = null;
            LayerInfo? targetLayer = null;
            if (i < baseLayers.Count)
            {
                baseLayer = baseLayers[i];
            }
            if (i < targetLayers.Count)
            {
                targetLayer = targetLayers[i];
            }

            CompareDiff diff = GetLayerDiff(baseLayer, targetLayer);
            layerComparisons.Add(new LayerComparison(baseLayer, targetLayer, diff));
        }

        return layerComparisons;
    }

    private static CompareDiff GetLayerDiff(LayerInfo? baseLayer, LayerInfo? targetLayer)
    {
        if (baseLayer is null)
        {
            if (targetLayer is null)
            {
                throw new Exception("Unexpected layer result: two null layers");
            }

            return CompareDiff.Added;
        }
        else
        {
            if (targetLayer is null)
            {
                return CompareDiff.Removed;
            }
            else
            {
                if (string.Equals(baseLayer.Digest, targetLayer.Digest, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(baseLayer.History, targetLayer.History, StringComparison.Ordinal))
                {
                    return CompareDiff.Equal;
                }
                else
                {
                    return CompareDiff.NotEqual;
                }
            }
        }
    }

    private static Color GetLayerDiffColor(CompareDiff diff, bool isBaseLayer, bool isColorDisabled) =>
        isColorDisabled ? Color.Default : diff switch
        {
            CompareDiff.Removed => Color.Red,
            CompareDiff.Added => Color.Green,
            CompareDiff.NotEqual => isBaseLayer ? Color.Red : Color.Green,
            CompareDiff.Equal => Color.Default,
            _ => throw new ArgumentOutOfRangeException(nameof(diff), diff, "Unsupported layer diff state.")
        };

    private static Markup GetLayerDataMarkup(string? layerData, CompareDiff diff, bool isBase, bool isColorDisabled,
        bool isInline) =>
        new(
            Markup.Escape($"{GetTextOffset(diff, isInline, isBase)}{layerData ?? string.Empty}"),
            new Style(GetLayerDiffColor(diff, isBaseLayer: isBase, isColorDisabled)));

    private static Markup GetDigestMarkup(LayerInfo? layer, CompareDiff diff, bool isBase, bool isColorDisabled,
        bool includeSupplementalData, bool isInline)
    {
        if (layer is null)
        {
            return new Markup(string.Empty);
        }

        string digestMarkup = string.Empty;
        if (includeSupplementalData)
        {
            digestMarkup += $"[{Decoration.Invert.ToString().ToLower()}]";
        }

        digestMarkup += $"{Markup.Escape(layer?.Digest ?? "<empty layer>")}";

        if (includeSupplementalData)
        {
            // Close the markup tag
            digestMarkup += "[/]";
        }

        return new(
            $"{GetTextOffset(diff, isInline, isBase)}{digestMarkup}",
            new Style(GetLayerDiffColor(diff, isBase, isColorDisabled)));
    }

    private static string GetTextOffset(CompareDiff diff, bool isInline, bool isBase) =>
        !isInline ? string.Empty : diff switch
        {
            CompareDiff.Added => "+ ",
            CompareDiff.Equal => "  ",
            CompareDiff.NotEqual => isBase ? "- " : "+ ",
            CompareDiff.Removed => "- ",
            _ => throw new ArgumentOutOfRangeException(nameof(diff), diff, "Unsupported layer diff state.")
        };

    private IList<LayerInfo> GetLayers(
        ResolvedImage source, string[]? contentDigests, CancellationToken cancellationToken)
    {
        IImageManifest manifest = source.Resolved.Manifest;
        ImageConfig imageConfig = source.Configuration;
        bool contentIdentities = contentDigests is not null;
        string[]? diffIds = contentDigests;
        if (contentIdentities && (diffIds?.Length ?? 0) != manifest.Layers.Length)
        {
            throw new InvalidDataException(
                $"Image '{source.Reference}' does not contain a complete rootfs diff-ID list for content-based layer comparison.");
        }

        IEnumerable<LayerHistory> histories = imageConfig.History;
        if (imageConfig.History.Length == 0)
        {
            histories = Enumerable.Range(0, manifest.Layers.Length).Select(static _ => new LayerHistory());
        }
        else if (contentIdentities &&
            imageConfig.History.Count(static history => !history.IsEmptyLayer) != manifest.Layers.Length)
        {
            throw new InvalidDataException(
                $"Image '{source.Reference}' has a history that does not match its layer count.");
        }

        List<LayerInfo> layerInfos = [];
        int layerIndex = 0;
        foreach (LayerHistory history in histories)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Options.IncludeHistory || !history.IsEmptyLayer)
            {
                string? layerDigest = history.IsEmptyLayer ? null :
                    contentIdentities ? diffIds![layerIndex] : manifest.Layers[layerIndex].Digest;
                long? compressedSize = null;
                if (Options.IncludeCompressedSize)
                {
                    if (history.IsEmptyLayer)
                    {
                        compressedSize = 0;
                    }
                    else
                    {
                        compressedSize = source.IsDaemon ? null : manifest.Layers[layerIndex].Size;
                    }
                }

                layerInfos.Add(
                    new LayerInfo(
                        layerDigest,
                        Options.IncludeHistory ? history.CreatedBy : null,
                        Options.IncludeCompressedSize ? compressedSize : null));

                if (!history.IsEmptyLayer)
                {
                    layerIndex++;
                }
            }
        }

        return layerInfos;
    }

    private static string? FormatCompressedSize(long? size)
    {
        if (size is null)
        {
            return null;
        }

        return $"Size (compressed): {SizeSuffix(size.Value)}";
    }

    private static string SizeSuffix(long value)
    {
        int decimalPlaces = 1;

        int i = 0;
        decimal dValue = value;
        while (Math.Round(dValue, decimalPlaces) >= 1000)
        {
            dValue /= 1024;
            i++;
        }

        dValue = Math.Round(dValue, decimalPlaces);

        // If the number to the right of the decimal point is 0, don't include the decimal point in the output
        if (dValue * 10 % 10 == 0)
        {
            decimalPlaces = 0;
        }

        return string.Format("{0:n" + decimalPlaces + "} {1}", dValue, SizeSuffixes[i]);
    }

    internal static class CompareLayersRenderer
    {
        public static IRenderable GetOutput(
            CompareLayersOptions options,
            CompareLayersResult result,
            bool isColorDisabled)
        {
            return options.OutputFormat switch
            {
                CompareOutput.Inline => GetInlineOutput(result, options, isColorDisabled),
                CompareOutput.Json => new Text(JsonHelper.Serialize(result)),
                CompareOutput.SideBySide => GetSideBySideOutput(result, options, isColorDisabled),
                _ => throw new NotSupportedException($"Unsupported layer comparison output format '{options.OutputFormat}'.")
            };
        }

        private static IRenderable GetSideBySideOutput(
            CompareLayersResult result,
            CompareLayersOptions options,
            bool isColorDisabled)
        {
            Table table = new Table()
                .AddColumn(options.BaseImage);

            if (isColorDisabled)
            {
                // Use a comparison column to indicate the diff result with text instead of color
                table.AddColumn(new TableColumn("Compare") { Alignment = Justify.Center });
            }

            table.AddColumn(options.TargetImage);

            for (int i = 0; i < result.LayerComparisons.Count(); i++)
            {
                AddTableRows(result, isColorDisabled, options.IncludeHistory, options.IncludeCompressedSize, table, i);
            }

            return table;
        }

        private static void AddTableRows(CompareLayersResult result, bool isColorDisabled, bool includeHistory,
            bool includeCompressedSize, Table table, int i)
        {
            LayerComparison layerComparison = result.LayerComparisons.ElementAt(i);
            IEnumerable<IRenderable> digestRowCells =
                GetDigestRowCells(isColorDisabled, includeHistory || includeCompressedSize, layerComparison);
            table.AddRow(digestRowCells);

            if (includeHistory)
            {
                List<IRenderable> historyRowCells = GetHistoryRowCells(isColorDisabled, layerComparison);
                table.AddRow(historyRowCells);
            }

            if (includeCompressedSize)
            {
                List<IRenderable> compressedSizeRowCells = GetCompressedSizeRowCells(isColorDisabled, layerComparison);
                table.AddRow(compressedSizeRowCells);
            }

            if ((includeHistory || includeCompressedSize) && i + 1 != result.LayerComparisons.Count())
            {
                table.AddEmptyRow();
            }
        }

        private static List<IRenderable> GetHistoryRowCells(bool isColorDisabled, LayerComparison layerComparison) =>
            GetLayerDataRowCells(isColorDisabled, layerComparison, static layerInfo => layerInfo?.History);

        private static List<IRenderable> GetCompressedSizeRowCells(bool isColorDisabled, LayerComparison layerComparison) =>
            GetLayerDataRowCells(isColorDisabled, layerComparison, static layerInfo => FormatCompressedSize(layerInfo?.CompressedSize));

        private static List<IRenderable> GetLayerDataRowCells(bool isColorDisabled, LayerComparison layerComparison, Func<LayerInfo?, string?> getLayerData)
        {
            List<IRenderable> historyCells =
            [
                GetLayerDataMarkup(getLayerData(layerComparison.Base), layerComparison.LayerDiff, isBase: true, isColorDisabled, isInline: false)
            ];

            if (isColorDisabled)
            {
                historyCells.Add(new Markup(string.Empty));
            }

            historyCells.Add(GetLayerDataMarkup(getLayerData(layerComparison.Target), layerComparison.LayerDiff, isBase: false, isColorDisabled, isInline: false));
            return historyCells;
        }

        private static List<IRenderable> GetDigestRowCells(bool isColorDisabled, bool includeSupplementalData, LayerComparison layerComparison)
        {
            List<IRenderable> shaCells =
            [
                GetDigestMarkup(
                    layerComparison.Base, layerComparison.LayerDiff, isBase : true, isColorDisabled, includeSupplementalData, isInline: false)
            ];
            if (isColorDisabled)
            {
                shaCells.Add(new Markup(GetLayerDiffDisplayName(layerComparison.LayerDiff)));
            }

            shaCells.Add(
                GetDigestMarkup(
                    layerComparison.Target, layerComparison.LayerDiff, isBase: false, isColorDisabled, includeSupplementalData, isInline: false));
            return shaCells;
        }

        private static string GetLayerDiffDisplayName(CompareDiff diff) =>
            diff switch
            {
                CompareDiff.NotEqual => "Not Equal",
                _ => diff.ToString(),
            };

        private static IRenderable GetInlineOutput(
            CompareLayersResult result,
            CompareLayersOptions options,
            bool isColorDisabled)
        {
            List<IRenderable> rows = [];

            for (int i = 0; i < result.LayerComparisons.Count(); i++)
            {
                LayerComparison layerComparison = result.LayerComparisons.ElementAt(i);

                if (layerComparison.Base is not null)
                {
                    AddInlineLayerInfo(
                        rows, layerComparison.Base, layerComparison.LayerDiff, isBase: true, isColorDisabled, options.IncludeHistory,
                        options.IncludeCompressedSize);
                }

                if (layerComparison.LayerDiff != CompareDiff.Equal && layerComparison.Target is not null)
                {
                    AddInlineLayerInfo(
                        rows, layerComparison.Target, layerComparison.LayerDiff, isBase: false, isColorDisabled, options.IncludeHistory,
                        options.IncludeCompressedSize);
                }

                if ((options.IncludeHistory || options.IncludeCompressedSize) && i + 1 != result.LayerComparisons.Count())
                {
                    rows.Add(new Text(string.Empty));
                }
            }

            return new Rows(rows);
        }

        private static void AddInlineLayerInfo(List<IRenderable> rows, LayerInfo layer, CompareDiff diff, bool isBase,
            bool isColorDisabled, bool includeHistory, bool includeCompressedSize)
        {
            rows.Add(GetDigestMarkup(layer, diff, isBase, isColorDisabled, includeHistory || includeCompressedSize, isInline: true));
            if (includeHistory)
            {
                rows.Add(GetLayerDataMarkup(layer.History, diff, isBase, isColorDisabled, isInline: true));
            }
            if (includeCompressedSize)
            {
                rows.Add(GetLayerDataMarkup(FormatCompressedSize(layer.CompressedSize), diff, isBase, isColorDisabled, isInline: true));
            }
        }
    }
}