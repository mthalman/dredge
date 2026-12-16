# Repository commands

Query repository names from registries that expose the `/v2/_catalog` endpoint.

| Subcommand | Description |
| --- | --- |
| [`list`](#list) | List repositories in a registry catalog |

## List

Lists repositories in `<registry>`. Docker Hub does not implement the OCI
`/v2/_catalog` endpoint and is not supported by this command.

See [Save command output](../README.md#save-command-output) for file options.

```shell
dredge repo list <registry> [--limit <count>] [--format <json|text>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--limit <count>` | Collect at most `<count>` repositories (`> 0`) before sorting and printing |
| `--format <json\|text>` | Output format: `json` array (default) or newline-delimited `text` |

By default, Dredge lists all repositories. `--limit <count>` restricts the
results to at most that many repositories, sorted for display.

Example:

```shell
dredge repo list mcr.microsoft.com --limit 5
```

Output:

```json
[
  "acc/samples/acc-perl",
  "acc/samples/attestation-inproc",
  "acc/samples/attestation-outproc",
  "acc/samples/attested-tls-inproc",
  "acc/samples/attested-tls-outproc"
]
```
