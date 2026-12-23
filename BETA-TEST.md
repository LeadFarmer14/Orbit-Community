# Orbit Community user and test guide

Orbit Community is a portable Windows dashboard and touchscreen Deck. It is an independent project and does not include or require Spooner Systems or a CORSAIR device.

## Install the current release

1. On the [official latest release](https://github.com/LeadFarmer14/Orbit-Community/releases/tag/v0.7.4), use **Manual Windows download** for **ORBIT-App-win-x64.zip**. If the manual asset is not listed, **Orbit-Community-win-x64.zip** still works. The automatically generated source archives do not contain the app.
2. On **64-bit Windows with .NET Framework 4.8 or newer**, extract the ZIP to a local folder you can write to, such as Documents. Open **ORBIT App → Orbit.exe** (or `Orbit.exe` in the folder where you extracted the flat ZIP), not from inside the archive. The executable is unsigned; check that the ZIP came from the repository linked above before running it.
3. Use the **settings gear** to choose a display, accent, and data sources. **F11** toggles full screen. Assign a **Deck navigation** button (next, previous, or a named page) with the normal button editor. Named links follow the page when renamed or moved; if removed, Edit the button to select another page. On Deck, tap **Edit** to reveal **+ Add** on empty tiles and drag tiles to reorder. Use the footer **+** to add a page. Use **Edit → Pages…** to add, rename, duplicate, reorder, or remove a page. Orbit asks for confirmation and always keeps at least one page. In **Pages… → Presets…**, save your selected page to a reusable local preset, load it as a new page or replace the selected page after confirmation. Presets keep image references, not copies, and have no inherited global shortcuts. Presets are separate from layout-only backup/export files and are not removed with a page.

**No dependency setup on Windows 11:** .NET Framework 4.8 or newer is part of Windows. The FPS and hardware sensor providers are included with ORBIT. Older Windows systems missing the system runtime may need a Windows update or [Microsoft’s .NET Framework 4.8 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48).

For an optional companion, download [Spooner Systems from CitizenSpooner](https://systems.citizenspooner.com/) separately. Orbit can detect common extraction locations or let you browse to the executable. It opens Spooner Systems separately and does not collect its telemetry.

## What to test

- In **Settings → FPS setup**, choose a running game or foreground mode, check **Enable FPS tracking** and use **Enable and save FPS**. Selecting a game alone does not start capture; **Save with FPS off** preserves choices without measuring. Check for FPS on the Dashboard or add a **Live FPS** Deck tile. **N/A** is shown when unavailable, with the Dashboard explaining when capture is waiting or tracking is off.

- Launch in a normal window and full screen. If you have a secondary display or a touchscreen, test that too. On a separate touchscreen, leave **Settings → Keep main cursor on touch** enabled (default), focus another app on the primary monitor, and tap a Deck action. Confirm a single action, unchanged foreground focus for non-launch actions, and the cursor remaining or returning to its original main-display position. Test normal mouse clicking, Edit mode, primary-display touch, and disabling the setting as well.
- In full screen, switch between a game and another app (also on separate monitors if available), then return from Spooner. Check that the taskbar does not unexpectedly cover Orbit's footer; press **F11**, minimize, restore, and close to confirm normal taskbar behavior returns. Never hide the taskbar globally to test.
- Choose **Edit Dashboard** to add, replace, move and resize widgets. Save or cancel edits, create and restore a named layout, and confirm the original Dashboard is available in Layouts. Test live appearance preview and Cancel/Apply in Settings. The optional advanced sensor provider is included; enable it only if you want these readings.
- Let the Dashboard run for a minute. Check CPU, memory, network, and storage and make sure unavailable readings look sensible. Turn GPU monitoring off once and try running with FPS capture disabled.
- Add and rename a Deck page, then rearrange a button. Open **Edit → Pages…** to duplicate, move, rename, and remove pages; try both canceling and confirming removal; the last page must be kept, other pages and shared images must stay intact, and a removed page's shortcut must no longer open it. Save and load a page preset; test canceling replacement, duplicate names, deleting a preset without affecting existing pages, and restarting Orbit. Close and reopen Orbit to confirm the layout and selected page are saved.
- Open Spooner Systems and tap Orbit’s **Return to Orbit** button. Confirm Spooner stays open and Orbit comes forward. On a wide display (especially 2560 × 720), check the large gold button in the upper header between the edit controls and reserved update progress area. Confirm neither adjacent control is covered, including while an update is visible. At smaller compatible widths check the compact Return target; in narrow or clipped layouts it should disappear rather than cover Spooner controls, and normal Alt+Tab should be available. Spooner layouts can vary by version; report remaining overlap.
- If coming from the original beta, install this beta manually once. In-app update prompts are for newer published builds, not ordinary Git commits.
- If you use Spooner Systems, try detection and selecting a custom location. The detected-package dialog offers Yes to open it, No to browse, or Cancel to leave Orbit unchanged. Orbit should still run when Spooner Systems is not installed.
- The header shows the installed version. Select the gold wrench button beside the clock to review a newer build on your channel. Earlier builds showed either red **OUTDATED** text or a gold wrench. The beta can find new betas and stable releases; stable builds do not switch to the beta channel. Orbit never installs an update without your approval.

## Send feedback

[Open a GitHub issue](https://github.com/LeadFarmer14/Orbit-Community/issues/new). Include your Orbit version, Windows version, display resolution and scaling, what you did, and what you expected versus what happened. Mention which sensor or optional tool was involved if relevant. Crop or redact screenshots to remove usernames, shortcuts, private links, file paths, and other personal information.

## Move back to the stable build

Close Orbit and open a separately extracted stable release. User settings are stored under `%LOCALAPPDATA%\OrbitCommunity` and are independent of the executable folder. Back up that folder before changing versions if you want to preserve your current preferences and layout.

**Optional global hotkeys:** Settings → Hotkeys. Use **Views** for Dashboard, Deck, Spooner, or view cycling, and **Deck pages** to step pages or open a particular page. Select an action, record a shortcut such as Ctrl + Shift + 1, and save. Defaults are unassigned. Pick combinations your other apps don’t use; editing the Deck or opening an Orbit dialog pauses the shortcuts. The Spooner shortcut reuses a running copy or a copy you already assigned to a Spooner Deck tile. It does not download a copy or add a shortcut on its own.

When automatic updates are enabled, Orbit checks at startup, and about every five minutes while visible. You can still use **Settings → Check now** to check sooner; GitHub rate limits apply either way.

**Button editor:** On Deck, enter **Edit** and select a tile. Search actions or choose a category; setup only asks for what that action uses. The live preview shows the label, placement, color and image fit. GIF previews are still images; **Animate GIF on Deck** controls the actual button. **Cancel** leaves your tile alone. Removing a tile asks for confirmation.

**Keyboard on Deck:** While ORBIT is focused, use Tab / Shift+Tab and the arrow keys to move among visible buttons and page controls, then Enter or Space to use one. A live widget is read-only. In Edit, press Enter or Space to open button options without running the tile. For a tile that sends keys to another app, focus that app first and use the touchscreen.

**Backup and repair:** Settings → Deck backup and recovery saves a local layout, not copies of apps, images or provider files. A backup may contain sensitive links; keep it private. Restore and Reset ask for confirmation and a recovery copy. Check links / relink helps repair unavailable tiles after a move.

**Button presets:** In Edit, tap a slot and choose **Button presets**. Use a ready-made button or save a configured button to the local list for reuse. Edit an applied copy without changing the preset. Replacing a populated slot asks first, and the normal button Undo can restore it. Presets stay on this PC and are separate from Deck layout backup.
