#!/usr/bin/env python3
"""Vùng Cách Ly — Unified E2E Test Suite Runner (Domains 1–8)."""

from __future__ import annotations

import argparse
import datetime
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Dict, List

# Ensure sibling modules resolve cleanly regardless of cwd
SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import checks_assets
import checks_code
import checks_glb
import checks_media
import checks_regressions
import checks_shaders
from common import ResultCollector, write_json_report

DOMAIN_SIM = "D7_E2ESim"


def _run_e2e_sim(root: Path, default_root: Path, res: ResultCollector) -> None:
    csproj = SCRIPT_DIR / "E2ESim" / "E2ESim.csproj"
    if not csproj.is_file():
        res.failed(DOMAIN_SIM, "sim.csproj", "Missing Tools/VCLE2E/E2ESim/E2ESim.csproj")
        return

    use_temp_artifacts = root.resolve() != default_root.resolve()
    try:
        with tempfile.TemporaryDirectory(prefix="vcl_e2esim_") as tmp:
            tmp_path = Path(tmp)
            out_json = tmp_path / "sim_results.json"
            cmd = ["dotnet", "run", "--project", str(csproj), "--nologo", f"-p:RepoRoot={root}"]
            if use_temp_artifacts:
                cmd.append(f"-p:BaseIntermediateOutputPath={tmp_path / 'obj'}{os.sep}")
                cmd.append(f"-p:BaseOutputPath={tmp_path / 'bin'}{os.sep}")
            cmd.extend(["--", "--json", str(out_json)])
            proc = subprocess.run(cmd, cwd=str(SCRIPT_DIR), capture_output=True, text=True, timeout=180)

            if not out_json.is_file():
                combined = (proc.stdout + "\n" + proc.stderr).strip()
                err_lines = [ln for ln in combined.splitlines() if "error " in ln.lower() or "exception" in ln.lower()]
                excerpt = " | ".join(err_lines[:8]) if err_lines else " | ".join(combined.splitlines()[-8:])
                res.failed(
                    DOMAIN_SIM,
                    "sim.build_or_run",
                    f"E2ESim failed to build/produce JSON report (exit {proc.returncode})",
                    excerpt[:400],
                )
                return

            data = json.loads(out_json.read_text(encoding="utf-8"))
            items = data.get("results", [])
            if not items:
                res.failed(DOMAIN_SIM, "sim.empty", "E2ESim produced 0 check results")
                return
            for item in items:
                res.add(
                    str(item.get("domain", DOMAIN_SIM)),
                    str(item.get("id", "sim.unknown")),
                    str(item.get("status", "FAIL")),
                    str(item.get("message", "")),
                    str(item.get("evidence", "")),
                )
    except FileNotFoundError:
        res.failed(DOMAIN_SIM, "sim.dotnet", "dotnet SDK not found in PATH")
    except subprocess.TimeoutExpired:
        res.failed(DOMAIN_SIM, "sim.timeout", "E2ESim timed out after 180s")
    except Exception as exc:
        res.failed(DOMAIN_SIM, "sim.harness_error", f"Unexpected E2ESim runner error: {exc}")


def _print_report(res: ResultCollector, root: Path, elapsed_s: float) -> None:
    print(f"=== Vùng Cách Ly E2E Suite ===")
    print(f"Root: {root}")
    print(f"Timestamp: {datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')}")
    print("")

    by_domain: Dict[str, List] = {}
    for r in res.results:
        by_domain.setdefault(r.domain, []).append(r)

    for dom in sorted(by_domain):
        rows = by_domain[dom]
        dp = sum(1 for r in rows if r.status == "PASS")
        df = sum(1 for r in rows if r.status == "FAIL")
        dw = sum(1 for r in rows if r.status == "WARN")
        print(f"[{dom}] PASS={dp} FAIL={df} WARN={dw}")
        for r in rows:
            line = f"  {r.status:<4} {r.id}: {r.message}"
            print(line)
            if r.evidence and r.status != "PASS":
                print(f"       -> {r.evidence}")
        print("")

    tp, tf, tw = res.counts()
    print(f"TOTAL: {tp} PASSED, {tf} FAILED, {tw} WARNED ({elapsed_s:.2f}s)")


def main() -> int:
    parser = argparse.ArgumentParser(description="Run Vùng Cách Ly E2E Test Suite (Domains 1–8)")
    default_root = SCRIPT_DIR.parents[1]
    parser.add_argument("--root", type=Path, default=default_root, help="Target repo root override")
    parser.add_argument("--json", type=Path, default=None, help="Optional path to write structured JSON report")
    args = parser.parse_args()

    root = args.root.resolve()
    t0 = datetime.datetime.now(datetime.timezone.utc)
    res = ResultCollector()

    checks_assets.run(root, res)
    checks_code.run(root, default_root.resolve(), res)
    checks_glb.run(root, res)
    checks_shaders.run(root, res)
    checks_media.run(root, res)
    _run_e2e_sim(root, default_root.resolve(), res)
    checks_regressions.run(root, res)

    elapsed_s = (datetime.datetime.now(datetime.timezone.utc) - t0).total_seconds()
    tp, tf, tw = res.counts()

    _print_report(res, root, elapsed_s)

    if args.json is not None:
        payload = {
            "timestamp_utc": t0.strftime("%Y-%m-%dT%H:%M:%SZ"),
            "root": str(root),
            "elapsed_seconds": round(elapsed_s, 3),
            "summary": {"passed": tp, "failed": tf, "warned": tw},
            "exit_code": 1 if tf > 0 else 0,
            "results": [r.to_dict() for r in res.results],
        }
        write_json_report(args.json, payload)

    return 1 if tf > 0 else 0


if __name__ == "__main__":
    raise SystemExit(main())
