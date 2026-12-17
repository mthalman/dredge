# Referrer commands

List, verify, inspect, and download OCI artifacts (such as signatures, SBOMs,
and attestations) attached to a manifest through the
[OCI Referrers API](https://github.com/opencontainers/distribution-spec/blob/main/spec.md#listing-referrers).

| Subcommand | Description |
| --- | --- |
| [`list`](#list) | List referrer descriptors attached to a manifest as an OCI image index |
| [`check`](#check) | Verify that required referrer artifact types exist on a manifest |
| [`inspect`](#inspect) | Show metadata and payload details for one referrer artifact |
| [`get`](#get) | Stream or save a referrer artifact payload |

## List

Prints an OCI image index JSON document listing the referrers attached to
`<image>`.

```shell
dredge referrer list <image> [--artifact-type <type>] [--limit <count>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--artifact-type <type>` | Filter referrers by exact artifact media type |
| `--limit <count>` | Return at most `<count>` referrers (`> 0`) |

By default, Dredge lists all referrers. `--limit` restricts the results to at
most the requested number.

Example:

```shell
dredge referrer list mcr.microsoft.com/dotnet/core/sdk:latest
```

Output:

```json
{
  "manifests": [
    {
      "mediaType": "application/vnd.oci.image.manifest.v1+json",
      "digest": "sha256:551e9aa2046071e51b1611a7e85f85af3d2cc6841935cc176a931de4194ecdc1",
      "size": 788,
      "urls": [],
      "annotations": {
        "org.opencontainers.image.created": "2024-08-13T14:20:19Z",
        "vnd.microsoft.artifact.lifecycle.end-of-life.date": "2022-12-13"
      },
      "artifactType": "application/vnd.microsoft.artifact.lifecycle"
    }
  ],
  "annotations": {},
  "schemaVersion": 2,
  "mediaType": "application/vnd.oci.image.index.v1+json"
}
```

## Check

Resolves `<image>` to its manifest digest, scans all referrer pages, and checks
whether every required `--artifact-type` is present. Matching is exact and
case-sensitive. `referrer check` verifies descriptor presence only; it does not
cryptographically verify signatures or validate payload contents.

```shell
dredge referrer check <image> --artifact-type <type> [--artifact-type <type> ...] [--format <summary|json>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--artifact-type <type>` | Required artifact media type (repeat for each required type) |
| `--format <summary\|json>` | Render human-readable status lines (`summary`, default) or JSON (`json`) |

| Exit code | Meaning |
| ---: | --- |
| `0` | Every required artifact type is present |
| `1` | Validation, authentication, or registry error |
| `2` | One or more required artifact types are missing |

For exit code `2`, publish the missing artifact with your signing or SBOM
workflow. Its artifact type must exactly match `--artifact-type`, and it must
refer to the manifest digest resolved from `<image>`. Run
`dredge referrer list <image>` to check which artifact types are attached.
`referrer check` reports missing artifacts; it does not create or publish them.
For exit code `1`, check the registry error and credentials. If the registry
requires authentication, run `docker login <registry>` or use another method
in [Authenticate with registries](../authentication.md), then retry.

Summary output example:

```shell
dredge referrer check mcr.microsoft.com/dotnet/sdk:10.0.300 \
  --artifact-type application/vnd.cncf.notary.signature \
  --artifact-type application/spdx+json
```

Output:

```text
PASS application/vnd.cncf.notary.signature
  sha256:ed1eda051b8d154c19e0499ae5dadf3022e1c07f38fef2b6652beaeac2ce5069
FAIL application/spdx+json
```

JSON output example:

```shell
dredge referrer check mcr.microsoft.com/dotnet/sdk:10.0.300 \
  --artifact-type application/vnd.cncf.notary.signature \
  --artifact-type application/spdx+json \
  --format json
```

Output:

```json
{
  "succeeded": false,
  "results": [
    {
      "artifactType": "application/vnd.cncf.notary.signature",
      "found": true,
      "referrers": [
        {
          "mediaType": "application/vnd.oci.image.manifest.v1+json",
          "digest": "sha256:ed1eda051b8d154c19e0499ae5dadf3022e1c07f38fef2b6652beaeac2ce5069",
          "size": 990,
          "urls": [],
          "annotations": {
            "io.cncf.notary.x509chain.thumbprint#S256": "[\"5461c8da6c44fc19706a093ae02cf04548a6c13242ae983d954be429666e6440\",\"9b1894f223d934cbd6575af3c6e1f6096b9221a7da132185f5a5cdc92235b5dc\",\"23ffe2b8bdb9a1711515d4cffda04bc7f793d513c76c243f1020507d8669b7db\"]",
            "org.opencontainers.image.created": "2026-05-20T21:19:22.3944247Z"
          },
          "artifactType": "application/vnd.cncf.notary.signature"
        }
      ]
    },
    {
      "artifactType": "application/spdx+json",
      "found": false,
      "referrers": []
    }
  ]
}
```

## Inspect

Displays manifest metadata and payload descriptors for one referrer artifact
identified by `<artifact-digest>`.

```shell
dredge referrer inspect <image> <artifact-digest> [--format <summary|json>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--format <summary\|json>` | Render formatted text (`summary`, default) or full JSON (`json`) |

Summary output shows artifact metadata and details parsed from recognized
payload formats.

Example:

```shell
dredge referrer inspect \
  mcr.microsoft.com/windows-cssc/python:3.13-windows-ltsc2019 \
  sha256:852619682b24fac4bf675a911d0c0d8b1b64e6cd742873137ad6998000f8a847
```

Output:

```text
Image: mcr.microsoft.com/windows-cssc/python:3.13-windows-ltsc2019
Artifact digest: sha256:852619682b24fac4bf675a911d0c0d8b1b64e6cd742873137ad6998000f8a847
Artifact type: application/vnd.cncf.notary.signature
Manifest media type: application/vnd.oci.image.manifest.v1+json
Subject digest: sha256:6f9f8b9a4fea0766f34c7c93deac4468ea2ed8ad26284b21a6a8ccca13a4ad1d
Config: sha256:44136fa355b3678a1146ad16f7e8649e94fb4fc21fe77e8310c060f61caaff8a (application/vnd.oci.empty.v1+json, 2 bytes)
Annotations:
  io.cncf.notary.x509chain.thumbprint#S256: ["303d73d0e9b4efe97e04bd58ad55423669f2a77c36e44408cc516388afbb18eb","9b1894f223d934cbd6575af3c6e1f6096b9221a7da132185f5a5cdc92235b5dc","23ffe2b8bdb9a1711515d4cffda04bc7f793d513c76c243f1020507d8669b7db"]
  org.opencontainers.image.created: 2026-08-13T09:51:15Z
Payloads:
  [0] sha256:dd27519d8486110d4e3c652fa1807862e8209fd7ae83fa9f8cfdc0effbd449d0
      Media type: application/cose
      Size: 10995 bytes
      Format: Notary signature
      Envelope format: COSE
```

## Get

Downloads a payload blob from `<artifact-digest>` to standard output or a file.

```shell
dredge referrer get <image> <artifact-digest> [--payload <index-or-digest>] [--output-file <path>] [--force]
```

| Option | Description |
| --- | --- |
| `--payload <index-or-digest>` | Zero-based payload index or blob digest (optional when the artifact has a single payload; required when multiple payloads exist) |
| `--output-file <path>` | Write the exact payload bytes to a file, or pass `-` for standard output |
| `--force` | Replace an existing output file |

Use [`referrer inspect`](#inspect) first when an artifact contains multiple
payload blobs. See [Save command output](../README.md#save-command-output) for
destination and overwrite behavior.

Example:

```shell
dredge referrer get registry.example.com/team/app:1.0 \
  sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef \
  --payload 0 \
  --output-file sbom.spdx.json
```
