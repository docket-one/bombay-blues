"""Read both founders' published handoffs, including work pending merge."""
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT).decode("utf-8").strip()


def report():
    git("fetch", "origin", "--prune", "+refs/heads/*:refs/remotes/origin/*")
    for owner, branch in [("founder", "lane/founder"), ("founder", "lane/qa-device"), ("cofounder", "lane/cofounder")]:
        path = f"docs/{owner}-tracker.md"
        ref = f"origin/{branch}"
        if not git("branch", "-r", "--list", ref):
            print(f"{ref} absent. Reading the main baseline.")
            ref = "origin/main"
        elif not git("log", "-1", "--format=%H", f"origin/main..{ref}", "--", path):
            ref = "origin/main"
        elif git("log", "-1", "--format=%H", f"{ref}..origin/main", "--", path):
            print("Tracker diverged. Also read the main update below.")
            print(git("show", f"origin/main:{path}"))
        print(ref, git("rev-parse", "--short", ref))
        print(git("show", f"{ref}:{path}"))
        if git("status", "--porcelain", "--", path) or git(
            "log", "-1", "--format=%H", "HEAD", "--not", "--remotes=origin", "--", path
        ):
            print("Local handoff differs. Check for unpublished work.")
            if (ROOT / path).exists():
                print((ROOT / path).read_text(encoding="utf-8"))


if __name__ == "__main__":
    sys.stdout.reconfigure(errors="replace")
    report()
