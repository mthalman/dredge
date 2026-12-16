using Valleysoft.DockerRegistryClient.Models.Manifests.Oci;

namespace Valleysoft.Dredge.Commands.Referrer;

public class ListCommand : RegistryCommandBase<ListOptions>
{
    public ListCommand(IDockerRegistryClientFactory dockerRegistryClientFactory, TextWriter? output = null)
        : base("list", "Lists the referrers to a manifest", dockerRegistryClientFactory, output)
    {
    }

    protected override Task ExecuteAsync(CancellationToken cancellationToken)
    {
        ImageName imageName = ImageName.Parse(Options.Image);
        return ExecuteCommandAsync(imageName.Registry, cancellationToken, async ct =>
        {
            await using CliTextOutputDestination destination = CliTextOutputDestination.Open(
                Options.OutputPath, Options.ForceOutput, Output);
            using IDockerRegistryClient client = await DockerRegistryClientFactory.GetClientAsync(imageName.Registry, ct);
            OciImageIndex index =
                await ReferrerHelper.GetReferrersAsync(
                    client,
                    imageName,
                    Options.ArtifactType,
                    ct,
                    Options.Limit);
            string output = JsonHelper.Serialize(index);

            destination.Writer.WriteLine(output);
            await destination.CommitAsync(ct);
        });
    }
}
