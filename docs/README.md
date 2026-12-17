# Dredge documentation

Start with installation and authentication if you are setting up Dredge for the
first time. Use the task guides for exploration, image comparison, and platform
or cache configuration, and use the command reference for exact CLI syntax,
options, output formats, and exit codes.

## Get started and configure

- [Install Dredge](installation.md): install release binaries, the
  .NET global tool, or the container image, and verify release checksums.
- [Authenticate with registries](authentication.md): configure tokens, basic
  credentials, or `docker login` helpers, and understand deletion permissions.
- [Image sources and Docker Engine](image-sources.md): reference registry and
  `docker://` images, configure Docker contexts or endpoints, and check Windows
  image support.
- [Resolve multi-architecture images](platform-resolution.md): select an OS,
  architecture, and OS version with CLI flags or saved defaults.
- [Configure persistent settings](settings.md): manage `settings.json`, the
  shared layer cache, external diff tools, and explorer preferences.

## Explore and compare images

- [Explore images and generate HTML reports](image-explorer.md): navigate the
  interactive terminal explorer, search paths, inspect packages, and export
  standalone HTML reports.
- [Compare container images](comparing-images.md): choose the right comparison
  mode (`semantic`, `report`, `metadata`, `layers`, or `files`) for local
  debugging or CI pipelines.

## Command reference

- [`dredge image`](commands/images.md): inspect filesystems, image configs, OS
  metadata, reconstructed Dockerfiles, saved layers, Explorer, and comparisons.
- [`dredge manifest`](commands/manifests.md): fetch, inspect, resolve digests,
  and delete manifests or manifest lists.
- [`dredge referrer`](commands/referrers.md): list OCI referrers, check
  required artifact types, and download artifact payloads.
- [`dredge repo`](commands/repositories.md): list repositories in a registry
  catalog.
- [`dredge tag`](commands/tags.md): list and delete repository tags.
- [`dredge settings`](commands/settings.md): read, update, and open persistent
  settings, or clear the layer cache.
- [Exit codes and error output](exit-codes.md): interpret exit codes (`0`, `1`,
  `2`) and `--format json` structured errors on `stderr`.

### Save command output

Use `--format` to choose a representation when a command offers more than one,
and `--output-file <path>` to save a single result where that option is listed.
Omit `--output-file` or pass `--output-file -` to write the result to standard
output. Dredge writes to a temporary file first and replaces an existing
destination only if you pass `--force`.

The terminal image explorer and `image compare files` do not take a file
destination. `image extract` and `image save-layers` take a positional
destination instead.

## Upgrade and maintain

- [Migration guides](migrations/README.md): upgrade across breaking changes in
  major releases.
- [Contributing guide](../CONTRIBUTING.md): build, test, label pull requests,
  and write breaking-change fragments.
