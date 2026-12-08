# Dredge

Dredge is a .NET CLI tool for inspecting container registry HTTP APIs (OCI Distribution Spec) and deleting tags or manifests. Deletion commands prompt by default and require `--yes` when stdin is redirected. It's published as a Native AOT standalone executable, a .NET global tool (`Valleysoft.Dredge`), and a container image.

## Build and Test

All commands run from the `src/` directory:

```shell
# Restore, build, test
dotnet restore
dotnet build -c Release --no-restore
dotnet test --no-restore -v normal -c Release

# Run a single test by fully qualified method name
dotnet test --project Valleysoft.Dredge.Tests/Valleysoft.Dredge.Tests.csproj --no-restore --filter-method Valleysoft.Dredge.Tests.CompareLayersCommandTests.DifferentImages_ExitTwo

# Run a single test class
dotnet test --project Valleysoft.Dredge.Tests/Valleysoft.Dredge.Tests.csproj --no-restore --filter-class Valleysoft.Dredge.Tests.CompareLayersCommandTests

# Run the settings generator test suite
dotnet test --project Valleysoft.Dredge.Analyzers.Tests/Valleysoft.Dredge.Analyzers.Tests.csproj -c Release --no-restore
```

When filtering tests, select the test project explicitly. Under the .NET 11 test runner, an unrelated project with no matching tests causes the solution-level command to fail.

The solution requires the .NET 11 SDK (see `global.json`). The application and analyzer projects target `net10.0` and `net11.0`; test projects target `net11.0`.

Target frameworks are defined once in `src/Directory.Build.props`: `DredgeTargetFrameworks` lists every shipped framework, and `DredgeTargetFramework` is the newest one, used by tests and published executables. Workflows and the Dockerfile read `DredgeTargetFramework` with `dotnet msbuild -getProperty` rather than hard-coding it. NuGet package versions are managed centrally in `src/Directory.Packages.props`; `PackageReference` items must not specify `Version`.

HTML report browser tests are opt-in. From `src/`, install Playwright Chromium
and set `DREDGE_HTML_BROWSER_TESTS=1` to run them:

```shell
pwsh Valleysoft.Dredge.Tests/bin/Release/net11.0/playwright.ps1 install chromium
dotnet test --project Valleysoft.Dredge.Tests/Valleysoft.Dredge.Tests.csproj -c Release -e DREDGE_HTML_BROWSER_TESTS=1 --filter-class Valleysoft.Dredge.Tests.HtmlReportBrowserTests
```

Without the opt-in, browser tests must skip before accessing `fixture.Data` or
other browser fixture members. For the non-container, non-browser suite, use:

```shell
dotnet test --no-restore -v normal -c Release --filter "Category!=Integration&Category!=Browser"
```

## Architecture

### Project structure

- **Valleysoft.Dredge** — The CLI application. Entry point is `Program.cs` which registers top-level commands (`image`, `manifest`, `referrer`, `repo`, `tag`, `settings`) using `System.CommandLine`.
- **Valleysoft.Dredge.Tests** — xUnit v3 tests using Moq for mocking. Test data lives in `TestData/` subdirectories with JSON inputs and expected output text files.
- **Valleysoft.Dredge.Analyzers** — A Roslyn incremental source generator that auto-generates `SetProperty`/`GetProperty` methods on classes marked with `[GenerateSettings]`. It resolves `[JsonPropertyName]` attributes through symbols to build property accessors by JSON path.
- **Valleysoft.Dredge.Analyzers.Tests** — Direct Roslyn generator-driver tests covering generated compilation, runtime accessors, diagnostics, and incremental caching.

### Command pattern

Every CLI command follows a consistent pattern:

1. A **command class** inherits `CommandWithOptions<TOptions>` (or `RegistryCommandBase<TOptions>` for commands that talk to a registry). The constructor wires up the command name/description and calls `SetAction` to bind execution.
2. An **options class** inherits `OptionsBase` (or `PlatformOptionsBase` for commands needing `--os`, `--arch`, `--os-version` platform filtering). Options are declared as `Argument<T>` or `Option<T>` in the constructor via `Add()`, and values are extracted in the `GetValues()` override.
3. The command implements `ExecuteAsync()` which typically calls `CommandHelper.ExecuteCommandAsync()` to get centralized error handling (auth errors produce a `docker login` hint).

To add a new command: create an options class, create a command class, and register it as a subcommand in the appropriate parent command (e.g., `ImageCommand`).

### Registry client abstraction

Registry access is abstracted through `IDockerRegistryClient` and `IDockerRegistryClientFactory`. `DockerRegistryClientFactory` handles credential resolution in priority order: `DREDGE_TOKEN` env var → `DREDGE_USERNAME`/`DREDGE_PASSWORD` env vars → Docker credential store. This abstraction enables test mocking.

### Manifest resolution

`ManifestHelper.GetResolvedManifestAsync` resolves manifest lists to a single platform-specific manifest using platform options (CLI flags) with fallback to persisted settings (`AppSettings.Platform`).

### Settings source generation

Settings classes (`AppSettings`, `FileCompareToolSettings`, `OperationsSettings`, `PlatformSettings`) are declared as `partial` with `[GenerateSettings]`. The generator supplies this internal marker attribute; the application does not reference the analyzer assembly at runtime. Annotate each setting property with `[JsonPropertyName("pathSegment")]`.

A leaf is a `string` or `string?` property with a getter and a non-init setter. A branch is a property whose type is another class marked with `[GenerateSettings]`. Branches require a getter but do not require a setter. Property accessors must be accessible from the generated partial class; private accessors on that class are permitted.

If a generated accessor encounters a null branch during traversal, it throws `InvalidOperationException` rather than creating an object. JSON path segments must be nonempty, unique within the type, and contain no dots. Matching is case-sensitive.

Generic classes and classes nested in partial containing classes are supported. Settings types cannot inherit from a class other than `object`. Static classes can contain settings types but cannot themselves be settings targets. Records, structs, interfaces, and file-local types are not supported as settings targets or containing types.

Unsupported declarations produce compiler errors, and the generator emits no accessors for invalid settings types.

## Conventions

- C# 14 for `net10.0` and C# 15 for `net11.0` (the framework defaults), nullable reference types enabled, implicit usings enabled.
- `IDE0290` (primary constructor suggestion) is suppressed — the codebase uses traditional constructors.
- JSON serialization uses System.Text.Json. Shared settings are in `JsonHelper.Settings`.
- Console output uses `Spectre.Console` for rich rendering (tables, colors, markup).
- `ImageName.Parse()` is the standard way to parse image reference strings (`image`, `image:tag`, `registry/image@digest`).
- Test assertions compare rendered output against expected text files, using `TestHelper.Normalize()` to strip `\r` and trailing whitespace.

## Pull request release labels

Follow the pinned [release-automation author guide](https://github.com/mthalman/release-automation/blob/90551757fe8b061d4dff1a4cab12f10e58f07201/docs/author-guide.md)
and [local contributor guidance](CONTRIBUTING.md#label-pull-requests).

- Before opening or updating a PR, resolve any caller `config-path` at the
  trusted PR base, or at the actual default branch discovered through GitHub
  metadata when preparing a PR. Merge overrides with toolkit defaults; proposed
  PR configuration does not govern its own validation. The installed callers
  currently use defaults without overrides.
- Apply exactly one resolved version label: `semver:major`, `semver:minor`, or
  `semver:patch` by default. Apply at most one resolved category label:
  `enhancement`, `bug`, `documentation`, or `dependencies`.
- Breaking changes require the resolved major label and a new completed
  `+short-kebab-slug.breaking.md` fragment in the resolved fragment root
  (`.changes` by default). Never combine breaking changes with the resolved
  skip label (`skip-changelog` by default).
- Use the skip label only for intentionally excluded non-breaking changes.
  Unrelated labels such as `breaking-change` do not select a release bump.
- Recheck labels when PR scope changes and remove conflicting configured labels.
  If permissions or release impact are unclear, report that for maintainer review.

MinVer derives build versions from Git tags prefixed with `v`; build checkouts
must include full history and tags. The shared prepare/finalize actions validate
the release tag and source; builds rely on MinVer for versioning.
Docker receives `MinVerVersionOverride` because its build context has no Git
metadata. See [Releasing Dredge](docs/releasing.md) before changing release
workflows. Keep all four shared entrypoint pins and pinned documentation links
synchronized when upgrading.
