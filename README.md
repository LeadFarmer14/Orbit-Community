# Orbit Community

Orbit Community is a local Windows dashboard and touchscreen launcher. It runs in a resizable window or full screen on a display you choose.

## Download and run

1. Download the Windows x64 ZIP from [Releases](../../releases).
2. Extract it and open `Orbit.exe`.
3. Open **Settings** to select a display, change the accent color, or enable full screen. **F11** toggles full screen.

The package requires Windows x64 and [.NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/install/on-windows-11). Core monitoring works as a standard user. The release executable is unsigned.

## Dashboard data sources

| Reading | Source | Configuration |
| --- | --- | --- |
| CPU and memory | Windows system APIs | Total CPU use and physical memory |
| GPU activity | NVIDIA NVML or Windows 3D engine counters | Auto, Windows, NVIDIA, or off |
| GPU temperature, power and VRAM | NVML supplied by a compatible NVIDIA driver | NVIDIA or Auto |
| Network traffic | Windows network interface byte totals | Automatic selection or a specific adapter |
| Router latency | ICMP to the chosen adapter’s IPv4 gateway | Off by default |
| Storage | Windows fixed volumes and Storage Management health status | Choose up to two fixed drives |
| FPS | Optional [PresentMon CLI](https://github.com/GameTechDev/PresentMon/releases) | Select an executable in Settings for the current session |

Select **Settings → Data sources** to change the GPU source, drives, and adapter. The Windows GPU figure is the busiest individual 3D engine across adapters. The NVIDIA source reads the first NVIDIA device. GPU temperature and power depend on NVIDIA driver support. When GPU utilization is unavailable the dashboard uses that tile for available memory. Unavailable widget and sensor readings show a dash.

Choose a trusted PresentMon CLI if you want FPS. Orbit estimates foreground presentation FPS from the busiest swap chain. Processes running at a different privilege may require additional Windows permissions for frame capture.

## Deck

The Deck has three pages of 24 buttons. Tap **+** to add a button or **Edit** to change and rearrange existing ones. Rename pages in Settings. Buttons can control media, launch apps, open files and folders, open websites, send keyboard shortcuts, run local scripts, and display live stats. Choose scripts you trust. Windows applies your current permissions and execution policy. For other companion apps, add an **Open file or app** button pointing to the installed executable.

### Optional: Spooner Systems

Download Spooner Systems separately from [CitizenSpooner's official site](https://systems.citizenspooner.com/) and extract it. In **Deck**, add a **Spooner Systems** button. Orbit checks common extraction locations in Documents, Downloads, and Desktop. Verify the detected path and save. If nothing is found or you have multiple copies, use **Browse** to select the intended `bin\SpoonerSystems.exe` from the official package. If you move or update Spooner Systems, edit the button to detect or select the new path.

Orbit only launches the copy you configure. It does not download, install, bundle, or collect any telemetry from Spooner Systems. The path stays in your local Deck layout.

## Build

Run `build.cmd` from the repository root. It creates `dist/Orbit.exe` using the x64 Windows .NET Framework compiler and framework assemblies. For example, `dist\Orbit.exe --display 2 --fullscreen` opens on the second enumerated display.

## Local configuration

Layouts and preferences live under `%LOCALAPPDATA%\OrbitCommunity` for each Windows user. Buttons may point to local paths and icons. Remove identifying details before sharing screenshots or diagnostics.

See [Development handoff](HANDOFF.md) for the project map and test checklist.
