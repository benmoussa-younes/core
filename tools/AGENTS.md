<!-- SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com> -->
<!-- SPDX-License-Identifier: CC-BY-SA-4.0 -->

# tools

- `tools/scripts/binaries/gate.scs` is read-only for tracked files: it clears the
  ignored `TestResults/`, writes one TRX per listed test project there (the GUI
  integration suite excepted) and writes the step log to
  `$TMPDIR/opencode/core/logs/gate.log` (`--log <path>` overrides it), nothing
  else in the tree; it fails when a test project is missing from the list or a
  TRX holds no result, and when `TestResults` cannot be cleared.
- `tools/scripts/binaries/lint-comments [--base <rev>] [<repository>]` refuses
  every comment a code file carries beyond its two SPDX header lines; a `.scs`
  file also keeps its shebang. Every code file opens with the two SPDX header
  lines; a file without them is refused, so a removal is never silent. It reads
  the tracked and untracked files, and writes nothing. `--base` is accepted for
  the old callers and no longer changes the scan.
- `tools/scripts/binaries/test-lint-comments` proves the linter on a git fixture
  under `/tmp/opencode/`; it writes nothing in the repository.
- `tools/scripts/binaries/test-gate` proves the gate's parser: it runs the gate
  with an unknown option, an empty token and one carrying a newline, and with
  `--aot` before an unknown token, and requires exit 2, an empty stdout, the
  JSON-quoted token and no verdict line; it also proves `--list` and `--help`
  exit 0 without running a check. The child carries a deadline so a broken guard
  fails instead of letting the run nest. It writes nothing.
- `tools/scripts/modules/` holds the shared blocks (`verdict`, `repo`, `report`,
  `secrets`, `contract`, `fs`, `testkit`) and the `gate-<concern>` routes; a
  route orchestrates and returns findings, and a new block descends here before
  it is copied.
