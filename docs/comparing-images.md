# Compare container images

Dredge provides five `dredge image compare` subcommands for automated checks,
pull request reports, and local debugging, in addition to interactive diffs in
[`dredge image explore`](image-explorer.md#compare-another-image).

## Choose a comparison command

| Command | What it compares | Downloads layers? | Exit code on differences | Best for |
| --- | --- | --- | --- | --- |
| [`image compare semantic`](commands/images.md#compare-semantic) | Effective filesystem, packages, image config, layers, and sizes | Yes (for `files`, `packages`, or `sizes` scopes, or `docker://` sources) | `2` (`1` if coverage is incomplete) | CI release gates, upgrade audits, and JSON diff pipelines |
| [`image compare report`](commands/images.md#compare-report) | Saved `compare semantic --format json` output | No (offline JSON to Markdown) | `0` (`1` if incomplete and `--incomplete fail`) | Rendering Markdown tables for PR comments or CI job summaries |
| [`image compare metadata`](commands/images.md#compare-metadata) | Platform index, manifest descriptors, image config, and history | Registry: No. `docker://`: exports daemon image | `0` | Checking env vars, labels, entrypoints, ports, and supported platforms |
| [`image compare layers`](commands/images.md#compare-layers) | Ordered layer digests (or diff IDs), optional history and compressed sizes | Registry: No. `docker://`: exports daemon image | `2` | Detecting base-image rebuilds or shared layer prefixes |
| [`image compare files`](commands/images.md#compare-files) | Extracted directory trees in your external diff viewer | Yes | `0` | Inspecting line-by-line file changes across two images or two layers |

For exact flags and argument rules, see [`dredge image`](commands/images.md)
and [Exit codes](exit-codes.md).

## Run semantic comparisons and generate Markdown reports

Run `image compare semantic` to compare two tags across all five scopes (`files`,
`packages`, `config`, `layers`, and `sizes`):

```shell
dredge image compare semantic myrepo/app:1.0 myrepo/app:1.1 --os linux --arch amd64
```

Narrow the comparison with repeatable `--scope` and `--ignore-path` options:

```shell
dredge image compare semantic myrepo/app:1.0 myrepo/app:1.1 \
  --os linux --arch amd64 \
  --scope files --scope packages \
  --ignore-path 'var/log/**' --ignore-path 'tmp/**'
```

### Produce JSON and Markdown in CI

`image compare semantic` returns exit code `2` when differences are found and
`1` when an error occurs or requested coverage is incomplete. In CI scripts
with `set -e` (Bash) or `$ErrorActionPreference = 'Stop'` (PowerShell), capture
the exit code before rendering a Markdown summary with `image compare report`.
If you're rerunning either example, choose new output paths or add `--force`
to replace the existing files.

In Bash (for example, writing to `$GITHUB_STEP_SUMMARY`):

```shell
status=0
dredge image compare semantic myrepo/app:1.0 myrepo/app:1.1 \
  --os linux --arch amd64 \
  --format json --output-file comparison.json || status=$?

if [ "$status" -ne 0 ] && [ "$status" -ne 2 ]; then
  exit "$status"
fi

dredge image compare report comparison.json >> "$GITHUB_STEP_SUMMARY"
```

In PowerShell:

```powershell
dredge image compare semantic myrepo/app:1.0 myrepo/app:1.1 `
  --os linux --arch amd64 `
  --format json --output-file comparison.json
$status = $LASTEXITCODE
if ($status -ne 0 -and $status -ne 2) {
  exit $status
}

dredge image compare report comparison.json --output-file report.md
```

JSON output conforms to
[`docs/schemas/image-compare-v1.schema.json`](schemas/image-compare-v1.schema.json).
Review JSON artifacts before publishing them publicly, because image
configurations can contain secrets in environment variables or build arguments.

## Compare metadata or layers without pulling registry blobs

When both operands are registry images, `compare metadata` and `compare layers`
read manifests and configuration blobs without downloading layer tarballs.

Inspect configuration and manifest differences inline:

```shell
dredge image compare metadata mcr.microsoft.com/dotnet/runtime:9.0 mcr.microsoft.com/dotnet/runtime:10.0 \
  --os linux --arch amd64 \
  --format inline
```

Compare layer digests alongside reconstructed Dockerfile instructions:

```shell
dredge image compare layers mcr.microsoft.com/dotnet/runtime:10.0.0 mcr.microsoft.com/dotnet/runtime:10.0.1 \
  --os linux --arch amd64 \
  --history
```

## Diff extracted files in an external tool

`image compare files` extracts both images to temporary directories and opens
your configured directory-diff tool, such as Meld or Beyond Compare.

1. Configure `fileCompareTool.exePath` and `fileCompareTool.args` once (see
   [Configure the file comparison tool](settings.md#configure-the-file-comparison-tool)):

   ```shell
   dredge settings set fileCompareTool.exePath meld
   dredge settings set fileCompareTool.args "\"{0}\" \"{1}\""
   ```

2. Compare two images:

   ```shell
   dredge image compare files alpine:3.21 alpine:3.22 --os linux --arch amd64
   ```

3. Optionally pass `--base-layer-index` and `--target-layer-index` to inspect
   changes introduced by a single layer within one image:

   ```shell
   dredge image compare files myrepo/app:1.1 myrepo/app:1.1 \
     --base-layer-index 2 --target-layer-index 3 \
     --os linux --arch amd64
   ```

4. Optionally, after closing your diff viewer, remove staged comparison
   directories with:

   ```shell
   dredge settings clear-cache
   ```

If preparing the comparison fails or the diff tool cannot start, Dredge
removes that run's temporary directory automatically. After a successful
launch, it keeps the directory until you run `dredge settings clear-cache`.

## Registry vs Docker Engine (`docker://`) differences

You can compare two registry images, two `docker://` images, or a registry
image against a `docker://` image (`dredge image compare semantic app:prod docker://app:dev`).
When either side uses `docker://`:

- **Layer identity:** `compare layers` and `compare semantic` compare
  uncompressed layer diff IDs rather than compressed registry blob digests, and
  note this on `stderr`.
- **Compressed sizes:** Original compressed layer sizes and registry download
  estimates are unavailable for `docker://` images (`null` in JSON output).
- **Manifest metadata:** `compare metadata` compares image configuration and
  history only, because original registry manifest annotations and multi-arch
  indexes are not stored by Docker Engine.
- **Windows daemon images:** `compare files` is not supported for Windows
  `docker://` images, and `compare semantic` omits package inventory on Windows.
  See [Command and platform support](image-sources.md#command-and-platform-support).
