"""Build the standalone Windows patcher using .NET Framework."""
from pathlib import Path
import hashlib
import os
import subprocess

root = Path(__file__).resolve().parent
src = root / "src"
out = root / "build" / "UMK3-FC2-v14.1-Sin-ROM.exe"
csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
delta = src / "scoped_delta.bin"
if hashlib.sha256(delta.read_bytes()).hexdigest() != "efa9536ad35a148a34af511b1ae0d841486cf1db923530946513bc51da4f43f7":
    raise SystemExit("Unexpected v11 patch data")
sources = "Aplicador ScopedPatch Diagnostics VerifiedAccess PatchMonitor Descarga Instalacion Reference UserRom".split()
refs = "System.Windows.Forms System.Drawing System.Web.Extensions System.IO.Compression".split()
out.parent.mkdir(exist_ok=True)
subprocess.run([
    str(csc), "/nologo", "/target:winexe", "/platform:anycpu", "/optimize+", "/codepage:65001",
    "/out:" + str(out), "/win32manifest:app.manifest", "/win32icon:umk3.ico",
    "/resource:scoped_delta.bin,scoped_delta", "/resource:umk3.ico,umk3.ico",
    *("/reference:" + ref + ".dll" for ref in refs),
    *(name + ".cs" for name in sources)
], cwd=src, check=True)
print(out.name, hashlib.sha256(out.read_bytes()).hexdigest())
