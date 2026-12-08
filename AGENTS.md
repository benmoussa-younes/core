# AGENTS.md — Core

C# foundation libraries for Linux desktop tools — primitives, platform ports,
IO, concurrency, serialization, MVP contracts and a shared Avalonia shell —
built for .NET 10, Native AOT and trimming. Core is consumed as source by the
products; it is not a NuGet package.

Gate profile: csharp-library. The `gate` skill names the profile's mandatory
checks.

## Build and test

```sh
dotnet build -c Release
dotnet test -c Release
reuse lint
tools/scripts/binaries/lint-comments     # comment form and the SPDX header of every code file
tools/scripts/binaries/gate.scs          # all checks (the default)
tools/scripts/binaries/gate.scs --list   # the csharp-library check names
tools/scripts/binaries/gate.scs self     # all checks, then prove the contract
```

The gate needs Git, this file and the Scripts interpreter on `PATH` (`scripts
run`); it does not change tracked files. It takes `all` (the default), one of
the contract's check names, or `self`; `--list` prints the check names and
`--help` the usage. `all` and `self` both end with the contract proof. It writes
the PASS and FAIL lines to
`$TMPDIR/opencode/core/logs/gate.log` (`--log <path>` overrides it) and prints
one verdict line; the exit code is 0 on a pass, 1 on a check failure and 2 on a
usage error. It checks the comment form of the lines added since the base and
the SPDX header of every code file, builds before it tests, and fails the tests
when the build fails. The `CI` workflow installs the interpreter from its
pinned release, runs the gate with `--log`, and uploads the step log and the
TRX evidence.

## Conventions

- Warnings are errors; the limits are measured, not silenced.
- `Result`/`Result<T>` and `CoreError` carry expected failure; an exception is a
  bug, not a control flow.
- Only AOT-safe and trim-safe types; `IsAotCompatible` and the trim analyzer stay
  on.
- Public API is declared in the `PublicAPI` pair and checked in the gate. Every
  public member is listed in `PublicAPI.Unshipped.txt`; `PublicAPI.Shipped.txt`
  stays at its header because Core is source-only and publishes no package, so
  there is no binary surface to freeze — a published package or a binary
  compatibility contract would promote the pair at each tag. Doc comments only
  on public API; a code file opens with the two SPDX header lines and no other
  file header; a comment states a reason and carries `// WHY:` (or `# WHY:` in
  scripts). `lint-comments` checks the form of the lines added since the base and
  refuses a code file without its SPDX header.
- A subfolder may carry a short `AGENTS.md` when it has rules of its own; the
  closest file wins.

## Repository facts

- Core is `LGPL-3.0-or-later`; no other source is vendored here, and the gate
  runs the Scripts interpreter from `PATH`.
- Native AOT targets `x86-64-v3` (AVX2, BMI2, FMA; Haswell 2013+). The Unix
  probe publishes with `OptimizationPreference=Speed` and
  `IlcInstructionSet=x86-64-v3`; the gate checks both in the ILC response
  file. A v4
  build is a separate artifact: the build host has no AVX-512, and Native AOT
  has no per-method runtime ISA dispatch.
- The tracked Markdown is `README.md`, `AGENTS.md`, `CHANGELOG.md`,
  `SECURITY.md`, `CONTRIBUTING.md` and the deltas (`src/**/AGENTS.md`,
  `tests/AGENTS.md`, `tools/AGENTS.md`).
- A release is a signed tag and the source tree; no package is published.

## Commits and releases

- One branch per task, `work/<slug>`; one concern per commit; English,
  imperative subject; the body says why.
- Commits and tags are GPG-signed. A change lands on `main` only when
  `tools/scripts/binaries/gate.scs` prints `VERDICT: PASS`; a release is the
  maintainer's decision.

## Security

- No secret and no consumer's data in the tree; a sample uses documentation
  values only.
- A vulnerability report is private: follow `SECURITY.md`.

## Maintenance

- Keep the version and `CHANGELOG.md` up to date after every release.
