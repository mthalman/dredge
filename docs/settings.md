# Configure persistent settings

Dredge stores persistent settings in `settings.json` and creates the file with
default values the first time a command reads or updates settings.

Default `settings.json` locations by operating system:

- **Windows:** `%LOCALAPPDATA%\Valleysoft.Dredge\settings.json`
- **Linux:** `$HOME/.local/share/Valleysoft.Dredge/settings.json` (or under
  `$XDG_DATA_HOME` when set)
- **macOS:** `$HOME/Library/Application Support/Valleysoft.Dredge/settings.json`

Run [`dredge settings open`](commands/settings.md#open) to open `settings.json`
in your default editor; if no associated application can be started, Dredge
prints the file path instead. Use [`dredge settings get`](commands/settings.md#get)
and [`dredge settings set`](commands/settings.md#set) to read or update
individual values from the CLI.

## Available settings

Setting names use case-sensitive dot notation:

| Setting | Default | Purpose |
| --- | --- | --- |
| `fileCompareTool.exePath` | `""` | Executable launched by [`image compare files`](commands/images.md#compare-files) |
| `fileCompareTool.args` | `""` | Arguments passed to `fileCompareTool.exePath` (`{0}` = base dir, `{1}` = target dir) |
| `operations.timeout` | `"00:30:00"` | Maximum duration of a command, except interactive `image explore` |
| `platform.os` | `""` | Default OS filter for [platform resolution](platform-resolution.md) |
| `platform.osVersion` | `""` | Default OS version filter for platform resolution |
| `platform.arch` | `""` | Default CPU architecture filter for platform resolution |
| `cache.path` | `""` | Custom layer cache directory; empty uses the OS default |
| `cache.maxBytes` | `"5368709120"` | Maximum retained cache bytes (5 GiB); `"0"` disables post-run retention |
| `explore.theme` | `"dark"` | Explorer color theme: `"dark"` or `"light"` |
| `explore.mouse` | `"true"` | Enable mouse input in `image explore`: `"true"` or `"false"` |
| `explore.viewer.exePath` | `""` | External text viewer for selected files in `image explore`; empty uses `less` on Unix or `cmd.exe` (`more`) on Windows |
| `explore.viewer.args` | `"\"{0}\""` | Arguments passed to the viewer (`{0}` = staged temporary file path) |
| `explore.viewer.terminal` | `"false"` | Set to `"true"` when a custom `explore.viewer.exePath` runs inside the current terminal |

### Timeout rules

`operations.timeout` accepts a .NET `TimeSpan` string (`hh:mm:ss` or
`d.hh:mm:ss`). Set it to `""`, `"null"`, `"00:00:00"`, or a negative `TimeSpan`
to disable the timeout. Positive values cannot exceed `TimeSpan.FromMilliseconds(int.MaxValue)`
(approximately 24.85 days). `image explore` does not enforce
`operations.timeout` for interactive exploration (`--output tui`) or HTML report
generation (`--output html`).

### Explorer text viewer rules

When `explore.viewer.exePath` is empty, opening selected text in
[`image explore`](image-explorer.md) runs `less -X "<file>"` on Linux and macOS
or `cmd.exe /d /s /c "more < "<file>""` on Windows in the current terminal.
When you configure a custom viewer, set `explore.viewer.terminal` to `"true"`
for terminal pagers/editors (such as `less`, `bat`, or `vim`) so Dredge
suspends the TUI until the process exits, or keep `"false"` for GUI editors
(such as `code`) that open a separate window.

## Configure the layer cache

`explore`, `ls`, `cat`, `extract`, `save-layers`, `compare semantic`,
`compare files`, and Linux `os` share a persistent on-disk cache of verified
layer blobs, filesystem indexes, and merged views across runs and concurrent
processes. Corrupt or incompatible cache entries are rebuilt automatically and
reported on `stderr`.

Default cache root locations:

| Operating system | Default cache root |
| --- | --- |
| Windows | `%LOCALAPPDATA%\Valleysoft.Dredge\cache` |
| Linux | `$XDG_CACHE_HOME/Valleysoft.Dredge` (when `XDG_CACHE_HOME` is an absolute path), otherwise `$HOME/.cache/Valleysoft.Dredge` |
| macOS | `$HOME/Library/Caches/Valleysoft.Dredge` |

Set `DREDGE_CACHE_DIR` to override `cache.path` for the current environment
(such as CI runners). To persist a custom directory and size limit:

```shell
dredge settings set cache.path /home/me/dredge-cache
dredge settings set cache.maxBytes 1073741824
```

Keep these security and storage rules in mind:

- **Private permissions:** Cached blobs and extraction scratch directories can
  contain sensitive files from private images. Dredge creates cache directories
  restricted to the current user (`0700` on Unix, current-user ACL on Windows)
  and rejects existing directories with broader permissions. Place the cache on
  a local filesystem supporting file locking and atomic renames, and do not
  share it across users or upload it as a public CI artifact.
- **Eviction and active disk use:** `cache.maxBytes` must be a nonnegative
  integer byte count. Dredge trims least-recently-used blobs before indexes and
  merged views when publishing entries or releasing leases. Active downloads,
  leased blobs, small lock files, and `image compare files` directories are not
  counted against `cache.maxBytes`, so peak disk usage during a command can
  exceed the retained limit.
- **Disabling retention (`0`):** Setting `cache.maxBytes` to `0` removes
  retained cache entries when each command finishes, while still avoiding
  duplicate layer downloads within a single invocation.
- **Clearing and network access:** Run
  [`dredge settings clear-cache`](commands/settings.md#clear-cache) to remove
  cached entries and staged `compare files` directories. Changing `cache.path`
  does not move or delete files at the previous path. Registry commands still
  contact the registry to resolve tags, manifests, and image configs even when
  layers are cached; Windows `image os` and `image dockerfile` also contact
  `mcr.microsoft.com` to identify Windows base images.

## Configure the file comparison tool

[`dredge image compare files`](commands/images.md#compare-files) requires both
`fileCompareTool.exePath` and `fileCompareTool.args`. Use `{0}` for the
extracted base directory and `{1}` for the extracted target directory, adding
quotes around placeholders if your diff tool expects quoted paths.

For example, configure Meld when it is available on `PATH`:

```shell
dredge settings set fileCompareTool.exePath meld
dredge settings set fileCompareTool.args "\"{0}\" \"{1}\""
```

## Settings file schema

```json
{
  "fileCompareTool": {
    "exePath": "<string>",
    "args": "<string>"
  },
  "operations": {
    "timeout": "00:30:00"
  },
  "platform": {
    "os": "<string>",
    "osVersion": "<string>",
    "arch": "<string>"
  },
  "cache": {
    "path": "<string>",
    "maxBytes": "5368709120"
  },
  "explore": {
    "theme": "dark",
    "mouse": "true",
    "viewer": {
      "exePath": "",
      "args": "\"{0}\"",
      "terminal": "false"
    }
  }
}
```
