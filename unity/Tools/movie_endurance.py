"""Evaluate only [MovieQA] numeric test events. No media or arbitrary logs are saved."""
import argparse
import json
import re
from statistics import median

FIELDS = "ms uah pct deciC heat budget pss heap frames movie".split()


def report(log):
    events = [line.partition("[MovieQA] ")[2].strip()
              for line in log.splitlines() if "[MovieQA] " in line]
    if not events:
        raise ValueError("No movie trial events")
    header = re.fullmatch(r"ready=(360|1800|10800) size=(\d+x\d+)(?: source=(clock))?", events[0])
    if header and events[1:] == ["end=wait_timeout"]:
        return dict(complete=False, end="wait_timeout", requested=int(header[1]),
                    seconds=0, samples=0, device_mah=None, intervals=[])
    if not header or events.count("unplugged") != 1 or events[1] != "unplugged":
        raise ValueError("Missing or ambiguous battery start")
    clock = header[3] == "clock"
    if any(e.startswith("end=") for e in events[2:-1]):
        raise ValueError("Events after trial end")
    rows = []
    for event in events[2:]:
        if event.startswith("end="):
            break
        row = dict((k, int(v)) for k,v in re.findall(r"(\w+)=(-?\d+)",event))
        if set(row) != set(FIELDS):
            raise ValueError("Incomplete numeric sample")
        rows.append(row)
    if len(rows)<2 or rows[0]["ms"] != 0:
        raise ValueError("Insufficient unplugged observations")
    first,last=rows[0],rows[-1]
    end = events[-1].partition("end=")[2] or "missing"
    dt=last["ms"]/1000
    if any(b["ms"]<=a["ms"] for a,b in zip(rows,rows[1:])):
        raise ValueError("Disordered samples")
    gaps=[b["ms"]-a["ms"] for a,b in zip(rows,rows[1:])]
    counts=[r["uah"] for r in rows]
    charge_ok = (min(counts)>0 and counts[0]>counts[-1]
                 and all(a>=b for a,b in zip(counts,counts[1:])))
    heat=max(r["heat"] for r in rows)
    coverage=max(gaps)<=8000 and heat<3 and all(r["movie"]>=0 for r in rows)
    movie = [r["movie"] for r in rows]
    wraps = sum(b<a for a,b in zip(movie,movie[1:]))
    drift = max(abs(r["movie"]/24 - r["ms"]/1000) for r in rows) if clock else None
    progress = (first["frames"] == 0 and all(a["frames"] < b["frames"]
                for a,b in zip(rows,rows[1:]))
                and all(a != b or gap < 3000 for a,b,gap in zip(movie,movie[1:],gaps)))
    if clock:
        progress = progress and not wraps and drift <= 2 and movie[0]==0 and movie[-1]<259200
    complete = (end=="complete" and int(header[1])<=dt<=int(header[1])+6 and coverage and progress
                and events.count("end=complete")==1 and header[2]=="1920x1080")
    def span(key):
        return [first[key],max(r[key] for r in rows),last[key]]
    # Battery readings are whole-device deltas, never an app-only estimate.
    used=round((counts[0]-counts[-1])/1000,3) if charge_ok and complete else None
    fps=[1000*(b["frames"]-a["frames"])/gap
         for a,b,gap in zip(rows,rows[1:],gaps) if gap>=3000]
    def first_level(key):
        return next((r["ms"]/1000 for r in rows if r[key] >= 2), None)

    # Use actual sample boundaries near each five-minute mark. Avoid a
    # misleading one-second tail when the final sample lands just after it.
    intervals = []
    start = 0
    boundary = 300000
    for i, row in enumerate(rows[1:], 1):
        if i != len(rows)-1 and (row["ms"] < boundary or last["ms"]-row["ms"] < 8000):
            continue
        base = rows[start]
        window = rows[start:i+1]
        elapsed = (row["ms"] - base["ms"])/1000
        intervals.append(dict(start_s=base["ms"]/1000, end_s=row["ms"]/1000,
            render_fps=round((row["frames"]-base["frames"])/elapsed, 2),
            peak_heat=max(r["heat"] for r in window),
            peak_budget=max(r["budget"] for r in window),
            end_battery_C=row["deciC"]/10, end_pss_kib=row["pss"],
            device_mah=(base["uah"]-row["uah"])/1000 if used is not None else None))
        start = i
        boundary += 300000
    return dict(complete=complete,end=end,seconds=dt,requested=int(header[1]),size=header[2],
                moderate_first_s=first_level("heat"), budget2_first_s=first_level("budget"),
                intervals=intervals,
                source="clock" if clock else "loop",frame_reversals=wraps,
                max_clock_error_s=round(drift,3) if clock else None,
                samples=len(rows),max_gap_ms=max(gaps),median_fps=round(median(fps),2) if fps else None,
                average_fps=round(last["frames"]/dt,2),peak_heat=heat,
                battery_C=[v/10 for v in span("deciC")],battery_pct=[first["pct"],last["pct"]],
                pss_kib=span("pss"),allocated_mib=span("heap"),device_mah=used)


if __name__=="__main__":
    from monitor_android import adb,PACKAGE
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--previous", action="store_true")
    args=parser.parse_args()
    file="session-previous.log" if args.previous else "session.log"
    data=adb("shell", "grep -F '[MovieQA]' /sdcard/Android/data/"+PACKAGE+"/files/"+file)
    print(json.dumps(report(data),indent=2))
