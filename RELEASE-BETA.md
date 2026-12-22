# Orbit Community v0.6.1-beta

## Discord summary

- Fixed the Spooner Systems tab crash when an installed copy is detected. Yes opens it, No browses, and Cancel leaves Orbit unchanged.

## Download and update

[Download ORBIT-App-win-x64.zip](https://github.com/LeadFarmer14/Orbit-Community/releases/download/v0.6.1-beta/ORBIT-App-win-x64.zip), extract it, and open **ORBIT App → Orbit.exe**. The separate flat `Orbit-Community-win-x64.zip` is for the in-app updater.

Already on v0.6.0-beta? Select the gold **Update available** wrench near the clock. Orbit checks automatically; **Settings → Check now** is also available. Your existing Deck, preferences, and local Spooner path stay unchanged. Take a backup in Settings before trying a new beta.

## Tested and still open

- Windows CI tests the real owned confirmation and Deck/Dashboard header navigation with synthetic legacy and current layout files, safe Cancel/No/Yes, running/ambiguous/missing copies, and updater packaging.
- Physical touch, DPI and actual Spooner/game focus on a real multi-monitor setup remain manual beta checks. CI does not launch a real Spooner process; no changes to Spooner itself. The app is unsigned.

Orbit Community is licensed under GPL-3.0-only. [Corresponding source](https://github.com/LeadFarmer14/Orbit-Community/tree/v0.6.1-beta) includes the license and build instructions. PresentMon and Spooner Systems are optional and not included.
