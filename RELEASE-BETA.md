# Orbit Community v0.7.3

## Discord summary

- Added dedicated secondary-display Deck touch handling to help preserve the primary application's focus and cursor position.
- Added automatic guarded cursor restoration and a **Keep main cursor on touch** setting, without affecting normal mouse or Deck editing interactions.

## Download and update

[Download ORBIT-App-win-x64.zip](https://github.com/LeadFarmer14/Orbit-Community/releases/download/v0.7.3/ORBIT-App-win-x64.zip), extract it, and open **ORBIT App → Orbit.exe**. The separate flat Orbit-Community-win-x64.zip is for the in-app updater.

Already on v0.7.2? Use the **Update available** wrench in the header or Settings → Check now. Automatic release checking takes up to approximately five minutes while the app is visible. Your existing Deck, local preferences and companion settings stay on your PC.

Touch protection is enabled by default for normal Deck use on a secondary display. Windows smoke checks cover the input policy and restoration guards; actual touchscreen behavior can vary by device and Windows configuration. The feature can be disabled in Settings. No global mouse hook or simulated mouse movement is used.

Orbit Community is licensed under GPL-3.0-only. [Corresponding source](https://github.com/LeadFarmer14/Orbit-Community/tree/v0.7.3) includes the build instructions. PresentMon and LibreHardwareMonitor library are included with their upstream licenses; Spooner Systems remains a separate optional download. The executable is unsigned.
