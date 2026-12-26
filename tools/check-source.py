"""PIPE-01 distribution gate. --staged checks the git index; --all checks source files.
Never stage MPQs, extracted assets, generated packs, builds, profiles or credentials.
"""
import argparse
import hashlib
import subprocess
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
mode=parser.add_mutually_exclusive_group(required=True)
mode.add_argument('--staged',action='store_true')
mode.add_argument('--all',action='store_true')
args=parser.parse_args()
excluded={'.git','_work','GameData','bin','obj','.godot','.vs','__pycache__'}
binary={'.mpq','.m2','.mdx','.wmo','.blp','.dds','.glb','.gltf','.png','.jpg','.jpeg','.wav','.ogg','.mp3','.pck','.exe','.dll','.pdb','.zip','.7z','.res','.mp4','.mov','.mkv','.webm','.avi','.m4a','.flac','.aac','.webp','.tga','.bmp','.ttf','.otf','.sqlite','.db','.pem','.key','.rar','.tar','.gz','.pak','.bin'}
# DEC-091. Only these exact owner-supplied recordings may ship.
soundtrack = {
    "data/audio/frag-pulse.mp3": "c7958780cf7ad48e0d023dd69c6d60e6f3871ea5889454324f8a253966cf1959",
    "data/audio/cellblock-overdrive.mp3": "c084aef85d3fda6419b04c2dcb27df01b11830249937919888805984ad2c5863",
    "data/audio/piston-choir.mp3": "f3799e453c35a5134723126449f88d0e986508b6cea2024f6531843e5e2eba59",
    "data/audio/crown-of-cinders.mp3": "4ac16f4d6afc2c3d12688a9f20b803865e296eecdba4c5f991be43a6b26bc496",
}
errors=[]
if args.staged:
    result=subprocess.run(['git','diff','--cached','--name-only','--diff-filter=ACMR','-z'],cwd=ROOT,capture_output=True)
    if result.returncode:
        raise SystemExit('Cannot inspect the git index. Run this gate from a git checkout; --all is a separate source-tree audit.')
    paths=[Path(p) for p in result.stdout.decode('utf-8').split('\0') if p]
else:
    paths=[]
    def walk(folder):
        for p in folder.iterdir():
            if p.is_dir():
                if p.name not in excluded: walk(p)
            elif p.is_file(): paths.append(p.relative_to(ROOT))
    walk(ROOT)
for p in paths:
    if any(x in excluded for x in p.parts): errors.append(f'{p}: generated/private directory')
    if p.as_posix() in soundtrack:
        content = (subprocess.check_output(['git', 'show', ':' + p.as_posix()], cwd=ROOT)
                   if args.staged else (ROOT / p).read_bytes())
        if hashlib.sha256(content).hexdigest() != soundtrack[p.as_posix()]:
            errors.append(f'{p}: unapproved soundtrack content')
        continue
    if p.suffix.lower() in binary: errors.append(f'{p}: extracted/generated binary asset')
    if p.name.lower().startswith('.env.') or p.name.lower() in {'.env','credentials.json','id_rsa','id_ed25519','mangosd.conf'}:
        errors.append(f'{p}: private configuration or credential file')
if errors:
    print('\n'.join(errors));raise SystemExit(1)
print(f'PASS: {len(paths)} source paths checked ({"index" if args.staged else "tree"}); no prohibited assets, caches or credential filenames.')
