# Deck button lifecycle QC

Candidate app source: [64cc996](https://github.com/LeadFarmer14/Orbit-Community/commit/64cc9960b91e2e1a021f62c0f2d851cf15d184af) (combined P0/P1 Deck). Test-only draft [#40](https://github.com/LeadFarmer14/Orbit-Community/pull/40). Windows [lifecycle QC run](https://github.com/LeadFarmer14/Orbit-Community/actions/runs/50984679873) passed at test commit [41f507a](https://github.com/LeadFarmer14/Orbit-Community/commit/41f507af2058b728ab609508c1f79bf945caa40d). Previous [standard Windows build/beta](https://github.com/LeadFarmer14/Orbit-Community/actions/runs/50984260833) passed on the same candidate application source. The exact final integrated release candidate must pass the checks again.

## Evidence matrix

| Scope | Windows test result / evidence | Boundary |
|---|---|---|
| Blank slot → Edit menu → Add → guided editor → Save | **Pass**: actual WinForms mouse entry point, menu and modal editor; persisted button read back. | Mouse event synthesis, not physical touchscreen. |
| All 29 catalog choices | **Pass**: actual catalog group/select, context-specific source fields, validation, save callback, exact strict disk re-read and canceled subsequent edit. Covers seven media actions, app/file/folder/website, two Windows presets, shortcut/script, Spooner, ten widgets, three page navigation actions. | Does not open third-party apps/websites or send OS input. |
| Browse app, cancel; invalid input | **Pass**: actual Windows app-picker Browse dialog canceled, field and layout untouched. Invalid required fields and a credential-bearing URL cannot save. | Native folder picker, successful browsing of a real user's installed apps, and actual browser behavior are manual. |
| Title and second label, positioning, font color, GIF, icon-only | **Pass**: actual Windows RGB picker chose a custom nondefault color; rendered preview contained that color; title/second label and color saved and reopened; local GIF dropped onto actual preview, still setting and hide-label choice persisted. Existing visual smoke checks built-in glyphs, top/center/bottom, font size and image budget. | The same font color is used for both labels; color is retained when labels are hidden. Real physical display scaling remains manual. |
| Actuate exactly once | **Pass**: actual normal-view tile pointer down/up. Media key pairs, shortcut ordering/focus guard, process/Spooner target dispatch, and page navigation checked. Benign temporary local executable and CMD marker script actually launched exactly once each. | Native media keys, other shortcuts, URL/file/folder/Windows preset launches, Spooner launch are intercepted at the external sink; no claims about the receiving application. PowerShell/BAT format supported by source, not executed here. |
| Widgets | **Pass**: nonexecuting tile, synthetic available/missing readings (including explicit N/A vs 51 FPS); no external action. | Real GPU/PresentMon/provider data, hardware and game performance aren't verified by these fixtures. |
| Edit again, cancel, I/O failure, restart | **Pass**: real editor cancel retains encoded button; blocked-directory write leaves editor and saved layout unchanged; fresh Orbit instance loads all exact GUIDs and encoded tiles. | Actual update helper/restart covered separately in standard Windows CI; real live users' upgrade path still merits manual smoke. |
| Copy/cut/paste/clear/undo | **Pass** on newly created, styled button; cross-page relocation, deep clone, atomic cut and Undo restore complete appearance. Existing tile operation smoke also covers drag, duplicate, occupied overwrite, invalid/stale cut, full page, failed write rollback. | Native touch drag physical validation pending. |
| Button presets/page presets | **Pass**: save styled button preset, read library independently, apply to a different slot, edit wording and reset color, Undo restores original while preset remains unchanged. Existing standard tests cover page preset save/apply and clone. | Local preset libraries remain separate from Deck layout-only backup. |
| Page rename/reorder/delete/navigation and missing target | **Pass**: standard page, selection, navigation and tile tests; lifecycle checks actual direct/next/previous pointer navigation. | Physical switching during actual gameplay pending. |
| Backup/restore/reset | **Pass**: every created action round-trips through strict backup parser; existing Windows recovery integration covers native cancel, locked-file rollback, restored-layout reopen and retained valid hotkeys, dedicated backup test covers v1–v4 and malicious input. | Actual Save As/Restore file picker navigation and real-user local relinking are manual. |
| Scale, accessibility, input | **Pass** in standard Windows smoke for requested 740×480, 1280×720 and 2560×720 layouts (bounded by runner work area), simulated DPI, native keyboard and accessibility tree. | Real multi-monitor 2560×720, differing DPI, touch hardware, actual assistive technology and game focus remain manual. |

## Running the QC

`build.cmd` verifies production code unchanged. Run `powershell -NoProfile -File tests\deck-lifecycle-qc.ps1` on an isolated Windows CI runner. The script copies source to a unique temporary directory and instruments only four external native action sinks in `Execute` (key emission, process start, Spooner launch and foreground query). Nothing is changed in the checkout or shipped binary. Actual editor, pointer handling, validation, settings, rendering, navigation, persistence, and undo code remain intact. Synthetic paths/data only; the only real child processes are harmless test-owned local marker fixtures. No real volume changes, website visits, messages, game input or personal data.

## Release gate

- [ ] Exact final integrated SHA: production Windows build, standard beta/visual tests, dedicated backup and lifecycle QC all green.
- [ ] Review any subsequent action or dialog change against this matrix; do not infer green from a previous branch.
- [ ] No known data loss, failed applicable test or false functionality claim. Document actual manual outstanding items and owner decision before release.
- [ ] Physical touch/DPI/monitor and real app/provider/game conditions are explicitly separate from CI. Do not label them verified until tested.
- [ ] Check release updater/changelog separately. No deployment is performed by this test or report.
