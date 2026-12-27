"""Exercise the real retry loops without launching PowerShell or sleeping."""
from types import SimpleNamespace

import pytest

import gates
import probes
import ship_convert_cases


@pytest.mark.parametrize("runner", ["coverage", "shipcheck", "smoke"])
@pytest.mark.parametrize("code,message,retry", [
    (1, "Another conversion is already running. [D2P_MUTEX_BUSY]", True),
    (1, "別の変換が実行中です", True),
    (1, "Invalid avatar", False),
    (0, "sample file [D2P_MUTEX_BUSY]", False),
])
def test_retry_only_a_busy_converter(tmp_path, monkeypatch, runner, code, message, retry):
    log = str(tmp_path / "convert.log")
    calls, waits = [], []

    def run(*args, **kwargs):
        calls.append(args[0])
        if len(calls) == 1:
            return SimpleNamespace(returncode=code, stdout="", stderr=message)
        return SimpleNamespace(returncode=0, stdout="converted", stderr="")

    def popen(*args, **kwargs):
        result = run(*args)
        kwargs["stdout"].write((result.stdout + result.stderr).encode("utf-8"))
        return SimpleNamespace(poll=lambda: result.returncode)

    monkeypatch.setattr(probes.subprocess, "run", run)
    monkeypatch.setattr(probes.subprocess, "Popen", popen)
    if runner == "coverage":
        result = probes.run_convert("job.json", log, sleep=waits.append)
    elif runner == "shipcheck":
        monkeypatch.setattr(gates.time, "sleep", waits.append)
        result = gates._run_conversion("job.json", log)
    else:
        result = ship_convert_cases._run_convert("job.json", log, sleep=waits.append)
    assert len(calls) == (2 if retry else 1)
    assert len(waits) == (1 if retry else 0)
    assert result[0] == (0 if retry else code)
