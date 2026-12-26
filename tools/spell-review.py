"""PRES-05. Encode a local --signature-qa --reel run captured at --fixed-fps 30."""
import argparse
import json
import subprocess
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=Path, help="Timestamped directory under _work/signature-qa")
    parser.add_argument("--ffmpeg", default="ffmpeg")
    args = parser.parse_args()
    root = args.run.resolve()
    report = json.loads((root / "results.json").read_text(encoding="utf-8-sig"))
    if not report["pass"] or not report["reel"]:
        parser.error("expected a successful --signature-qa --reel run")
    frames = sorted(root.glob("frame*.jpg"))
    if len(frames) != report["frame"] or any(
        f.name != f"frame{i:05d}.jpg" or not f.stat().st_size for i, f in enumerate(frames)
    ):
        parser.error("missing frames")
    metadata = [";FFMETADATA1", "title=Blackrock Depths • Spell review"]
    for row in report["rows"]:
        title = f"{row['key'].title()} · {row['Id'].replace('-', ' ').title()} ({row['form']})"
        metadata += ["[CHAPTER]", "TIMEBASE=1/30", f"START={row['start']}",
                     f"END={row['end']}", f"title={title}"]
    (root / "chapters.ffmeta").write_text("\n".join(metadata) + "\n", encoding="utf-8")
    output = root / "Blackrock-Depths.mp4"
    subprocess.run([
        args.ffmpeg, "-v", "error", "-n", "-framerate", "30", "-i", "frame%05d.jpg",
        "-f", "ffmetadata", "-i", "chapters.ffmeta", "-map_metadata", "1",
        "-map_chapters", "1", "-c:v", "libx264", "-preset", "fast", "-crf", "15",
        "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-force_key_frames",
        "chapters", str(output)
    ], check=True, cwd=root)
    print(f"{output} ({len(frames)} frames, {len(report['rows'])} chapters)")


if __name__ == "__main__":
    main()
