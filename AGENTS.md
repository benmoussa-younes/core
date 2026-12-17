# AGENTS.md — Core

C# foundation libraries for Linux desktop tools: .NET 10 (C# 14), Native AOT and
trim-safe. Core is consumed as source by the products; it is not a NuGet
package. Gate profile: csharp-library.

## Commands

```sh
dotnet build -c Release
dotnet test -c Release
reuse lint
tools/scripts/binaries/lint-comments
tools/scripts/binaries/gate.scs          # every check; the default
tools/scripts/binaries/gate.scs --list   # the check names
tools/scripts/binaries/gate.scs self     # every check, then the contract proof
```

The gate is the only verdict and takes `all` (the default), one check name, or
`self`; `--help` prints the usage. It writes the step log to
`$TMPDIR/opencode/core/logs/gate.log` (`--log <path>` overrides it) and prints
one line: `VERDICT: PASS`, or `VERDICT: FAIL <problem> (log: <path>)`. The exit
code is 0 on a pass, 1 on a check failure and 2 on a usage error. It builds
before it tests, so a red build stops the tests. It needs Git, this file and the
Scripts interpreter on `PATH` (`scripts run`).

## Rules

- Gate: nothing lands on `main` unless `gate.scs` prints `VERDICT: PASS`; a red
  gate stops the session.
- Comments: a code file carries only its two SPDX header lines (a `.scs` file
  keeps its shebang); `lint-comments` refuses anything else. Put the reason in a
  name, a smaller function or a test.
- Warnings are errors; do not silence one to make a build green.
- Expected failure is a value: `Result`/`Result<T>` and `CoreError`; an
  exception is a bug, not control flow. Guard at the boundary.
- Native AOT and trimming stay on: no reflection, no dynamic code, no runtime
  codegen; JSON goes through the source-generated context.
- No Linux API outside `Core.Platform.Linux`, except
  `Core.Concurrency/Platform.Linux/ProcessorTopology.cs`; the gate checks it.
- No secret, credential, internal URL or personal path in a tracked file. The
  copyright address `younes.benmoussa@bit-crafts.com` is the only allowed use of
  the internal domain.
- Tests: xUnit v3, one behaviour per test, the name states the condition and
  the outcome; GUI tests use the headless collection.

## Stack

- .NET 10, C# 14, `linux-x64`, `x86-64-v3` Native AOT, invariant globalization.
- Avalonia 12 for `Core.UI`: no MVVM toolkit, no DI container, no service
  locator. The view is passive: the presenter owns the state, the view publishes
  a snapshot and sends commands back by id.
- Package versions are central in `Directory.Packages.props`; the SDK is pinned
  in `global.json`.

## Workflow

1. Branch `work/<slug>` from `main`; one concern per commit, English imperative
   subject, the body says why, every commit signed.
2. Implement the smallest change; add or update the test that proves it.
3. Run `gate.scs`; fix every failure before proceeding.
4. Get a fresh review bound to the head sha; a later push voids it.
5. Open one pull request. Delegated under the skill gates: auto-merge after a
   fresh review bound to the head sha with all checks green, signed-tag release
   and pending-deployment approval per `OWNER.md`; any missing precondition
   stops for the owner. Never force push.
6. A release is a signed `v<version>` tag on `main` after `VersionPrefix` and
   `CHANGELOG.md` are bumped.

## Where the rules live

- `README.md`: what Core is and how to use it.
- `CONTRIBUTING.md`: the maintainer build and rules; `SECURITY.md`: the private
  report.
- `src/AGENTS.md`, `tests/AGENTS.md`, `tools/AGENTS.md` and the per-folder
  deltas carry the rules of that folder; the closest file wins.
