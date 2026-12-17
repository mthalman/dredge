![Dredge: Dig deeper into container images. A dredger uses a blue crane to lift a layer from a stack of three.](docs/images/dredge-hero.png)

# Dredge

Dredge is a command-line tool and terminal UI for inspecting container images,
comparing tags, and calling container registry HTTP APIs defined by the
[OCI Distribution Specification](https://github.com/opencontainers/distribution-spec).
It is built for developers, platform engineers, and CI pipelines that need to
inspect layers, files, packages, manifests, tags, and OCI referrers.

Registry commands talk directly to the registry HTTP API without a local
container runtime. Prefix an image reference with `docker://` to inspect images
stored in a local or remote Docker Engine.

## Install Dredge

Choose one installation method.

### Release executable

Download the standalone binary for your OS and architecture from
[GitHub Releases](https://github.com/mthalman/dredge/releases). Release
executables do not require .NET. Linux glibc builds require glibc 2.39 or later;
Alpine and other musl distributions use the `linux-musl-*` assets.

See [Install Dredge](docs/installation.md) for asset names, SHA-256
verification, and macOS quarantine removal.

### .NET global tool

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
or [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), then run:

```shell
dotnet tool install -g Valleysoft.Dredge
```

### Container

Run Dredge directly from GitHub Container Registry:

```shell
docker run --rm ghcr.io/mthalman/dredge --help
```

Replace `dredge` in command examples with `docker run --rm ghcr.io/mthalman/dredge`.
Add `-it` for interactive commands such as `image explore`. To inspect host
`docker://` images from inside the container, see
[Access Docker Engine images](docs/installation.md#access-docker-engine-images).

## Quickstart

### Query a registry

Resolve the platform-specific manifest digest of a public multi-architecture
image without pulling its layers:

```shell
dredge manifest resolve mcr.microsoft.com/dotnet/runtime:10.0 --os linux --arch amd64
```

Example output:

```text
mcr.microsoft.com/dotnet/runtime@sha256:7b8f0d8a9f5d7c6e4b3a2f1e0d9c8b7a6f5e4d3c2b1a0987654321fedcba9876
```

Inspect OS release metadata from the image's filesystem:

```shell
dredge image os mcr.microsoft.com/dotnet/runtime:10.0 --os linux --arch amd64
```

### Explore an image in your terminal

Open the full-screen terminal explorer to inspect layers, cumulative files, file
history diffs, installed packages, wasted space, and tag-to-tag comparisons:

```shell
dredge image explore mcr.microsoft.com/dotnet/aspnet:10.0
```

![Dredge exploring an ASP.NET image, showing layers on the left and the selected layer's file tree on the right](docs/images/image-explorer.png)

Inspect a locally built Docker Engine image before pushing it:

```shell
dredge image explore docker://myimage:dev
```

Generate a self-contained HTML report instead of opening the terminal UI:

```shell
dredge image explore mcr.microsoft.com/dotnet/aspnet:10.0 --os linux --arch amd64 --format html --output-file aspnet-report.html
```

## Common tasks

- [Explore layers, packages, wasted space, and HTML reports](docs/image-explorer.md)
- [Compare two images semantically, by layer, or in a diff tool](docs/comparing-images.md)
- [Browse, read, or extract files from an image](docs/commands/images.md#ls)
- [Authenticate with private registries](docs/authentication.md)
- [Reference registry and Docker Engine images](docs/image-sources.md)
- [Select a platform from multi-architecture images](docs/platform-resolution.md)
- [Query and delete manifests, tags, and OCI referrers](docs/README.md#command-reference)
- [Configure defaults, external tools, and the layer cache](docs/settings.md)

## Important behavior

- **Image source prefixes:** Unprefixed references and `registry://` target
  container registries (`mcr.microsoft.com/dotnet/runtime:10.0`,
  `localhost:5000/app:dev`, or `alpine:latest`, which defaults to Docker Hub).
  Use `docker://` on `dredge image` commands to inspect Docker Engine images
  (`docker://myimage:dev` or `docker://sha256:<id>`). See
  [Image sources and Docker Engine](docs/image-sources.md).
- **Multi-architecture tags:** Non-interactive commands require a manifest list
  to match a single image. Pass `--os`, `--arch`, or `--os-version`, or save
  defaults in [`platform.*` settings](docs/platform-resolution.md).
  `image explore` prompts you to choose when multiple platforms match.
- **Deletion safety:** `tag delete` and `manifest delete` prompt for
  confirmation in interactive terminals and require `--yes` when standard input
  is redirected.
- **Comparison exit codes:** `image compare semantic`, `image compare layers`,
  and `referrer check` exit with `2` when differences or missing artifact types
  are found, and `1` on execution errors or incomplete semantic coverage. See
  [Exit codes](docs/exit-codes.md).

## Documentation, contributing, and license

- [Documentation index](docs/README.md)
- [Upgrade and migration guides](docs/migrations/README.md)
- [Issue tracker](https://github.com/mthalman/dredge/issues)
- [Contributing guide](CONTRIBUTING.md)
- [MIT License](LICENSE)
