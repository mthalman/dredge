using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Nodes;
using Markdig;
using Valleysoft.Dredge.Commands.Image;
using static Valleysoft.Dredge.Tests.SemanticCompareFixture;

namespace Valleysoft.Dredge.Tests;

public sealed class CompareReportTests
{
    [Fact]
    public async Task MarkdownReportIncludesUnredactedValuesAndResolvedIdentities()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = new([], Configuration([], execution: "{\"Env\":[\"REPORT_TOKEN=old-secret\"]}"));
        fixture.Images["target"] = new([], Configuration([], execution: "{\"Env\":[\"REPORT_TOKEN=new-secret\"]}"));
        CompareResult result = await fixture.CompareAsync("base", "target", "--scope", "config");

        string report = CompareMarkdownRenderer.Render(result, 50);

        Assert.Contains("**Status:** Different", report);
        Assert.Contains(result.Base.Identity, report);
        Assert.Contains(result.Target.Identity, report);
        Assert.Contains($"| Base | base | {result.Base.Identity} | linux/amd64 |", report);
        Assert.DoesNotContain(result.Base.IdentityKind, report);
        Assert.DoesNotContain("In GitHub Actions, download the", report);
        Assert.Contains("old\\-secret", report);
        Assert.Contains("new\\-secret", report);
        Assert.Contains("REPORT\\_TOKEN", report);
    }

    [Fact]
    public async Task MarkdownEscapesUntrustedTextAndLimitsChangeDetails()
    {
        using SemanticCompareFixture fixture = new();
        byte[] baseLayer = Layer(Enumerable.Range(0, 3).Select(i => new TarItem($"<img src=x onerror={i}>|file-{i}", "old")).ToArray());
        byte[] targetLayer = Layer(Enumerable.Range(0, 3).Select(i => new TarItem($"<img src=x onerror={i}>|file-{i}", "new")).ToArray());
        fixture.Images["base"] = Image(baseLayer);
        fixture.Images["target"] = Image(targetLayer);
        CompareResult result = await fixture.CompareAsync("base", "target", "--scope", "files");
        result = result with { Base = result.Base with { Requested = "base\u202E\nimage" } };

        string report = CompareMarkdownRenderer.Render(result, 1);

        Assert.DoesNotContain("<img", report);
        Assert.Contains("&lt;img", report);
        Assert.Contains("\\|file\\-", report);
        Assert.Contains("| Path | Change | Reasons |", report);
        Assert.Contains(" | changed | ", report);
        Assert.Contains("\\u202E", report);
        Assert.Equal(-1, report.IndexOf('\u202E'));
        Assert.DoesNotContain("base\nimage", report);
        Assert.Contains("Showing 1 of 3 changes", report);
        Assert.DoesNotContain("artifact", report);
        string html = Markdown.ToHtml(report, new MarkdownPipelineBuilder().UsePipeTables().Build());
        Assert.Contains("<table>", html);
        Assert.DoesNotContain("<img", html);
        Assert.Equal(3, CompareReportCommand.ReadResult(JsonHelper.Serialize(result)).Files.Count);
    }

    [Theory]
    [InlineData(-1, 60)]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public async Task ReportCommandLimitsFileTableRowsOrShowsAllChanges(int limit, int expectedRows)
    {
        using SemanticCompareFixture fixture = new();
        byte[] baseLayer = Layer(new TarItem("unchanged", "base"));
        fixture.Images["base"] = Image(baseLayer);
        fixture.Images["target"] = Image(baseLayer, Layer(Enumerable.Range(0, 60)
            .Select(i => new TarItem($"file{i:D2}", "new")).ToArray()));
        CompareResult result = await fixture.CompareAsync("base", "target", "--scope", "files");
        Directory.CreateDirectory(fixture.Root);
        string input = Path.Combine(fixture.Root, "comparison.json");
        await File.WriteAllTextAsync(input, JsonHelper.Serialize(result), TestContext.Current.CancellationToken);
        using StringWriter output = new();
        using StringWriter error = new();
        CompareReportCommand command = new(output, error);

        int exitCode = await command.Parse([input, "--limit", limit.ToString(System.Globalization.CultureInfo.InvariantCulture)])
            .InvokeAsync(new InvocationConfiguration(), TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Empty(error.ToString());
        string report = output.ToString();
        Assert.Equal(expectedRows, report.Split('\n')
            .Count(static line => line.StartsWith("| file", StringComparison.Ordinal) &&
                line.Contains(" | added |", StringComparison.Ordinal)));
        if (limit == -1)
        {
            Assert.Contains("| file59 | added |", report);
            Assert.DoesNotContain("Showing ", report);
        }
        else
        {
            Assert.Contains($"Showing {expectedRows} of 60 changes", report);
        }
    }

    [Fact]
    public async Task AllDifferencesAreRenderedInEscapedTables()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("file|name", "old")));
        fixture.Images["target"] = Image(Layer(new TarItem("file|name", "new")));
        CompareResult files = await fixture.CompareAsync("base", "target", "--scope", "files");
        using JsonDocument before = JsonDocument.Parse("\"<script>|old\"");
        using JsonDocument after = JsonDocument.Parse("\"new|value\"");
        ComparePackageFact packageBase = new("npm", "app|scope", "package|name", ["1"], []);
        ComparePackageFact packageTarget = packageBase with { Versions = ["2"] };
        CompareResult result = files with
        {
            Options = files.Options with { Scopes = ["files", "packages", "config", "layers"] },
            Packages = [new("npm", "app|scope", "package|name", "changed", packageBase, packageTarget, false)],
            Config = [new("config|path", "changed", before.RootElement.Clone(), after.RootElement.Clone())],
            Layers = [new("history|path", "added", null, after.RootElement.Clone())]
        };

        string report = CompareMarkdownRenderer.Render(result, -1);

        Assert.Contains("| Path | Change | Reasons |", report);
        Assert.Contains("| file\\|name | changed |", report);
        Assert.Contains("| Package | Ecosystem | Change | Base | Target | Scope |", report);
        Assert.Contains("| package\\|name | npm | changed \\(observed\\) | 1 | 2 | app\\|scope |", report);
        Assert.Contains("includes observed changes", report);
        Assert.Contains("| config\\|path | changed | \"&lt;script&gt;\\|old\" | \"new\\|value\" |", report);
        Assert.Contains("| history\\|path | added | \\(missing\\) | \"new\\|value\" |", report);
        Assert.DoesNotContain("\n- ", report);

        string limited = CompareMarkdownRenderer.Render(result, 2);
        Assert.Contains("### Files", limited);
        Assert.Contains("### Packages", limited);
        Assert.DoesNotContain("### Configuration", limited);
        Assert.Contains("Showing 2 of 4 changes", limited);
    }

    [Fact]
    public async Task NullValuesAreDistinctFromMissingValues()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("file", "old")));
        fixture.Images["target"] = Image(Layer(new TarItem("file", "new")));
        CompareResult files = await fixture.CompareAsync("base", "target", "--scope", "config");
        using JsonDocument nullValue = JsonDocument.Parse("null");
        CompareResult result = files with
        {
            Config =
            [
                new("missing|path", "added", null, JsonDocument.Parse("\"value\"").RootElement.Clone()),
                new("null|path", "changed", nullValue.RootElement.Clone(), JsonDocument.Parse("\"value\"").RootElement.Clone())
            ]
        };

        string report = CompareMarkdownRenderer.Render(result, -1);

        Assert.Contains("| missing\\|path | added | \\(missing\\) | \"value\" |", report);
        Assert.Contains("| null\\|path | changed | null | \"value\" |", report);
    }

    [Fact]
    public async Task DefaultLimitShowsChangesFromEachScope()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("unchanged", "base")));
        fixture.Images["target"] = Image(Layer(Enumerable.Range(0, 60)
            .Select(i => new TarItem($"file{i:D2}", "new")).ToArray()));
        CompareResult files = await fixture.CompareAsync("base", "target", "--scope", "files");
        using JsonDocument before = JsonDocument.Parse("\"old\"");
        using JsonDocument after = JsonDocument.Parse("\"new\"");
        CompareResult result = files with
        {
            Options = files.Options with { Scopes = ["files", "packages", "config", "layers"] },
            Packages = [new("npm", "app", "package", "changed",
                new("npm", "app", "package", ["1"], []),
                new("npm", "app", "package", ["2"], []), false)],
            Config = [new("config.path", "changed", before.RootElement.Clone(), after.RootElement.Clone())],
            Layers = [new("history.path", "changed", before.RootElement.Clone(), after.RootElement.Clone())]
        };

        string report = CompareMarkdownRenderer.Render(result, 50);

        Assert.Contains("### Files", report);
        Assert.Contains("### Packages", report);
        Assert.Contains("### Configuration", report);
        Assert.Contains("### Layers", report);
        int detailCount = result.Files.Count + result.Packages.Count + result.Config.Count + result.Layers.Count;
        Assert.Contains($"Showing 50 of {detailCount} changes", report);
        Assert.Equal(47, report.Split('\n')
            .Count(static line => line.StartsWith("| file", StringComparison.Ordinal) &&
                line.Contains(" | added |", StringComparison.Ordinal)));
    }

    [Fact]
    public void ReportCommandRejectsLimitsBelowMinusOne()
    {
        CompareReportCommand command = new();
        Assert.NotEmpty(command.Parse(["comparison.json", "--limit", "-2"]).Errors);
    }

    [Theory]
    [InlineData("fail", 1)]
    [InlineData("warn", 0)]
    public async Task ReportCommandAppliesConfiguredPartialCoveragePolicy(string policy, int expectedExitCode)
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("file", "old")));
        fixture.Images["docker://target"] = Image(Uncompress(Layer(new TarItem("file", "new"))));
        CompareResult result = await fixture.CompareAsync("base", "docker://target");
        Assert.False(result.Complete);

        string input = Path.Combine(fixture.Root, "comparison.json");
        Directory.CreateDirectory(fixture.Root);
        await File.WriteAllTextAsync(input, JsonHelper.Serialize(result), TestContext.Current.CancellationToken);
        using StringWriter output = new();
        using StringWriter error = new();
        CompareReportCommand command = new(output, error);

        int exitCode = await command.Parse($"\"{input}\" --incomplete {policy}")
            .InvokeAsync(new InvocationConfiguration(), TestContext.Current.CancellationToken);

        Assert.Equal(expectedExitCode, exitCode);
        Assert.Contains("**Status:** Incomplete", output.ToString());
        Assert.Contains("compressed", output.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("| sizes |", output.ToString());
        Assert.Contains("## Sizes", output.ToString());
        Assert.Contains("| Registry compressed layer bytes |", output.ToString());
        Assert.Contains("| unavailable |", output.ToString());
        Assert.Contains("\\(unavailable coverage\\)", output.ToString());
        Assert.DoesNotContain("| Coverage |", output.ToString());
        Assert.Contains("| Scope | Result | Added | Removed | Changed |", output.ToString());
        Assert.Contains("| Measurement | Base | Target | Change |", output.ToString());
        Assert.DoesNotContain("Coverage and diagnostics", output.ToString());
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task SizesOnlyReportDoesNotShowAnEmptyScopeTable()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("file", "old")));
        fixture.Images["target"] = Image(Layer(new TarItem("file", "new")));
        CompareResult result = await fixture.CompareAsync("base", "target", "--scope", "sizes");

        string report = CompareMarkdownRenderer.Render(result, 50);

        Assert.DoesNotContain("| Scope | Result |", report);
        Assert.Contains("## Sizes", report);
        Assert.Contains("| Effective live content |", report);
    }

    [Fact]
    public async Task PartialSizeCoverageIsMarkedInReport()
    {
        using SemanticCompareFixture fixture = new();
        byte[] layer = Layer(new TarItem("Files/file", "data"), new TarItem("Hives/registry", "excluded"));
        fixture.Images["base"] = new([layer], Configuration([layer], os: "windows"));
        fixture.Images["target"] = fixture.Images["base"];
        CompareResult result = await fixture.CompareAsync("base", "target", "--scope", "sizes");

        string report = CompareMarkdownRenderer.Render(result, 50);

        Assert.Contains("\\(partial coverage\\)", report);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"schemaVersion\":2}")]
    [InlineData("{\"schemaVersion\":1,\"complete\":true,\"areEqual\":true,\"exitCode\":2}")]
    public void InvalidComparisonJsonIsRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => CompareReportCommand.ReadResult(json));
    }

    [Fact]
    public async Task ReportCommandRejectsUnsupportedSchemaVersion()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("file", "old")));
        fixture.Images["target"] = Image(Layer(new TarItem("file", "new")));
        CompareResult result = await fixture.CompareAsync("base", "target");
        JsonObject json = JsonNode.Parse(JsonHelper.Serialize(result))!.AsObject();
        json["schemaVersion"] = 2;

        Assert.Throws<InvalidDataException>(() => CompareReportCommand.ReadResult(json.ToJsonString()));
    }

    [Fact]
    public async Task ReportCommandRejectsCompleteStatusWithPartialSectionCoverage()
    {
        using SemanticCompareFixture fixture = new();
        fixture.Images["base"] = Image(Layer(new TarItem("file", "old")));
        fixture.Images["docker://target"] = Image(Uncompress(Layer(new TarItem("file", "new"))));
        CompareResult result = await fixture.CompareAsync("base", "docker://target");
        CompareResult inconsistent = result with { Complete = true, AreEqual = true, ExitCode = 0 };

        Assert.Throws<InvalidDataException>(() =>
            CompareReportCommand.ReadResult(JsonHelper.Serialize(inconsistent)));
    }
}
