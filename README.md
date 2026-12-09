# Core

[![CI](https://github.com/benmoussa-younes/core/actions/workflows/ci.yml/badge.svg)](https://github.com/benmoussa-younes/core/actions/workflows/ci.yml)

Foundation libraries for building Linux desktop tools on .NET: one model for
expected failure, platform adapters, IO and concurrency, data-document
serialization, passive-view MVP contracts and a shared Avalonia shell. Built for
.NET 10 with Native AOT and trimming.

Core is source-only. A product references the projects it needs from a sibling
checkout or a pinned submodule; no NuGet package is published.

## What is in the box

| Project | Use it for |
|---|---|
| `Core` | `Result`/`Result<T>`, `CoreError`, application paths, diagnostics, units of measure |
| `Core.Platform` | the OS ports: file system, atomic writes, memory mapping, single instance, the platform composition |
| `Core.Platform.Linux` | the Linux adapters: file system, `mmap`, atomic writer, rotated logs, Unix sockets and pipes, pseudo-terminals, process spawning and hardening |
| `Core.IO` | portable IO algorithms: pinned directory walks, safe reads, mapped files, the parallel record scan and the block pipeline |
| `Core.Serialization` | one typed, ordered data document read and written as JSON, CSV and INI, with atomic storage and mapping helpers |
| `Core.Concurrency` | the bounded worker pool, the cooperative abort model and the pipeline's parallel primitives |
| `Core.Mvp` | passive-view MVP: `IService`, `IModel`, `IView`, `IPresenter<TView>` and `PresenterBase<TView>` |
| `Core.UI` | the Avalonia shell: backend selection, theme and accent tokens, the Adwaita window and header bar, dialogs, notifications, the tray, the file picker and the clipboard |

## Requirements

- .NET SDK 10 (`global.json`)
- Linux with glibc 2.34 or later (Debian 12+, Ubuntu 22.04+)
- x86-64-v3 (AVX2, BMI2, FMA; Haswell 2013+) for the Native AOT probe and the
  products; an AVX-512 build is a separate artifact

## Get started

Add the projects your product uses:

```xml
<ItemGroup>
  <ProjectReference Include="../../core/src/Core/Core.csproj" />
  <ProjectReference Include="../../core/src/Core.UI/Core.UI.csproj" />
  <ProjectReference Include="../../core/src/Core.Platform.Linux/Core.Platform.Linux.csproj" />
</ItemGroup>
```

Start the shell from the application's entry point:

```csharp
public static AppBuilder BuildAvaloniaApp()
    => CoreAppBuilder.Configure<App>("my-product");

public static int Main(string[] args)
    => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
```

`CoreHost.Create` adds the application paths, the diagnostics sinks, the single
instance lock, the tray and the injected system services when the product needs
them.

## Notifications

The shell exposes `CoreWindow.Notifications`; `INotificationService` renders a
transient toast and a persistent banner, and `NotificationOptions` shapes both
without reaching for a control:

```csharp
window.Notifications.Options = NotificationOptions.Default with
{
    ToastDuration = TimeSpan.FromSeconds(10),
    ToastPlacement = NotificationPlacement.TopCenter,
    IsToastStretched = true,
    IsBannerDismissible = true,
};
```

The defaults reproduce the 4-second bottom-right toast and a banner without a
close button. A top-centre stack sits under the banner; a stretched toast caps
at 720 px so a maximised window keeps a readable measure; a dismissible banner
carries a borderless close button that calls `DismissBanner`.

## Build and test

```sh
dotnet build -c Release
dotnet test -c Release
reuse lint
tools/scripts/binaries/lint-comments   # the no-comment rule and the SPDX header of code files
tools/scripts/binaries/gate.scs        # all checks: tree, secrets, build, format, lint, tests, api, aot, reuse, self
tools/scripts/binaries/gate.scs --list # the contract names
tools/scripts/binaries/gate.scs self   # all checks, then prove the contract
```

The gate needs a Git checkout (it uses `git ls-files`), the root `AGENTS.md` and
the Scripts interpreter on `PATH` (`scripts run`); it is not a source-tarball
tool. It builds before it tests, so a red build fails the test step instead of
running the previous binaries. `all` and `self` both end with the contract
proof. The `CI` workflow installs the Scripts interpreter (pinned version and
SHA-256) and `reuse`, runs the gate with `--log`, and uploads the step log and
the TRX evidence; the gate publishes the Unix probe for x86-64-v3 and runs its
self-test, so there is no separate AOT job. The integration workflow's `desktop`
job runs the GUI integration suite under Xvfb.

A code file carries only its two SPDX header lines (a `.scs` file also keeps its
shebang); `lint-comments` refuses any other comment, so a reason lives in a
name, a small function or a test instead of a note.

## Native AOT

The published binary targets `x86-64-v3`. An application sets the optimisation
and the floor in its own project file:

```xml
<PropertyGroup>
  <OptimizationPreference>Speed</OptimizationPreference>
  <IlcInstructionSet>x86-64-v3</IlcInstructionSet>
</PropertyGroup>
```

A v3 binary does not run on a pre-Haswell CPU. An AVX-512 build is a separate
artifact: Native AOT has no per-method runtime ISA dispatch. The Unix probe
publishes with the same two settings, so the gate proves them; the libraries do
not set the ILC target, the probe and the consuming application do.

## Release

A `v*` tag runs `.github/workflows/release.yml`: it builds, tests, runs
`reuse lint`, verifies that the tag matches `VersionPrefix` and that the tag is
signed and on `main`, and attaches the source archive with its SHA-256 and the
SPDX document to the GitHub release. Core is source-only: no NuGet package is
published.

## Licence

LGPL-3.0-or-later. See [`LICENSE`](LICENSE); the licence texts that cover the
assets (MIT, OFL-1.1, Apache-2.0, BSD-3-Clause, CC-BY-SA-4.0) live in
[`LICENSES/`](LICENSES/), and the third-party components are listed in
[`THIRD-PARTY`](THIRD-PARTY). The documentation is CC BY-SA 4.0. The Scripts
interpreter is a toolchain prerequisite, installed separately and read from
`PATH`.

## Contributing and security

External contributions are **not accepted at this time**; unsolicited pull
requests or patches may be closed without review. No support, service level or
warranty is provided beyond the licences. See [`CONTRIBUTING.md`](CONTRIBUTING.md)
for the maintainer workflow and [`SECURITY.md`](SECURITY.md) for the private
vulnerability report. A fork is welcome: the licence grants use, study, change
and redistribution, and the software is delivered **as is**.
