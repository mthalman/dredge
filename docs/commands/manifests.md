# Manifest commands

Query, resolve, and delete container manifests and manifest lists from a
registry. `dredge manifest` commands operate on registry references only and do
not accept `docker://` prefixes.

See [Save command output](../README.md#save-command-output) for file options.

| Subcommand | Description |
| --- | --- |
| [`get`](#get) | Print the raw manifest or manifest list JSON |
| [`digest`](#digest) | Print the top-level content digest of a manifest or manifest list |
| [`resolve`](#resolve) | Resolve a manifest list to a platform-specific `<repo>@<digest>` reference |
| [`delete`](#delete) | Delete a manifest and untag every tag pointing to its digest |

## Get

Prints the raw JSON manifest or manifest list for `<image>` (omitting a tag or
digest defaults to `:latest`).

```shell
dredge manifest get <image> [--output-file <path>] [--force]
```

Example:

```shell
dredge manifest get ubuntu:22.04
```

Output (abbreviated):

```json
{
  "manifests": [
    {
      "mediaType": "application/vnd.docker.distribution.manifest.v2+json",
      "size": 529,
      "digest": "sha256:817cfe4672284dcbfee885b1a66094fd907630d610cab329114d036716be49ba",
      "platform": {
        "architecture": "amd64",
        "os": "linux",
        "os.version": null,
        "os.features": [],
        "variant": null,
        "features": []
      }
    }
  ],
  "mediaType": "application/vnd.docker.distribution.manifest.list.v2+json",
  "schemaVersion": 2
}
```

## Digest

Prints the registry content digest (`Docker-Content-Digest`) of `<image>`
without resolving child manifests of a manifest list.

```shell
dredge manifest digest <image> [--output-file <path>] [--force]
```

Example:

```shell
dredge manifest digest ubuntu:22.04
```

Output:

```text
sha256:4b1d0c4a2d2aaf63b37111f34eb9fa89fa1bf53dd6e4ca954d47caebca4005c2
```

## Resolve

Resolves a manifest list or image index to a single platform's digest-qualified
image reference using [platform resolution](../platform-resolution.md).

```shell
dredge manifest resolve <image> [--os <os>] [--arch <arch>] [--os-version <version>] [--output-file <path>] [--force]
```

Example:

```shell
dredge manifest resolve ubuntu:22.04 --os linux --arch amd64
```

Output:

```text
library/ubuntu@sha256:817cfe4672284dcbfee885b1a66094fd907630d610cab329114d036716be49ba
```

## Delete

Deletes a manifest by digest (or resolves an explicit `:tag` to its digest and
deletes that manifest). **Every tag in the repository pointing to the deleted
manifest digest stops resolving**, not just the tag passed on the command line.
To remove a single tag association without deleting the manifest, use
[`dredge tag delete`](tags.md#delete).

Your registry must enable manifest deletion and grant delete permission to your
credentials; see [Deletion permissions](../authentication.md#deletion-permissions).

```shell
dredge manifest delete <image>:<tag> [--yes|-y]
dredge manifest delete <image>@<digest> [--yes|-y]
```

| Option | Description |
| --- | --- |
| `--yes`, `-y` | Skip the interactive confirmation prompt; required when `stdin` is redirected |

Keep these confirmation and validation rules in mind:

- **Explicit `:tag` or `@digest` required:** Bare repository names do not
  default to `:latest`.
- **Interactive confirmation:** Without `--yes`, Dredge fetches the top-level
  manifest, prints its resolved digest and impact warning to `stderr`, and
  prompts `[y/N]` (default `No`). Dredge deletes that exact confirmed digest
  even if the tag moves while you answer. Declining exits with `1`.
- **Non-interactive execution:** When `stdin` is redirected, piped input is not
  accepted as confirmation; pass `--yes`.

Prompt before deleting a tag's manifest:

```shell
dredge manifest delete registry.example.com/team/app:old
```

Delete a manifest by digest without prompting:

```shell
dredge manifest delete registry.example.com/team/app@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef --yes
```

Output:

```text
Deleted manifest 'registry.example.com/team/app@sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef'.
```

### Manifest lists and storage cleanup

`manifest delete` does not filter by platform or consult saved `platform.*`
settings. Targeting a Docker manifest list or OCI image index deletes that
index document as a whole, leaving child platform manifests, config blobs,
layers, and referrers untouched (though Dredge updates fallback referrers tags
when deleting a subject-bearing manifest).

Deleting a child platform digest directly can break any image index that still
references it. Reclaiming physical blob storage depends on the registry's
retention rules and garbage collector.
