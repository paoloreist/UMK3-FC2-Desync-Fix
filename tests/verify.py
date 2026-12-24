"""Exercise a separate, temporary Fightcade tree. Never start the client."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

APP = Path(__file__).resolve().parents[1] / 'build/UMK3-FC2-v14.1-Sin-ROM.exe'
ORIGINAL = '95cf89875dd4eafd591369d73683c5a5d58d7c4ae33127b627d3bf92cbb928d7'
PATCHED = '677a33b38836aef29c7b1be90589f9a7a1349d68b00857a14447f4f84c430525'
USA = '75dd7e0c182a759a7e5beabbca7581ff11336c416fa4711804cf6f148fbc45c0'
BACKUP = 'fcadefbneo.original55-before-mdscan01.exe'

def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def verify(installation, image, tmp, previous=None):
    assert sha(image) == USA, 'Expected original Genesis USA ROM'
    root = tmp / 'FC2 prueba ñ'
    for name in ('Fightcade2.exe','fc2-electron/fc2-electron.exe','fc2-electron/resources/app/lib/main.js'):
        dest = root / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(installation / name, dest)
    exe = root / 'emulator/fbneo/fcadefbneo.exe'
    exe.parent.mkdir(parents=True)
    rom = exe.parent / 'roms/megadrive/umk3u.zip'
    backup = exe.with_name(BACKUP)
    for filename in (exe.name, BACKUP):
        source = installation / 'emulator/fbneo' / filename
        if source.is_file() and sha(source)==ORIGINAL:
            shutil.copyfile(source, exe)
            break
    assert exe.exists(), 'Missing original reference FBNeo'
    def run(mode, *args, ok=True):
        proc = subprocess.run([APP, '--'+mode, root, *args], capture_output=True, timeout=60)
        assert (proc.returncode==0)==ok, (mode,proc.returncode,proc.stdout,proc.stderr)
        return proc.stdout.decode('utf-8-sig')
    assert json.loads(run('inspect'))['CanApply']
    bad = tmp / 'invalid.bin'
    bad.write_bytes(b'\0' * 4194304)
    run('apply',ok=False)
    run('apply',bad,ok=False)
    assert not backup.exists() and not rom.exists() and sha(exe)==ORIGINAL
    rom.parent.mkdir(parents=True)
    rom.write_bytes(b'unrelated file')
    run('apply',image,ok=False)
    assert rom.read_bytes()==b'unrelated file' and not backup.exists() and sha(exe)==ORIGINAL
    rom.rename(tmp / 'preserved.zip')
    print('PASS rejected missing ROM, wrong 4 MiB ROM and conflicting ZIP',flush=True)
    run('apply',image)
    assert sha(exe)==PATCHED and sha(backup)==ORIGINAL
    with zipfile.ZipFile(rom) as z:
        assert z.namelist()==['ultimate mortal kombat 3 (usa).bin']
        assert z.read(z.namelist()[0])==image.read_bytes()
    assert json.loads(run('launch-check'))['Status']=='ready'
    info=json.loads(run('diagnose'))
    assert info['rom_verified'] and info['patch_verified'] and info['patch_code']=='UMK3-S11-677A33B3'
    print('PASS verified v11, backup, ZIP, access and diagnostics',flush=True)
    fingerprint = (sha(rom),rom.stat().st_mtime_ns)
    run('apply')
    assert sha(exe)==PATCHED and (sha(rom),rom.stat().st_mtime_ns)==fingerprint
    run('restore')
    assert sha(exe)==ORIGINAL and (sha(rom),rom.stat().st_mtime_ns)==fingerprint
    if previous:
        # Simulate an existing compatible archive from an earlier installation.
        shutil.copyfile(previous, rom)
        prior = (sha(rom),rom.stat().st_mtime_ns)
        run('apply')
        assert json.loads(run('launch-check'))['Status']=='ready'
        assert sha(exe)==PATCHED and (sha(rom),rom.stat().st_mtime_ns)==prior
        run('restore')
        assert sha(exe)==ORIGINAL and (sha(rom),rom.stat().st_mtime_ns)==prior
        print('PASS previous ZIP preserved',flush=True)
    marker = root / '.genzero-installation.json'
    marker.write_bytes(b'{}')
    assert json.loads(run('inspect'))['State']=='genzero'
    run('apply',image,ok=False)
    assert sha(exe)==ORIGINAL
    marker.rename(tmp / 'marker-test.json')
    print('PASS protected GenZero marker',flush=True)
    exe.write_bytes(b'incompatible version')
    run('apply',image,ok=False)
    assert exe.read_bytes()==b'incompatible version' and sha(image)==USA
    print('PASS preserved ZIP on reapply and restore, blocked unknown emulator',flush=True)

if __name__=='__main__':
    if not __debug__ or len(sys.argv) not in (3,4):
        raise SystemExit('python tests/verify.py FIGHTCADE_FOLDER ORIGINAL_USA.bin [PREVIOUS_ZIP]')
    with tempfile.TemporaryDirectory(prefix='FC2-patch-test-') as folder:
        verify(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve(),Path(folder).resolve(),
               Path(sys.argv[3]).resolve() if len(sys.argv)==4 else None)
