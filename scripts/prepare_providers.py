"""Stage immutable upstream provider assets for the Windows compiler."""
import hashlib
import pathlib
import sys
import urllib.request
import zipfile
import shutil

ROOT = pathlib.Path(__file__).resolve().parents[1]
CACHE = ROOT / "providers" / "stage"
PRESENTMON = "PresentMon-2.6.1-x64.exe"
ASSETS = (
    (PRESENTMON, "https://github.com/GameTechDev/PresentMon/releases/download/v2.6.1/" + PRESENTMON, 980320, "809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a"),
    ("lhm.zip", "https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/download/v0.9.6/LibreHardwareMonitor.zip", 6632626, "086d9f1b5a99e643edc2cfaaac16051685b551e4c5ac0b32a57c58c0e529c001"),
)
# Do not include upstream GUI, drivers, installers, debug symbols, or GUI-only DLLs.
DLLS = {
    "LibreHardwareMonitorLib.dll", "DiskInfoToolkit.dll", "HidSharp.dll",
    "RAMSPDToolkit-NDD.dll", "BlackSharp.Core.dll",
    "Microsoft.Bcl.AsyncInterfaces.dll", "Microsoft.Bcl.HashCode.dll",
    "System.Buffers.dll", "System.CodeDom.dll", "System.Collections.Immutable.dll",
    "System.Formats.Nrbf.dll", "System.IO.Pipelines.dll", "System.Memory.dll",
    "System.Numerics.Vectors.dll", "System.Reflection.Metadata.dll",
    "System.Resources.Extensions.dll", "System.Runtime.CompilerServices.Unsafe.dll",
    "System.Security.AccessControl.dll", "System.Security.Principal.Windows.dll",
    "System.Text.Encodings.Web.dll", "System.Threading.AccessControl.dll",
    "System.Text.Json.dll", "System.Threading.Tasks.Extensions.dll",
}
def verified(path, size, digest):
    return path.is_file() and path.stat().st_size == size and hashlib.sha256(path.read_bytes()).hexdigest() == digest

def stage():
    CACHE.mkdir(parents=True, exist_ok=True)
    for name,url,size,digest in ASSETS:
        path = CACHE / name
        if not verified(path,size,digest):
            with urllib.request.urlopen(url,timeout=45) as r:
                payload=r.read(size+1)
            if len(payload)!=size or hashlib.sha256(payload).hexdigest()!=digest:
                raise ValueError("Provider integrity mismatch: "+name)
            path.write_bytes(payload)
        print("Verified", name)
    libs = CACHE / "sensors"
    libs.mkdir(exist_ok=True)
    with zipfile.ZipFile(CACHE/"lhm.zip") as z:
        for name in sorted(DLLS):
            (libs/name).write_bytes(z.read(name))
        # Use the upstream framework binding redirects under the helper's name.
        (libs/"Orbit.SensorHost.exe.config").write_bytes(z.read("LibreHardwareMonitor.exe.config"))
    for name in ("LHM-LICENSE.md","LHM-THIRD-PARTY-NOTICES.md","DEPENDENCY-NOTICES.md","README.md"):
        shutil.copyfile(ROOT/"providers"/name,libs/name)

def pack():
    libs=CACHE/"sensors"
    host = libs/"Orbit.SensorHost.exe"
    if not host.is_file():
        raise ValueError("Compile sensor host first")
    files=DLLS|{"Orbit.SensorHost.exe","Orbit.SensorHost.exe.config","LHM-LICENSE.md","LHM-THIRD-PARTY-NOTICES.md","DEPENDENCY-NOTICES.md","README.md"}
    with zipfile.ZipFile(CACHE/"sensors.zip","w",compression=zipfile.ZIP_DEFLATED) as z:
        for name in sorted(files):
            z.write(libs/name,name)
if __name__=="__main__":
    if sys.argv[1:]==["pack"]:pack()
    elif not sys.argv[1:]:stage()
    else:raise SystemExit("usage: prepare_providers.py [pack]")
