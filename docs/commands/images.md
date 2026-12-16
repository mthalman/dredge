# Image commands

Inspect, explore, extract, and compare container images from registries or
Docker Engine.

| Subcommand | Description |
| --- | --- |
| [`inspect`](#inspect) | Print the image configuration JSON |
| [`os`](#os) | Print operating system metadata |
| [`explore`](#explore) | Open the interactive explorer or generate an HTML report |
| [`ls`](#ls) | List effective filesystem entries and layer provenance |
| [`cat`](#cat) | Stream an image file to standard output or a file |
| [`extract`](#extract) | Extract a file or directory subtree to disk |
| [`compare semantic`](#compare-semantic) | Compare filesystem, packages, config, layers, and sizes |
| [`compare report`](#compare-report) | Render Markdown tables from semantic comparison JSON |
| [`compare metadata`](#compare-metadata) | Compare manifest descriptors, platforms, and image config |
| [`compare layers`](#compare-layers) | Compare ordered layer digests and history |
| [`compare files`](#compare-files) | Diff extracted image filesystems in an external tool |
| [`save-layers`](#save-layers) | Export squashed or per-layer filesystems to disk |
| [`dockerfile`](#dockerfile) | Reconstruct a Dockerfile from image metadata and history |

## Shared options and image sources

For commands that accept `--output-file`, see
[Save command output](../README.md#save-command-output).

Every `dredge image` subcommand **except [`compare report`](#compare-report)**
accepts these shared options:

| Option | Description |
| --- | --- |
| `--os <os>` | Target OS for [platform resolution](../platform-resolution.md) (for example, `linux` or `windows`) |
| `--arch <arch>` | Target CPU architecture (for example, `amd64` or `arm64`) |
| `--os-version <version>` | Target OS version (pass `--os-version=""` to ignore a saved setting) |
| `--docker-context <name>` | Docker CLI context for `docker://` operands (mutually exclusive with `--docker-host`) |
| `--docker-host <endpoint>` | Docker Engine endpoint URI for `docker://` operands (mutually exclusive with `--docker-context`) |

### Image sources

Image arguments accept unprefixed registry references (`alpine:latest`),
explicit `registry://<image>` references, or `docker://<image>` /
`docker://sha256:<id>` references for Docker Engine images. `docker://` never
pulls missing images or falls back to a registry. See
[Command and platform support](../image-sources.md#command-and-platform-support)
for per-command availability by image source and OS.

### Docker connections

Dredge connects to Docker Engine over `unix://`, `npipe://` (Windows), `http://`,
or `tcp://` without requiring the `docker` CLI. SSH (`ssh://`), HTTPS
(`https://`), and Docker TLS settings are rejected without fallback. See
[Image sources and Docker Engine](../image-sources.md#docker-connections) for
connection precedence and capability matrices.

### Windows filesystem support

Windows paths are case-insensitive (`C:\Windows\System32`, `Windows\System32`,
or `/Windows/System32`). Dredge inspects gzip-compressed tar layers as a
content-only filesystem view without evaluating registry hives, VM state, or
Windows ACLs. See
[Windows filesystem support](../image-sources.md#windows-filesystem-support)
for full details.

### Shared layer cache

`explore`, `ls`, `cat`, `extract`, `save-layers`, `compare semantic`,
`compare files`, and Linux `os` share a persistent layer cache. See
[Configure the layer cache](../settings.md#configure-the-layer-cache).

## Inspect

Prints the OCI or Docker image configuration JSON for the resolved image.

```shell
dredge image inspect <image> [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

Example:

```shell
dredge image inspect amd64/ubuntu:22.04
```

Output (abbreviated):

```json
{
  "architecture": "amd64",
  "config": {
    "Env": [
      "PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin"
    ],
    "Cmd": [
      "/bin/bash"
    ]
  },
  "os": "linux",
  "rootfs": {
    "type": "layers",
    "diff_ids": [
      "sha256:f4a670ac65b68f8757aea863ac0de19e627c0ea57165abad8094eae512ca7dad"
    ]
  }
}
```

## OS

Prints OS release metadata as JSON for Linux and Windows images, or exits with
`1` if OS metadata cannot be determined.

- **Linux images:** Reads `etc/os-release` from the effective filesystem,
  falling back to `usr/lib/os-release` if missing or empty.
- **Windows images:** Matches base layers or manifest diff IDs against official
  Windows repositories on `mcr.microsoft.com` (`Nano Server`, `Server Core`,
  `Server`, or `Windows`). If the image config omits `os.version`, Dredge uses
  the selected manifest-list descriptor's `os.version`. Output keys keep Pascal
  casing (`Type` and `Version`).

```shell
dredge image os <image> [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

Linux example:

```shell
dredge image os amd64/ubuntu:22.04
```

Output:

```json
{
  "PRETTY_NAME": "Ubuntu 22.04.1 LTS",
  "NAME": "Ubuntu",
  "ID": "ubuntu",
  "ID_LIKE": [
    "debian"
  ],
  "VERSION": "22.04.1 LTS (Jammy Jellyfish)",
  "VERSION_ID": "22.04",
  "VERSION_CODENAME": "jammy",
  "HOME_URL": "https://www.ubuntu.com/",
  "SUPPORT_URL": "https://help.ubuntu.com/",
  "BUG_REPORT_URL": "https://bugs.launchpad.net/ubuntu/",
  "PRIVACY_POLICY_URL": "https://www.ubuntu.com/legal/terms-and-policies/privacy-policy"
}
```

Windows example:

```shell
dredge image os mcr.microsoft.com/windows/nanoserver:ltsc2022-amd64
```

Output:

```json
{
  "Type": "Nano Server",
  "Version": "10.0.20348.1249"
}
```

## Explore

Opens the full-screen terminal explorer (`--format tui`) or generates a
self-contained interactive HTML report (`--format html`).

For interactive exploration, package inspection, wasted-space insights, and
in-app comparisons, see
[Explore images and generate HTML reports](../image-explorer.md).

```shell
dredge image explore <image> [--layer <n>] [--compare <image-or-tag>] [--base-image <image> ...] [--format <tui|html>] [--no-mouse] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--layer <n>` | Select zero-based layer `<n>` on startup |
| `--compare <image-or-tag>` | Open in comparison mode against another image or a bare tag in the same repository |
| `--base-image <image>` | Mark layers belonging to an ancestor image (repeatable; defaults to image annotations when present) |
| `--format <tui\|html>` | Launch the terminal UI (`tui`, default) or generate a standalone HTML report (`html`) |
| `--output-file <path>` | Save the HTML report instead of writing it to standard output. Available only with `--format html`. |
| `--no-mouse` | Disable mouse capture in the terminal UI so the terminal handles text selection |

### HTML reports

Write a standalone HTML report for a single image or a tag comparison:

```shell
dredge image explore mcr.microsoft.com/dotnet/aspnet:10.0 --os linux --arch amd64 --format html --output-file report.html
```

```shell
dredge image explore myrepo/app:base --compare dev --os linux --arch amd64 --format html --output-file comparison.html
```

## Ls

Lists entries in an image's effective filesystem without extracting the full
image to disk.

```shell
dredge image ls <image> [path] [-l|--long] [--provenance] [--recursive] [--show-deleted] [--layer <index>] [--format <text|json>] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `-l`, `--long` | Show type/mode, UID, GID, byte size, UTC timestamp (`Z`), and symlink target |
| `--provenance` | Show zero-based layer index and short digest for introduced (`i`), modified (`m`), and deleted (`d`) state |
| `--recursive` | Recursively list all descendants under `path` (or `/`) |
| `--show-deleted` | Include entries removed by ordinary or opaque OCI whiteouts |
| `--layer <index>` | Inspect filesystem state after applying layer `<index>` and all earlier layers (indexes start at `0`) |
| `--format <text\|json>` | Render human-readable text (`text`, default) or camelCase JSON (`json`) |

By default, `image ls` lists direct children of `/` or `path` (leading `/` is
optional). If `path` names a file or link, only that entry is listed. Terminal
`text` output arranges names in columns; redirected output writes one entry per
line.

For Windows images, `--long` prints `win:` with hexadecimal Windows file
attributes and `?` for UID/GID. `--format json` adds a `windows` metadata
object; top-level `mode`, `userId`, and `groupId` reflect archive headers
rather than Windows ACLs. Text detail flags (`-l`, `--provenance`) do not change
`--format json`.

List directory entries one per line when redirected:

```shell
dredge image ls alpine:3.22.1 /etc/periodic | cat
```

Output:

```text
15min
daily
hourly
monthly
weekly
```

Show long metadata and layer provenance for a single file:

```shell
dredge image ls mcr.microsoft.com/dotnet/runtime-deps:10.0.8-alpine3.23-amd64 /etc/apk/world -l --provenance
```

Output:

```text
-rw-r--r-- 0 0 127 2026-05-12 05:31Z etc/apk/world  i=0:6a0ac1617861 m=1:243c8d038cfe
```

Emit JSON metadata:

```shell
dredge image ls alpine:3.22.1 /etc/alpine-release --format json
```

Output:

```json
[
  {
    "path": "etc/alpine-release",
    "type": "File",
    "mode": 420,
    "userId": 0,
    "groupId": 0,
    "size": 7,
    "modifiedTime": "2025-07-15T10:41:41Z",
    "introducedLayer": {
      "index": 0,
      "digest": "sha256:9824c27679d3b27c5e1cb00a73adb6f4f8d556994111c12db3c5d61a0c843df8"
    }
  }
]
```

## Cat

Writes the raw bytes of one effective image file. Pipe standard output to
another command, or save the bytes directly with `--output-file`.

```shell
dredge image cat <image> <path> [--layer <index>] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--layer <index>` | Read the file from filesystem state after applying layer `<index>` and all earlier layers (indexes start at `0`) |

`image cat` resolves symbolic and hard links within the image root and fails on
directories, deleted paths, dangling links, link loops, or unsupported entry
types.

Example:

```shell
dredge image cat alpine:3.22.1 /etc/alpine-release
```

Output:

```text
3.22.1
```

## Extract

Extracts a single effective file or directory subtree from an image to a new
host path. Pass `/` as `<path>` to extract the entire effective filesystem.

```shell
dredge image extract <image> <path> <output-path> [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>]
```

`<output-path>` must not exist. Dredge validates archive paths and destination
containment before writing and rejects name collisions without overwriting
files:

- **Linux images:** Preserves modification timestamps and, on Unix hosts, file
  permission modes (UID/GID ownership is not applied). Symbolic links keep
  their target strings; hard links stay linked when their target is within the
  extracted subtree, and are copied as regular files otherwise.
- **Windows images:** Exports regular files and directories only; subtrees
  containing reparse points or unsupported entries are rejected before creating
  `<output-path>`. See
  [Windows filesystem support](../image-sources.md#windows-filesystem-support).

Example:

```shell
dredge image extract alpine:3.22.1 /etc/alpine-release ./alpine-release
```

## Compare semantic

Compares two images across effective filesystem entries, installed packages,
image configuration, layers, and sizes without launching a UI. For workflow
guidance, see [Compare container images](../comparing-images.md).

```shell
dredge image compare semantic <base> <target> [--format <text|json>] [--scope <files|packages|config|layers|sizes> ...] [--ignore-path <glob> ...] [--include-timestamps] [--limit <n>] [--no-color] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--format <text\|json>` | Render human-readable text (`text`, default) or versioned JSON (`json`) |
| `--scope <name>` | Restrict comparison to `files`, `packages`, `config`, `layers`, or `sizes` (repeatable; default compares all five) |
| `--ignore-path <glob>` | Exclude matching image-relative `/` globs from `files` comparison (`*` and `?` match within a segment; `**` crosses segments; repeatable) |
| `--include-timestamps` | Treat file modification timestamp changes as differences |
| `--limit <n>` | Maximum detail rows in `text` output (default `100`; must be `>= 0`; does not truncate `json`) |
| `--no-color` | Disable ANSI color output |

Package comparison covers `apk`, `dpkg`, `npm`, `NuGet`, and `pip` metadata on
Linux images (package inventory is unavailable on Windows). JSON output conforms
to [`image-compare-v1.schema.json`](../schemas/image-compare-v1.schema.json);
review it before sharing because image configuration can include sensitive
environment or build values.

| Exit code | Meaning |
| ---: | --- |
| `0` | All requested scopes have complete coverage and no differences |
| `1` | Command failed, or at least one requested scope has incomplete coverage (takes precedence over `2`) |
| `2` | All requested scopes have complete coverage and at least one difference was found |

Example:

```shell
dredge image compare semantic app:previous app:current \
  --os linux --arch amd64 \
  --scope files --scope packages \
  --ignore-path 'var/log/**'
```

## Compare report

Renders Markdown summary and detail tables from saved
`image compare semantic --format json` output without contacting registries or
Docker Engine. This command does not accept platform or Docker connection flags.

```shell
dredge image compare report <input> [--limit <n>] [--incomplete <fail|warn>] [--output-file <path>] [--force]
```

| Argument / option | Description |
| --- | --- |
| `<input>` | Path to a semantic comparison JSON file, or `-` to read standard input |
| `--limit <n>` | Maximum change detail rows across sections (`50` default; `0` omits detail rows; `-1` includes all rows) |
| `--incomplete <fail\|warn>` | Exit code policy when the input JSON reports incomplete coverage: `fail` (`1`, default) or `warn` (`0`) |

| Exit code | Meaning |
| ---: | --- |
| `0` | Markdown report rendered with complete coverage (whether equal or different), or incomplete coverage with `--incomplete warn` |
| `1` | Invalid JSON/schema input, I/O error, or incomplete coverage with `--incomplete fail` |

Example:

```shell
dredge image compare report comparison.json --limit 100 --output-file report.md
```

## Compare metadata

Compares platform indexes, manifest descriptors, image configurations, and
layer history. When both images are registry references, Dredge does not
download image layers.

```shell
dredge image compare metadata <base> <target> [--format <side-by-side|inline|json>] [--no-color] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--format <format>` | Output format: `side-by-side` (default), `inline`, or `json` |
| `--no-color` | Disable color output and use text diff markers |

For two registry images, Dredge compares the full multi-platform index (when
present) plus the resolved platform's manifest descriptors, annotations, image
config, rootfs diff IDs, and history. When either side uses
`docker://`, Dredge exports the daemon image and compares image configuration
and history only.

| Exit code | Meaning |
| ---: | --- |
| `0` | Comparison completed (whether metadata is equal or different) |
| `1` | Execution or resolution error |

Example:

```shell
dredge image compare metadata --format inline \
  mcr.microsoft.com/dotnet/runtime:9.0.0 \
  mcr.microsoft.com/dotnet/runtime:10.0.0 \
  --os linux --arch amd64
```

Example excerpt:

```diff
- Config.environment["DOTNET_VERSION"] = "9.0.0"
+ Config.environment["DOTNET_VERSION"] = "10.0.0"
```

## Compare layers

Compares the ordered layers of two images.

```shell
dredge image compare layers <base> <target> [--format <side-by-side|inline|json>] [--history] [--compressed-size] [--no-color] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--format <format>` | Output format: `side-by-side` (default), `inline`, or `json` |
| `--history` | Include Dockerfile layer history entries alongside digests |
| `--compressed-size` | Include compressed layer sizes (`null` in JSON for `docker://` layers) |
| `--no-color` | Disable color output and use text diff markers |

For two registry images, Dredge compares compressed layer blob digests. When
either side uses `docker://`, Dredge compares uncompressed content diff IDs for
both images and notes this on `stderr`.

| Exit code | Meaning |
| ---: | --- |
| `0` | Images have identical layers |
| `1` | Execution or resolution error |
| `2` | Layer differences were found |

Inline example:

```shell
dredge image compare layers --format inline amd64/node:19.1-alpine amd64/node:19.2-alpine
```

Output:

```diff
  sha256:ca7dd9ec2225f2385955c43b2379305acd51543c28cf1d4e94522b3d94cce3ce
- sha256:4487691952c066cb3964b94606825bc96c698377909c7d74c889fd12e24e36a7
+ sha256:bfebca31f7556839677aca8626941ec4be0d5e2a1a59f1bd991807828de37167
- sha256:206c50ffab466a0ed68db742d6d2015abcedd0a0b2500babb1938ce2a272b425
+ sha256:cc0056ab0c4160f34cd7046016f9aa6d1d14c206f61768b34efa69c45c38a0cb
- sha256:f6d4361cf153f2e83958f504356eef6e3d041eb3c4d23da466480ee2dfe656ae
+ sha256:6e25476b6324255c964f6b86e587d867e79046e94933123d0f1312dbddfe87b7
```

Side-by-side example with `--history`:

```shell
dredge image compare layers --history --no-color \
  mcr.microsoft.com/dotnet/runtime:6.0.5-jammy-amd64 \
  mcr.microsoft.com/dotnet/runtime:6.0.6-jammy-amd64
```

## Compare files

Extracts two images into isolated temporary directories and launches the
configured external diff tool. Configure `fileCompareTool.exePath` and
`fileCompareTool.args` before running this command; see
[Configure the file comparison tool](../settings.md#configure-the-file-comparison-tool).

```shell
dredge image compare files <base> <target> [--base-layer-index <n>] [--target-layer-index <n>] [--format <external-tool>] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>]
```

| Option | Description |
| --- | --- |
| `--base-layer-index <n>` | Compare the base image through layer `<n>`, inclusive (indexes start at `0`) |
| `--target-layer-index <n>` | Compare the target image through layer `<n>`, inclusive (indexes start at `0`) |
| `--format <type>` | Output target (`external-tool`, the only supported value and default) |

Dredge prints the staged comparison path on `stderr` and exits once the
configured launcher starts. It keeps the directory so the diff viewer can
continue using its inputs. After closing the viewer, run
[`dredge settings clear-cache`](settings.md#clear-cache) to remove it. If
preparing the comparison fails or the launcher cannot start, Dredge removes
that comparison's directory automatically.

Compare the final filesystems of two tags:

```shell
dredge image compare files amd64/node:19.1-alpine amd64/node:19.2-alpine
```

Compare changes introduced between layer `1` and layer `2` of the same image:

```shell
dredge image compare files amd64/node:19.1-alpine amd64/node:19.1-alpine --base-layer-index 1 --target-layer-index 2
```

## Save layers

Extracts image layers to disk either squashed into one directory (default) or
as separate `layer<index>-<digest>` directories (`--no-squash`).

```shell
dredge image save-layers <image> <output-path> [--no-squash] [--layer-index <n>] [--force] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>]
```

| Option | Description |
| --- | --- |
| `--no-squash` | Write each layer to its own `layer<index>-<digest>` subdirectory instead of merging layers |
| `--layer-index <n>` | Indexes start at `0`. With squashing, apply layers through `<n>`, inclusive; with `--no-squash`, export only layer `<n>` |
| `--force` | Permit writing into a non-empty `<output-path>` (may overwrite or delete files when squashing, or replace matching `layer<index>-<digest>` folders with `--no-squash`) |

Without `--force`, `<output-path>` must either not exist or be an empty
directory. On Unix hosts, exported entries keep archived permission bits; on
Windows hosts, invalid filename characters are replaced with `-`.

Example:

```shell
dredge image save-layers amd64/node:19.2-alpine ./out/node-rootfs
```

## Dockerfile

Reconstructs a readable Dockerfile from an image's configuration and layer
history. For Windows images, Dredge queries `mcr.microsoft.com` to identify the
matching `FROM mcr.microsoft.com/windows/...` base image and skips base-image
history entries.

```shell
dredge image dockerfile <image> [--no-format] [--no-color] [--os <os>] [--arch <arch>] [--os-version <version>] [--docker-context <name> | --docker-host <endpoint>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--no-format` | Disable heuristic line-break formatting of shell and PowerShell `RUN` commands |
| `--no-color` | Disable syntax coloring |

By default, Dredge inserts line breaks across chained shell commands (including
balanced `$()` command substitutions) and PowerShell `-Command` statements when
parsing is lossless, leaving complex constructs such as here-documents, `case`
blocks, or nested double-quoted PowerShell scripts untouched.

Example:

```shell
dredge image dockerfile mcr.microsoft.com/dotnet/runtime:10.0 --os linux --arch amd64 --no-color
```
