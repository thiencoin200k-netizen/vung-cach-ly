"""Shared utilities for Vùng Cách Ly E2E verification suite (stdlib only)."""

from __future__ import annotations

import json
import os
import re
from dataclasses import dataclass, asdict
from pathlib import Path
from typing import Iterable, List, Optional, Tuple


@dataclass
class CheckResult:
    domain: str
    id: str
    status: str  # "PASS", "FAIL", or "WARN"
    message: str
    evidence: str = ""

    def to_dict(self) -> dict:
        return asdict(self)


class ResultCollector:
    def __init__(self) -> None:
        self.results: List[CheckResult] = []

    def add(self, domain: str, check_id: str, status: str, message: str, evidence: str = "") -> None:
        if status not in ("PASS", "FAIL", "WARN"):
            raise ValueError(f"Invalid check status: {status}")
        self.results.append(CheckResult(domain=domain, id=check_id, status=status, message=message, evidence=evidence))

    def passed(self, domain: str, check_id: str, message: str, evidence: str = "") -> None:
        self.add(domain, check_id, "PASS", message, evidence)

    def failed(self, domain: str, check_id: str, message: str, evidence: str = "") -> None:
        self.add(domain, check_id, "FAIL", message, evidence)

    def warned(self, domain: str, check_id: str, message: str, evidence: str = "") -> None:
        self.add(domain, check_id, "WARN", message, evidence)

    def counts(self) -> Tuple[int, int, int]:
        p = sum(1 for r in self.results if r.status == "PASS")
        f = sum(1 for r in self.results if r.status == "FAIL")
        w = sum(1 for r in self.results if r.status == "WARN")
        return p, f, w


def read_text_utf8(path: Path) -> str:
    return path.read_text(encoding="utf-8", errors="replace")


def decode_unity_yaml_escapes(text: str) -> str:
    """Decode \\uXXXX, \\UXXXXXXXX, and \\xXX escapes used by Unity YAML strings."""
    def repl_u4(m: re.Match) -> str:
        try:
            return chr(int(m.group(1), 16))
        except ValueError:
            return m.group(0)

    out = re.sub(r"\\u([0-9a-fA-F]{4})", repl_u4, text)
    out = re.sub(r"\\U([0-9a-fA-F]{8})", repl_u4, out)
    out = re.sub(r"\\x([0-9a-fA-F]{2})", repl_u4, out)
    return out


def _scan_clike(src: str, blank_strings: bool) -> Tuple[str, List[Tuple[int, str]]]:
    """
    Single-pass C# / HLSL lexer that strips // and /* */ comments while preserving newlines.
    When blank_strings is True, replaces characters inside string/char literals with spaces
    (keeping delimiters and newlines) so syntax regexes do not false-positive on literal text.
    Also records any unquoted C# 11 raw string literal openings (\"\"\") with 1-based line numbers.
    """
    n = len(src)
    out: List[str] = []
    raw_quotes: List[Tuple[int, str]] = []
    i = 0
    line = 1
    while i < n:
        ch = src[i]
        nxt = src[i + 1] if i + 1 < n else ""

        # Line comment
        if ch == "/" and nxt == "/":
            i += 2
            while i < n and src[i] != "\n":
                i += 1
            continue

        # Block comment
        if ch == "/" and nxt == "*":
            i += 2
            while i < n:
                if src[i] == "*" and i + 1 < n and src[i + 1] == "/":
                    i += 2
                    break
                if src[i] == "\n":
                    out.append("\n")
                    line += 1
                i += 1
            continue

        # Verbatim string @"..." or $@"..." / @$"..."
        if (ch == "@" and nxt == '"') or (
            ch in ("$", "@") and nxt in ("$", "@") and ch != nxt and i + 2 < n and src[i + 2] == '"'
        ):
            prefix_len = 2 if ch == "@" else 3
            out.append(src[i : i + prefix_len])
            i += prefix_len
            while i < n:
                c = src[i]
                if c == '"':
                    if i + 1 < n and src[i + 1] == '"':
                        out.append("  " if blank_strings else '""')
                        i += 2
                        continue
                    out.append('"')
                    i += 1
                    break
                if c == "\n":
                    out.append("\n")
                    line += 1
                else:
                    out.append(" " if blank_strings else c)
                i += 1
            continue

        # Raw string literal opener (""" or $""")
        if ch == '"' and i + 2 < n and src[i + 1] == '"' and src[i + 2] == '"':
            qcount = 0
            start = i
            while i < n and src[i] == '"':
                qcount += 1
                i += 1
            raw_quotes.append((line, '"' * qcount))
            out.append('"' * qcount)
            # Consume until matching closing quotes
            closing = '"' * qcount
            while i < n:
                if src.startswith(closing, i):
                    out.append(" " * qcount if blank_strings else closing)
                    i += qcount
                    break
                if src[i] == "\n":
                    out.append("\n")
                    line += 1
                else:
                    out.append(" " if blank_strings else src[i])
                i += 1
            continue

        # Normal or interpolated string "..."
        if ch == '"' or (ch == "$" and nxt == '"'):
            prefix_len = 1 if ch == '"' else 2
            out.append(src[i : i + prefix_len])
            i += prefix_len
            while i < n:
                c = src[i]
                if c == "\\":
                    if i + 1 < n:
                        if src[i + 1] == "\n":
                            out.append("\n")
                            line += 1
                        else:
                            out.append("  " if blank_strings else src[i : i + 2])
                        i += 2
                        continue
                if c == '"':
                    out.append('"')
                    i += 1
                    break
                if c == "\n":
                    out.append("\n")
                    line += 1
                else:
                    out.append(" " if blank_strings else c)
                i += 1
            continue

        # Char literal '...'
        if ch == "'":
            out.append("'")
            i += 1
            while i < n:
                c = src[i]
                if c == "\\":
                    if i + 1 < n:
                        out.append("  " if blank_strings else src[i : i + 2])
                        i += 2
                        continue
                if c == "'":
                    out.append("'")
                    i += 1
                    break
                if c == "\n":
                    out.append("\n")
                    line += 1
                else:
                    out.append(" " if blank_strings else c)
                i += 1
            continue

        out.append(ch)
        if ch == "\n":
            line += 1
        i += 1

    return "".join(out), raw_quotes


def strip_comments(src: str) -> str:
    cleaned, _ = _scan_clike(src, blank_strings=False)
    return cleaned


def strip_comments_and_strings(src: str) -> str:
    cleaned, _ = _scan_clike(src, blank_strings=True)
    return cleaned


def scan_raw_string_literals(src: str) -> List[int]:
    _, raws = _scan_clike(src, blank_strings=True)
    return [ln for ln, _ in raws]


def extract_brace_block(src: str, open_brace_idx: int) -> Optional[str]:
    """Return substring inside matching {...} starting at open_brace_idx (inclusive of braces)."""
    if open_brace_idx < 0 or open_brace_idx >= len(src) or src[open_brace_idx] != "{":
        return None
    depth = 0
    for i in range(open_brace_idx, len(src)):
        c = src[i]
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return src[open_brace_idx : i + 1]
    return None


def extract_method_body(src_no_comments: str, header_pattern: str) -> Optional[str]:
    """Find a method matching header_pattern and return its balanced {...} body."""
    m = re.search(header_pattern, src_no_comments, flags=re.MULTILINE)
    if not m:
        return None
    brace_idx = src_no_comments.find("{", m.end() - 1)
    if brace_idx == -1:
        # Handle brace just after match
        brace_idx = src_no_comments.find("{", m.start())
    if brace_idx == -1:
        return None
    # Guard against matching a semicolon-terminated abstract/extern declaration
    between = src_no_comments[m.end() : brace_idx]
    if ";" in between:
        return None
    return extract_brace_block(src_no_comments, brace_idx)


def line_of(text: str, index: int) -> int:
    return text.count("\n", 0, max(0, index)) + 1


def parse_unity_yaml_docs(text: str) -> List[Tuple[str, str, str]]:
    """Split Unity YAML asset into (class_id, file_id, body) tuples; supports negative fileIDs."""
    pat = re.compile(r"^--- !u!(\d+)\s+&(-?\d+).*$", flags=re.MULTILINE)
    matches = list(pat.finditer(text))
    docs: List[Tuple[str, str, str]] = []
    for idx, m in enumerate(matches):
        start = m.end()
        end = matches[idx + 1].start() if idx + 1 < len(matches) else len(text)
        docs.append((m.group(1), m.group(2), text[start:end]))
    return docs


def parse_meta_guid(meta_path: Path) -> Optional[str]:
    if not meta_path.is_file():
        return None
    txt = read_text_utf8(meta_path)
    m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", txt, flags=re.MULTILINE)
    return m.group(1) if m else None


def find_shader_guids(repo_root: Path) -> dict:
    """Return mapping shader_stem -> guid for Assets/VungCachLy/Shaders/*.shader."""
    shader_dir = repo_root / "Assets" / "VungCachLy" / "Shaders"
    out = {}
    if not shader_dir.is_dir():
        return out
    for sh in sorted(shader_dir.glob("*.shader")):
        guid = parse_meta_guid(sh.with_suffix(sh.suffix + ".meta"))
        out[sh.stem] = guid
    return out


def rel_posix(path: Path, root: Path) -> str:
    try:
        return path.relative_to(root).as_posix()
    except ValueError:
        return path.as_posix()


def summarize_list(items: Iterable[str], limit: int = 8) -> str:
    lst = list(items)
    if len(lst) <= limit:
        return ", ".join(lst)
    return ", ".join(lst[:limit]) + f" (+{len(lst) - limit} more)"


def write_json_report(path: Path, payload: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")


def pruned_walk_find_dirs(root: Path, target_name: str, skip_dirs: Optional[set] = None) -> List[Path]:
    found: List[Path] = []
    skip = skip_dirs or {".git", "Library", "Temp", "Logs", "UserSettings"}
    for dirpath, dirnames, _ in os.walk(root):
        if target_name in dirnames:
            found.append(Path(dirpath) / target_name)
        dirnames[:] = [d for d in dirnames if d not in skip and d != target_name]
    return found
