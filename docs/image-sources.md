# Image sources and Docker Engine

Dredge `image` subcommands (except `image compare report`) inspect images from
either a container registry HTTP API or a Docker Engine daemon. Commands under
`manifest`, `referrer`, `repo`, and `tag` always operate on container
registries directly and do not accept `docker://` or `registry://` prefixes.

## Image source prefixes

Select an image source explicitly or implicitly on `dredge image` commands:

| Reference | Source |
| --- | --- |
| `alpine:latest` | Container registry (implicit default) |
| `registry://alpine:latest` | Container registry (explicit) |
| `docker://myimage:dev` | Docker Engine image by repository and tag |
| `docker://sha256:<64-hex-chars>` | Docker Engine image by full image ID |

`docker://` inspects images already present in the selected Docker Engine. It
does not pull missing images. Because a registry and a daemon can hold
different images under the same tag, Dredge never falls back from one source to
the other.

## Image reference syntax

Registry image references use the form
`[<registry>/]<repository>[:<tag>|@<digest>]`:

- **Default registry:** Omitting `<registry>` selects Docker Hub
  (`registry-1.docker.io`). Single-segment Docker Hub names such as `alpine`
  expand to `library/alpine`.
- **Registry host detection:** The first `/`-delimited segment is parsed as a
  registry host when it contains `.` or `:`, equals `localhost`, starts with
  `[` (bracketed IPv6), or contains an uppercase ASCII letter.
- **Local registries vs Docker Hub `localhost`:** `localhost/<repo>` and
  `localhost:<port>/<repo>` target a local registry. To target a repository in
  Docker Hub's `localhost` namespace, specify Docker Hub explicitly:
  `registry-1.docker.io/localhost/<repo>`.
- **Tags and digests:** Omitting both `:tag` and `@digest` defaults to
  `:latest`, except on [`tag list`](commands/tags.md#list) (which accepts
  repository names only) and [`manifest delete`](commands/manifests.md#delete)
  (which requires an explicit `:tag` or `@digest`).
- **Validation rules:** Do not include `http://` or `https://` URL schemes in
  image references, and do not combine `:tag` and `@digest` in one reference.
  `sha256` digests require 64 lowercase hexadecimal characters (`sha512`
  requires 128).

## Docker connections

Dredge connects to Docker Engine through its HTTP API client without requiring
the `docker` CLI. Pass `--docker-context <name>` or `--docker-host <endpoint>`
to any `dredge image` subcommand (except `image compare report`). The two
options are mutually exclusive and apply to every `docker://` operand in the
command.

Dredge resolves the Docker Engine connection in this order:

1. `--docker-context <name>` or `--docker-host <endpoint>`.
2. The `DOCKER_CONTEXT` environment variable.
3. The `DOCKER_HOST` environment variable.
4. `currentContext` in `$DOCKER_CONFIG/config.json` (or `~/.docker/config.json`
   when `DOCKER_CONFIG` is unset).
5. The platform default: `unix:///var/run/docker.sock` on Linux and macOS, or
   `npipe://./pipe/docker_engine` on Windows.

Passing `--docker-context default` selects the platform default endpoint,
ignoring `DOCKER_HOST`.

### Supported endpoints and TLS restrictions

Supported endpoint schemes are:

- `unix:///<absolute-socket-path>`
- `npipe://./pipe/<pipe-name>` (Windows hosts only)
- `http://<host>[:<port>]`
- `tcp://<host>[:<port>]` (treated as `http://`, defaulting to port `2375`)

SSH contexts (`ssh://`), HTTPS endpoints (`https://`), and Docker TLS or
certificate settings are not supported. Dredge rejects `https://` endpoints,
contexts containing TLS material or `SkipTLSVerify=true`, and any nonempty
`DOCKER_TLS_VERIFY`, `DOCKER_TLS`, or `DOCKER_CERT_PATH` environment variable,
even when `--docker-context` or `--docker-host` is set explicitly. Dredge never
disables TLS, downgrades HTTPS to HTTP, or falls back to another endpoint. To
reach a remote daemon securely, forward its socket over a separately secured
local tunnel and point `--docker-host` at the local socket or HTTP port.

## Command and platform support

Support across `dredge image` commands depends on the image source and image
OS:

| Commands | Registry | Linux daemon (`docker://`) | Windows daemon (`docker://`) |
| --- | --- | --- | --- |
| `inspect`, `dockerfile` | Supported | Supported | Supported |
| `os` | Supported (Linux and Windows) | Supported | Metadata match; fails if OS cannot be identified |
| `compare semantic` | Supported | Supported (including mixed registry/daemon pairs; compressed sizes and download estimates unavailable for daemon side) | Supported filesystem subset; package inventory unavailable |
| `compare metadata`, `compare layers` | Supported | Supported (including mixed pairs) | Supported without filesystem analysis |
| `explore`, `ls`, `cat`, `extract` | Supported (Linux and Windows) | Supported | Supported with [Windows filesystem limitations](#windows-filesystem-support) |
| `compare files` | Supported | Supported | Not supported |
| `save-layers` | Supported | Supported | Not supported |

For Windows images (both registry and `docker://`), `image os` and
`image dockerfile` query `mcr.microsoft.com` to match base layers or base
manifest diff IDs against official Windows base image repositories.

## Windows filesystem support

Windows container paths are case-insensitive in Dredge. You can pass paths as
`C:\Windows\System32`, `Windows\System32`, or `/Windows/System32`; output paths
are normalized relative to the image root.

Keep these constraints in mind when inspecting or extracting Windows images:

- **Layer format:** Supported Windows images use gzip-compressed tar layers.
  Other layer formats return an error.
- **Filesystem scope only:** Dredge inspects file entries under the container
  filesystem root (`Files/`). Registry hives (`Hives/*`), VM state, Windows
  installer databases, and full Windows security descriptors (ACLs) are not
  evaluated as installed packages or effective permissions. Reported sizes
  reflect supported file contents rather than full expanded disk usage.
- **Content-only extraction:** `image extract` (and extraction in
  `image explore`) exports regular files and directories, preserves available
  modification timestamps, and copies hard-linked file contents. It does not
  restore ACLs, alternate data streams, or Windows reparse points. Subtrees
  containing symbolic links, junctions, or unsupported entries are rejected
  before any output is written.
