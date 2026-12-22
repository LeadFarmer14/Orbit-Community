# Embedded optional providers

The portable release carries Intel PresentMon CLI 2.6.1 (MIT) and the
LibreHardwareMonitor 0.9.6 library (MPL-2.0), not either upstream GUI or installer.
Source: https://github.com/GameTechDev/PresentMon/tree/95d0312ab564d89f4b98278a3501ba347259f6cb
and https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/3d331e3370efb858411f19511373eff65a218701 .
Upstream licenses and notices are included in the provider resources. See [the exact dependency and license inventory](DEPENDENCY-NOTICES.md), [LibreHardwareMonitor license](LHM-LICENSE.md), [LibreHardwareMonitor third-party notices](LHM-THIRD-PARTY-NOTICES.md) and [PresentMon license](PRESENTMON-LICENSE.md).
ORBIT does not install drivers, elevate, open network listeners, or modify
hardware controls. Driver-dependent or unsupported readings remain N/A.
