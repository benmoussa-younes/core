# Core

[![CI](https://github.com/benmoussa-younes/core/actions/workflows/ci.yml/badge.svg)](https://github.com/benmoussa-younes/core/actions/workflows/ci.yml)

Core is the foundation library set for Linux desktop tools on .NET 10 (Native
AOT and trim-safe): expected-failure results, platform adapters, IO and
concurrency, data-document serialization, passive-view MVP contracts, and the
shared Avalonia shell with the Verdant Signal theme.

## Why

It gives the BitCrafts desktop products one source for typed failure, portable
IO, document data and a single themable Avalonia shell (`Core.UI`), so each
product owns its domain instead of its own tokens, fonts and control styles,
and every consumer gets the Verdant Signal Light/Dark theme by default. It is
source-only: a product references the projects it needs from a sibling
checkout or a pinned submodule; no NuGet package is published.

The projects are `Core`, `Core.Platform`, `Core.Platform.Linux`, `Core.IO`,
`Core.Serialization`, `Core.Concurrency`, `Core.Mvp`, `Core.UI` and
`Core.UI.Showcase` (the tabbed theme and control showcase).

## Get started

Prerequisites: .NET SDK 10 (`global.json`) on Linux (glibc 2.34+); the gate
also needs Git, `reuse` and the Scripts interpreter on `PATH`.

```sh
git clone https://github.com/benmoussa-younes/core.git
cd core
dotnet build -c Release
dotnet test -c Release
tools/scripts/binaries/lint-comments
tools/scripts/binaries/gate.scs
```

Open the theme showcase (select Light or Dark in the toolbar, or pass
`-- --light` / `-- --dark`):

```sh
dotnet run --project src/Core.UI.Showcase -c Release
```

## Help

- Issues: <https://github.com/benmoussa-younes/core/issues>
- Rules and commands: [`AGENTS.md`](AGENTS.md) and [`CONTRIBUTING.md`](CONTRIBUTING.md)
- Security report: [`SECURITY.md`](SECURITY.md)
- Changes: [`CHANGELOG.md`](CHANGELOG.md)
- Licence: [`LICENSE`](LICENSE), [`LICENSES/`](LICENSES/), [`THIRD-PARTY`](THIRD-PARTY)

## Maintainers

Maintained by Younes BENMOUSSA. Core is a personal, source-only project;
external contributions are not accepted at this time (see
[`CONTRIBUTING.md`](CONTRIBUTING.md)).
