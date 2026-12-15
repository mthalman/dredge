# Resolve multi-architecture images

A container tag often points to a Docker manifest list or OCI image index that
lists images for multiple operating systems and CPU architectures. Commands
that inspect or compare a single image must narrow a manifest list to one
platform-specific image manifest.

Non-interactive commands require the filter to match **exactly one** manifest.
If zero or multiple manifests match, Dredge exits with `1` and suggests running
`dredge manifest get <image>` to inspect the available platforms.

In interactive terminal mode (`--output tui`), [`dredge image explore`](image-explorer.md)
opens a platform picker when multiple manifests match. When comparing Windows
registry images inside the explorer, Dredge also lets you select a compatible
target OS version if an exact OS-version match is unavailable; see
[Compare another image](image-explorer.md#compare-another-image).

## Commands that resolve platforms

Platform resolution applies to:

- [`dredge manifest resolve`](commands/manifests.md#resolve)
- Every [`dredge image`](commands/images.md) subcommand **except**
  [`dredge image compare report`](commands/images.md#compare-report) (which
  renders saved semantic comparison JSON offline)

`manifest get`, `manifest digest`, and `manifest delete` operate on the
top-level manifest or manifest list directly without platform filtering.

## Select a platform on the command line

Pass any combination of platform options needed to leave one matching manifest:

- `--os <os>`: Operating system, such as `linux` or `windows`.
- `--arch <arch>`: CPU architecture, such as `amd64`, `arm64`, or `arm`.
- `--os-version <version>`: Operating system version, such as
  `10.0.20348.1129` for Windows images.

For example, resolve `alpine:latest` to its Linux `amd64` digest:

```shell
dredge manifest resolve alpine:latest --os linux --arch amd64
```

### Docker Engine (`docker://`) platform checks

For [`docker://` image sources](image-sources.md), Docker Engine exposes a
single local image configuration rather than selectable manifest-list entries.
Dredge verifies that the daemon image's OS, architecture, and OS version match
any requested platform options or saved `platform.*` settings. If they do not
match, pass a local image tag or `docker://sha256:<id>` built for the target
platform, or override saved platform settings on the command line.

## Set default platform values

Save frequently used platform filters in [`settings.json`](settings.md) so you
do not need to repeat `--os` and `--arch` on every command:

```shell
dredge settings set platform.os linux
dredge settings set platform.arch amd64
```

Those commands write the `platform` section of `settings.json`:

```json
{
  "platform": {
    "os": "linux",
    "osVersion": "",
    "arch": "amd64"
  }
}
```

## Precedence and clearing a saved filter

For each field (`os`, `osVersion`, `arch`), Dredge resolves values in this
order:

1. The CLI option (`--os`, `--os-version`, `--arch`).
2. The saved setting (`platform.os`, `platform.osVersion`, `platform.arch`).
3. Unfiltered when both are empty.

Pass an empty string on the command line (for example, `--os-version=""`) to
ignore a saved setting for a single invocation without editing `settings.json`:

```shell
dredge image inspect docker://myimage:dev --os linux --arch amd64 --os-version=""
```
