using Valleysoft.DockerRegistryClient.Models.Manifests.Oci;

namespace Valleysoft.Dredge.Commands.Referrer;

public class CheckCommand : RegistryCommandBase<CheckOptions>
{
    public CheckCommand(
        IDockerRegistryClientFactory dockerRegistryClientFactory,
        TextWriter? output = null)
        : base(
            "check",
            "Checks for required OCI referrer artifact types. Exit code 2 means one or more required types are missing, not a command failure.",
            dockerRegistryClientFactory,
            output)
    {
    }

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        ImageName imageName = ImageName.Parse(Options.Image);
        bool succeeded = true;

        await ExecuteCommandAsync(imageName.Registry, cancellationToken, async ct =>
        {
            await using CliTextOutputDestination output = CliTextOutputDestination.Open(
                Options.OutputPath, Options.ForceOutput, Output);
            using IDockerRegistryClient client =
                await DockerRegistryClientFactory.GetClientAsync(imageName.Registry, ct);
            // Fetch all types once instead of traversing the registry for each requirement.
            OciImageIndex index =
                await ReferrerHelper.GetReferrersAsync(client, imageName, artifactType: null, ct);
            CheckResult result = GetResult(index);
            WriteResult(result, output.Writer);
            await output.CommitAsync(ct);
            succeeded = result.Succeeded;
        });

        if (!succeeded)
        {
            Exit(2);
        }
    }

    private CheckResult GetResult(OciImageIndex index) =>
        new(Options.ArtifactTypes.Select(artifactType =>
            new ArtifactTypeCheckResult(
                artifactType,
                index.Manifests.Where(referrer =>
                    string.Equals(referrer.ArtifactType, artifactType, StringComparison.Ordinal)))));

    private void WriteResult(CheckResult result, TextWriter output)
    {
        if (Options.OutputFormat == CheckOutput.Json)
        {
            output.WriteLine(JsonHelper.Serialize(result));
            return;
        }

        foreach (ArtifactTypeCheckResult artifactTypeResult in result.Results)
        {
            output.WriteLine(
                $"{(artifactTypeResult.Found ? "PASS" : "FAIL")} {artifactTypeResult.ArtifactType}");
            foreach (ManifestReference referrer in artifactTypeResult.Referrers)
            {
                output.WriteLine($"  {referrer.Digest}");
            }
        }
    }
}
