# Exit codes and error output

Dredge uses process exit codes to distinguish successful execution, operational
failures, and completed checks or comparisons that detected differences.

## Exit code summary

| Exit code | Meaning |
| ---: | --- |
| `0` | Command succeeded. For `image compare semantic`, all requested scopes have complete coverage and are equal; for `image compare layers`, layers match; for `referrer check`, all required artifact types exist. |
| `1` | Command failed (invalid arguments, network/registry/daemon error, canceled operation, or timeout), declined deletion confirmation, or incomplete semantic comparison coverage (`image compare semantic`, or `image compare report --incomplete fail`). |
| `2` | Comparison or check completed and found differences or missing required referrers. |

## Commands with specialized exit codes

| Command | `0` | `1` | `2` |
| --- | --- | --- | --- |
| [`image compare semantic`](commands/images.md#compare-semantic) | Complete coverage and no differences in requested scopes | Execution error, or incomplete coverage in any requested scope (takes precedence over `2`) | Complete coverage and at least one difference in requested scopes |
| [`image compare report`](commands/images.md#compare-report) | Report rendered with complete coverage (equal or different), or incomplete coverage with `--incomplete warn` | Invalid input, I/O error, or incomplete coverage with `--incomplete fail` (default) | Never returned |
| [`image compare layers`](commands/images.md#compare-layers) | Layer lists are equal | Execution error | Layer lists differ |
| [`image compare metadata`](commands/images.md#compare-metadata) | Comparison completed (whether metadata is equal or different) | Execution error | Never returned |
| [`referrer check`](commands/referrers.md#check) | Every `--artifact-type` value is present on the subject | Execution error | One or more required artifact types are missing |
| [`manifest delete`](commands/manifests.md#delete), [`tag delete`](commands/tags.md#delete) | Deletion succeeded | Execution error, missing `--yes` with redirected `stdin`, or user declined confirmation | Never returned |

## Error output format

By default, Dredge writes human-readable error messages to standard error
(`stderr`). When a registry returns `UNAUTHORIZED`, Dredge hints to run
`docker login` for that registry.

When you pass `--output json` to a command whose `--output` option selects a
rendering format (such as `image ls`, `image compare semantic`,
`image compare metadata`, `image compare layers`, `referrer check`,
`referrer inspect`, `repo list`, or `tag list`), Dredge writes errors to
`stderr` as a single-line JSON object:

```json
{"error":{"code":"MANIFEST_UNKNOWN","message":"manifest unknown"}}
```

`code` contains the OCI registry error code when the failure came from a
registry response, and is omitted for local validation, filesystem, or timeout
errors:

```json
{"error":{"message":"The operation timed out after 30 minute(s)."}}
```

Note that [`referrer get --output <file>`](commands/referrers.md#get) sets an
output file path rather than a rendering format, so its errors remain plain
text on `stderr`.
