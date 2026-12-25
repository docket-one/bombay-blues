"""Summarize Unity's five-second intervals and thermal samples. Do not infer missing frames."""
import argparse
import csv
from datetime import datetime, timedelta
from pathlib import Path
import re
import statistics

FRAME = re.compile(r"^\d\d-\d\d (\d\d:\d\d:\d\d\.\d+)\s+(\d+).*?\[Frames\] ([\d.]+) fps .*?worst ([\d.]+) ms.*?display (\d+) Hz")


def parse(log):
    rows = []
    start = None
    for line in log.splitlines():
        match = FRAME.search(line)
        if not match:
            continue
        stamp, pid, fps, worst, display = match.groups()
        instant = datetime.strptime(stamp, "%H:%M:%S.%f")
        if not rows:
            start, first_pid = instant, pid
        if pid != first_pid:
            raise ValueError("Multiple Android processes in one run")
        if instant < start:
            instant += timedelta(days=1)
        elapsed = (instant - start).total_seconds()
        if rows and elapsed <= rows[-1][0]:
            raise ValueError("Non-monotonic frame log")
        rows.append((elapsed, float(fps), float(worst), int(display)))
    return rows


def drain_mah(rows):
    # Reject short, powered, background and incomplete samples.
    if len(rows) < 2 or any(row.get("powered") != "False" or row["foreground"] != "True"
                            or not row.get("charge_uah") for row in rows):
        return None
    if float(rows[-1]["elapsed_s"]) - float(rows[0]["elapsed_s"]) < 300:
        return None
    values = [int(row["charge_uah"]) for row in rows]
    if min(values) <= 0 or any(b > a for a, b in zip(values, values[1:])):
        return None
    return (values[0] - values[-1]) / 1000


def summarize(file):
    rows = parse(file.read_text(encoding="utf8", errors="replace"))
    if len(rows) < 2:
        raise ValueError("Insufficient frame records")
    longest = max(b[0] - a[0] for a, b in zip(rows, rows[1:]))
    print(f"{len(rows)} records over {rows[-1][0]:.1f} s, longest interval {longest:.2f} s")
    print("Start (s), samples, min FPS, mean FPS, max FPS, worst frame ms, display Hz")
    for start in range(0, int(rows[-1][0])+1, 300):
        group = [r for r in rows if start <= r[0] < start + 300]
        if not group:
            continue
        rates = [r[1] for r in group]
        print(start, len(group), min(rates), round(statistics.mean(rates), 2), max(rates),
              max(r[2] for r in group), sorted(set(r[3] for r in group)))
    samples = file.with_name("samples.csv")
    if samples.exists():
        with samples.open(newline="") as stream:
            data = list(csv.DictReader(stream))
        for key in ("pss_kb", "thermal", "skin_C", "battery_C", "level_pct"):
            values = [float(r[key]) for r in data if r[key]]
            if values:
                print(key, "first/min/max/last", values[0], min(values), max(values), values[-1])
        used = drain_mah(data)
        print("Device drain mAh", used if used is not None else "unavailable for this run")
        print("Background samples", sum(row["foreground"] != "True" for row in data))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("file", type=Path)
    summarize(parser.parse_args().file)
