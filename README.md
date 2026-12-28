# Orbit Community

Orbit Community is a local Windows dashboard and touchscreen launcher. It runs in a resizable window or full screen on a display you choose.

**Getting started:** Start with the [user and test guide](BETA-TEST.md) for the current download, installation, and how to report feedback.

## Custom Dashboard

Choose **Edit Dashboard** (or F2) to arrange a personal widget layout. Drag a widget to a free space or swap matching tiles; drag its bottom-right grip to resize. Each widget type has sensible minimum/maximum dimensions and proportion limits; resizing snaps to the nearest valid footprint without overlapping adjacent cards. Click a widget to change its type, display style, or exact position, or remove it. Use **Add Widget** for live readings and **Layouts** to save or load named layouts, including Original ORBIT. **Done** saves the draft; **Cancel** or Escape restores the last saved board. ORBIT samples only the visible Dashboard widgets, plus the optional FPS footer. Existing Deck pages are unaffected.

### Optional advanced hardware sensors

ORBIT includes a local [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) library worker; no separate app, local web server, account, or download is required. In Settings → Data sources → Advanced sensors, enable the source and test available readings. Add an advanced widget and choose a discovered sensor. Readings vary by hardware and driver; unavailable readings show N/A.

The private worker starts only for sensor discovery or visible advanced Dashboard widgets and exits when idle. ORBIT never installs a driver, changes hardware controls, or sends sensor data over a network. Existing Windows and NVIDIA sources remain independent. See [provider sources and licenses](providers/README.md).

## Appearance

League Gold remains the default. In Settings, select a theme to preview it on ORBIT immediately, or choose Customize to pick or paste hex colors for the background, panels, accent, primary and secondary text, and dividers. The inline Dashboard/Deck preview updates while settings are open. Use colors stages your custom theme; Apply saves it, while Cancel or closing Settings restores the original appearance. Choose Gold to restore the default. Individual Deck artwork and manually selected button text colors are unchanged.

## Download and run

1. On the [release page](../../releases), use the **Manual Windows download** link for **ORBIT-App-win-x64.zip**. If that file is not listed on an older release, download **Orbit-Community-win-x64.zip** instead.
2. Extract the ZIP to a writable location. Open **ORBIT App → Orbit.exe** for the manual ZIP, or `Orbit.exe` in the folder you extracted the older ZIP into.
3. Open the **settings gear** to select a display, change the accent color, or enable full screen. **F11** toggles full screen.

To start ORBIT at sign-in, extract it to a permanent local folder, then enable **Settings → Launch ORBIT on Windows startup** and select **Apply**. It is off by default and only applies to your Windows account. If Windows has disabled it, reopen **Windows Settings → Apps → Startup**. In-app updates preserve the registration; if you move ORBIT, turn the old registration off and enable it again from the new location.

Orbit marks only its own visible fullscreen window with Windows' taskbar service, so the Shell can keep the taskbar below it when appropriate. Windowed mode, minimize, and close remove that mark; Orbit does not change the user's taskbar settings, hide it globally, or make the Dashboard always on top.

Windows 11 x64 already includes the required [.NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-11). The portable app includes the FPS and hardware sensor providers; no extra downloads are needed for normal Dashboard or Deck use. Core monitoring works as a standard user. The release executable is unsigned.

The Dashboard and Deck use a gold-on-navy appearance on a fresh profile. The header pairs ORBIT’s original Heritage planet-and-ring emblem with the THE LEAGUE and ORBIT wordmarks, using a compact layout in smaller windows. The League Gold theme remains the default; the Windows icon uses the same planetary silhouette. Other accents are available in **Settings**, and existing accent choices, page names, and button layouts are preserved. **Settings → Appearance → FESTIVE** is an optional red-and-evergreen theme with a Santa hat and oversized multicolored string lights that twinkle and change hue. The animation redraws only the visible header strand and remains still when Windows animations are off or high contrast is on. The Deck adapts its 24-tile grid to the window, with eight columns on a 2560 × 720 display. The **Spooner Systems** header button opens the optional companion separately. Orbit’s gold **Return to Orbit** control starts in the upper header when the measured slot fits. On other display shapes, DPI scales, or clipped windows, it uses a movable compact control inside the visible lower-right companion area. It does not take keyboard focus or stay over unrelated windows. This control is tied to the verified native SpoonerSystems.exe window, not to a general browser tab. Drag **↔** to move it and **↘** to resize it; the reset arrow restores the starting location. Your custom placement is stored locally per display and clamped to the visible companion area. Choose a clear spot for your Spooner version. If the area truly cannot fit a usable control, use **Alt+Tab** normally. An incidental focus switch or minimizing Orbit does not permanently dismiss the native companion control; it returns when Spooner is visible again. Explicit Return minimizes the tracked companion window, not the process.

## Updates

Orbit checks this repository's official GitHub releases at startup when visible and about every five minutes while visible. It waits longer after network errors or GitHub rate limits and pauses automatic checks while minimized. Stable builds check stable releases; beta builds also check for newer betas. The original v0.2.0-beta.1 checks stable only, so download the newer beta once to move to the beta update channel. It does not install updates from ordinary Git commits. The header shows the installed version. **CURRENT** means that version matched public release metadata. A gold **UPDATE AVAILABLE** button with a wrench appears beside the clock only when a newer verified package is offered. Select it to review the update; when you're current, there's no update button. Orbit downloads the official Windows x64 ZIP in the background, verifies GitHub's SHA-256 digest and the executable version, then briefly closes and reopens on the same display and Deck page. It waits while you are editing the Deck. Your Deck and preferences stay in place. If the install folder is not writable or the update cannot be verified, use the official release page instead. Orbit's executable remains unsigned. The optional release check can be turned off in **Settings**. When enabled, Orbit makes outbound HTTPS requests to GitHub for release metadata and, if an update is approved, the ZIP. Orbit does not upload telemetry, settings, or Deck layouts.

## Dashboard data sources

| Reading | Source | Configuration |
| --- | --- | --- |
| CPU and memory | Windows system APIs | Total CPU use and physical memory |
| GPU activity | NVIDIA NVML or Windows 3D engine counters | Auto, Windows, NVIDIA, or off |
| GPU temperature, power and VRAM | NVML supplied by a compatible NVIDIA driver | NVIDIA or Auto |
| Network traffic | Windows network interface byte totals | Automatic selection or a specific adapter |
| Router latency | ICMP to the chosen adapter’s IPv4 gateway | Off by default |
| Storage | Windows fixed volumes and Storage Management health status | Choose up to two fixed drives |
| FPS | Included optional PresentMon CLI | Enable FPS setup and choose foreground or selected apps |

Select **Settings → Data sources** to change the GPU source, drives, and adapter. The Windows GPU figure is the busiest individual 3D engine across adapters. The NVIDIA source reads the first NVIDIA device. GPU temperature and power depend on NVIDIA driver support. Unavailable widget and sensor readings show a dash.

The Dashboard can show the CPU model and core/thread counts reported by Windows WMI. With NVIDIA selected, it can show the model and sensors of the same device that supplies GPU utilization. The Windows 3D reading stays generically labeled because the sampled engine can move between adapters. A drive model appears only when Windows can map the selected volume to one direct, basic disk; RAID, Storage Spaces, virtual disks, ambiguous mappings, and missing metadata keep the drive-letter label. These details are cached locally in memory, not sent anywhere.

### FPS setup
1. Open **Settings → FPS setup**. FPS capture is included with ORBIT; no extra download is required.
2. Open your game, then choose **Only apps I select** and check it (use **Refresh running apps** if needed). Or choose **App I’m using (foreground)** to follow the active eligible window.
3. Check **Enable FPS tracking**, then click **Enable and save FPS**. Selecting an app by itself does not start capture. If you prefer to remember the selection without tracking, choose **Save with FPS off**. The Dashboard shows the reading; to show it on the Deck, add a **Live FPS** tile. Choices persist on this PC. Orbit remembers only executable names, not window titles or game paths.

FPS is an estimate from the busiest presenting swap chain, not a measurement of final displayed frames. **N/A** means there is no current reading. The Dashboard and the FPS setup screen distinguish waiting, starting, no frames and provider errors. Some protected or higher-privilege games may not be measurable by an unelevated capture; Orbit never requests elevation. Orbit captures one PID at a time and does not collect input, GPU timings or display timing through PresentMon.

Orbit pauses metric collection when minimized. A button-only Deck does not poll system metrics; live widgets request only the sources they need. A Dashboard on a second display stays live while another app has focus. The Windows GPU fallback polls every five seconds while needed and retries less often when unavailable. Drive capacity refreshes every 15 seconds when displayed. Optional PresentMon capture pauses when there is no visible FPS reading.

## Deck

Version 0.6.0-beta introduced the guided Deck editor, page management, reusable presets, and visually matched dialogs. Version 0.6.1-beta fixes the Spooner Systems tab confirmation crash. Version 0.7.0 adds global appearance customization and a customizable Dashboard with optional advanced hardware sensors. Version 0.7.1 introduces the restored Heritage planet emblem and matching Windows icon. Version 0.7.2 adjusts the FESTIVE Santa hat to tilt across the planet’s upper crown. Version 0.7.3 adds secondary-display Deck touch and cursor protection. Version 0.7.4 makes Return to ORBIT larger and more visible in the Spooner header on supported wide layouts. Version 0.7.5 lets users move, resize and remember the return control. Version 0.7.6 keeps the return control recoverable after focus and z-order changes and provides a compact fallback for more visible window layouts. Version 0.7.7 automatically imports application and website icons for Deck buttons and adds optional Windows startup. Version 0.7.8 improves switching to an already running Spooner Systems window. Version 0.7.9 makes Deck-to-Spooner handoffs faster while preserving focus on other displays. See the [user guide](BETA-TEST.md) for testing and migration notes.

A fresh Deck starts with one **Home** page of 24 buttons. Tap the **+** beside the page tabs to add a page (up to 24); unused tiles stay blank in normal view. Use **Edit**, then tap an empty tile to add a button. Drag a tile onto another slot while in **Edit** to insert it and slide nearby buttons aside. Drop on an empty slot to move only that button. Press Escape or release outside the grid to cancel. Edit mode also lets you rename the active page. Existing populated or renamed pages are carried over; the old layout is kept on disk. Buttons can control media, launch apps, open files and folders, open websites, send keyboard shortcuts, run local scripts, and display live stats. Choose scripts you trust. Windows applies your current permissions and execution policy. For other companion apps, add an **Open file or app** button pointing to the installed executable.

In the Deck button editor, search or filter for an action, follow the fields for that action, and see your changes in the live preview. Media actions and widgets need no source. To launch an installed app, look through Start menu shortcuts or choose an app file. Use **Make it yours** to place the main label at the top, center, or bottom. Center overlays the icon without resizing it. Add an optional second edge label, choose a font size or automatic sizing, and set a text color. Uncheck **Show labels on tile** for an icon-only button; its label is kept for accessibility. Pick an original **Built-in ORBIT icon** or drop one local PNG, JPG, BMP, or GIF (up to 8 MB) onto the preview. Artwork keeps its proportions. **Stop media** sends the standard Windows media Stop command to a player that supports it. GIFs animate only on the active, visible Deck page and can be set to a still image per button. Oversized animations use the first frame when it fits the artwork budget. Prior Deck layout files stay intact for older Orbit builds.

### Optional: Spooner Systems

Download Spooner Systems separately from [CitizenSpooner's official site](https://systems.citizenspooner.com/) and extract it. In **Deck**, add a **Spooner Systems** button. Orbit checks common extraction locations in Documents, Downloads, and Desktop. Verify the detected path and save. If nothing is found or you have multiple copies, use **Browse** to select the intended `bin\SpoonerSystems.exe` from the official package. If you move or update Spooner Systems, edit the button to detect or select the new path.

Orbit only launches the copy you configure. It does not download, install, bundle, or collect any telemetry from Spooner Systems. The path stays in your local Deck layout.

## Build

Run `build.cmd` from the repository root with Python 3 available. The build verifies pinned upstream assets, compiles the sensor helper and embeds both provider packs. It creates `dist/Orbit.exe` using the x64 Windows .NET Framework compiler and framework assemblies. For example, `dist\Orbit.exe --display 2 --fullscreen` opens on the second enumerated display.

## Local configuration

Layouts and preferences live under `%LOCALAPPDATA%\OrbitCommunity` for each Windows user. Buttons may point to local paths and icons. Remove identifying details before sharing screenshots or diagnostics.

See [Development handoff](HANDOFF.md) for the project map and test checklist.

## License

Copyright (c) Orbit Community contributors.

The public Orbit Community source code is licensed under the [GNU General Public License, version 3 only](LICENSE) (`GPL-3.0-only`). This license does not grant rights to use the ORBIT or The League names, logos, or other marks as trademarks. Spooner Systems is independent software, is not bundled with Orbit Community, and is not covered by this license.

### Automatic Deck icons
Choose an installed app or shortcut and ORBIT imports an available application icon. For websites, enter the address and press Enter or Save; ORBIT checks the site's own origin for a raster icon without cookies, credentials or third-party image services. Explicit Import website icon also supports selected local sites. Imported PNGs stay on your computer and remain available if the source moves. Your own image, GIF or ORBIT glyph is never replaced automatically. Use Import application/website icon to refresh it, or Choose image for unavailable icons.
