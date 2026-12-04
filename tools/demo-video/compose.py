#!/usr/bin/env python3
"""Composes the product demonstration video from the recorded frames (record.mjs), the shot list (shots.json) and the
rendered layers (render-overlays.mjs). Output in OUT/video: <brand>-product-demo.mp4 (1920x1080, H.264, 30 fps, no
audio – plays in PowerPoint), one clip per chapter, and a poster image."""
import json
import os
import shutil
import subprocess

OUT = os.environ.get("OUT", "/out")
HERE = os.path.dirname(os.path.abspath(__file__))
FPS = 30

cfg = json.load(open(os.path.join(HERE, os.environ.get("SHOTS", "shots.json")), encoding="utf-8"))
marks = {m["name"]: m["t"] for m in json.load(open(f"{OUT}/marks.json", encoding="utf-8"))["marks"]}
L = json.load(open(f"{OUT}/overlays/layout.json", encoding="utf-8"))
OV = f"{OUT}/overlays"
WORK = f"{OUT}/work"
VIDEO = f"{OUT}/video"
for d in (WORK, VIDEO) + ((f"{VIDEO}/chapters",) if cfg.get("chapters") else ()):
    os.makedirs(d, exist_ok=True)
END = max(marks.values()) + 1.0
SIZES = {"phone": (L["phone"]["w"], L["phone"]["h"])}
FADE_COLOR = L.get("fadeColor", "#0E1B3D").replace("#", "0x")
# Transition length in seconds (shot list "fade"); 0 = straight cuts, so consecutive shots play as one continuous take.
FADE = float(cfg.get("fade", 0.35))


def fades(duration, length):
    if length <= 0:
        return ""
    return (f"fade=t=in:st=0:d={length}:color={FADE_COLOR},"
            f"fade=t=out:st={max(duration - length, 0):.3f}:d={length}:color={FADE_COLOR},")


def run(args):
    subprocess.run(args, check=True)


def capture_video(name):
    """Constant-frame-rate video of one capture over the whole timeline, so shots can be cut by time."""
    out = f"{WORK}/cap-{name}.mp4"
    if os.path.exists(out):
        return out
    src = f"{OUT}/frames/{name}"
    frames = [f for f in json.load(open(f"{src}/index.json")) if f["t"] <= END]
    width, height = SIZES.get(name, (1440, 900))
    lst = f"{WORK}/cap-{name}.txt"
    with open(lst, "w") as fh:
        for i, f in enumerate(frames):
            start = 0.0 if i == 0 else f["t"]
            nxt = frames[i + 1]["t"] if i + 1 < len(frames) else END
            fh.write(f"file '{src}/{f['file']}'\nduration {max(nxt - start, 0.001):.4f}\n")
        fh.write(f"file '{src}/{frames[-1]['file']}'\n")
    run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", lst,
         "-vf", f"scale={width}:{height}:flags=lanczos,fps={FPS},format=yuv420p",
         "-c:v", "libx264", "-preset", "veryfast", "-crf", "12", out])
    print(f"capture {name}: {len(frames)} frames → {out}")
    return out


def encode_args(out):
    return ["-r", str(FPS), "-c:v", "libx264", "-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p",
            "-movflags", "+faststart", out]


def still_segment(name, seconds):
    out = f"{WORK}/seg-{name}.mp4"
    run(["ffmpeg", "-y", "-v", "error", "-loop", "1", "-framerate", str(FPS), "-t", f"{seconds}", "-i", f"{OV}/{name}.png",
         "-vf", f"{fades(seconds, 0.6 if FADE > 0 else 0)}format=yuv420p",
         *encode_args(out)])
    return out


def shot_segment(s):
    t0, t1 = marks[s["from"]] + s.get("skip", 0), marks[s["to"]]
    src_dur = t1 - t0
    # "seconds" = time budget: played faster to fit, never slower; otherwise an explicit "speed".
    speed = max(1.0, src_dur / s["seconds"]) if "seconds" in s else s["speed"]
    s = {**s, "speed": round(speed, 4)}
    dur = src_dur / s["speed"]
    out = f"{WORK}/seg-{s['id']}.mp4"
    ph, wi = L["phone"], L["window"]
    loop = lambda path: ["-loop", "1", "-framerate", str(FPS), "-t", f"{dur:.3f}", "-i", path]
    fc = (
        f"[1:v]setpts=(PTS-STARTPTS)/{s['speed']},fps={FPS}[ph0];[5:v]format=gray[pm];[ph0][pm]alphamerge[ph];"
        f"[2:v]setpts=(PTS-STARTPTS)/{s['speed']},fps={FPS},scale={wi['w']}:{wi['h']}:flags=lanczos[po0];[6:v]format=gray[wm];[po0][wm]alphamerge[po];"
        f"[0:v][ph]overlay={ph['x']}:{ph['y']}[a];[a][po]overlay={wi['x']}:{wi['y']}[b];[b][3:v]overlay=0:0[c];"
        f"[c][4:v]overlay=0:0,{fades(dur, FADE)}format=yuv420p[v]"
    )
    run(["ffmpeg", "-y", "-v", "error",
         *loop(f"{OV}/bg.png"),
         "-ss", f"{t0:.3f}", "-t", f"{src_dur:.3f}", "-i", capture_video("phone"),
         "-ss", f"{t0:.3f}", "-t", f"{src_dur:.3f}", "-i", capture_video(s["portal"]),
         *loop(f"{OV}/frame.png"), *loop(f"{OV}/cap-{s['id']}.png"),
         *loop(f"{OV}/phone-mask.png"), *loop(f"{OV}/window-mask.png"),
         "-filter_complex", fc, "-map", "[v]", "-t", f"{dur:.3f}", *encode_args(out)])
    print(f"shot {s['id']}: {src_dur:.1f}s recorded → {dur:.1f}s (x{s['speed']:.2f})")
    return out


def concat(parts, out):
    lst = out + ".txt"
    with open(lst, "w") as fh:
        fh.writelines(f"file '{p}'\n" for p in parts)
    run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", "-movflags", "+faststart", out])
    os.remove(lst)


segments = {s["id"]: shot_segment(s) for s in cfg["shots"]}
title = still_segment("title", cfg["title"]["seconds"])
closing = still_segment("closing", cfg["closing"]["seconds"])

name = f"{L.get('brand', 'maakum')}-{cfg.get('name', 'product-demo')}"
concat([title, *(segments[s["id"]] for s in cfg["shots"]), closing], f"{VIDEO}/{name}.mp4")
for ch in cfg["chapters"]:
    concat([segments[i] for i in ch["shots"]], f"{VIDEO}/chapters/{ch['id']}.mp4")
shutil.copy(f"{OV}/title.png", f"{VIDEO}/{name}-poster.png")

total = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0",
                              f"{VIDEO}/{name}.mp4"], capture_output=True, text=True, check=True).stdout)
print(f"video: {VIDEO}/{name}.mp4  ({total:.1f} s)")
if cfg.get("maxSeconds") and total > cfg["maxSeconds"] + 0.05:
    raise SystemExit(f"Too long: {total:.1f} s > {cfg['maxSeconds']} s – shorten the shot budgets in the shot list")
