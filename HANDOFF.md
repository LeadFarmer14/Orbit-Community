# Development handoff

Read [README.md](README.md), then check the current Git commit and latest release before making changes.

## Project map

- [Orbit.cs](src/Orbit.cs) contains the Windows Forms shell, dashboard, display selection, and preferences.
- [Deck.cs](src/Deck.cs) contains the button grid, editor, persistence, launch actions, and widgets.
- [Metrics.cs](src/Metrics.cs) reads Windows, NVIDIA, and optional frame metrics.
- [Sources.cs](src/Sources.cs) contains data source selection and Windows GPU polling.
- [Spooner.cs](src/Spooner.cs) contains the optional Spooner Systems Deck launcher and local file lookup.
- [Theme.cs](src/Theme.cs) contains the responsive Dashboard, header, and update badge styling.
- [Updates.cs](src/Updates.cs) checks GitHub releases, verifies and stages the ZIP, and handles the restart and replacement.
- [build.cmd](build.cmd) builds the Windows x64 app.

## Verifying changes

- Build and test on Windows x64. Start with a fresh profile.
- Check a standard window and a wide secondary screen.
- Confirm dashboard values update with Windows data sources. Test with GPU telemetry disabled and without PresentMon.
- Change and rearrange Deck buttons, then restart and check the saved layout.
- Test the Spooner Systems Deck action with no package, one detected copy, multiple copies, and a manually selected copy. Move the selected package, then check the missing-file prompt and recovery through Edit. Confirm launch from an extraction path with spaces on Windows x64.
- For update tests, use a disposable writable copy with an older version, and check the badge, failed download, read-only directory, restart in full screen and on Deck, and preservation of local settings. Use the official stable release asset `Orbit-Community-win-x64.zip` with `Orbit.exe` at the ZIP root. Match `AssemblyVersion` to the release tag and confirm GitHub provides the asset digest.
- Review all staged files and release archive entries. Keep local preferences, personalized layouts, screenshots, paths, private project references, logs, and third-party binaries out of public artifacts.

## Resuming from another device

Give your coding assistant this repository URL and the change you want. The public repo provides source and release context. Pushing changes requires GitHub authorization. Running Windows tests requires a Windows session. Use a branch and pull request for changes and build releases from their version tags.
