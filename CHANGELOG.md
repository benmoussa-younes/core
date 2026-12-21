# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.6.0] - 2026-12-21

### Added

- Portable background ports in `Core.Platform`: `IBackgroundService`
  (`IsTrayAvailableAsync`, `GetCapabilitiesAsync`, `RequestBackgroundAsync`,
  `SetStatusAsync`, `ClearStatusAsync`), optional `IBackgroundHostServices`,
  `BackgroundRequest` (with a nullable `ResponseTimeout`; the Linux adapter
  defaults a null value to 60 s), `BackgroundRequestResult`,
  `BackgroundCapabilities` and the nullable `CorePlatform.Background`
  property. Existing custom `ICoreHostServices` implementations stay source
  compatible.
- Linux `org.freedesktop.portal.Background` support (`RequestBackground` with
  reason, autostart and handle token; `SetStatus` v2 with a single-line
  message of at most 96 characters; `ClearStatusAsync` sending an empty
  message; capability query with portal version/background/autostart/status),
  `PortalWindowIdentity` deriving an `x11:` parent window handle (explicit
  `ParentWindow` overrides it), the `org.kde.StatusNotifierWatcher` probe and
  a session-bus `org.freedesktop.Notifications` notifier with a default
  `Open` action that shows and raises the window, product actions exposed as
  `NotificationActionInvoked` (`IActionableNotifier`, `NotificationAction`,
  `NotificationActionEvent`), notification ids, `replaces_id` from
  `NotificationRequest.ReplaceId`, `CloseNotificationAsync`,
  `NotificationClosed` (`NotificationClosedEvent`) and non-notifying
  availability (`INotifierStatus`), with `Tmds.DBus.Protocol` `0.95.2`
  referenced only by `Core.Platform.Linux`.
- One consumer background API, `CoreHost.Background` (`IBackgroundController`),
  covering the close policy (`CloseBehavior.Background`, with
  `CloseBehavior.Quit` as the default),
  pre-hide `BackgroundCloseRequested` approval/veto (`BackgroundRequested`
  after hide), `IsTrayAvailable`/`ShowTray`/`HideTray`,
  `RefreshTrayAvailabilityAsync`/`TrayAvailabilityChanged`/`TrayActivated`,
  `ShowWindow`, `GetCapabilitiesAsync`, `RequestBackgroundAsync`,
  `SetStatusAsync`, `ClearStatusAsync`, `NotifyAsync`,
  `CloseNotificationAsync`, `BackgroundRequested`,
  `NotificationActionInvoked` (product actions; the default action shows and
  raises the window) and `NotificationClosed`;
  `ITrayService.IsAvailable` gates tray operations. A headless test project
  proves the background contracts compose without `Core.UI` or Avalonia.
- The six catalog accents (`AccentEmerald`, `AccentBlue`, `AccentViolet`,
  `AccentAmber`, `AccentRose`, `AccentCyan`) each define Light and Dark anchor
  colours and derive complete accent token sets: `AccentBrush`,
  `AccentStrongBrush`, `AccentWashBrush`, `AccentTextBrush`, `OnAccentBrush`,
  `FocusBrush`, `HoverBrush`, `SelectionBrush`, `SelectedBrush`,
  `PrimaryBrush`, `PrimaryForegroundBrush`, picker/scrollbar/selection
  surfaces and `CodeAccentBrush`. `OnAccent` and `PrimaryForegroundBrush` are
  chosen by contrast to meet WCAG AA.

### Changed

- `CoreApplication.ApplyAccent`/`SetAccent` and `AppearanceService` update
  Light and Dark accent tokens and both Fluent palettes independently;
  `AppearanceService.Apply` restores the default emerald pair when the stored
  accent key is missing or unknown. The default remains Light `#047857`,
  Dark `#6FC7A6`.
- Avalonia packages updated to 12.2.2.
- `CloseBehavior.HideToTray` is replaced by tray-independent
  `CloseBehavior.Background`; the default remains `CloseBehavior.Quit`.
  Background close waits for the optional pre-hide approval hook before
  hiding, hides the window and keeps the host alive on approval, activation
  shows and raises the hidden window, explicit `QuitAsync` bypasses hide, and
  tray operations are safe no-ops or refreshable when the watcher probe
  reports unavailable or appears later.
- `LinuxCoreHostServices.CreateNotifier` returns the session-bus notifier;
  `NotifySendNotifier` remains available for source compatibility.
- Missing, malformed or mismatched portal/D-Bus replies, version 1, unknown
  methods, denied requests, timeouts, broken session factories and dropped
  sessions degrade to `Result`/`CoreError`; unhealthy sessions are disposed
  and replaced on retry rather than crashing the host.
- The legacy mark document and brand wording are removed from the README,
  showcase and third-party notes; the showcase uses the owner namespace.
- The release workflow's `release` job declares the `release` environment.

## [0.5.0] - 2026-12-17

### Added

- `Core.UI.Showcase`: a tabbed showcase application (Theme, Buttons, Inputs,
  Collections, Containers, Navigation, Text & Media, Overlays & Shell) that
  demonstrates the shared theme in Light and Dark, every shared control and
  token, the Avalonia containers, navigation pages (TabbedPage, ContentPage,
  CarouselPage, DrawerPage, PipsPager), the scroll bars and the CoreWindow
  header chrome, toolbar commands, notifications and dialogs. `--light` and
  `--dark` select the startup variant for screenshots.
- `CoreApplication` merges the shared theme by default: a consumer whose
  `App.axaml` declares no resources or styles gets the tokens, icons, accents,
  controls and the Verdant Signal Fluent palette in both variants. Existing
  explicit includes keep working.
- Scroll bar resources (thumb, track, hover, pressed, disabled, arrow and
  button colours) are defined in the shared tokens for Light and Dark.
- Notifications are dismissible by default: every banner carries the close
  glyph and every toast carries its dismiss glyph, both controlled by
  `NotificationOptions.IsBannerDismissible` and `IsToastDismissible` (default
  true). The toast timeout stays the configured `ToastDuration` (4 s default),
  and a toast closes individually from its glyph.
- `CoreApplication` loads the Verdant Signal palette into `FluentTheme` for both
  variants (accent, surfaces, text, error, lists) so the controls the shared
  styles do not own (check boxes, radio buttons, combo boxes, sliders, progress
  bars, expanders) follow the theme in Light and Dark.

### Changed

- `Core.UI` tokens adopt the softened Verdant Signal light and dark palette:
  the dark page is `#1A2622`, the card `#22302B` and the raised surface
  `#2A3B34` instead of near-black, the dark text is `#DCE8E2` and the muted ink
  `#A6BAB2`, the dark accent is `#6FC7A6` with `#8BD6BA` strong, the dark
  warning `#D8A85E` with `#3B2C18` wash, the selection `#2A5A4B` and the
  danger wash `#572A25`; the light surface is `#FBFCFA`. The Branding source
  tokens (`brand-tokens.json`, `palette.json`, `brand.css`, `gtk-brand.css`,
  `avalonia-brand.axaml`, `README.md`) carry the same values.
- The `CoreWindow` frame and `CoreDialog` frame use the shared
  `WindowCornerRadius` (12) with a transparent window background and a one
  pixel rule border; a maximized or full-screen window drops the radius. The
  Fluent palette carries the lifted dark surfaces so expanders, calendars and
  tab items are no longer black.
- Date and time pickers use the shared type size and vertically centred host
  text; the date picker and time picker button colours follow the shared
  tokens in Light and Dark.
- Status tones are carried by background and glyph as well as the border: the
  banner and each toast use the severity wash, tone text and a severity glyph
  (information, check, warning, cross); the `StatusChip` is a wash pill with
  tone text and dot. The warning, danger and success surfaces use the wash,
  tone border and a glyph.
- The showcase layouts adapt to window resizing: the scroll sample keeps its
  content left-aligned with a minimum scroll width (no centred gap on a wide
  window, horizontal scroll on a narrow one), the container and overlay pages
  wrap their columns, and the window minimum size is 860x560 so the tab strip
  stays visible.
- Default spacing tokens and control metrics are defined in the shared tokens:
  control, field, list item, menu item, card, tab item, chip, tooltip,
  expander header padding and the control/field min-heights; the shared
  styles apply them to buttons, fields, lists, tabs, combo boxes, menu items,
  tree items, sliders, progress bars, check boxes and radio buttons.
- `Core.UI` tokens cover page, card, raised, overlay, ink, muted ink, rule,
  accent, accent-strong, accent-wash, on-accent, focus, hover, selection, warn,
  danger, success, code and inline surfaces. The former token names remain as
  aliases so products keep building.
- The interface family is Inter and the type scale is the desktop scale
  (caption 12, small 13, body 14, section 16, title 20, display 28); radii are
  6 for controls, 8 for surfaces and 12 for dialogs.
- Shared control styles cover Button, ToggleButton, TextBox, ListBox row, focus
  rings, TabControl/TabItem and the Expander header, so products no longer
  restate them.
- The checked ToggleButton uses the primary accent with the on-accent
  foreground in both variants; the dark danger surface is `#572A25` so it reads
  apart from the `#1A2622` page.

## [0.4.2] - 2026-12-09

### Added

- `INotificationService.Options` carries a `NotificationOptions`: the toast
  duration (default 4 s), its placement (`BottomRight`, the v0.4.1 corner, or
  `TopCenter`), a stretched width capped at 720 px, and a close button for a
  dismissible banner. The defaults reproduce v0.4.1, so a product that sets
  nothing sees no change; a product that sets the options gives a long error a
  readable top-centre message and lets the operator close a persistent banner.

### Changed

- The public API pair and its analyzer are gone: the compiler and the tests are
  the contract, and no XML documentation file is generated.
- The source tree drops every code comment beyond the two SPDX header lines; the
  linter checks the whole file now, and the copyright address is
  `younes.benmoussa@bit-crafts.com` in every header, `NOTICE` and `REUSE.toml`.
- The build and test packages take their latest patches: Avalonia 12.2.1,
  Microsoft.NET.Test.Sdk 18.13.0, `xunit.v3.mtp-off` 4.0.4 and
  `xunit.runner.visualstudio` 4.0.2.

## [0.4.1] - 2026-12-07

### Changed

- The concurrency cursors take a unit-step fast path: `ClaimCursor.TryClaim`
  and `ChunkCursor.IndexAt` skip the `Int128` multiply when the range cannot
  leave `long`, and the static slice increments instead of adding in `Int128`.
  The AOT cursor kernel measures 0.23–0.54 ns/item for the index mapping, down
  from 1.36–2.36; the strided claim stayed within noise of the unit-step claim
  in the merged benchmark (1.866 against 1.858 ns/item).
- `WorkPartition.ClaimOne` and `ConcurrencyOptions.Partition` state the caller
  contract: a CPU-bound caller keeps the `ClaimChunk` default; `ClaimOne` is
  for a prompt child abort.
- Native AOT targets `x86-64-v3` (AVX2, BMI2, FMA; Haswell 2013+), a raised CPU
  floor. The Unix probe publishes with `OptimizationPreference=Speed` and
  `IlcInstructionSet=x86-64-v3`; CI checks both in the ILC response file and the
  README states the consumer contract. A v4 (AVX-512) build is a separate
  artifact: the build host has no AVX-512.
- `lint-comments` refuses a code file that does not open with the two SPDX
  header lines, and accepts those lines as licence metadata instead of refusing
  them as narration. Every code file now carries its header: the C# files added
  since 0.1.0 and the scripts programs had lost it, which `reuse lint` could not
  report because `REUSE.toml` covers every path.
- CI pins the Scripts interpreter 0.3.0 by version and SHA-256 instead of 0.1.2.
- `gate.scs` rejects an argument it does not know with one `VERDICT: FAIL` and
  exit 1 instead of running the fast gate under a green verdict, and quotes that
  argument as JSON text so a newline cannot forge a log line.

## [0.4.0] - 2026-11-24

### Added

- `UnixPipe.Create()` returns both ends of a pipe opened with
  `pipe2(O_CLOEXEC)`; `TryWriteAll` writes every byte (the prefix is reported on
  failure) and reports `EPIPE` when the reader is gone, `CloseWrite` closes the
  write end so the reader reaches end-of-file after draining the buffer, and
  disposing closes both ends.
- `UnixProcessSpawn.Start` starts a child with `posix_spawn` and no shell: an
  absolute program, explicit arguments, environment and working directory, and
  parent-to-child descriptor mappings. `UnixChildProcess` reaps it without
  blocking (`TryWait`) and signals the child or its process group
  (`TrySignal`). The `/proc` scan closes every descriptor it observes except
  the sources and the targets, a source that is not a target is closed after its
  duplication, and `addclosefrom_np` closes the close-from base (3 or the highest
  target plus one) and above, skipped when the base reaches the soft limit. A
  descriptor at or above the soft `RLIMIT_NOFILE` cannot be closed by a file
  action, so the spawn is refused with `InvalidArgument` unless it is
  close-on-exec, which the exec closes. The child is a session leader; a source
  that is also a target is duplicated.
  `LinuxErrno` names `ESRCH`, `E2BIG`, `ENOEXEC`, `ECHILD` and `ETXTBSY`, and
  `CoreErrorCodes.UnixSpawnFailed` is `unix.spawn`.

- `UnixPseudoTerminal.Create()` opens a pseudo-terminal with `posix_openpt`,
  `grantpt` and `unlockpt`: the master is close-on-exec, and the slave belongs
  to the caller with the group and mode of the devpts mount (0600 by default).
  `TryGetSize`/`TrySetSize` read and write the window
  size (`TIOCGWINSZ`/`TIOCSWINSZ`) and `SlavePath` names the device.
  `UnixSpawnRequest` takes the terminal: the child opens the slave on descriptors
  0, 1 and 2 and, as a session leader, acquires it as its controlling terminal;
  such a request cannot map those three descriptors. `UnixTerminalRawMode`
  applies the `cfmakeraw` attributes to a terminal for the lifetime of the
  object and restores the previous ones on dispose.

### Security

- `UnixPipe` opens both ends close-on-exec, so a child that execs without being
  given the read end cannot inherit it; the .NET runtime normally ignores
  `SIGPIPE`, so a write to a closed reader returns `LinuxErrno.BrokenPipe` (a
  host that restores `SIG_DFL` must ignore or handle it, as blocking only leaves
  the signal pending).
- `UnixProcessSpawn` passes the environment explicitly (the parent's is not
  inherited), closes every descriptor the `/proc/self/fd` scan observes except
  the sources and the targets, lets `addclosefrom_np` close the close-from base
  and above, refuses a descriptor left at or above a lowered soft
  `RLIMIT_NOFILE`, starts the program without a shell or a `PATH` lookup, and
  resets `SIGPIPE` to the default at exec (a .NET child's runtime may ignore it
  again). The caller keeps its other descriptors close-on-exec or ensures no
  other thread opens a non-CLOEXEC one during the spawn.

## [0.3.0] - 2026-11-23

### Added

- `UnixPeerCredentials` and `UnixSocket.TryGetPeerCredentials` read the peer
  identity of a connected Unix domain socket (`SO_PEERCRED`) through the BCL,
  so the peer-credentials path adds no libc import; a listening or unconnected
  socket is refused with `LinuxErrno.NotConnected`, a socket without peer
  credentials with `ProtocolNotAvailable`, and `LinuxErrno` names both
  (107, 92). `SingleInstanceLock` uses the same helper.
- `UnixLockedMemory.Lock(byte[])` pins a caller buffer and calls `mlock`;
  `Dispose` zeroes it before `munlock`, and a refused lock returns a
  `CoreError("unix.mlock")`.
- `UnixProcessControl` sets the dumpable and no-new-privileges flags and the
  thread name; `UnixProcessLimits` reads and writes the kernel resource limits;
  `UnixMaskScope` applies a process `umask` and restores it.
- `UnixTerminalEcho.Disable(int)` turns terminal echo off and restores the
  previous attributes on dispose; `TryGetEcho` reads the flag without changing
  it, and a non-terminal descriptor is refused with `NotATty` (25).
- `UnixSocket.TrySend`/`TryReceive` attach and receive file descriptors
  (`SCM_RIGHTS`, `MSG_CMSG_CLOEXEC`), `TrySetPassCredentials` enables the
  per-message sender credentials, and a truncated control buffer fails with
  `MessageTooLong` after closing every descriptor it installed.

### Security

- NuGet restores require a package signature trusted by the configured nuget.org
  repository or Microsoft author certificates.
- The Unix surface keeps secrets out of swap (`UnixLockedMemory` zeroes before
  `munlock`), lets a process turn off dumpable and tracing (`UnixProcessControl`)
  and set its no-new-privileges flag, exposes the kernel resource limits
  (`UnixProcessLimits`), hides a passphrase with terminal echo control, receives
  descriptors close-on-exec, and never leaks a descriptor on a refused or
  truncated message. `UnixMaskScope` applies the caller's mask and restores it
  (the tests use 0077). `SO_PEERCRED` identifies a connected peer and refuses a
  listening socket.

### Changed

- CI installs the Scripts interpreter from its pinned release and runs the same
  gate as the maintainer, so the comment form, the architecture checks and the
  build/test ordering apply to every pull request.
- The gate reads the version from `Directory.Build.props` and checks every
  evaluated `PackageReference` against `THIRD-PARTY`; the restore requires signed
  packages, and CI publishes the Unix probe with its ILC count and native
  self-test.
- Avalonia 12.2.0, xunit.v3.mtp-off 4.0.3, xunit.runner.visualstudio 4.0.1,
  Microsoft.NET.Test.Sdk 18.12.0, Microsoft.CodeAnalysis.PublicApiAnalyzers
  5.6.0 and coverlet.collector 10.1.1.
- The file system and directory handles refuse a path that contains a NUL or is
  too large to encode; the text store and the process runner state their
  follow-link and trusted-caller contracts.

## [0.2.3] - 2026-11-22

### Added

- `HeaderBar.IsDirty` shows a dot before the title; a view with a tab keeps the
  marker on the tab, and the header carries it for a view without one. The dot
  follows the theme and the accent, and `ClearChrome` removes it.

### Changed

- The gate runs `lint-comments` on the lines added since the base and
  `test-lint-comments` on a git fixture, and a failed build stops the test step
  instead of running it on the previous binaries. A build failure now reports the
  compiler error lines.

## [0.2.2] - 2026-11-21

### Added

- `SingleInstanceSocketName.For(vendor, application)` builds
  `<vendor>-<application>.socket` for a product whose runtime directory is
  already per-user. Both parts are validated path components, and the
  three-argument overload is unchanged.
- `CoreHostOptions.IncludeUserInSingleInstanceName` selects the socket name. Its
  default, `true`, keeps the released
  `<vendor>-<application>-<user>.sock`; `false` uses
  `<vendor>-<application>.socket` and reads no user name.

### Changed

- With `IncludeUserInSingleInstanceName: false`, `CoreHost.Create` no longer
  calls `Environment.UserName` and names the single-instance socket and its
  `.lock` after the vendor and the application only.

### Security

- The user-less name is correct only when `XDG_RUNTIME_DIR` is per-user and
  owner-only, as the XDG base directory specification requires. The default that
  carries the user stays the safe choice for a runtime directory shared by
  mistake.

## [0.2.1] - 2026-11-21

### Added

- `AboutDialog` accepts an `ISystemLinkLauncher`. When it is supplied, every link
  goes through the shell's scheme validation, so the platform launcher never sees
  an unvalidated `file:` or `smb:` URL. The parameter is optional: an existing
  construction keeps the platform navigation. A relative URL is refused when the
  dialog is constructed instead of failing inside the click handler.

### Changed

- The shell routes a programming fault from a lifecycle callback to
  `CoreApplication.ReportUnhandledException`, which writes the crash log, in
  addition to the banner the operator sees. An I/O, cancellation or disposal
  failure is a banner and a warning in the application log, because the operator
  can act on it.

## [0.2.0] - 2026-11-21

Security and robustness fixes from the 0.1.1 audit, the diagnostics composition
and a GUI integration suite. Every rule below landed with the test that failed
before it.

### Added

- `CoreDiagnostics` composes the application log, the operation journal and the
  crash log below the XDG state directory (`<state>/<vendor>/<application>`), and
  `CoreApplication.Diagnostics` gives a product without a host the same durable
  sink: an unhandled exception reaches both files instead of being lost.
  `ApplicationPaths` declares the three file names.
- `tests/Core.UI.IntegrationTests` hosts Avalonia on the real X11 backend, for the
  two facts the headless suite cannot prove: the dispatcher refuses a foreign
  thread, and a shell window reaches a compositor. It runs in CI under Xvfb.

### Changed

- The committed file mode is the intersection of the requested mode and the
  destination's: a commit never widens access, and an owner-only save repairs an
  over-permissive file. `EnsureDirectory` no longer tightens a pre-existing
  directory; it creates owner-only and refuses group- or world-writable.
- `CoreHost.Attach` writes the application log as well as the crash log, and
  `ShutdownAsync` restores the application's previous last-chance handler.
- `CoreApplication.ReportUnhandledException` no longer throws for the failure it
  reports: a handler or a sink that throws cannot take the process down.
- `TrayService.Show` reuses its native menu when the command set and the tooltip
  are unchanged.

### Security

- An owner-only save narrows an existing settings file to 0600 instead of
  preserving a wider mode, and a commit never widens a destination's access.
- A settings directory is created owner-only; a pre-existing one is checked for
  group or world write access, never re-chmoded, so a 0750 state directory
  survives and a directory owned by another user no longer fails with EPERM.
- A path with an interior NUL is refused by the platform encoder instead of being
  silently truncated at the NUL.
- Clearing a settings file removes only a regular file, so it no longer unlinks a
  symbolic link that loading and saving refuse.
- Two vendors that share an application name no longer share one single-instance
  socket; the name is built by `SingleInstanceSocketName`.
- A password prompt clears its field and its mask when it closes.
- A host that has shut down no longer raises activation, and it restores the
  application's last-chance handler on shutdown.
- The application survives an exception thrown from the dispatcher: it is reported
  once to the crash log and marked handled, instead of killing the process and
  writing the same entry twice.
- An unhandled exception reaches the application log as well as the crash log, and
  the home directory is redacted wherever it appears in a line, not only when the
  line is a bare path. Secrets are scrubbed before the line is capped.
- A UI service called from a foreign thread fails fast (`VerifyAccess`) instead of
  mutating the visual tree off the UI thread, and the dialog gate keeps the
  caller's context across its await. A cancellation raised while the dispatcher
  shuts down releases the gate instead of waiting for a post that never runs.
- A control character in `XDG_STATE_HOME` falls back to the spec default instead
  of throwing, a state directory that is a symbolic link is refused, and every
  state component the host creates is owner-only.
- A folder picked from a remote URI (`smb://`, `sftp://`, `http://`) no longer maps
  to a local path such as `/share`; the picker returns no path.

### Fixed

- The tray menu is reused when the command set and the tooltip are unchanged,
  instead of rebuilding the DBus menu on every publication.
- The modal layer is released only by the dialog that owns it: a stale completion
  no longer re-enables the shell under another overlay.
- A saved placement with a NaN or out-of-range size is ignored, and quitting then
  closing writes the placement once instead of twice.
- A closed presenter is no longer retained by the window for its whole lifetime.
- Each toast expires on its own deadline instead of a single timer that a stream of
  toasts re-armed forever; a burst keeps the ten most recent, and a live theme
  switch re-resolves the brushes of the toasts already showing.

## [0.1.1] - 2026-11-17

Security hardening for the raw Linux walker.

### Security

- Harden `RawFileWalker` name handling: derive the `openat` pointer from a
  bounds-checked array index instead of unchecked pointer arithmetic. This
  addresses the CodeQL `cs/unvalidated-local-pointer-arithmetic` finding
  (CWE-119, CWE-120, CWE-122, CWE-788). The pre-fix code held the same
  invariant in `ReadEntries`; the new form makes the bound explicit.
- Add a regression test with 300 long names so the 64 KiB name buffer grows
  and the long-name `openat` path stays covered.

## [0.1.0] - 2026-11-16

First public source release.

### Added

- **`Core`** — the zero-dependency kernel: `Result` / `Result<T>`, `CoreError`
  and its code catalogue, `ByteSize`, `PathPattern`, `PathComponent`,
  `PathRedaction`, `ICapability`, the application paths, the process seam,
  diagnostics, validation, text primitives and the units of measure.
- **`Core.Platform`** — the OS ports and the explicit composition: `IFileSystem`,
  `IAtomicFileWriter`, `IMemoryMapping`, `IPathResolver`, `ISingleInstance`,
  `ICoreHostServices` and `CorePlatform`.
- **`Core.Platform.Linux`** — the Linux adapters: the file system, directory
  reader, raw `mmap`, atomic writer, owner-only rotated diagnostics, Unix-domain
  single-instance lock, process runner, raw walker, XDG resolution and
  `LinuxPlatform`.
- **`Core.IO`** — the portable algorithms: descriptor-pinned directory walk,
  file metadata, safe streaming reads and writes, the read-only memory-mapped
  file, the parallel record scan and index, and the generic block pipeline.
- **`Core.Concurrency`** — the bounded worker pool, the cooperative abort model,
  the work partitioners and the CPU-topology probe.
- **`Core.Serialization`** — the canonical `DataDocument`/`DataTable` model, the
  JSON, CSV and INI codecs, the atomic `DataFileStore`, the typed mapping layer
  and the table/view/join/projection helpers.
- **`Core.Mvp`** — the passive-view MVP contracts: `IService`, `IModel`, `IView`,
  `IPresenter<TView>` and `PresenterBase<TView>`. Command activation carries the
  active view, so a background presenter can ignore another tab's command.
- **`Core.UI`** — the shared Avalonia shell: host bootstrap on `CorePlatform`,
  platform selection (Win32, macOS, Wayland, X11), theme and accent tokens,
  controls, the GNOME header bar and Adwaita window, dialogs, preferences,
  notifications, the tray, the file picker and the clipboard. The shell owns
  tabs and the navigation stack, the presenter initialize/activate/deactivate/
  dispose lifecycle, modal confirmation and prompt overlays, and an awaitable
  quit path (`QuitAsync`) that lets a product flush before shutdown.

### Notes

- Core is source-only: a consumer references the projects directly, no NuGet
  package is produced.
- External contributions are not accepted at this time. No support, service
  level or warranty is provided beyond the licences.
- Licence: LGPL-3.0-or-later; the documentation is CC BY-SA 4.0. The the Scripts interpreter
  scripts project is vendored by source, not as a binary, under
  GPL-3.0-or-later; its complete source and licence ship in the vendored tree.
- Every file under `src/**` and `tests/**` carries SPDX copyright and licence
  headers; non-commentable `.txt` files use `.license` sidecars.
- The texts in `LICENSES/` are the official Apache, GNU, Creative Commons and
  SPDX License List texts; the project `LICENSE` embeds the official LGPL text.

[0.6.0]: https://github.com/benmoussa-younes/core/releases/tag/v0.6.0

[0.5.0]: https://github.com/benmoussa-younes/core/releases/tag/v0.5.0

[0.4.2]: https://github.com/benmoussa-younes/core/releases/tag/v0.4.2

[0.4.1]: https://github.com/benmoussa-younes/core/releases/tag/v0.4.1

[0.4.0]: https://github.com/benmoussa-younes/core/releases/tag/v0.4.0

[0.3.0]: https://github.com/benmoussa-younes/core/releases/tag/v0.3.0

[0.2.1]: https://github.com/benmoussa-younes/core/releases/tag/v0.2.1

[0.2.0]: https://github.com/benmoussa-younes/core/releases/tag/v0.2.0

[0.1.1]: https://github.com/benmoussa-younes/core/releases/tag/v0.1.1

[0.1.0]: https://github.com/benmoussa-younes/core/releases/tag/v0.1.0
