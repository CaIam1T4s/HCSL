# Repository guidance

This repository publishes product code; user-facing documentation will be added
in a later version. Internal planning notes, manual-verification records, and
development skills are kept local (see `.gitignore`) and are not published.

## Editing code

Make code and XAML changes with targeted `edit` calls, one precise block at a time. Use a script
(for example python) only for a bulk replacement that applies the same change verbatim across many
files, and check the resulting `git diff` by hand afterwards.

Keep scaffold directories separate from implemented projects: only add a project
to the solution when its project file and implementation exist. Report build and
runtime verification limits accurately.

Architecture and placement rules follow the existing solution and project files;
do not add platform logic to ViewModels or UI projects, and keep the dependency
direction `Application → Core`, `Infrastructure → Application + Core`.

## Commits and reversions

For all future changes, automatically make a separate commit after completing
and verifying each small, coherent unit of work. Use `type(scope):` commit
messages and do not include unrelated working-tree changes.

If the user explicitly rejects a change, automatically revert only that change.
Use `git revert` for an isolated committed change; otherwise make and commit a
targeted inverse change. Preserve unrelated work and do not rewrite history.

## Verification

Build only the affected project (`dotnet build <project> -c Debug --no-restore -v:q`) and run only the
matching test section (`dotnet run --project tests/<suite> -c Debug --no-build -- --only <section>`).
Use Debug for routine builds and verification. Keep Host Debug output in
`src/HCSL.Host/bin/Debug/net10.0` and launch the Host from that directory. Do not redirect
Debug builds to temporary output directories. The operator authorizes interrupting the running Host and CS2 servers it manages when needed to build a new Host; stop only those owned processes, preserve unrelated processes, and report the interruption in the verification result. Windows client functionality must behave the same in
Debug and Release; do not gate Windows client capabilities behind `DEBUG`.

**Never run the full suite** (`./build/test-fast.sh full`) without explicit permission from the
operator. When permission is given, say which sections will run and why before starting, and
report build success separately from tests and from real runtime verification.

## Development skills

`skills/` holds the development skills that stay out of the published tree (see `.gitignore`).
Load the matching skill before the work starts, not after it:

| Skill | Read it when |
|---|---|
| `skills/audit-before-change/SKILL.md` | any bug fix, feature, refactor or long debugging session: evidence-first audit table, implementation order, small gates, end-of-session cleanup |
| `skills/cs2-project-architecture/SKILL.md` | placing or moving host, player client, TUI, daemon or plugin code; project dependencies and feature boundaries |
| `skills/hcsl-overlay-surfaces/SKILL.md` | adding or reviewing any dialog, drawer, popover, menu, toast, tooltip or other floating surface: 80% material opacity and backdrop blur |
| `skills/tkcode-arc/SKILL.md` | any Avalonia/TKCode.Arc screen: component choice, design tokens, motion, copy, accessibility; finish by running its `checklist.md` |

Do not invoke Spyglass synchronously and wait for it to return. The Spyglass GUI, `spyglass mcp --http`, and `spyglass run` are long-running processes. Start them in a separate process, then verify readiness through the listening port, process state, or MCP connection; stop them explicitly when verification is complete. `spyglass run` must launch the actual Debug Host from `src/HCSL.Host/bin/Debug/net10.0` when runtime UI verification is intended.


- **Arc table row rules at fractional scaling**: with `RowHeight = 52` and a display scale such as
  1.104, Spyglass measured row pitches of 51.6 / 51.7 / 52.5, so the 1px rule Arc draws inside a
  row is sometimes blended away between two rows' backgrounds. A self-drawn, pixel-snapped
  separator layer was tried and reverted: the occasional missing rule is accepted for now. Do not
  re-raise it without an operator decision.
