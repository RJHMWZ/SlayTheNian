"""Aggregate captured Play Mode counters and independent targetFrameRate runs.

Usage: python Tools/Performance/summarize.py path/to/captures [--output results.csv]
The two series measure different things. Never combine unpaced counter samples
with timing from an Editor polling tick.
"""
from argparse import ArgumentParser
from csv import DictReader, writer
from pathlib import Path
from statistics import mean, median
import sys

PHASES = {"idle": 121, "deal": 45, "aim": 91, "attacks": 180, "effects": 95}
COLUMNS = ["version", "phase", "run", "n", "avg_fps", "p50_ms", "p95_ms",
           "p99_ms", "max_ms", "frames_gt_20ms", "gc_mean_B", "gc_p50_B",
           "gc_p95_B", "gc_max_B", "ui_update_p95_ms", "buildbatch_p95_ms",
           "behaviours_p95_ms", "draw_median", "passes_median",
           "peak_particles", "peak_effects", "gen0_collections"]


def percentile(values, q):
    ordered = sorted(values)
    pos = q * (len(ordered) - 1)
    i = int(pos)
    return ordered[i] + (ordered[min(i + 1, len(ordered) - 1)] - ordered[i]) * (pos - i)


def samples(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(DictReader(stream))


def window(data, phase, run):
    rows = [r for r in data if r["phase"] == phase and (run == "all" or r["run"] == run)]
    expected = PHASES[phase] * (3 if run == "all" else 1)
    if len(rows) != expected:
        raise ValueError(f"{phase}/{run} needs {expected} frames, got {len(rows)}")
    return rows


def summarize(folder, out):
    output = writer(out, lineterminator="\n")
    output.writerow(COLUMNS)
    for key in ("Before", "Final"):
        captures = samples(folder / ("perf" + key) / "frames.csv")
        timing = samples(folder / ("perfCapped" + key) / "frames.csv")
        for phase in PHASES:
            for run in ("1", "2", "3", "all"):
                rows = window(captures, phase, run)
                times = [float(r["wall"]) for r in window(timing, phase, run)]

                def values(name):
                    nums = [int(row[name]) for row in rows]
                    if min(nums) < 0:
                        raise ValueError(f"unavailable counter {name}")
                    return nums

                def p95_ms(name):
                    return percentile(values(name), .95) / 1e6

                if not min(values("Draw Calls Count")) or min(times) <= 0:
                    raise ValueError("Invalid render sample or clock")
                gc = values("GC Allocated In Frame")
                collections = sum(int(b["gen"]) - int(a["gen"])
                                  for a, b in zip(rows, rows[1:]) if a["run"] == b["run"])
                result = [
                    1000 / mean(times), median(times), percentile(times, .95),
                    percentile(times, .99), max(times), sum(t > 20 for t in times),
                    mean(gc), median(gc), percentile(gc, .95), max(gc),
                    p95_ms("PostLateUpdate.PlayerUpdateCanvases"), p95_ms("Canvas.BuildBatch"),
                    p95_ms("BehaviourUpdate"), median(values("Draw Calls Count")),
                    median(values("SetPass Calls Count")), max(values("particles")),
                    max(values("effects")), collections,
                ]
                output.writerow([key, phase, run, len(rows)] + [round(x, 4) for x in result])


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    if args.output:
        with args.output.open("w", encoding="utf8", newline="") as file:
            summarize(args.folder, file)
    else:
        summarize(args.folder, sys.stdout)
