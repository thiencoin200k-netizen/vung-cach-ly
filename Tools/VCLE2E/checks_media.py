"""Domain 6 — Audio WAVs, UI PNG Icons & Pure-Python SFNT Vietnamese Font Coverage."""

from __future__ import annotations

import math
import struct
from pathlib import Path
from typing import List, Optional, Set, Tuple

from PIL import Image, ImageStat

from common import ResultCollector, rel_posix, summarize_list

DOMAIN = "D6_AudioUIFonts"

VN_DIACRITICS = (
    "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ"
    "ÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÈÉẺẼẸÊỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÙÚỦŨỤƯỪỨỬỮỰỲÝỶỸỴĐ"
)
ASCII_PRINTABLE = "".join(chr(c) for c in range(32, 127))

HOME_WAVS = {"Chime", "Drawer", "Fan", "Flush", "Fridge", "Latch", "Switch", "Tap", "Water"}

REQUIRED_SFX_CATEGORIES = [
    "rain", "thunder", "hum", "blackout", "drip", "footstep",
    "melee", "can", "zombie", "alarm", "siphon", "h08",
    "breaker", "peephole", "knock", "heartbeat", "ui",
]

REQUIRED_WEAPON_ICONS = ["daobep", "chaogang", "caylaunha", "xabeng", "binhpccc", "taykhong"]
REQUIRED_ITEM_ICONS = [
    "lonbia", "hopsocuu", "nuocuong", "denpin", "chiakhoa", "bando",
    "canxang", "onghutxang", "pin",
]


def _inspect_wav(path: Path) -> Tuple[Optional[dict], Optional[str]]:
    raw = path.read_bytes()
    if len(raw) < 44 or raw[0:4] != b"RIFF" or raw[8:12] != b"WAVE":
        return None, "invalid RIFF/WAVE header"
    pos = 12
    fmt = None
    data = None
    while pos + 8 <= len(raw):
        cid = raw[pos : pos + 4]
        clen = struct.unpack_from("<I", raw, pos + 4)[0]
        pos += 8
        chunk = raw[pos : pos + clen]
        pos += clen + (clen & 1)  # RIFF word-align pad byte
        if cid == b"fmt ":
            if len(chunk) < 16:
                return None, "truncated fmt chunk"
            afmt, ch, sr, _br, block_align, bits = struct.unpack_from("<HHIIHH", chunk, 0)
            fmt = (afmt, ch, sr, block_align, bits)
        elif cid == b"data":
            data = chunk
    if fmt is None or data is None:
        return None, "missing fmt or data chunk"
    afmt, ch, sr, block_align, bits = fmt
    if afmt not in (1, 3):
        return None, f"unsupported audioFormat={afmt} (expected PCM=1 or float=3)"
    if ch < 1 or sr <= 0 or bits not in (8, 16, 24, 32):
        return None, f"bad fmt ch={ch}, sr={sr}, bits={bits}"
    bytes_per_sample = bits // 8
    frame_bytes = ch * bytes_per_sample
    if frame_bytes <= 0 or len(data) < frame_bytes:
        return None, "empty data chunk"
    num_frames = len(data) // frame_bytes
    duration = num_frames / float(sr)
    if duration <= 0.02:
        return None, f"duration too short ({duration:.4f}s)"

    # Decode samples for RMS and clipping ratio (stride if huge so suite stays fast)
    total_samples = num_frames * ch
    step = max(1, total_samples // 100000)
    sum_sq = 0.0
    clips = 0
    sampled = 0
    for si in range(0, total_samples, step):
        off = si * bytes_per_sample
        if afmt == 3 and bits == 32:
            val = struct.unpack_from("<f", data, off)[0]
            if not math.isfinite(val):
                val = 1.0
        elif bits == 8:
            val = (data[off] - 128) / 128.0
        elif bits == 16:
            val = struct.unpack_from("<h", data, off)[0] / 32768.0
        elif bits == 24:
            b0, b1, b2 = data[off], data[off + 1], data[off + 2]
            raw24 = b0 | (b1 << 8) | (b2 << 16)
            if raw24 & 0x800000:
                raw24 -= 0x1000000
            val = raw24 / 8388608.0
        else:
            val = struct.unpack_from("<i", data, off)[0] / 2147483648.0
        sum_sq += val * val
        if abs(val) >= 0.999:
            clips += 1
        sampled += 1

    rms = math.sqrt(sum_sq / max(1, sampled))
    clip_ratio = clips / float(max(1, sampled))
    return {"channels": ch, "sample_rate": sr, "bits": bits, "duration": duration, "rms": rms, "clip_ratio": clip_ratio}, None


def _audit_audio(root: Path, res: ResultCollector) -> None:
    audio_dir = root / "Assets" / "VungCachLy" / "Audio"
    if not audio_dir.is_dir():
        res.failed(DOMAIN, "audio.wavs", "Missing Assets/VungCachLy/Audio/ directory")
        return

    wavs = sorted(audio_dir.rglob("*.wav"))
    if not wavs:
        res.failed(DOMAIN, "audio.wavs", "No WAV files under Assets/VungCachLy/Audio/")
        return

    home_dir = audio_dir / "Home"
    home_found = set()
    bad_wavs: List[str] = []
    non_home_stems: List[str] = []

    for w in wavs:
        rel = rel_posix(w, root)
        info, err = _inspect_wav(w)
        if err:
            bad_wavs.append(f"{rel}: {err}")
            continue
        is_home = False
        try:
            w.relative_to(home_dir)
            is_home = True
            home_found.add(w.stem)
        except ValueError:
            non_home_stems.append(w.stem.lower())
            non_home_stems.append(rel.lower())

        sr = info["sample_rate"]
        if is_home:
            if sr not in (22050, 44100, 48000):
                bad_wavs.append(f"{rel}: unexpected Home sample rate {sr} Hz")
        else:
            if sr not in (44100, 48000):
                bad_wavs.append(f"{rel}: M4 WAV sample rate {sr} Hz (expected 44100 or 48000)")
        if info["rms"] <= 1e-4:
            bad_wavs.append(f"{rel}: silent (RMS={info['rms']:.2e})")
        if info["clip_ratio"] >= 0.05:
            bad_wavs.append(f"{rel}: heavy clipping ({info['clip_ratio'] * 100:.1f}%)")

    if bad_wavs:
        res.failed(DOMAIN, "audio.wav_integrity", f"{len(bad_wavs)} WAV file(s) failed quality/format audit", summarize_list(bad_wavs, 10))
    else:
        res.passed(DOMAIN, "audio.wav_integrity", f"All {len(wavs)} WAV files valid (RIFF/PCM, non-silent, <5% clip, correct Hz)")

    missing_home = sorted(HOME_WAVS - home_found)
    if missing_home:
        res.failed(DOMAIN, "audio.home_preserved", f"Missing preserved Audio/Home WAV(s): {', '.join(missing_home)}")
    else:
        res.passed(DOMAIN, "audio.home_preserved", f"All {len(HOME_WAVS)} preserved Audio/Home/*.wav files intact")

    haystack = " ".join(non_home_stems)
    missing_cats = [c for c in REQUIRED_SFX_CATEGORIES if c not in haystack]
    if missing_cats:
        res.failed(DOMAIN, "audio.m4_categories", f"Missing {len(missing_cats)}/{len(REQUIRED_SFX_CATEGORIES)} required M4 SFX categories outside Audio/Home/", ", ".join(missing_cats))
    else:
        res.passed(DOMAIN, "audio.m4_categories", f"All {len(REQUIRED_SFX_CATEGORIES)} M4 SFX categories present outside Audio/Home/")


def _audit_ui_pngs(root: Path, res: ResultCollector) -> None:
    ui_dir = root / "Assets" / "VungCachLy" / "Textures" / "UI"
    if not ui_dir.is_dir():
        res.failed(DOMAIN, "ui.icons_dir", "Missing Assets/VungCachLy/Textures/UI/ (planned M4)")
        return
    pngs = sorted(ui_dir.rglob("*.png"))
    if not pngs:
        res.failed(DOMAIN, "ui.icons_dir", "Assets/VungCachLy/Textures/UI/ contains 0 PNG files")
        return

    bad: List[str] = []
    names_norm: List[str] = []
    for p in pngs:
        rel = rel_posix(p, root)
        raw = p.read_bytes()
        if raw[:8] != b"\x89PNG\r\n\x1a\n":
            bad.append(f"{rel}: bad PNG magic")
            continue
        try:
            with Image.open(p) as im:
                im.load()
                w, h = im.size
                has_alpha = im.mode in ("RGBA", "LA") or ("transparency" in im.info)
                rgba = im.convert("RGBA")
                stat = ImageStat.Stat(rgba)
                rgb_std = max(stat.stddev[0], stat.stddev[1], stat.stddev[2])
                alpha_max = rgba.getextrema()[3][1]
                alpha_min = rgba.getextrema()[3][0]
                if rgb_std < 1.0:
                    bad.append(f"{rel}: flat/blank RGB (stddev={rgb_std:.2f})")
                if not has_alpha:
                    bad.append(f"{rel}: missing alpha channel (mode={im.mode})")
                elif alpha_max == 0:
                    bad.append(f"{rel}: completely transparent alpha")
                stem_low = rel.lower()
                names_norm.append(stem_low.replace("_", "").replace("-", ""))
                if "vignette" in stem_low or "mask" in stem_low or "peephole" in stem_low:
                    if max(w, h) < 512:
                        bad.append(f"{rel}: mask/vignette too small ({w}x{h}, expected >=512)")
                elif "logo" in stem_low or "lockup" in stem_low:
                    if max(w, h) < 256:
                        bad.append(f"{rel}: logo too small ({w}x{h})")
                else:
                    if w < 256 or h < 256:
                        bad.append(f"{rel}: icon/portrait too small ({w}x{h}, expected >=256x256)")
                # Suppress unused var warning conceptually
                _ = alpha_min
        except Exception as exc:
            bad.append(f"{rel}: PIL error {exc}")

    if bad:
        res.failed(DOMAIN, "ui.png_quality", f"{len(bad)} UI PNG issue(s) across {len(pngs)} file(s)", summarize_list(bad, 10))
    else:
        res.passed(DOMAIN, "ui.png_quality", f"All {len(pngs)} UI PNGs valid (magic, RGBA, non-blank, crisp resolution)")

    joined = " ".join(names_norm)
    missing_assets = []
    for k in REQUIRED_WEAPON_ICONS:
        if k not in joined:
            missing_assets.append(f"weapon:{k}")
    for k in REQUIRED_ITEM_ICONS:
        if k not in joined:
            missing_assets.append(f"item:{k}")
    if "logo" not in joined and "vungcachly" not in joined:
        missing_assets.append("logo")
    if "peephole" not in joined and "vignette" not in joined:
        missing_assets.append("vignette/peephole")
    if "thien" not in joined or "my" not in joined:
        missing_assets.append("portraits(thien/my)")

    if missing_assets:
        res.failed(DOMAIN, "ui.required_assets", f"Missing {len(missing_assets)} expected UI asset categories", ", ".join(missing_assets))
    else:
        res.passed(DOMAIN, "ui.required_assets", "All required weapon/item/logo/vignette/portrait UI PNGs present")


def _parse_sfnt_codepoints_and_family(path: Path) -> Tuple[Set[int], str]:
    """Pure-Python SFNT parser supporting TrueType (0x00010000) & OTF (OTTO), cmap Format 4 & 12."""
    data = path.read_bytes()
    if len(data) < 12:
        raise ValueError("SFNT file too short")
    sfnt_ver, num_tables = struct.unpack_from(">IH", data, 0)
    if sfnt_ver not in (0x00010000, 0x4F54544F, 0x74727565):
        raise ValueError(f"Unsupported SFNT version 0x{sfnt_ver:08x}")

    tables = {}
    for i in range(num_tables):
        tag, _csum, off, length = struct.unpack_from(">4sIII", data, 12 + i * 16)
        tables[tag] = (off, length)

    if b"cmap" not in tables:
        raise ValueError("Font missing cmap table")

    cmap_off, _cmap_len = tables[b"cmap"]
    _ver, num_sub = struct.unpack_from(">HH", data, cmap_off)
    codepoints: Set[int] = set()

    for s in range(num_sub):
        plat, enc, rel_off = struct.unpack_from(">HHI", data, cmap_off + 4 + s * 8)
        if not (plat == 0 or (plat == 3 and enc in (1, 10))):
            continue
        so = cmap_off + rel_off
        if so + 4 > len(data):
            continue
        fmt = struct.unpack_from(">H", data, so)[0]
        if fmt == 4:
            seg_count_x2 = struct.unpack_from(">H", data, so + 6)[0]
            seg_count = seg_count_x2 // 2
            end_pos = so + 14
            start_pos = so + 16 + 2 * seg_count
            delta_pos = so + 16 + 4 * seg_count
            range_pos = so + 16 + 6 * seg_count
            for idx in range(seg_count):
                ec = struct.unpack_from(">H", data, end_pos + idx * 2)[0]
                sc = struct.unpack_from(">H", data, start_pos + idx * 2)[0]
                if sc == 0xFFFF and ec == 0xFFFF:
                    continue
                delta = struct.unpack_from(">h", data, delta_pos + idx * 2)[0]
                ro = struct.unpack_from(">H", data, range_pos + idx * 2)[0]
                for cp in range(sc, ec + 1):
                    if cp == 0xFFFF:
                        continue
                    if ro == 0:
                        gid = (cp + delta) & 0xFFFF
                    else:
                        g_off = range_pos + idx * 2 + ro + (cp - sc) * 2
                        if g_off + 2 > len(data):
                            continue
                        raw_gid = struct.unpack_from(">H", data, g_off)[0]
                        gid = ((raw_gid + delta) & 0xFFFF) if raw_gid != 0 else 0
                    if gid != 0:
                        codepoints.add(cp)
        elif fmt == 12:
            if so + 16 > len(data):
                continue
            num_groups = struct.unpack_from(">I", data, so + 12)[0]
            gbase = so + 16
            for gi in range(num_groups):
                go = gbase + gi * 12
                if go + 12 > len(data):
                    break
                sc, ec, sg = struct.unpack_from(">III", data, go)
                for cp in range(sc, ec + 1):
                    if sg + (cp - sc) != 0:
                        codepoints.add(cp)

    # Extract font family name from 'name' table if available
    family = ""
    if b"name" in tables:
        noff, _nlen = tables[b"name"]
        _nfmt, ncount, str_off = struct.unpack_from(">HHH", data, noff)
        storage = noff + str_off
        for i in range(ncount):
            plat, _enc, _lang, name_id, length, offset = struct.unpack_from(">HHHHHH", data, noff + 6 + i * 12)
            if name_id in (1, 4) and storage + offset + length <= len(data):
                raw_s = data[storage + offset : storage + offset + length]
                if plat in (0, 3):
                    decoded = raw_s.decode("utf-16-be", errors="ignore").strip()
                else:
                    decoded = raw_s.decode("latin-1", errors="ignore").strip()
                if decoded and (name_id == 1 or not family):
                    family = decoded
                    if name_id == 1:
                        break
    return codepoints, family


def _check_font_coverage(font_path: Path) -> Tuple[bool, str]:
    cps, family = _parse_sfnt_codepoints_and_family(font_path)
    missing_vn = [ch for ch in VN_DIACRITICS if ord(ch) not in cps]
    missing_ascii = [ch for ch in ASCII_PRINTABLE if ord(ch) not in cps]
    if missing_vn or missing_ascii:
        return False, f"family='{family}' missing VN={len(missing_vn)}/{len(VN_DIACRITICS)} ASCII={len(missing_ascii)}/{len(ASCII_PRINTABLE)}"
    return True, f"family='{family}', VN=134/134, ASCII=95/95, total={len(cps)}"


def _audit_fonts(root: Path, res: ResultCollector) -> None:
    # 1. Preserved fallback font
    fallback = root / "Assets" / "VungCachLy" / "Resources" / "VCLMenuFont.ttf"
    if not fallback.is_file():
        res.failed(DOMAIN, "fonts.legacy_fallback", "Missing preserved Assets/VungCachLy/Resources/VCLMenuFont.ttf")
    else:
        try:
            ok, msg = _check_font_coverage(fallback)
            if ok:
                res.passed(DOMAIN, "fonts.legacy_fallback", f"Legacy fallback VCLMenuFont.ttf intact ({msg})")
            else:
                res.failed(DOMAIN, "fonts.legacy_fallback", f"VCLMenuFont.ttf glyph coverage defect ({msg})")
        except Exception as exc:
            res.failed(DOMAIN, "fonts.legacy_fallback", f"Failed parsing VCLMenuFont.ttf: {exc}")

    # 2. Bundled OFL VN fonts
    fonts_dir = root / "Assets" / "VungCachLy" / "Resources" / "Fonts"
    if not fonts_dir.is_dir():
        res.failed(DOMAIN, "fonts.ofl_vn", "Missing Assets/VungCachLy/Resources/Fonts/ (planned M4: Be Vietnam Pro + Barlow Condensed)")
        return

    font_files = sorted(list(fonts_dir.rglob("*.ttf")) + list(fonts_dir.rglob("*.otf")))
    if not font_files:
        res.failed(DOMAIN, "fonts.ofl_vn", "Assets/VungCachLy/Resources/Fonts/ has no TTF/OTF files")
        return

    norm_map = {}
    bad_fonts = []
    for f in font_files:
        try:
            ok, msg = _check_font_coverage(f)
            if not ok:
                bad_fonts.append(f"{f.name}: {msg}")
            if "segoe ui" in msg.lower():
                bad_fonts.append(f"{f.name}: proprietary Segoe UI detected in OFL Fonts dir")
            norm_map[f.stem.lower().replace("-", "").replace("_", "").replace(" ", "")] = (f.name, msg)
        except Exception as exc:
            bad_fonts.append(f"{f.name}: parse error {exc}")

    missing_families = []
    for req_key, label in (("bevietnampro", "Be Vietnam Pro"), ("barlowcondensed", "Barlow Condensed")):
        if not any(req_key in k for k in norm_map):
            missing_families.append(label)

    if missing_families or bad_fonts:
        parts = []
        if missing_families:
            parts.append("missing families: " + ", ".join(missing_families))
        if bad_fonts:
            parts.append("issues: " + summarize_list(bad_fonts, 6))
        res.failed(DOMAIN, "fonts.ofl_vn", "OFL Vietnamese font check failed", "; ".join(parts))
    else:
        res.passed(DOMAIN, "fonts.ofl_vn", f"OFL fonts Be Vietnam Pro + Barlow Condensed verified ({len(font_files)} font files, 134/134 VN & 95/95 ASCII)")


def run(root: Path, res: ResultCollector) -> None:
    _audit_audio(root, res)
    _audit_ui_pngs(root, res)
    _audit_fonts(root, res)
