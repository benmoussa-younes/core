# Core

Foundation libraries for Linux desktop tools on .NET 10 (Native AOT and
trim-safe): expected-failure results, platform adapters, IO and concurrency,
data-document serialization, passive-view MVP contracts, and the shared
Avalonia shell.

## Why

- Gives desktop products one source for typed failure, portable IO, document
  data and a single themable Avalonia shell (`Core.UI`), so each product owns
  its domain instead of its own tokens, fonts and control styles.
- Every consumer gets the shared Light/Dark theme by default, including the
  Verdant Signal palette. The six catalog accents derive their Light and Dark
  tokens and Fluent palettes dynamically; the default emerald pair stays
  `#047857` Light and `#6FC7A6` Dark.
- `CoreHost.Background` is the single consumer background API: opt into
  `CloseBehavior.Background` with a pre-hide approval hook, probe or refresh
  tray availability and show/hide the tray only when the session bus
  advertises a StatusNotifierItem watcher, query capabilities, request the
  XDG Background portal (60 s response timeout by default), set or clear the
  background status, raise the window, send correlated notifications and
  close them (a default `Open` action shows and raises the window; product
  actions arrive as notification-action events) and receive background, tray,
  notification-action and notification-closed events; unavailable or broken
  portal/D-Bus peers degrade to unavailable results or no-ops.
- Headless products without `Core.UI` consume the same port directly:
  `CorePlatform.Background` returns the `IBackgroundService` from an
  `IBackgroundHostServices` host service, or `null` when absent.
- Source-only: a product references the projects it needs from a sibling
  checkout or a pinned submodule; no NuGet package is published.
- The projects are `Core`, `Core.Platform`, `Core.Platform.Linux`, `Core.IO`,
  `Core.Serialization`, `Core.Concurrency`, `Core.Mvp`, `Core.UI` and
  `Core.UI.Showcase`.

## Get started

Prerequisites: .NET SDK 10 on Linux (glibc 2.34+); the gate also needs Git,
`reuse` and the Scripts interpreter on `PATH`.

```sh
git clone https://github.com/benmoussa-younes/core.git
cd core
dotnet build -c Release
dotnet test -c Release
tools/scripts/binaries/lint-comments
tools/scripts/binaries/gate.scs
```

Open the theme showcase:

```sh
dotnet run --project src/Core.UI.Showcase -c Release
```

## Help

- Security policy and private reports: [`SECURITY.md`](SECURITY.md)
- Changes: [`CHANGELOG.md`](CHANGELOG.md)
- Licence: [`LICENSE`](LICENSE), [`LICENSES/`](LICENSES/) and
  [`THIRD-PARTY`](THIRD-PARTY)

## Contributing

- External contributions are not accepted: fork the project to change it.
- Workflow: [`CONTRIBUTING.md`](CONTRIBUTING.md)
- Security reports: [`SECURITY.md`](SECURITY.md), never a public issue.

## Maintainers

- Younes BENMOUSSA; personal, source-only project, maintained as is.
