# Install Dredge

Install Dredge through WinGet on Windows, as a standalone executable, as a
.NET global tool, or as a container image.

## Install with WinGet

On Windows x64 or Arm64, run:

```powershell
winget install --id Valleysoft.Dredge --exact --source winget
```

Run `dredge --version` to verify the installation. To update a WinGet
installation, run:

```powershell
winget upgrade --id Valleysoft.Dredge --exact --source winget
```

New versions may appear on GitHub Releases before they reach WinGet.

## Choose an executable

Download the release asset and matching `.sha256sum` file for your platform
from [GitHub Releases](https://github.com/mthalman/dredge/releases):

| Platform | Release asset |
| --- | --- |
| Windows x64 | `dredge-<version>-win-x64.exe` |
| Windows Arm64 | `dredge-<version>-win-arm64.exe` |
| macOS x64 (Intel) | `dredge-<version>-osx-x64` |
| macOS Arm64 (Apple silicon) | `dredge-<version>-osx-arm64` |
| Linux x64 (glibc) | `dredge-<version>-linux-x64` |
| Linux Arm64 (glibc) | `dredge-<version>-linux-arm64` |
| Linux x64 (musl, such as Alpine) | `dredge-<version>-linux-musl-x64` |
| Linux Arm64 (musl, such as Alpine) | `dredge-<version>-linux-musl-arm64` |

Replace `<version>` in the commands below with the release version number (for
example, `7.0.0`, without a leading `v`). Debug symbol files are not published
with release executables.

## Check platform requirements

Release executables support the OS versions listed in
[.NET 11 supported OS versions](https://github.com/dotnet/core/blob/main/release-notes/11.0/supported-os.md),
plus these Linux C library and runtime library requirements:

- **Linux glibc builds** are compiled on Ubuntu 24.04 and require **glibc 2.39
  or later** (such as Ubuntu 24.04+, Debian 13+, or RHEL 10+). Check your
  installed version with `ldd --version`. Older glibc distributions are
  unsupported; use the [.NET global tool](#install-as-a-net-global-tool) or
  [container image](#run-as-a-container) instead.
- **Linux musl builds** are compiled on Alpine Linux for musl-based
  distributions.
- **Linux runtime libraries:** Both Linux variants load OpenSSL (`libssl`) and
  system CA certificates for HTTPS registry requests, plus ICU (`libicu` on
  glibc distributions, `icu-libs` on Alpine) for globalization. If ICU is not
  installed, set `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`.

## Verify the download

Save the binary and its `.sha256sum` file in the same directory, then verify
the SHA-256 checksum before making the file executable.

On Linux:

```shell
sha256sum --check dredge-<version>-linux-x64.sha256sum
```

On macOS:

```shell
shasum -a 256 --check dredge-<version>-osx-arm64.sha256sum
```

On Windows PowerShell, confirm that both commands print the same lowercase hash:

```powershell
(Get-FileHash .\dredge-<version>-win-x64.exe -Algorithm SHA256).Hash.ToLower()
(Get-Content .\dredge-<version>-win-x64.exe.sha256sum).Split(' ')[0]
```

## Install the executable

1. Rename the verified file to `dredge` (`dredge.exe` on Windows) and move it
   to a directory on your `PATH`.
2. On Linux and macOS, mark the binary executable:

   ```shell
   chmod +x dredge
   ```

3. On macOS, if you downloaded the binary in a browser, Gatekeeper blocks
   unsigned binaries because release assets are not signed with an Apple
   Developer ID or notarized. After verifying the SHA-256 checksum, clear the
   quarantine attribute:

   ```shell
   xattr -d com.apple.quarantine dredge
   ```

4. Verify the installation:

   ```shell
   dredge --version
   ```

## Install as a .NET global tool

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
or [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), then run:

```shell
dotnet tool install -g Valleysoft.Dredge
```

To update an existing installation to the latest version:

```shell
dotnet tool update -g Valleysoft.Dredge
```

## Run as a container

Pull and run the multi-architecture image published to GitHub Container
Registry:

```shell
docker run --rm ghcr.io/mthalman/dredge --help
```

Pass `-it` when running [`dredge image explore`](image-explorer.md) so the
terminal UI receives keyboard input and terminal size events:

```shell
docker run --rm -it ghcr.io/mthalman/dredge image explore mcr.microsoft.com/dotnet/runtime:10.0
```

## Access Docker Engine images

To inspect `docker://` images, Dredge connects directly to the Docker Engine
API socket, pipe, or HTTP endpoint; the `docker` CLI is not needed. Ensure the
user running `dredge` has permission to access that endpoint. See
[Docker connections](image-sources.md#docker-connections).

When running Dredge inside a Linux container, bind-mount the host Unix socket
and add the socket's group ID so the non-root container user can connect:

```shell
docker run --rm -it \
  --mount type=bind,source=/var/run/docker.sock,target=/var/run/docker.sock \
  --group-add "$(stat -c '%g' /var/run/docker.sock)" \
  ghcr.io/mthalman/dredge image explore docker://myimage:dev
```
