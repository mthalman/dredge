# Authenticate with registries

For each container registry request, Dredge resolves credentials in priority
order:

1. `DREDGE_TOKEN` environment variable (bearer or OAuth access token).
2. `DREDGE_USERNAME` and `DREDGE_PASSWORD` environment variables (used only
   when both variables are set).
3. Credentials stored by `docker login` in your Docker config or configured
   credential helper.
4. Anonymous requests when none of the sources above provide credentials.

When `DREDGE_TOKEN` is set, Dredge ignores `DREDGE_USERNAME`,
`DREDGE_PASSWORD`, and saved Docker credentials for every registry contacted
during that command.

## Use an access token

Set `DREDGE_TOKEN` in the shell where you run Dredge. Replace `<token>` with
a bearer or OAuth access token issued by your registry:

```shell
export DREDGE_TOKEN="<token>"
dredge manifest get myregistry.azurecr.io/myimage:latest
```

In PowerShell:

```powershell
$env:DREDGE_TOKEN = "<token>"
dredge manifest get myregistry.azurecr.io/myimage:latest
```

## Use a username and password

Set both `DREDGE_USERNAME` and `DREDGE_PASSWORD` in the shell where you run
Dredge:

```shell
export DREDGE_USERNAME="<username>"
export DREDGE_PASSWORD="<password>"
dredge manifest get myregistry.example.com/myimage:latest
```

In PowerShell:

```powershell
$env:DREDGE_USERNAME = "<username>"
$env:DREDGE_PASSWORD = "<password>"
dredge manifest get myregistry.example.com/myimage:latest
```

## Use saved Docker credentials

Sign in once with `docker login`, then run Dredge against that registry:

```shell
docker login myregistry.azurecr.io
dredge manifest get myregistry.azurecr.io/myimage:latest
```

Dredge reads credentials from Docker's `config.json` and any configured
credential helper (`credsStore` or `credHelpers`). Docker Engine does not need
to keep running after you sign in.

## Deletion permissions

[`tag delete`](commands/tags.md#delete) and
[`manifest delete`](commands/manifests.md#delete) use the same credential
precedence as read operations, with additional registry requirements:

- **Delete scope and registry configuration:** Pull access does not grant
  delete access. Your token or account must hold delete permission, and the
  registry must enable its deletion API.
- **Optional tag deletion API:** Tag deletion is optional in the OCI
  Distribution Specification. Some registries allow manifest deletion while
  rejecting tag deletion; Dredge reports the error and never substitutes
  manifest deletion automatically.
- **Direct digest deletion with `--yes`:** Passing an explicit `@<digest>` with
  `--yes` sends the delete request without a separate manifest read first.
- **Referrers fallback index updates:** Deleting a manifest that declares a
  `subject` on a registry without native OCI 1.1 referrers API support updates
  the fallback referrers tag index, which can require push permission. If that
  fallback update fails after the manifest is deleted, Dredge reports the
  error and exits with `1`.
