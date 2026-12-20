"""Compress only the two rendered views and the timed impact mix from -kvDuelProof."""
import csv
import subprocess
import sys
from pathlib import Path


def check_side(image):
    """Look for both corner colours on the gloves, away from the ring posts."""
    rgb = subprocess.check_output([
        "ffmpeg", "-loglevel", "error", "-i", str(image), "-vf", "crop=400:230:760:40",
        "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"
    ])
    pixels = list(zip(rgb[0::3], rgb[1::3], rgb[2::3]))
    blue = sum(b > 110 and b - r > 55 for r, g, b in pixels)
    red = sum(r > 110 and r - b > 55 for r, g, b in pixels)
    if min(blue, red) < 32:
        raise ValueError(f"Side camera obstructed: blue={blue}, red={red}")


def encode(folder):
    audio = folder / "mix.s16le"
    out = folder / "encoded"
    out.mkdir(exist_ok=True)
    count = 0
    with (folder / "frames.csv").open(encoding="utf-8-sig") as index:
        for row in csv.DictReader(index):
            name = row["trial"]
            first, frames = int(row["first"]), int(row["count"])
            if not name.replace("-", "").isalnum() or first != count or frames <= 0:
                raise ValueError(row)
            check_side(folder / "frames" / f"{first:05d}.jpg")
            count += frames
            video = out / (name + ".webm")
            subprocess.run([
                "ffmpeg", "-loglevel", "error", "-y", "-framerate", "25",
                "-start_number", str(first), "-i", str(folder / "frames" / "%05d.jpg"),
                "-f", "s16le", "-ar", "24000", "-ac", "1", "-ss", str(first / 25),
                "-i", str(audio), "-t", str(frames / 25), "-c:a", "libopus", "-b:a", "48k",
                "-c:v", "libvpx-vp9", "-pix_fmt", "yuv420p", "-crf", "23", "-b:v", "0",
                "-g", "12", "-threads", "3", "-row-mt", "1", "-speed", "4",
                "-deadline", "good", "-color_range", "tv", str(video)
            ], check=True)
            actual = int(subprocess.check_output([
                "ffprobe", "-loglevel", "error", "-select_streams", "v:0", "-count_packets",
                "-show_entries", "stream=nb_read_packets", "-of", "csv=p=0", str(video)
            ]))
            if actual != frames:
                raise ValueError(f"{name}: {actual} frames, expected {frames}")
            print(name, frames, video.stat().st_size, flush=True)
    if audio.stat().st_size != count * 960 * 2 or count != len(list((folder / "frames").glob("*.jpg"))):
        raise ValueError("Frame index does not match picture or audio length")


if __name__ == "__main__":
    encode(Path(sys.argv[1]))
