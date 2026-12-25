"""Bundle one self-contained dotnet publish directory; ad hoc development signature only."""
import os, plistlib, re, shutil, stat, struct, subprocess, sys, tempfile, zipfile
from pathlib import Path

published = Path(sys.argv[1]).resolve()
signer = sys.argv[2]
version = os.environ.get('WANGCAI_VERSION', '2.3.0')
if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+',version): raise ValueError('Bad version')
arch = published.name
cpu = {'osx-arm64': 0x100000c, 'osx-x64': 0x1000007}[arch]
out = published.parent / ('WangCai-' + arch + '.zip')
with tempfile.TemporaryDirectory() as temp:
    app = Path(temp)/'WangCai.app'
    folder = app/'Contents'/'MacOS'
    folder.mkdir(parents=True)
    (app/'Contents'/'Resources').mkdir()
    if len(sys.argv)>3:
        sounds=app/'Contents'/'Resources'/'Sounds'
        sounds.mkdir()
        for track in ('pat.wav','pats.wav','purr.wav'):
            shutil.copy2(Path(sys.argv[3])/track,sounds/track)
    for item in published.iterdir():
        if item.is_file() and item.suffix != '.pdb':
            shutil.copy2(item, folder/item.name)
    info = dict(CFBundleName='WangCai', CFBundleDisplayName='旺财', CFBundleExecutable='WangCai',
                CFBundleIdentifier='local.wangcai.desktop.play',CFBundlePackageType='APPL',
                CFBundleShortVersionString=version, CFBundleVersion=version, LSUIElement=True,
                NSHighResolutionCapable=True, LSMinimumSystemVersion='12.0')
    (app/'Contents'/'Info.plist').write_bytes(plistlib.dumps(info))
    exe = folder/'WangCai'
    before = exe.read_bytes()
    assert struct.unpack_from('<II',before) == (0xfeedfacf,cpu)
    assert len(before)>50_000_000 and b'WangCai.dll' in before and b'libcoreclr.dylib' in before
    if signer=='codesign':
        subprocess.run(['codesign','--force','--sign','-','--timestamp=none',str(app)],check=True)
        subprocess.run(['codesign','--verify','--strict','--verbose=2',str(app)],check=True)
    else:
        subprocess.run([signer,'sign','--timestamp-url','none',str(app)],check=True)
    # An ad-hoc signature has no certificate or CMS. Inspect the structure and ensure
    # the complete bundled runtime survived signing. This is not Gatekeeper validation.
    after = exe.read_bytes()
    # A native SDK build may already have an ad hoc signature at the end.
    offset=32; payload_end=len(before)
    for _ in range(struct.unpack_from('<I',before,16)[0]):
        cmd,size=struct.unpack_from('<II',before,offset)
        if cmd==29:payload_end=struct.unpack_from('<I',before,offset+8)[0]
        offset+=size
    assert payload_end>50_000_000 and after[1048576:payload_end] == before[1048576:payload_end]
    if signer!='codesign':
        report=subprocess.check_output([signer,'print-signature-info',str(exe)],text=True,encoding='utf8')
        assert 'local.wangcai.desktop.play' in report and 'adhoc' in report.lower().replace('_','').replace('-',''), report[:1500]
    assert (app/'Contents'/'_CodeSignature'/'CodeResources').is_file()
    with zipfile.ZipFile(out,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for item in sorted(app.rglob('*')):
            if not item.is_file(): continue
            zi = zipfile.ZipInfo.from_file(item,item.relative_to(temp).as_posix())
            zi.create_system = 3
            executable = item == exe or item.suffix == '.dylib' or item.name == 'createdump'
            zi.external_attr = (stat.S_IFREG | (0o755 if executable else 0o644)) << 16
            z.writestr(zi,item.read_bytes(),compress_type=zipfile.ZIP_DEFLATED)
        z.write(Path(__file__).resolve().parents[1]/'README.md','README.md')
    with zipfile.ZipFile(out) as z:
        assert z.testzip() is None
        assert z.getinfo('WangCai.app/Contents/MacOS/WangCai').external_attr >> 16 & 0o111
        print(arch, len(z.namelist()), out.stat().st_size, 'bytes')
