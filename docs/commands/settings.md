# Settings commands

Inspect and update persistent configuration in [`settings.json`](../settings.md)
and manage the local layer cache.

| Subcommand | Description |
| --- | --- |
| [`open`](#open) | Open `settings.json` in its associated application |
| [`get`](#get) | Print the current value of one setting |
| [`set`](#set) | Update the value of one setting |
| [`clear-cache`](#clear-cache) | Delete cached layer data and staged comparison directories |

## Open

Opens [`settings.json`](../settings.md) in the program associated with JSON
files on your operating system. If Dredge cannot start that program, it prints
the path to `settings.json`.

```shell
dredge settings open
```

## Get

Prints the value of `<setting>` using case-sensitive dot notation. See
[Available settings](../settings.md#available-settings) for all supported keys.

```shell
dredge settings get <setting>
```

Example:

```shell
dredge settings get operations.timeout
```

Output:

```text
00:30:00
```

## Set

Writes `<value>` to `<setting>` in `settings.json` using case-sensitive dot
notation. Pass `""` to clear a string setting.

```shell
dredge settings set <setting> <value>
```

Example:

```shell
dredge settings set platform.os linux
```

## Clear cache

Deletes compressed layer blobs, filesystem indexes, and merged views from the
configured [persistent layer cache](../settings.md#configure-the-layer-cache),
along with legacy extracted-layer cache data and staged inputs created by
[`image compare files`](images.md#compare-files). `settings.json` and unrelated
files are left untouched.

Close any open external diff viewers and let active Dredge commands finish
before running `clear-cache`:

```shell
dredge settings clear-cache
```

`clear-cache` prints the total bytes removed. Blobs or staging files currently
locked by another running Dredge process are skipped with a diagnostic on
`stderr` (re-run `clear-cache` once that process exits). Small lock coordination
files and the root cache directory remain in place. Do not run `clear-cache`
while Dredge versions earlier than 7.0 are running, as pre-7.0 builds do not
use the same cache lock files.
