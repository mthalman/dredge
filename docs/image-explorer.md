# Explore images and generate HTML reports

`dredge image explore` opens a full-screen terminal UI (or writes a standalone
HTML report) to inspect an image's layers, cumulative filesystem, file history,
installed packages, wasted space, and differences against another image.

## Open the terminal explorer

Explore an image from a container registry:

```shell
dredge image explore mcr.microsoft.com/dotnet/aspnet:10.0
```

If a registry tag points to a multi-architecture manifest list and multiple
platforms match your CLI flags or saved `platform.*` settings, the terminal
explorer prompts you to pick a platform.

Explore a local Docker Engine image without pushing it to a registry:

```shell
dredge image explore docker://myimage:dev
```

Common startup options:

- `--layer <n>`: Start with zero-based layer `<n>` selected.
- `--compare <image-or-tag>`: Open directly in comparison mode. A bare tag
  (such as `--compare 10.0-alpine`) resolves against the same repository as the
  primary image.
- `--base-image <image>`: Highlight layers inherited from a base image. Repeat
  `--base-image` to mark multiple ancestors. When omitted, Dredge uses base
  image annotations recorded on the image if present.
- `--no-mouse`: Leave mouse selection to your terminal emulator instead of
  capturing mouse clicks and scroll events.

See [`dredge image explore`](commands/images.md#explore) for the complete CLI
synopsis and options.

## Generate standalone HTML reports

Pass `--format html` to generate a self-contained, interactive HTML report
instead of launching the terminal UI. Use `--output-file` to save it, or omit
the option to write it to standard output. To replace an existing report, add
`--force`.

```shell
dredge image explore mcr.microsoft.com/dotnet/aspnet:10.0 --os linux --arch amd64 --format html --output-file report.html
```

Include `--compare` to generate an interactive comparison report:

```shell
dredge image explore myrepo/app:1.0 --compare 1.1 --os linux --arch amd64 --format html --output-file comparison.html
```

Because `--format html` runs non-interactively, multi-architecture tags must
resolve to a single platform through `--os`, `--arch`, `--os-version`, or saved
[`platform.*` settings](platform-resolution.md).

Open the report in a browser to explore it. The **Whole filesystem** view shows
the files present at the selected layer, including files from earlier layers.

![HTML report in a browser with Whole filesystem selected at layer 5](images/image-explorer-report.png)

## Browse layers, files, and file history

The explorer opens with layers on the left and the selected layer's file tree
on the right:

![Terminal explorer showing layer 5 of ASP.NET 10.0 and the files it added](images/image-explorer.png)

- Select a layer to inspect its changes, or switch to the cumulative filesystem
  and filter entries by change type.
- Select a file to preview its metadata and decoded text, or open it in your
  configured text viewer.
- View a file's history to find the layers that changed it. Select a historical
  version to preview it or compare it with the previous version.
- In comparison views, choose an inline or side-by-side diff layout.

![File history for /etc/passwd, showing its addition in layer 0 and modification in layer 2](images/image-explorer-history.png)

For Windows images, historical previews display hexadecimal Windows file
attributes instead of Unix mode/UID/GID values, and diffs report attribute or
raw-metadata fingerprint changes without interpreting ACLs. "No text
differences" indicates identical decoded text even if byte-level BOMs or line
endings differ.

## Search paths and find wasted space

Search file and directory names across the whole image or only the selected
layer. Search can include deleted paths and require exact-case matches.

![Whole-image search for etc/passwd showing two matching paths and their layer history](images/image-explorer-search.png)

Efficiency insights show the image's score and files that add wasted bytes
because later layers overwrite or delete them. Select a finding to jump to the
affected path, or filter the file tree to show paths with findings. When a
banner reports base-image verification, package metadata, or Windows analysis
warnings, open it to read the full diagnostic.

![Efficiency insights showing how much space later layers made redundant](images/image-explorer-insights.png)

## Inspect installed packages

The package view lists packages present as of the selected layer, including
packages inherited from earlier layers. Dredge detects packages from:

- `apk` (Alpine)
- `dpkg` (Debian and Ubuntu)
- `npm` (Node.js)
- `NuGet` (.NET `deps.json` and package metadata)
- `pip` (Python `dist-info` / `egg-info`)

Filter the package list or select a package to inspect its version, location,
and associated files. Package inventory and package comparison are not
available for Windows images.

![Package inventory showing package names and versions available through the selected layer](images/image-explorer-packages.png)

## Compare another image

Choose a tag or full image reference, then compare **Files** or **Packages**.
The image you opened first is the baseline. You can swap the baseline and
target, navigate between differences, and view a comparison summary. Select a
changed file to view its content diff, or a changed package to inspect its
changed files. Return to single-image exploration when you finish.

![Side-by-side diff of /usr/lib/os-release in ASP.NET 10.0 and 9.0](images/image-explorer-comparison.png)

When comparing Windows registry images, Dredge checks for an exact OS-version
match first. If the target tag does not contain that exact build, Dredge
selects the single compatible Windows version automatically or prompts you to
choose when multiple compatible versions exist. Comparisons involving
`docker://` images require matching OS versions.

## Extract files and copy CLI commands

- **Extract:** Export the selected file or directory subtree to a local path
  that does not yet exist. Windows extraction is content-only; see
  [Windows filesystem support](image-sources.md#windows-filesystem-support).
- **Copy CLI command:** Copy an equivalent `dredge image` command for the
  current selection to your clipboard. Over SSH and on Linux or macOS terminals
  without local clipboard integration, clipboard copy relies on OSC 52 support.

![File inspector for /etc/passwd showing its CLI command and the extraction destination prompt](images/image-explorer-extract.png)

## Customize appearance and viewer

Configure persistent explorer defaults in [`settings.json`](settings.md):

- `explore.theme`: `"dark"` (default) or `"light"`. Setting the `NO_COLOR`
  environment variable disables color styling regardless of `explore.theme`.
- `explore.mouse`: `"true"` (default) or `"false"`.
- `explore.viewer.exePath`, `explore.viewer.args`, and
  `explore.viewer.terminal`: customize the program used to open files. See
  [Explorer text viewer rules](settings.md#explorer-text-viewer-rules).
