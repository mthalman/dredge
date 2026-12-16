namespace Valleysoft.Dredge.Tests;

using System.CommandLine;
using System.CommandLine.Parsing;
using System.Globalization;
using Valleysoft.Dredge.Commands;
using Valleysoft.Dredge.Commands.Image;
using Valleysoft.Dredge.Commands.Manifest;
using Valleysoft.Dredge.Commands.Referrer;
using Valleysoft.Dredge.Commands.Repo;
using Valleysoft.Dredge.Commands.Settings;
using Valleysoft.Dredge.Commands.Tag;
using ImageInspectOptions = Valleysoft.Dredge.Commands.Image.InspectOptions;
using ManifestDigestOptions = Valleysoft.Dredge.Commands.Manifest.DigestOptions;
using ManifestGetOptions = Valleysoft.Dredge.Commands.Manifest.GetOptions;
using ManifestResolveOptions = Valleysoft.Dredge.Commands.Manifest.SetOptions;
using ReferrerGetOptions = Valleysoft.Dredge.Commands.Referrer.GetOptions;
using ReferrerInspectOptions = Valleysoft.Dredge.Commands.Referrer.InspectOptions;
using ReferrerListOptions = Valleysoft.Dredge.Commands.Referrer.ListOptions;
using RepoListOptions = Valleysoft.Dredge.Commands.Repo.ListOptions;
using SettingsGetOptions = Valleysoft.Dredge.Commands.Settings.GetOptions;
using SettingsSetOptions = Valleysoft.Dredge.Commands.Settings.SetOptions;
using TagListOptions = Valleysoft.Dredge.Commands.Tag.ListOptions;

public class CommandStructureTests
{
    [Fact]
    public void TopLevelCommands_RegisterExpectedSubcommands()
    {
        Mock<IDockerRegistryClientFactory> factory = new();

        Assert.Equal(
            ["compare", "ls", "cat", "extract", "inspect", "os", "save-layers", "dockerfile", "explore"],
            new ImageCommand(factory.Object).Subcommands.Select(static command => command.Name));
        Assert.Equal(
            ["get", "digest", "resolve", "delete"],
            new ManifestCommand(factory.Object).Subcommands.Select(static command => command.Name));
        Assert.Equal(
            ["list", "check", "inspect", "get"],
            new ReferrerCommand(factory.Object).Subcommands.Select(static command => command.Name));
        Assert.Equal(["list"], new RepoCommand(factory.Object).Subcommands.Select(static command => command.Name));
        Assert.Equal(["list", "delete"], new TagCommand(factory.Object).Subcommands.Select(static command => command.Name));
        Assert.Equal(
            ["open", "get", "set", "clear-cache"],
            new SettingsCommand().Subcommands.Select(static command => command.Name));
    }

    [Fact]
    public void ImageFilesystemOptions_BindArgumentsOptionsAndPlatform()
    {
        LsOptions ls = Bind(
            new LsOptions(),
            "image:tag",
            "/etc",
            "--recursive",
            "--show-deleted",
            "-l",
            "--provenance",
            "--layer",
            "2",
            "--format",
            "json",
            "--os",
            "linux",
            "--arch",
            "arm64");
        CatOptions cat = Bind(
            new CatOptions(),
            "image:tag",
            "/etc/hosts",
            "--layer",
            "1",
            "--os-version",
            "1");
        ExtractOptions extract = Bind(
            new ExtractOptions(),
            "image:tag",
            "/etc",
            "output",
            "--arch",
            "amd64");

        Assert.Equal("/etc", ls.Path);
        Assert.True(ls.Recursive);
        Assert.True(ls.ShowDeleted);
        Assert.True(ls.Long);
        Assert.True(ls.ShowProvenance);
        Assert.Equal(2, ls.Layer);
        Assert.Equal(LsOutput.Json, ls.OutputFormat);
        Assert.Equal("linux", ls.Os);
        Assert.Equal("arm64", ls.Architecture);
        Assert.Equal("/etc/hosts", cat.Path);
        Assert.Equal(1, cat.Layer);
        Assert.Equal("1", cat.OsVersion);
        Assert.Equal("/etc", extract.Path);
        Assert.Equal("output", extract.OutputPath);
        Assert.Equal("amd64", extract.Architecture);
    }

    [Fact]
    public void LsOptions_UseExpectedDefaults()
    {
        LsOptions options = Bind(new LsOptions(), "image");

        Assert.Null(options.Path);
        Assert.False(options.Recursive);
        Assert.False(options.ShowDeleted);
        Assert.False(options.Long);
        Assert.False(options.ShowProvenance);
        Assert.Null(options.Layer);
        Assert.Equal(LsOutput.Text, options.OutputFormat);
    }

    [Fact]
    public void LsOptions_AdvertiseLowercaseOutputValues()
    {
        LsOptions options = new();
        Command command = new("test");
        options.SetCommandOptions(command);
        Option outputOption = Assert.Single(
            command.Options,
            static option => option.Name == "--format");

        Assert.Equal("text|json", outputOption.HelpName);
        Assert.Empty(command.Parse(["image", "--format", "JSON"]).Errors);
    }

    [Fact]
    public void SaveLayersOptions_BindAllArgumentsAndOptions()
    {
        SaveLayersOptions options = Bind(
            new SaveLayersOptions(),
            "image:tag",
            "output",
            "--no-squash",
            "--force",
            "--layer-index",
            "3",
            "--os",
            "linux",
            "--os-version",
            "1",
            "--arch",
            "arm64");

        Assert.Equal("image:tag", options.Image);
        Assert.Equal("output", options.OutputPath);
        Assert.True(options.NoSquash);
        Assert.True(options.Force);
        Assert.Equal(3, options.LayerIndex);
        Assert.Equal("linux", options.Os);
        Assert.Equal("1", options.OsVersion);
        Assert.Equal("arm64", options.Architecture);
    }

    [Fact]
    public void CompareFilesOptions_BindComparisonSettings()
    {
        CompareFilesOptions options = Bind(
            new CompareFilesOptions(),
            "base",
            "target",
            "--base-layer-index",
            "1",
            "--target-layer-index",
            "2",
            "--format",
            "EXTERNAL-TOOL");

        Assert.Equal("base", options.BaseImage);
        Assert.Equal("target", options.TargetImage);
        Assert.Equal(1, options.BaseLayerIndex);
        Assert.Equal(2, options.TargetLayerIndex);
        Assert.Equal(CompareFilesOutput.ExternalTool, options.OutputType);
    }

    [Fact]
    public void LayerIndexOptions_DescribeIndexesAsZeroBased()
    {
        (OptionsBase Options, string OptionName, string ExpectedDescription)[] cases =
        [
            (
                new LsOptions(),
                "--layer",
                "Zero-based index of the image layer to inspect"),
            (
                new CatOptions(),
                "--layer",
                "Zero-based index of the image layer to inspect"),
            (
                new SaveLayersOptions(),
                "--layer-index",
                "Zero-based index of the image layer to target"),
            (
                new CompareFilesOptions(),
                CompareFilesOptions.BaseLayerIndexOptionName,
                "Zero-based non-empty layer index of the base container image to compare with"),
            (
                new CompareFilesOptions(),
                CompareFilesOptions.TargetLayerIndexOptionName,
                "Zero-based non-empty layer index of the target container image to compare against")
        ];

        foreach ((OptionsBase options, string optionName, string expectedDescription) in cases)
        {
            Command command = new("test");
            options.SetCommandOptions(command);

            Option option = Assert.Single(command.Options, option => option.Name == optionName);

            Assert.Equal(expectedDescription, option.Description);
        }
    }

    [Fact]
    public void LayerIndexOptions_RejectNegativeValuesAndAcceptZero()
    {
        (OptionsBase Options, string[] Arguments, string OptionName)[] cases =
        [
            (
                new LsOptions(),
                ["image", "--layer"],
                "--layer"),
            (
                new CatOptions(),
                ["image", "path", "--layer"],
                "--layer"),
            (
                new SaveLayersOptions(),
                ["image", "output", "--layer-index"],
                "--layer-index"),
            (
                new CompareFilesOptions(),
                ["base", "target", CompareFilesOptions.BaseLayerIndexOptionName],
                CompareFilesOptions.BaseLayerIndexOptionName),
            (
                new CompareFilesOptions(),
                ["base", "target", CompareFilesOptions.TargetLayerIndexOptionName],
                CompareFilesOptions.TargetLayerIndexOptionName)
        ];

        foreach ((OptionsBase options, string[] arguments, string optionName) in cases)
        {
            Command command = new("test");
            options.SetCommandOptions(command);

            ParseResult negativeResult = command.Parse([.. arguments, "-1"]);
            ParseResult zeroResult = command.Parse([.. arguments, "0"]);

            Assert.Single(negativeResult.Errors);
            Assert.Equal(
                $"Layer index for option '{optionName}' must be zero or greater.",
                negativeResult.Errors[0].Message);
            Assert.Empty(zeroResult.Errors);
        }
    }

    [Fact]
    public void LayerIndexOptions_ValidateIndexesAgainstImageLayerCount()
    {
        InvalidOperationException outOfRange =
            Assert.Throws<InvalidOperationException>(() => LayerIndexOption.ValidateLayer(2, 2));
        InvalidOperationException noLayers =
            Assert.Throws<InvalidOperationException>(() => LayerIndexOption.ValidateLayer(0, 0));

        Assert.Equal("--layer must be between 0 and 1.", outOfRange.Message);
        Assert.Equal("--layer can't be used with an image that has no layers.", noLayers.Message);
        LayerIndexOption.ValidateLayer(null, 0);
        LayerIndexOption.ValidateLayer(0, 1);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("2147483648")]
    [InlineData("-2147483649")]
    public void LayerIndexOptions_ReportInvalidIntegerValuesWithoutThrowing(string value)
    {
        (OptionsBase Options, string[] Arguments)[] cases =
        [
            (
                new LsOptions(),
                ["image", "--layer"]),
            (
                new CatOptions(),
                ["image", "path", "--layer"]),
            (
                new SaveLayersOptions(),
                ["image", "output", "--layer-index"]),
            (
                new CompareFilesOptions(),
                ["base", "target", CompareFilesOptions.BaseLayerIndexOptionName]),
            (
                new CompareFilesOptions(),
                ["base", "target", CompareFilesOptions.TargetLayerIndexOptionName])
        ];

        foreach ((OptionsBase options, string[] arguments) in cases)
        {
            Command command = new("test");
            options.SetCommandOptions(command);

            ParseResult result = command.Parse([.. arguments, value]);

            Assert.Single(result.Errors);
            Assert.Contains(value, result.Errors[0].Message);
        }
    }

    [Fact]
    public void LayerIndexOptions_RejectCultureSpecificNegativeValues()
    {
        (OptionsBase Options, string[] Arguments, string OptionName)[] cases =
        [
            (
                new SaveLayersOptions(),
                ["image", "output", "--layer-index"],
                "--layer-index"),
            (
                new CompareFilesOptions(),
                ["base", "target", CompareFilesOptions.BaseLayerIndexOptionName],
                CompareFilesOptions.BaseLayerIndexOptionName),
            (
                new CompareFilesOptions(),
                ["base", "target", CompareFilesOptions.TargetLayerIndexOptionName],
                CompareFilesOptions.TargetLayerIndexOptionName)
        ];
        CultureInfo originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
            string negativeOne =
                $"{CultureInfo.CurrentCulture.NumberFormat.NegativeSign}1";

            foreach ((OptionsBase options, string[] arguments, string optionName) in cases)
            {
                Command command = new("test");
                options.SetCommandOptions(command);

                ParseResult result = command.Parse([.. arguments, negativeOne]);

                Assert.Single(result.Errors);
                Assert.Equal(
                    $"Layer index for option '{optionName}' must be zero or greater.",
                    result.Errors[0].Message);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void CompareLayersOptions_UseExpectedDefaults()
    {
        CompareLayersOptions options = Bind(new CompareLayersOptions(), "base", "target");

        Assert.Equal(CompareOutput.SideBySide, options.OutputFormat);
        Assert.False(options.IsColorDisabled);
        Assert.False(options.IncludeHistory);
        Assert.False(options.IncludeCompressedSize);
    }

    [Fact]
    public void CompareOptions_BindCliStyleOutputValuesCaseInsensitively()
    {
        CompareLayersOptions layers = Bind(
            new CompareLayersOptions(),
            "base",
            "target",
            "--format",
            "SIDE-BY-SIDE");
        CompareMetadataOptions metadata = Bind(
            new CompareMetadataOptions(),
            "base",
            "target",
            "--format",
            "INLINE");

        Assert.Equal(CompareOutput.SideBySide, layers.OutputFormat);
        Assert.Equal(CompareOutput.Inline, metadata.OutputFormat);
    }

    [Fact]
    public void OutputOptions_AdvertiseCliStyleValues()
    {
        (OptionsBase Options, string ExpectedHelpName)[] cases =
        [
            (new CompareFilesOptions(), "external-tool"),
            (new CompareLayersOptions(), "side-by-side|inline|json"),
            (new CompareMetadataOptions(), "side-by-side|inline|json"),
            (new LsOptions(), "text|json"),
            (new CheckOptions(), "summary|json"),
            (new ReferrerInspectOptions(), "summary|json")
        ];

        foreach ((OptionsBase options, string expectedHelpName) in cases)
        {
            Command command = new("test");
            options.SetCommandOptions(command);
            Option outputOption = Assert.Single(
                command.Options,
                static option => option.Name == "--format");

            Assert.Equal(expectedHelpName, outputOption.HelpName);
        }
    }

    [Theory]
    [InlineData("SideBySide", "side-by-side", "inline", "json")]
    [InlineData("sidebyside", "side-by-side", "inline", "json")]
    public void CompareLayersOptions_RejectLegacyOutputValues(
        string value,
        params string[] expectedValues)
    {
        Command command = new("test");
        new CompareLayersOptions().SetCommandOptions(command);

        ParseResult result = command.Parse(["base", "target", "--format", value]);

        Assert.Single(result.Errors);
        Assert.Equal(
            $"Invalid output value '{value}'. Expected one of: " +
            $"{string.Join(", ", expectedValues.Select(static expected => $"'{expected}'"))}.",
            result.Errors[0].Message);
    }

    [Theory]
    [InlineData("ExternalTool")]
    [InlineData("externaltool")]
    public void CompareFilesOptions_RejectLegacyOutputValues(string value)
    {
        Command command = new("test");
        new CompareFilesOptions().SetCommandOptions(command);

        ParseResult result = command.Parse(["base", "target", "--format", value]);

        Assert.Single(result.Errors);
        Assert.Equal(
            $"Invalid output value '{value}'. Expected one of: 'external-tool'.",
            result.Errors[0].Message);
    }

    [Fact]
    public void ReferrerInspectOptions_BindArgumentsAndOutput()
    {
        ReferrerInspectOptions options = Bind(
            new ReferrerInspectOptions(),
            "registry.example/repo:tag",
            "sha256:artifact",
            "--format",
            "Json");

        Assert.Equal("registry.example/repo:tag", options.Image);
        Assert.Equal("sha256:artifact", options.ArtifactDigest);
        Assert.Equal(ArtifactInspectOutput.Json, options.OutputFormat);
    }

    [Fact]
    public void ReferrerCheckOptions_BindRequiredArtifactTypesAndOutput()
    {
        CheckOptions options = Bind(
            new CheckOptions(),
            "registry.example/repo:tag",
            "--artifact-type",
            "application/spdx+json",
            "--artifact-type",
            "application/vnd.in-toto+json",
            "--format",
            "Json");

        Assert.Equal("registry.example/repo:tag", options.Image);
        Assert.Equal(
            ["application/spdx+json", "application/vnd.in-toto+json"],
            options.ArtifactTypes);
        Assert.Equal(CheckOutput.Json, options.OutputFormat);
    }

    [Fact]
    public void ReferrerCheckOptions_RequireArtifactType()
    {
        Command command = new("check");
        new CheckOptions().SetCommandOptions(command);

        ParseResult parseResult = command.Parse("registry.example/repo:tag");

        Assert.Single(parseResult.Errors);
        Assert.Contains("--artifact-type", parseResult.Errors[0].Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ReferrerCheckOptions_RejectEmptyArtifactType(string artifactType)
    {
        Command command = new("check");
        new CheckOptions().SetCommandOptions(command);

        ParseResult parseResult = command.Parse(
            ["registry.example/repo:tag", "--artifact-type", artifactType]);

        Assert.Single(parseResult.Errors);
        Assert.Equal(
            "Artifact types cannot be empty or whitespace.",
            parseResult.Errors[0].Message);
    }

    [Fact]
    public void BoundedListOptions_BindLimit()
    {
        RepoListOptions repo = Bind(new RepoListOptions(), "registry.example", "--limit", "3");
        TagListOptions tag = Bind(new TagListOptions(), "registry.example/repo", "--limit", "3");
        ReferrerListOptions referrer = Bind(
            new ReferrerListOptions(),
            "registry.example/repo:tag",
            "--limit",
            "3");

        Assert.Equal(3, repo.Limit);
        Assert.Equal(3, tag.Limit);
        Assert.Equal(3, referrer.Limit);
    }

    [Fact]
    public void ImageArguments_RejectInvalidReferencesWithAcceptedForms()
    {
        OptionsBase[] options =
        [
            new ImageInspectOptions(),
            new OsOptions(),
            new LsOptions(),
            new CatOptions(),
            new ExtractOptions(),
            new CompareFilesOptions(),
            new SaveLayersOptions(),
            new DockerfileOptions(),
            new ManifestGetOptions(),
            new ManifestDigestOptions(),
            new ManifestResolveOptions(),
            new ReferrerListOptions(),
            new CheckOptions(),
            new ReferrerInspectOptions(),
            new ReferrerGetOptions()
        ];

        foreach (OptionsBase imageOptions in options)
        {
            Command command = new("test");
            imageOptions.SetCommandOptions(command);
            string invalidArgumentName = imageOptions is CompareFilesOptions
                ? CompareOptionsBase.BaseArg
                : "image";
            string[] extraArguments = imageOptions is CheckOptions
                ? ["--artifact-type", "application/test"]
                : [];
            string[] arguments =
            [
                .. command.Arguments.Select(static argument => argument.Name switch
                {
                    "image" or "base" => "Invalid/Repo",
                    "target" => "valid/target",
                    "path" => "/path",
                    "output-path" => "output",
                    "artifact-digest" => "sha256:artifact",
                    _ => throw new InvalidOperationException(
                        $"Unexpected argument '{argument.Name}'.")
                }),
                .. extraArguments
            ];

            ParseResult parseResult = command.Parse(arguments);

            Assert.Contains(
                parseResult.Errors,
                error => error.Message.Contains("Invalid repository", StringComparison.Ordinal) &&
                    error.Message.Contains(
                        $"Expected <{invalidArgumentName}>, <{invalidArgumentName}>:<tag>, " +
                        $"or <{invalidArgumentName}>@<digest>.",
                        StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("Invalid/Repo", "valid/target", "base")]
    [InlineData("valid/base", "Invalid/Repo", "target")]
    public void CompareImageArguments_UseArgumentNameInValidationError(
        string baseImage,
        string targetImage,
        string invalidArgumentName)
    {
        Command command = new("test");
        new CompareFilesOptions().SetCommandOptions(command);

        ParseResult parseResult = command.Parse([baseImage, targetImage]);

        ParseError error = Assert.Single(parseResult.Errors);
        Assert.Contains(
            $"Expected <{invalidArgumentName}>, <{invalidArgumentName}>:<tag>, " +
                $"or <{invalidArgumentName}>@<digest>.",
            error.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("repository:tag")]
    [InlineData("repository@sha256:digest")]
    public void TagListOptions_RejectTagAndDigest(string repository)
    {
        Command command = new("test");
        new TagListOptions().SetCommandOptions(command);

        ParseResult parseResult = command.Parse(repository);

        ParseError error = Assert.Single(parseResult.Errors);
        Assert.Contains("Invalid repository", error.Message, StringComparison.Ordinal);
        Assert.Contains(
            "Expected <repository> or <registry>/<repository>.",
            error.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void BoundedListOptions_RejectNonPositiveLimit(string limit)
    {
        OptionsBase[] options =
        [
            new RepoListOptions(),
            new TagListOptions(),
            new ReferrerListOptions()
        ];

        foreach (OptionsBase listOptions in options)
        {
            Command command = new("list");
            listOptions.SetCommandOptions(command);

            string value = listOptions is TagListOptions
                ? "registry.example/repo"
                : "registry.example/repo:tag";
            ParseResult parseResult = command.Parse([value, "--limit", limit]);

            Assert.Single(parseResult.Errors);
            Assert.Equal("Limit must be greater than zero.", parseResult.Errors[0].Message);
        }
    }

    [Fact]
    public void ReferrerGetOptions_BindArgumentsAndOptions()
    {
        ReferrerGetOptions options = Bind(
            new ReferrerGetOptions(),
            "registry.example/repo:tag",
            "sha256:artifact",
            "--payload",
            "2",
            "--output-file",
            "artifact.json",
            "--force");

        Assert.Equal("registry.example/repo:tag", options.Image);
        Assert.Equal("sha256:artifact", options.ArtifactDigest);
        Assert.Equal("2", options.Payload);
        Assert.Equal("artifact.json", options.OutputPath);
        Assert.True(options.ForceOutput);
    }

    [Fact]
    public void OutputFileOptionUsesExplicitNameAndRejectsLegacyOutputName()
    {
        Command command = new("test");
        new ReferrerGetOptions().SetCommandOptions(command);

        ParseResult outputFile = command.Parse(
            ["registry.example/repo:tag", "sha256:artifact", "--output-file", "artifact.bin"]);
        ParseResult legacyOutput = command.Parse(
            ["registry.example/repo:tag", "sha256:artifact", "--output", "json"]);

        Assert.Empty(outputFile.Errors);
        Assert.NotEmpty(legacyOutput.Errors);
    }

    [Fact]
    public void PositionalArguments_UseConsistentNamesAndDescriptions()
    {
        const string ImageSyntax = "(<image>, <image>:<tag>, or <image>@<digest>)";
        const string ImageDescription = "Container image reference " + ImageSyntax;
        const string SourceSuffix = "; docker:// for Docker Engine, registry:// or no prefix for a registry";
        const string ImageSourceDescription = ImageDescription + SourceSuffix;

        AssertArguments(new ImageInspectOptions(), ("image", ImageSourceDescription));
        AssertArguments(new OsOptions(), ("image", ImageSourceDescription));
        AssertArguments(
            new LsOptions(),
            ("image", ImageSourceDescription),
            ("path", "Image path to list"));
        AssertArguments(
            new CatOptions(),
            ("image", ImageSourceDescription),
            ("path", "Image file path to write to standard output"));
        AssertArguments(
            new ExtractOptions(),
            ("image", ImageSourceDescription),
            ("path", "Image file or directory path to extract"),
            ("output-path", "New destination path"));
        AssertArguments(
            new CompareFilesOptions(),
            ("base", "Base container image reference " + ImageSyntax + SourceSuffix),
            ("target", "Target container image reference " + ImageSyntax + SourceSuffix));
        AssertArguments(
            new SaveLayersOptions(),
            ("image", ImageSourceDescription),
            ("output-path", "Path to the output location"));
        AssertArguments(new DockerfileOptions(), ("image", ImageSourceDescription));

        AssertArguments(new ManifestGetOptions(), ("image", ImageDescription));
        AssertArguments(new ManifestDigestOptions(), ("image", ImageDescription));
        AssertArguments(new ManifestResolveOptions(), ("image", ImageDescription));

        AssertArguments(new ReferrerListOptions(), ("image", ImageDescription));
        AssertArguments(
            new CheckOptions(),
            ("image", ImageDescription));
        AssertArguments(
            new ReferrerInspectOptions(),
            ("image", ImageDescription),
            ("artifact-digest", "Digest of the artifact manifest"));
        AssertArguments(
            new ReferrerGetOptions(),
            ("image", ImageDescription),
            ("artifact-digest", "Digest of the artifact manifest"));

        AssertArguments(new RepoListOptions(), ("registry", "Container registry host"));
        AssertArguments(new TagListOptions(), ("repository", "Container repository name"));
        AssertArguments(new SettingsGetOptions(), ("setting", "Setting name to get"));
        AssertArguments(
            new SettingsSetOptions(),
            ("setting", "Setting name to set"),
            ("value", "Value to assign to the setting"));
    }

    [Fact]
    public void CommandDescriptions_UseCorrectGrammar()
    {
        Mock<IDockerRegistryClientFactory> factory = new();

        Assert.Equal(
            "Lists the tags contained in the container repository",
            new Valleysoft.Dredge.Commands.Tag.ListCommand(factory.Object).Description);
        Assert.Equal(
            "Returns low-level information on a container image",
            new Valleysoft.Dredge.Commands.Image.InspectCommand(factory.Object).Description);
    }

    private static void AssertArguments(
        OptionsBase options,
        params (string Name, string Description)[] expected)
    {
        Command command = new("test");
        options.SetCommandOptions(command);

        Assert.Equal(
            expected,
            command.Arguments.Select(
                static argument => (argument.Name, argument.Description!)).ToArray());
    }

    private static TOptions Bind<TOptions>(TOptions options, params string[] args)
        where TOptions : OptionsBase
    {
        Command command = new("test");
        options.SetCommandOptions(command);
        ParseResult parseResult = command.Parse(args);
        Assert.Empty(parseResult.Errors);
        options.SetParseResult(parseResult);
        return options;
    }
}
