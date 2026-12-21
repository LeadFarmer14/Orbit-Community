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

## Performance is a release requirement

Orbit is a companion app: keep gameplay ahead of monitoring. Keep future metrics local, prefer inexpensive Windows APIs or supported drivers, document each data source and its sampling interval, and show an unavailable value rather than retrying aggressively. Optional capture and companion apps must stay opt-in, and a launcher-only Deck page should stay responsive without collecting unused metrics.

- Budget work by what is visible: pause nonessential collection and rendering while minimized; on a visible secondary display, keep only the active page's metrics live. Never pause merely because the game has focus. Refresh cheap live stats separately from slower storage, network adapter discovery, or WMI; back off on errors. Do not queue samples faster than the UI can consume them.
- Invalidate only what changes. Keep sample buffers and image caches bounded; evict and dispose replaced images and release timers, WMI results, native handles and child processes on stop/exit. Optional PresentMon capture should run only when explicitly enabled and an FPS reading is needed; count the helper as part of Orbit's overhead.
- For every change affecting polling, painting, storage, or a helper process, compare the previous public build and the candidate on Windows x64. Test Dashboard, a launcher-only Deck, a live-widget Deck, and minimized; cover NVIDIA NVML and Windows GPU counters and test PresentMon separately. Use a repeatable game benchmark with Orbit closed and with each relevant mode open; compare frame times (including p95/p99), not just average FPS. Record Orbit plus helper CPU, GPU, private bytes, handles and GDI objects; include WMI provider activity when measuring Windows GPU polling.
- Run a 30–60 minute soak with page changes, minimize/restore, repeated icon replacements, and FPS capture start/stop. Check that memory and handle counts settle after warm-up, sample work does not backlog, and no helper is left running after close. Investigate sustained growth or repeatable frame-time regressions before release. Windows CI build and sample-data renders are not a substitute for this check; mark anything not measured explicitly.

## Optional Discord release announcements

Create a read-only Discord channel for announcements. In the channel's **Edit Channel → Integrations → Webhooks**, create a dedicated webhook and set the display name/avatar in Discord. Save its unmodified URL in this repository's **Settings → Secrets and variables → Actions** as an Actions repository secret named `DISCORD_RELEASE_WEBHOOK`. Do not paste the URL into a chat or commit it. Delete the secret or webhook to turn off posting.

Only published releases with the Windows ZIP are announced; commits, pull requests, drafts, and edits do not post. Add a `## Discord summary` heading in the GitHub release notes with at most three short bullets describing what changed for users. Keep commits, implementation details, and longer instructions outside that section. The embed includes only those bullets, the version, and the exact Windows download link. Without a summary, it points readers to the release notes instead of copying them. It does not ping anyone. The automatic beta publisher posts only after a new release was created, because publication with the default Actions token does not start the separate `release: published` workflow. The separate workflow handles manually published releases. Existing releases are not backfilled.

## Resuming from another device

Give your coding assistant this repository URL and the change you want. The public repo provides source and release context. Pushing changes requires GitHub authorization. Running Windows tests requires a Windows session. Use a branch and pull request for changes and build releases from their version tags.
