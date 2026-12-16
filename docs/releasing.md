# Releasing Dredge

Dredge uses [release-automation][installation] to draft release notes
and compile migration guides. A maintainer pushes the prepared `vMAJOR.MINOR.PATCH`
tag to trigger publication. The **Release** workflow validates preparation,
runs the full CI matrix, builds and verifies eight Native AOT executables on the
draft release, pushes `Valleysoft.Dredge` to NuGet, pushes container images to
`ghcr.io/mthalman/dredge`, and publishes the GitHub Release.

## Versioning model

- **Git tag source of truth:** MinVer derives application and NuGet versions
  from `v`-prefixed Git tags without manual version files or build overrides.
  All workflow checkouts fetch full history and tags (`fetch-depth: 0`).
- **Tag and source verification:** The shared `prepare-release` and
  `finalize-release` actions validate the pushed tag and commit SHA against the
  prepared draft release metadata.
- **Container builds:** Docker builds calculate the version through the `MinVer`
  MSBuild target and pass `MinVerVersionOverride` into `src/Dockerfile` because
  the `src` build context excludes `.git`. Pull request container builds use
  MinVer's prerelease version and are never pushed.

## Native AOT release assets

Each standalone executable is compiled with `PublishAot=true` on a runner
matching its target architecture:

| Runtime identifiers | GitHub Actions runner |
| --- | --- |
| `win-x64` | `windows-latest` |
| `win-arm64` | `windows-11-arm` |
| `osx-x64`, `osx-arm64` | `macos-latest` |
| `linux-x64`, `linux-musl-x64` | `ubuntu-24.04` |
| `linux-arm64`, `linux-musl-arm64` | `ubuntu-24.04-arm` |

- **Linux libc baselines:** `linux-x64` and `linux-arm64` inherit their `glibc`
  requirement from `ubuntu-24.04` (documented in [Installation](installation.md)).
  Updating those runner versions changes the minimum `glibc` baseline.
  `linux-musl-*` builds run inside a digest-pinned
  `mcr.microsoft.com/dotnet/sdk:11.0-alpine-aot` container on the native runner
  (updated by a custom Renovate manager).
- **Static output verification:** `.github/scripts/check-native-aot-output.sh`
  verifies that each publish output contains no managed runtime assemblies and
  matches the expected binary format, CPU architecture, and Linux dynamic
  loader. Runtime smoke testing (tracked in [#342](https://github.com/mthalman/dredge/issues/342))
  is separate from this static check.
- **Draft asset verification:** Each `exe` matrix job uploads its binary and
  `.sha256sum` file directly to the draft release without storing workflow
  artifacts. The **Verify executables** job downloads `dredge-*` from the draft,
  checks that all 16 expected files (eight binaries and eight `.sha256sum`
  files) are present, and runs `sha256sum --check --strict` before NuGet or
  Docker publication starts.

## Repository configuration

Verify these repository settings before publishing:

- **Actions permissions:** Under **Settings > Actions > General**, allow the
  pinned workflows and actions and enable **Allow GitHub Actions to create and
  approve pull requests** (used to open draft migration PRs; automation never
  approves or merges PRs).
- **Labels:** Keep `semver:major`, `semver:minor`, `semver:patch`,
  `skip-changelog`, `enhancement`, `bug`, `documentation`, and `dependencies`
  configured.
- **Secrets and package permissions:** Configure `NUGET_ORG_API_KEY` with push
  rights for `Valleysoft.Dredge`, and ensure `GITHUB_TOKEN` has `packages: write`
  access to `ghcr.io/mthalman/dredge`.
- **Tag protection:** Restrict `v*` tag creation and deletion with repository
  rulesets. Never delete, move, or recreate a release tag to recover from a
  failed workflow.
- **Optional `RELEASE_GITHUB_TOKEN`:** Publication uses `GITHUB_TOKEN` unless
  `RELEASE_GITHUB_TOKEN` is set. Configure `RELEASE_GITHUB_TOKEN` only when
  needed (for example, when publishing an older prepared commit after workflow
  files on `main` have changed, which requires `workflows: write` in addition
  to `contents: write` and draft visibility). See the pinned
  [credential requirements][credentials].

## Prepare and publish a release

1. Verify PR titles, [release labels, and breaking-change fragments][contributing]
   on commits merged to `main`. Each push to `main` (or manual dispatch) runs
   the **Release draft** workflow against the current tip of `main`.
2. If **Release draft** opens or updates a PR from `automation/migration-guides`
   (which fails the draft run at **Wait for merged migration guides** while
   leaving any existing draft untouched), review the generated migration files
   and `.github/migration-guides.json`.
3. Have a human mark the `automation/migration-guides` PR ready for review so
   **CI** and **Docker** run, then merge once green. Every subsequent
   automation push converts that PR back to draft and requires a human to mark
   it ready again.
4. Wait for **Release draft** to succeed after the migration PR merges (or
   dispatch **Release draft** manually if needed). After installing or
   upgrading `release-automation`, always run **Release draft** to refresh
   preparation metadata before pushing a tag.
5. Inspect the prepared draft release:

   ```shell
   gh api repos/mthalman/dredge/releases --paginate --jq '.[] | select(.draft) | {id, tag_name, target_commitish, html_url}'
   ```

   Confirm there is exactly one draft with an exact `vMAJOR.MINOR.PATCH`
   `tag_name` and full 40-character `target_commitish` SHA, passing CI on that
   commit, and intact release notes, title, preparation metadata, and migration
   links.
6. Tag and push that exact `target_commitish` from a local checkout (do not tag
   `origin/main` blindly if newer commits have landed, and push as a human user
   so the tag push triggers **Release**):

   ```shell
   git fetch origin main --tags
   git tag <prepared-tag> <prepared-commit-sha>
   git push origin refs/tags/<prepared-tag>
   ```

7. Monitor the **Release** workflow through finalization, then verify:
   - The GitHub Release is published with all eight binaries and `.sha256sum` files.
   - `Valleysoft.Dredge` is listed on NuGet with the matching version.
   - `ghcr.io/mthalman/dredge` has updated `<version>`, `<major>`, and `latest` tags.

The **Release** workflow shares the `release-drafter` concurrency group
(`cancel-in-progress: false`, `queue: max`) with the reusable draft workflow
(do not add a concurrency block to `.github/workflows/release-draft.yml`,
because the reusable workflow already declares it).

## Recover from a failed release run

Never edit the draft release while **Release** is running, and never move or
delete a pushed release tag. `finalize-release` revalidates the tag, draft,
source commit, and preparation metadata before publishing the GitHub Release.

If a job fails transiently:

1. **Inspect external state before retrying:**
   - Draft binaries upload with `--clobber` and container tags overwrite cleanly
     on retry, while **Verify executables** gates NuGet publication until all 16
     draft assets pass checksum verification.
   - `dotnet nuget push` fails if that package version was already accepted by
     NuGet.org. If the **Publish NuGet Package** job failed after NuGet accepted
     the upload, verify the package on NuGet.org before deciding how to proceed.
   - If **Publish GitHub Release** failed after a network error, check whether
     the GitHub Release is already published.
2. **Re-run failed jobs only:** Use **Re-run failed jobs** on the original tag
   workflow run rather than re-running all jobs.

Once a GitHub Release is published, re-running the tag workflow validates
provenance and skips all build and publish jobs (`already-published == 'true'`).
See [Rerun and recover safely][recovery] for full recovery rules.

## Upgrade `release-automation` pins

Renovate groups updates to `mthalman/release-automation` across workflow files,
but it does not rewrite pinned commit SHAs inside Markdown documentation. When
reviewing an upgrade PR:

1. Confirm all four workflow entrypoints (`.github/workflows/release-draft.yml`,
   `.github/workflows/migration-policy.yml`, and both `prepare-release` and
   `finalize-release` in `.github/workflows/release.yml`) share the identical
   40-character release commit SHA and `# vX.Y.Z` tag comment.
2. Update the pinned commit SHA and version label in `CONTRIBUTING.md`,
   `AGENTS.md`, and the reference links at the bottom of this file in the same
   PR, following the [upgrade guide][upgrading].
3. After merging, confirm **Release draft** completes cleanly before pushing the
   next release tag.

[installation]: https://github.com/mthalman/release-automation/blob/dbda9774dde7b70af4eb22be7257ee9cd17c2d6f/docs/installation.md
[credentials]: https://github.com/mthalman/release-automation/blob/dbda9774dde7b70af4eb22be7257ee9cd17c2d6f/docs/tag-publishing.md#choose-credentials-and-verify-draft-visibility
[contributing]: ../CONTRIBUTING.md#label-pull-requests
[recovery]: https://github.com/mthalman/release-automation/blob/dbda9774dde7b70af4eb22be7257ee9cd17c2d6f/docs/tag-publishing.md#rerun-and-recover-safely
[upgrading]: https://github.com/mthalman/release-automation/blob/dbda9774dde7b70af4eb22be7257ee9cd17c2d6f/docs/upgrading.md
