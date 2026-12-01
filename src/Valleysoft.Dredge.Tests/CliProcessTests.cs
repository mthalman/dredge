using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;

namespace Valleysoft.Dredge.Tests;

public sealed class CliProcessTests
{
    [Fact]
    public async Task ExploreRequiresAnInteractiveTerminal()
    {
        ProcessResult result = await InvokeDredgeProcessAsync("image", "explore", "registry.invalid/app:1");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("requires an interactive terminal", result.StandardError + result.StandardOutput);
    }

    [Fact]
    public async Task Help_ListsTopLevelCommands()
    {
        ProcessResult result = await InvokeDredgeProcessAsync("--help");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("image", result.StandardOutput);
        Assert.Contains("manifest", result.StandardOutput);
        Assert.Contains("referrer", result.StandardOutput);
        Assert.Contains("settings", result.StandardOutput);
        Assert.Contains(
            "CLI for inspecting container images and executing commands on a container registry's HTTP API.",
            result.StandardOutput);
        Assert.DoesNotContain("Exit codes:", result.StandardOutput);
    }

    [Fact]
    public async Task BareLaunch_ShowsWelcomeAndRootHelp()
    {
        ProcessResult result = await InvokeDredgeProcessAsync();

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Welcome to Dredge", result.StandardOutput);
        Assert.Contains("Usage:", result.StandardOutput);
        Assert.Contains("dredge [command] [options]", result.StandardOutput);
        Assert.Contains("image", result.StandardOutput);
    }

    [Theory]
    [InlineData("image compare", "layers comparison uses exit code 2")]
    [InlineData("image compare layers", "layer differences were found")]
    [InlineData("referrer check", "required types are missing")]
    public async Task Help_DescribesDifferenceExitCode(string command, string expectedDetails)
    {
        ProcessResult result = await InvokeDredgeProcessAsync([..command.Split(' '), "--help"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Exit code 2", result.StandardOutput);
        Assert.Contains("not a command failure", result.StandardOutput);
        Assert.Contains(expectedDetails, result.StandardOutput);
    }

    [Fact]
    public async Task UnknownCommand_ReturnsParseFailure()
    {
        ProcessResult result = await InvokeDredgeProcessAsync("not-a-command");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("not-a-command", result.StandardError);
    }

    [Fact]
    public async Task InvalidImageReference_ReturnsComponentErrorAndAcceptedForms()
    {
        ProcessResult result = await InvokeDredgeProcessAsync(
            "manifest",
            "digest",
            "Invalid/Repo");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Invalid repository", result.StandardError);
        Assert.Contains(
            "Expected <image>, <image>:<tag>, or <image>@<digest>.",
            result.StandardError);
    }

    [Theory]
    [InlineData("get", "unknown")]
    [InlineData("set", "unknown", "value")]
    public async Task InvalidSetting_ReturnsConciseFailure(params string[] args)
    {
        ProcessResult result = await InvokeDredgeProcessAsync(["settings", ..args]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Unknown property: unknown", result.StandardError);
        Assert.DoesNotContain("Unhandled exception", result.StandardError);
        Assert.DoesNotContain("System.ArgumentException", result.StandardError);
        Assert.DoesNotContain(" at Valleysoft.Dredge", result.StandardError);
    }

    [Theory]
    [InlineData("tag")]
    [InlineData("manifest")]
    public async Task Delete_WithRedirectedInputRequiresYes(string command)
    {
        ProcessResult result = await InvokeDredgeProcessAsync(command, "delete", "registry.invalid/repo:tag");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("--yes", result.StandardError);
        Assert.Contains("redirected", result.StandardError);
        Assert.Empty(result.StandardOutput);
        Assert.DoesNotContain("Unhandled exception", result.StandardError);
    }

    [Theory]
    [InlineData("tag")]
    [InlineData("manifest")]
    public async Task Delete_RejectsImplicitLatest(string command)
    {
        ProcessResult result = await InvokeDredgeProcessAsync(command, "delete", "registry.invalid/repo", "--yes");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("'latest' is not implied", result.StandardError);
    }

    [Theory]
    [InlineData("tag")]
    [InlineData("manifest")]
    public async Task Delete_HelpDescribesConfirmation(string command)
    {
        ProcessResult result = await InvokeDredgeProcessAsync(command, "delete", "--help");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("--yes", result.StandardOutput);
        Assert.Contains("redirected", result.StandardOutput);
        Assert.Contains("Explicit reference", result.StandardOutput);
    }

    private static async Task<ProcessResult> InvokeDredgeProcessAsync(params string[] args)
    {
        string localDataPath = Path.Combine(
            Path.GetTempPath(),
            $"dredge-process-{Guid.NewGuid():N}");
        Directory.CreateDirectory(localDataPath);

        ProcessStartInfo startInfo = new("dotnet")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
            UseShellExecute = false
        };
        startInfo.Environment["DREDGE_FIRST_RUN_STATE_DIRECTORY"] = localDataPath;
        startInfo.ArgumentList.Add(GetDredgeAssemblyPath());
        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        try
        {
            using Process process = Process.Start(startInfo)!;
            process.StandardInput.Close();
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync(
                TestContext.Current.CancellationToken);
            Task<string> standardError = process.StandardError.ReadToEndAsync(
                TestContext.Current.CancellationToken);
            try
            {
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            return new(process.ExitCode, await standardOutput, await standardError);
        }
        finally
        {
            Directory.Delete(localDataPath, recursive: true);
        }
    }

    internal static string GetDredgeAssemblyPath()
    {
        DirectoryInfo targetFrameworkDirectory = new(AppContext.BaseDirectory);
        FrameworkName framework = new(typeof(ImageName).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName);
        string targetFramework = $"net{framework.Version.Major}.{framework.Version.Minor}";
        DirectoryInfo configurationDirectory = targetFrameworkDirectory.Parent!;
        string configuration = configurationDirectory.Name;
        DirectoryInfo testProjectDirectory = configurationDirectory.Parent!.Parent!;
        string path = Path.Combine(
            testProjectDirectory.Parent!.FullName,
            "Valleysoft.Dredge",
            "bin",
            configuration,
            targetFramework,
            "dredge.dll");
        Assert.True(File.Exists(path), $"Dredge assembly was not found at '{path}'.");
        return path;
    }

    private sealed record ProcessResult(
        int ExitCode,
        string StandardOutput,
        string StandardError);
}
