# Orbit Community beta test

Orbit Community is a portable Windows dashboard and touchscreen Deck. It is an independent project and does not include or require Spooner Systems or a CORSAIR device.

## Install the beta

1. On [GitHub Releases](https://github.com/LeadFarmer14/Orbit-Community/releases), open the release marked **Pre-release** and download **Orbit-Community-win-x64.zip** from **Assets**. The automatically generated source archives do not contain the app.
2. On **64-bit Windows with .NET Framework 4.8 or newer**, extract the ZIP to a local folder you can write to, such as a new folder in Documents. Open **Orbit.exe** from the extracted folder, not from inside the ZIP. The beta is unsigned; check that the ZIP came from the repository linked above before running it.
3. Use **Settings** to choose a display, accent, and data sources. **F11** toggles full screen. Use **Deck → +** to add a button; use **Edit** to rearrange buttons.

**Need .NET Framework?** Windows 11 already includes .NET Framework 4.8 or newer. If Windows tells you the runtime is missing, download and install the **Runtime** (not the Developer Pack) from [Microsoft’s .NET Framework 4.8 download page](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48), then open `Orbit.exe` again. The portable ZIP does not include or install .NET.

For an optional companion, download [Spooner Systems from CitizenSpooner](https://systems.citizenspooner.com/) separately. Orbit can detect common extraction locations or let you browse to the executable. It opens Spooner Systems separately and does not collect its telemetry.

## What to test

- Launch in a normal window and full screen. If you have a secondary display or a touchscreen, test that too.
- Let the Dashboard run for a minute. Check CPU, memory, network, and storage and make sure unavailable readings look sensible. Turn GPU monitoring off once and try running without PresentMon.
- Add, edit, and rearrange a Deck button. Close and reopen Orbit to confirm the layout is saved.
- If you use Spooner Systems, try detection and selecting a custom location. Orbit should still run when Spooner Systems is not installed.
- The wrench appears only when a **newer stable Orbit release** is available. It does not prompt you to downgrade or automatically install a beta.

## Send feedback

[Open a GitHub issue](https://github.com/LeadFarmer14/Orbit-Community/issues/new). Include your Orbit version, Windows version, display resolution and scaling, what you did, and what you expected versus what happened. Mention which sensor or optional tool was involved if relevant. Crop or redact screenshots to remove usernames, shortcuts, private links, file paths, and other personal information.

## Move back to the stable build

Close Orbit and open a separately extracted stable release. User settings are stored under `%LOCALAPPDATA%\OrbitCommunity` and are independent of the executable folder. Back up that folder before changing versions if you want to preserve your current preferences and layout.
