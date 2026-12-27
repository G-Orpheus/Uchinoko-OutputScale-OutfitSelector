"""Shared environment and conversion runner for the fork's local release checks."""
import os
from pathlib import Path
import shutil
import subprocess
import time


ROOT = Path(__file__).resolve().parents[1]
SHARED_CACHE_DIR = str(ROOT / "work" / "_shared_cache")


def build_convert_env():
    env = os.environ.copy()
    env.setdefault("D2P_SHARED_CACHE", SHARED_CACHE_DIR)
    return env


def run_convert(job_path, report, name):
    """Preserve the per-job diagnostic output, including failures."""
    job = Path(job_path).resolve()
    script = ROOT / "pipeline" / "cli" / "convert.ps1"
    command = [shutil.which("pwsh") or "powershell.exe", "-NoProfile", "-File", str(script),
               "-Job", str(job), "-EngineMode", "noue"]
    started = time.monotonic()
    result = subprocess.run(command, cwd=ROOT, env=build_convert_env(), capture_output=True,
                            text=True, encoding="utf-8", errors="replace")
    elapsed = time.monotonic() - started
    log = job.parent / "convert_stdout.log"
    log.write_text((result.stdout or "") + "\n" + (result.stderr or ""), encoding="utf-8")
    report.log(f"{name}  exit={result.returncode}  elapsed={elapsed:.1f}s  {log.name}")
    return result.returncode, elapsed
