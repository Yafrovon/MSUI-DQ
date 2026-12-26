"""DEC-070/078: pinned optional music, tempo derivatives and user-provided local tracks."""
import argparse
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
import urllib.request
from pathlib import Path

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--ffmpeg', help='FFmpeg executable for tempo derivatives; pinned render uses FFmpeg7.1')
args = parser.parse_args()
manifest = json.loads((root / 'data/audio/action-music.json').read_text(encoding='utf-8'))
output = root / '_work/action-music'
output.mkdir(parents=True, exist_ok=True)

def digest(data):
    return hashlib.sha256(data).hexdigest()

def filename(name):
    if Path(name).name != name or Path(name).suffix not in {'.mp3', '.ogg'}:
        raise ValueError('Expected an audio filename')
    return name

def ffmpeg():
    if args.ffmpeg:
        return args.ffmpeg
    found = shutil.which('ffmpeg')
    if found:
        return found
    sys.path.insert(0, str(root / '_work/audio-tools'))
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except (ImportError, AttributeError) as exc:
        raise RuntimeError('Install imageio-ffmpeg==0.6.0 into _work/audio-tools or supply --ffmpeg') from exc

for track in manifest['tracks']:
    folder = root / 'data/audio' if track.get('bundled') else output
    path = folder / filename(track['file'])
    if path.exists() and digest(path.read_bytes()) == track['sha256']:
        print('Verified cached:', track['title'])
        continue
    if not track.get('url'):
        print('Optional user-provided track missing or different; supply the matching file:', path.name)
        continue
    source_hash = track.get('sourceSha256', track['sha256'])
    source = output / filename(track.get('sourceFile', track['file']))
    if source.exists() and digest(source.read_bytes()) == source_hash:
        audio = source.read_bytes()
    else:
        request = urllib.request.Request(track['url'], headers={'User-Agent': 'AzerothFPS-Music-Setup/1.0'})
        with urllib.request.urlopen(request, timeout=60) as response:
            audio = response.read(32 * 1024 * 1024 + 1)
    if len(audio) > 32 * 1024 * 1024 or digest(audio) != source_hash:
        raise ValueError('Source download hash/size mismatch: ' + source.name)
    with tempfile.TemporaryDirectory(prefix='music-', dir=output) as temporary:
        staged = Path(temporary) / path.name
        if 'tempo' in track:
            original = Path(temporary) / ('source' + source.suffix)
            original.write_bytes(audio)
            subprocess.run([ffmpeg(), '-hide_banner', '-loglevel', 'error', '-y', '-i', str(original),
                            '-filter:a', 'atempo=' + str(float(track['tempo'])), '-map_metadata', '-1',
                            '-codec:a', 'libmp3lame', '-q:a', '2', str(staged)], check=True)
        else:
            staged.write_bytes(audio)
        if digest(staged.read_bytes()) != track['sha256']:
            raise ValueError('Rendered hash mismatch; use the FFmpeg version recorded in the manifest: ' + path.name)
        staged.replace(path)
    print('Prepared:', track['title'], 'by', track['author'], track.get('license', manifest['license']))
print('Available optional music ready. Original BRD audio remains enabled.')
