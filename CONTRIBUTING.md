# Contributing

Contributions are welcome. Open an issue to report a bug or discuss a larger
design change, or submit a pull request directly.

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) (configured in [`global.json`](global.json))
- [Docker](https://docs.docker.com/get-docker/) with a running engine to run container-backed integration tests or build the container image
- [PowerShell](https://learn.microsoft.com/powershell/) (`pwsh`) if you want to install Playwright browsers for opt-in HTML report tests

## Build and test

Run build and test commands from the `src/` directory:

```shell
cd src
dotnet restore
dotnet build -c Release --no-restore -warnaserror
dotnet test --no-restore -v normal -c Release
```

### Run fast unit tests without Docker or a browser

`RegistryIntegrationTests` starts disposable registry containers through
Testcontainers, and `HtmlReportBrowserTests` launches Chromium when opted in.
To run the fast unit and analyzer test suites without Docker or Playwright:

```shell
dotnet test --no-restore -v normal -c Release --filter "Category!=Integration&Category!=Browser"
```

### Filter to a single test class or method

Dredge uses `Microsoft.Testing.Platform` on .NET 11 (`global.json`). When
filtering tests, always pass `--project` so unrelated test projects with zero
matching tests do not fail the run:

```shell
# Run one test class
dotnet test --project Valleysoft.Dredge.Tests/Valleysoft.Dredge.Tests.csproj -c Release --no-restore --filter-class Valleysoft.Dredge.Tests.CompareLayersCommandTests

# Run one test method
dotnet test --project Valleysoft.Dredge.Tests/Valleysoft.Dredge.Tests.csproj -c Release --no-restore --filter-method Valleysoft.Dredge.Tests.CompareLayersCommandTests.DifferentImages_ExitTwo

# Run the Roslyn settings source-generator test suite
dotnet test --project Valleysoft.Dredge.Analyzers.Tests/Valleysoft.Dredge.Analyzers.Tests.csproj -c Release --no-restore
```

### Run HTML report browser tests

Install Playwright's Chromium browser once from `src/`, then opt in with
`DREDGE_HTML_BROWSER_TESTS=1`:

```shell
pwsh Valleysoft.Dredge.Tests/bin/Release/net11.0/playwright.ps1 install chromium
dotnet test --project Valleysoft.Dredge.Tests/Valleysoft.Dredge.Tests.csproj -c Release -e DREDGE_HTML_BROWSER_TESTS=1 --filter-class Valleysoft.Dredge.Tests.HtmlReportBrowserTests
```

Without `DREDGE_HTML_BROWSER_TESTS=1`, browser tests skip automatically before
initializing Playwright.

## Project conventions

- **Target frameworks and packages:** Shipped target frameworks
  (`DredgeTargetFrameworks` and `DredgeTargetFramework`) live in
  `src/Directory.Build.props`. NuGet versions are managed centrally in
  `src/Directory.Packages.props`; omit `Version` on `PackageReference` items.
- **Native AOT compatibility:** Release binaries publish with `PublishAot=true`.
  Register any new JSON-serialized runtime types in `DredgeJsonContext` or
  `DockerJsonContext` rather than relying on reflection.
- **Settings changes:** Settings classes use `[GenerateSettings]` source
  generation. When adding or changing a setting on `AppSettings`, update both
  the settings table and JSON schema in [`docs/settings.md`](docs/settings.md).

## Build versions

[MinVer](https://github.com/adamralph/minver) calculates application and NuGet
versions from `v`-prefixed Git tags (`v7.2.3` produces `7.2.3`; commits after a
tag produce a prerelease version). Clone with full history and tags rather than
setting `Version` manually.

To inspect the calculated version from the repository root after `dotnet restore`:

```shell
dotnet msbuild src/Valleysoft.Dredge -nologo -target:MinVer -getProperty:Version
```

When building [`src/Dockerfile`](src/Dockerfile) locally with `src` as the
Docker build context, pass that version with
`--build-arg MinVerVersionOverride=<version>` because `.git` lies outside the
build context:

```shell
docker build --build-arg MinVerVersionOverride=0.0.0-local -t dredge:local src
```

## Label pull requests

Release notes and version bumps are generated from pull request titles and
labels using [release-automation v1.0.2][release-author-guide] with default
configuration:

- **Version label (choose one):**
  - `semver:major` for breaking changes (including breaking dependency updates)
  - `semver:minor` for backward-compatible features
  - `semver:patch` for bug fixes, documentation, dependencies, and internal maintenance
- **Category label (at most one):** `enhancement`, `bug`, `documentation`, or `dependencies`.
- **Excluding non-breaking changes:** Apply `skip-changelog` only when a
  non-breaking change should be omitted from release notes. Never combine
  `skip-changelog` with `semver:major`.

Renovate labels dependency update PRs `dependencies`. Configuration-only
maintenance, such as a Renovate config migration, uses no category label.
Release tooling and publishing automation are also maintenance, not product
features.
Reviewers must still choose the appropriate version label for every PR;
dependency upgrades can be breaking changes.

Unconfigured labels such as `breaking-change` do not trigger a major bump or
satisfy migration policy checks. Missing version labels default to a patch
bump, and multiple version labels pick the highest bump; verify labels before
merging.

## Document breaking changes

Every PR labeled `semver:major` must add a new file directly under `.changes/`
named `+short-kebab-slug.breaking.md`. Include one H3 title, a short summary
paragraph, and these six H4 sections in exact order:

1. `#### Previous behavior`
2. `#### New behavior`
3. `#### Type of breaking change`
4. `#### Reason for change`
5. `#### Recommended action`
6. `#### Affected APIs`

Follow the pinned [fragment template][fragment-template]:

- Provide concrete prose in every section rather than placeholders such as `TODO` or `N/A` (describe affected CLI commands or behavior under `Affected APIs` when no library API applies).
- Use standard Markdown instead of raw HTML outside code fences.
- Keep existing fragments in `.changes/` after release; a new breaking change requires a new fragment file rather than editing an older one.

Automation compiles fragments into versioned guides under `docs/migrations/`
and updates `.github/migration-guides.json` on the
`automation/migration-guides` branch. Do not edit that branch or state file by
hand. A human maintainer must mark generated draft PRs ready for review so CI
runs.

For maintainer release procedures, see [Releasing Dredge](docs/releasing.md).

[release-author-guide]: https://github.com/mthalman/release-automation/blob/dbda9774dde7b70af4eb22be7257ee9cd17c2d6f/docs/author-guide.md
[fragment-template]: https://github.com/mthalman/release-automation/blob/dbda9774dde7b70af4eb22be7257ee9cd17c2d6f/docs/fragment-template.md
