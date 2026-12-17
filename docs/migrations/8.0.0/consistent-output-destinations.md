# Separate output formats from destinations

**Version introduced:** 8.0.0

Use `--format` to choose a representation and `--output-file` to save a result.

## Previous behavior

Several commands used `--output` to select a format such as `json`, `text`,
`inline`, or `html`, while `referrer get --output` named a payload file.
Other commands could write only to standard output or used positional paths.

## New behavior

Commands that select a representation use `--format`. Commands that produce a
single text or binary result can write it to standard output by default or use
`--output-file <path>` to save it to a file. `--output-file -` explicitly
selects standard output. Existing files are preserved unless `--force` is
provided; file output is staged and only replaces the destination after the
result is complete.
Binary payloads remain byte-exact. Directory exports keep their positional
destinations.

## Type of breaking change

This changes command-line option names and adds file output destinations.
Scripts using `--output <format>` must switch to `--format <format>`. Scripts
using `referrer get --output <path>` must switch to `--output-file <path>`.
The old `--output` option is no longer accepted.

## Reason for change

Using one option for both a representation and a destination was ambiguous and
made commands inconsistent. Separating the concepts gives scripts one clear way
to choose formats and save results.

## Recommended action

Replace format-selection uses of `--output` with `--format`, for example:

```sh
dredge image ls alpine --format json
dredge image compare layers base target --format inline
dredge referrer inspect app:tag sha256:artifact --format json
```

To save command output, provide a file path and use `--force` only when
replacement is intended:

```sh
dredge image compare semantic base target --format json --output-file comparison.json
dredge referrer get app:tag sha256:artifact --output-file payload.bin
```

## Affected APIs

The affected CLI options include `--format` on image listing, HTML exploration,
semantic and metadata/layer/file comparisons, repository/tag listing, and
referrer check/inspect commands. `--output-file` destinations are available for
single-result image, manifest, repository/tag, comparison/report, and referrer
commands. `image extract` and `image save-layers` retain positional filesystem
destinations.
