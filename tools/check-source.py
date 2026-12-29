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
# DEC-091 and DEC-113. Only these exact owner-supplied recordings may ship.
soundtrack = {
    "data/audio/frag-pulse.mp3": "c7958780cf7ad48e0d023dd69c6d60e6f3871ea5889454324f8a253966cf1959",
    "data/audio/cellblock-overdrive.mp3": "c084aef85d3fda6419b04c2dcb27df01b11830249937919888805984ad2c5863",
    "data/audio/piston-choir.mp3": "f3799e453c35a5134723126449f88d0e986508b6cea2024f6531843e5e2eba59",
    "data/audio/crown-of-cinders.mp3": "4ac16f4d6afc2c3d12688a9f20b803865e296eecdba4c5f991be43a6b26bc496",
    "data/audio/the-breach-at-dawn-2.mp3": "b39a1518836effb7161806fb50d35d15be0bb9771947b9833758b987cd86403e",
    "data/audio/empty-farmland-2.mp3": "80e37e5bf2851a198da6b237240588686d02cb8fe3504faea303b62eb60daa33",
    "data/audio/empty-farmland.mp3": "05e9b3d114ae20f93e4ee4782a0410dc5e0a92af4c2b6233995a1dc687014ee2",
    "data/audio/deep-knock-2.mp3": "e836cb2bbb1b8decf59432b48860dd136839dbbe71d2b6324e0e33b43e7fe62b",
    "data/audio/the-breach-at-dawn.mp3": "5aeae6192f9d0d0748148d9fd7b5d4ca4c3f6b13441510ace81103cec290ab5a",
    "data/audio/deep-knock.mp3": "3fa239d5e28926ca4d2e843da9c773a73e6f645150d3c311902cc4f00e743439",
    "data/audio/anvil-breathing.mp3": "c5c156e4f130bf38989849cc8c81900b6bdccdd549cbfc745e8ac01b378dd40b",
    "data/audio/combat-sound-effects.mp3": "507961278c48d19f9c5166d9f0ccdda8f9a2368652b8d63117bbe327da2f1e5b",
    "data/audio/anvil-breathing-2.mp3": "79e052c68b7dc40b1ffe4d967b156a1d21f62f92da9af61cc93abd9b30d09d61",
    "data/audio/the-toll-of-the-iron-bell-2.mp3": "1b48a3f5a7c39bcd19f9e7686a084a90294d0d917623d1b008c96b4cfb6368ed",
    "data/audio/the-toll-of-the-iron-bell.mp3": "44db9085cc21d3f7dd6a5ec0c468645cd422e3e64ff2941c8283307890563883",
    "data/audio/yellow-steppe-pursuit.mp3": "c9de64b6e18fdb8f9f2cd56a66400d188ac3b4029ebc16d6af51a001ed3e2371",
    "data/audio/yellow-steppe-pursuit-2.mp3": "fb4792ba488fa1e4237858998c555044dce15d439fa4e3d19901241ea048bc2e",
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
