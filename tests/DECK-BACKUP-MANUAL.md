# Deck backup and recovery acceptance

Open Preferences → Deck backup and recovery. Backups are local, newly named `.orbitdeck` files. They contain button labels, addresses, local path references, action and style settings, and page GUIDs. There is no automatic sharing, network upload, package extraction, copied linked artwork, or navigation hotkey export. Keep backups private, especially when websites contain private query parameters; use only trusted backups. Missing files can be reassigned using Check links / relink. An image or executable is not bundled by backup; existing files remain untouched. Reset preserves unrelated preferences and requires a recovery backup.

## Windows tests to record on the exact combined candidate

Use a disposable Windows user/profile and non-sensitive synthetic button targets; do not use a real player's layout.

- Create two named pages with media, a benign local file, a local image, HTTP(S) test URL and a shortcut. Configure a page-specific and global navigation hotkey. Save a new backup; inspect that it only includes the layout and does not contain unrelated settings. A second attempt to use the same filename must fail without replacing the original.
- Save dialog Cancel, privacy prompt Cancel, restore picker Cancel, preview No, replacement recovery Save As Cancel, and reset No: existing layout, selection, hotkeys, and config on disk remain unchanged.
- Change the original layout. Restore the backup; confirm preview page/button counts, page names and warning. Confirm replacement and save a distinct recovery copy. Page IDs, labels, links, positions, style, and GIF preference match backup; unrelated preferences and matching local hotkeys unchanged. No imported actions have launched.
- Restart. Retained layout and matching hotkeys persist. Unmatched page shortcuts cannot navigate and should be pruned from local storage; remaining global hotkeys work. Confirm restored selected page behavior against page manager.
- Restore legacy v1, v2, v3 fixtures from the isolated test profile. Empty legacy placeholders may disappear; named/populated legacy pages survive. Original files remain untouched. Verify current v4 format round-trips.
- Try corrupt, truncated, unsupported version, duplicate IDs, oversized input, malformed styles, URL credentials, network/device/relative/traversal path fixtures. All rejected before mutation. Apply write denial to the disposable config directory and verify failed restore preserves the in-memory layout and existing config; restore remains possible after write access returns.
- Move a benign fixture and its icon. Check links / relink lists the affected page and slot; edit lets you choose a new location. Cancel keeps original button. Relink and verify normal tile behavior. Click a missing file button and confirm clear recovery prompt; choosing Edit does not execute the target.
- Reset: explicitly confirm, save recovery backup, see only Home and six media controls. Restart, verify unrelated settings. Restore the recovery file and verify the pre-reset pages. No linked artwork or other files were deleted.
- Check keyboard Tab and Escape, narrow screen, 150% DPI, mouse and actual touchscreen. Verify dialogs do not steal in-game focus or trigger shortcuts while editing. Test game-focus transitions and normal background usage.
- Log physical testing and screenshots separately; CI synthetic fixtures do not prove real touch, DPI, focus, or dialog usability.

Automated format/IO check: run `build.cmd`, then Windows PowerShell ` .\tests\deck-backup.ps1 `. The check does not instantiate or interact with the running app and uses only synthetic fixtures in a temporary directory.

Integration: use the shared page manager transaction for whole-layout commits and clear tile-session history after successful restore/reset. That removes duplicate layout state logic when the coordinated Deck work lands.
