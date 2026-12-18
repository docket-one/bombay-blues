"""Measure the presentation cadence of a local ScreenSnap QA clip without exporting images."""
import argparse
import csv
import json
from pathlib import Path
import statistics
import subprocess


def measure(path):
    raw = subprocess.check_output([
        "ffprobe", "-v", "error", "-select_streams", "v:0",
        "-show_entries", "stream=duration,width,height:frame=best_effort_timestamp_time",
        "-of", "json", str(path),
    ], timeout=120)
    info = json.loads(raw)
    video = info["streams"][0]
    duration = float(video["duration"])
    times = [float(f["best_effort_timestamp_time"]) for f in info["frames"]]
    if duration <= 0 or len(times) < 2:
        raise ValueError("No usable frame sequence")
    gaps = [(b-a)*1000 for a, b in zip(times, times[1:])]
    if min(gaps) <= 0:
        raise ValueError("Presentation timestamps must strictly increase")
    # Includes any final sample hold in the timeline. Distinguish cadence
    # shortfalls from actual encoder drops, which require producer counters.
    expected = round(duration * 30)
    return {
        "width": video["width"], "height": video["height"], "seconds": duration,
        "frames": len(times), "fps": round(len(times)/duration, 3),
        "difference_from_30fps_target": len(times) - expected,
        "median_gap_ms": round(statistics.median(gaps), 3),
        "p95_gap_ms": round(statistics.quantiles(gaps, n=100, method="inclusive")[94], 3)
        if len(gaps) > 1 else round(gaps[0], 3),
        "max_gap_ms": round(max(gaps), 3),
        "gaps_over_50ms": sum(g > 50.001 for g in gaps),
        "last_sample_ms": round(1000*(duration - (times[-1]-times[0])), 3),
    }


def report(folder):
    stats = {p.name: measure(p) for p in folder.glob("*.mp4")}
    if not stats:
        raise ValueError("No QA recording in this folder")
    samples = folder / "performance" / "samples.csv"
    if samples.exists():
        with samples.open(newline="") as file:
            rows = list(csv.DictReader(file))
        ranges = {}
        for key in ["pss_kb", "thermal", "skin_C", "battery_C", "level_pct"]:
            values = [float(r[key]) for r in rows if r.get(key)]
            if values:
                ranges[key] = [min(values), max(values)]
        stats["whole_run_ranges"] = ranges
    return stats


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    print(json.dumps(report(parser.parse_args().folder), indent=2))
