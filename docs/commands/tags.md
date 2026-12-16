# Tag commands

List and delete tags in a container registry repository.

| Subcommand | Description |
| --- | --- |
| [`list`](#list) | List tags in a repository |
| [`delete`](#delete) | Delete a single tag association without deleting its manifest |

## List

Lists tags in `<repository>`. Pass a repository reference only (such as
`ubuntu` or `mcr.microsoft.com/dotnet/runtime`); `:tag` and `@digest`
qualifiers are rejected.

See [Save command output](../README.md#save-command-output) for file options.

```shell
dredge tag list <repository> [--limit <count>] [--format <json|text>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--limit <count>` | Collect at most `<count>` tags (`> 0`) before sorting and printing |
| `--format <json\|text>` | Output format: `json` array (default) or newline-delimited `text` |

By default, Dredge lists all tags. `--limit <count>` restricts the results to
at most that many tags, sorted for display.

Example:

```shell
dredge tag list ubuntu --limit 5
```

Output:

```json
[
  "10.04",
  "12.04",
  "12.04.5",
  "12.10",
  "13.04"
]
```

## Delete

Deletes one tag association while leaving the referenced manifest (or manifest
list), child manifests, blobs, and other tags intact. To delete the manifest
and every tag pointing to it, use [`dredge manifest delete`](manifests.md#delete).

Tag deletion is optional in the OCI Distribution Specification. Your registry
must support tag deletion and grant delete permission to your credentials.
Dredge reports unsupported or disabled tag deletion as an error and **never
falls back to deleting the manifest**. See
[Deletion permissions](../authentication.md#deletion-permissions).

```shell
dredge tag delete <image>:<tag> [--yes|-y]
```

| Option | Description |
| --- | --- |
| `--yes`, `-y` | Skip the interactive confirmation prompt; required when `stdin` is redirected |

Keep these rules in mind:

- **Explicit `:tag` required:** Include `:latest` explicitly when deleting
  `latest`. Bare repository names and `@digest` references are rejected.
- **Interactive confirmation:** Without `--yes`, Dredge prints the target tag
  to `stderr` and prompts `[y/N]` (default `No`). Declining exits with `1`.
- **Non-interactive execution:** Pass `--yes` in scripts or when `stdin` is
  redirected; piped confirmation is not accepted.
- **Storage cleanup:** Removing a tag does not immediately reclaim storage;
  registries remove unreferenced blobs according to their own retention and
  garbage-collection policies.

Example:

```shell
dredge tag delete registry.example.com/team/app:old --yes
```

Output:

```text
Deleted tag 'registry.example.com/team/app:old'.
```
