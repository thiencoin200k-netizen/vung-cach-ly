#!/usr/bin/env python3
"""Procedural survival-horror audio library generator for Vung Cach Ly (Unity 6).

Generates all 64 distinct 44.1 kHz, 16-bit signed PCM WAV files across:
  Assets/VungCachLy/Audio/{Ambience,Footsteps,Combat,Zombies,Story,UI}/
plus:
  Assets/VungCachLy/Audio/LICENSES.md
  Unity .meta files (fileFormatVersion: 2, deterministic unique GUIDs) for every
  new folder, WAV clip, and LICENSES.md created by this script.

Pure Python 3.12 standard library only (zero numpy/scipy/external dependencies).
Preserves Assets/VungCachLy/Audio/Home/** and Audio.meta / Home.meta untouched.
"""

from __future__ import annotations

import hashlib
import math
import os
import random
import re
import struct
import sys
import time
import wave
from pathlib import Path
from typing import Callable, Dict, List, Optional, Sequence, Set, Tuple

SR = 44100
TAU = math.tau
PI = math.pi
HALF_PI = math.pi * 0.5
TWO_PI_OVER_SR = TAU / SR
MAX_PCM = 32767
# Strictly <= -1.0 dBFS ceiling (10^(-1.0/20) = 0.89125 -> 29203)
DBFS_NEG1 = 10.0 ** (-1.0 / 20.0)

REPO_ROOT = Path(__file__).resolve().parent.parent
AUDIO_ROOT = REPO_ROOT / "Assets" / "VungCachLy" / "Audio"
ASSETS_ROOT = REPO_ROOT / "Assets"


# ---------------------------------------------------------------------------
# Deterministic seeds & helpers
# ---------------------------------------------------------------------------

def seed_for(tag: str) -> int:
    digest = hashlib.sha256(f"vcl-audio-v1:{tag}".encode("utf-8")).digest()
    return int.from_bytes(digest[:8], "big")


def db_to_lin(db: float) -> float:
    return 10.0 ** (db / 20.0)


def clamp(x: float, lo: float, hi: float) -> float:
    return lo if x < lo else (hi if x > hi else x)


def quantize_loop_freq(freq: float, dur: float) -> float:
    """Snap frequency to an exact integer number of cycles inside loop duration."""
    cycles = max(1, round(freq * dur))
    return cycles / dur


def zeros(n: int) -> List[float]:
    return [0.0] * n


# ---------------------------------------------------------------------------
# Noise generators (pure Python, deterministic per rng)
# ---------------------------------------------------------------------------

def white_noise(n: int, rng: random.Random) -> List[float]:
    rr = rng.random
    return [rr() * 2.0 - 1.0 for _ in range(n)]


def pink_noise(n: int, rng: random.Random) -> List[float]:
    """Paul Kellet refined 7-state pink noise filter (~ -3 dB/oct)."""
    rr = rng.random
    b0 = b1 = b2 = b3 = b4 = b5 = b6 = 0.0
    out = [0.0] * n
    for i in range(n):
        w = rr() * 2.0 - 1.0
        b0 = 0.99886 * b0 + w * 0.0555179
        b1 = 0.99332 * b1 + w * 0.0750759
        b2 = 0.96900 * b2 + w * 0.1538520
        b3 = 0.86650 * b3 + w * 0.3104856
        b4 = 0.55000 * b4 + w * 0.5329522
        b5 = -0.7616 * b5 - w * 0.0168980
        out[i] = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362) * 0.11
        b6 = w * 0.115926
    return out


def brown_noise(n: int, rng: random.Random, leak: float = 0.992) -> List[float]:
    """Leaky-integrator brown noise normalized to unit-ish amplitude."""
    rr = rng.random
    acc = 0.0
    out = [0.0] * n
    scale = math.sqrt(1.0 - leak * leak) * 1.4
    for i in range(n):
        w = rr() * 2.0 - 1.0
        acc = leak * acc + w * scale
        out[i] = acc
    return out


# ---------------------------------------------------------------------------
# RBJ Biquad filters (Direct Form II transposed)
# ---------------------------------------------------------------------------

def biquad_coeffs(kind: str, fc: float, q: float = 0.7071, gain_db: float = 0.0) -> Tuple[float, float, float, float, float]:
    fc = clamp(fc, 15.0, SR * 0.47)
    q = max(0.1, q)
    w0 = TWO_PI_OVER_SR * fc
    cw = math.cos(w0)
    sw = math.sin(w0)
    alpha = sw / (2.0 * q)

    if kind == "lp":
        b0 = (1.0 - cw) * 0.5
        b1 = 1.0 - cw
        b2 = (1.0 - cw) * 0.5
        a0 = 1.0 + alpha
        a1 = -2.0 * cw
        a2 = 1.0 - alpha
    elif kind == "hp":
        b0 = (1.0 + cw) * 0.5
        b1 = -(1.0 + cw)
        b2 = (1.0 + cw) * 0.5
        a0 = 1.0 + alpha
        a1 = -2.0 * cw
        a2 = 1.0 - alpha
    elif kind == "bp":
        b0 = alpha
        b1 = 0.0
        b2 = -alpha
        a0 = 1.0 + alpha
        a1 = -2.0 * cw
        a2 = 1.0 - alpha
    elif kind == "notch":
        b0 = 1.0
        b1 = -2.0 * cw
        b2 = 1.0
        a0 = 1.0 + alpha
        a1 = -2.0 * cw
        a2 = 1.0 - alpha
    elif kind == "peak":
        a = 10.0 ** (gain_db / 40.0)
        b0 = 1.0 + alpha * a
        b1 = -2.0 * cw
        b2 = 1.0 - alpha * a
        a0 = 1.0 + alpha / a
        a1 = -2.0 * cw
        a2 = 1.0 - alpha / a
    else:
        raise ValueError(f"Unknown biquad kind: {kind}")

    inv = 1.0 / a0
    return (b0 * inv, b1 * inv, b2 * inv, a1 * inv, a2 * inv)


def biquad_filter(buf: Sequence[float], kind: str, fc: float, q: float = 0.7071, gain_db: float = 0.0) -> List[float]:
    b0, b1, b2, a1, a2 = biquad_coeffs(kind, fc, q, gain_db)
    s1 = 0.0
    s2 = 0.0
    out = [0.0] * len(buf)
    for i, x in enumerate(buf):
        y = b0 * x + s1
        s1 = b1 * x - a1 * y + s2
        s2 = b2 * x - a2 * y
        out[i] = y
    return out


def biquad_swept(
    buf: Sequence[float],
    kind: str,
    fc_fn: Callable[[float], float],
    q: float = 0.7071,
    update_every: int = 32,
) -> List[float]:
    """Time-varying biquad with periodic coefficient refresh (fast & click-free)."""
    n = len(buf)
    inv_n = 1.0 / max(1, n - 1)
    s1 = 0.0
    s2 = 0.0
    b0, b1, b2, a1, a2 = biquad_coeffs(kind, fc_fn(0.0), q)
    out = [0.0] * n
    for i, x in enumerate(buf):
        if i > 0 and (i % update_every) == 0:
            b0, b1, b2, a1, a2 = biquad_coeffs(kind, fc_fn(i * inv_n), q)
        y = b0 * x + s1
        s1 = b1 * x - a1 * y + s2
        s2 = b2 * x - a2 * y
        out[i] = y
    return out


def one_pole_lp(buf: Sequence[float], fc: float) -> List[float]:
    x = math.exp(-TWO_PI_OVER_SR * clamp(fc, 10.0, SR * 0.45))
    a0 = 1.0 - x
    y = 0.0
    out = [0.0] * len(buf)
    for i, s in enumerate(buf):
        y = a0 * s + x * y
        out[i] = y
    return out


# ---------------------------------------------------------------------------
# Schroeder Feedback-Comb + Allpass Reverb
# ---------------------------------------------------------------------------

def apply_reverb(
    buf: Sequence[float],
    wet: float = 0.30,
    room: float = 0.78,
    damp: float = 0.42,
    delays_ms: Sequence[float] = (29.7, 37.1, 41.3, 47.9),
) -> List[float]:
    n = len(buf)
    room = clamp(room, 0.1, 0.94)
    damp = clamp(damp, 0.05, 0.85)
    damp_inv = 1.0 - damp
    acc = [0.0] * n

    for d_ms in delays_ms:
        d = max(16, int(SR * d_ms * 0.001))
        ring = [0.0] * d
        idx = 0
        lp = 0.0
        for i in range(n):
            rd = ring[idx]
            lp = rd * damp_inv + lp * damp
            ring[idx] = buf[i] + lp * room
            acc[i] += rd
            idx += 1
            if idx == d:
                idx = 0

    inv_combs = 1.0 / len(delays_ms)
    diff = [v * inv_combs for v in acc]

    # Two series allpass diffusers
    for ap_ms, g in ((5.1, 0.5), (1.9, 0.5)):
        d = max(8, int(SR * ap_ms * 0.001))
        ring = [0.0] * d
        idx = 0
        out_ap = [0.0] * n
        for i in range(n):
            x = diff[i]
            rd = ring[idx]
            v = x + rd * g
            ring[idx] = v
            out_ap[i] = rd - x * g
            idx += 1
            if idx == d:
                idx = 0
        diff = out_ap

    dry = 1.0 - wet * 0.55
    return [buf[i] * dry + diff[i] * wet for i in range(n)]


# ---------------------------------------------------------------------------
# Modal resonance, droplets, & envelopes
# ---------------------------------------------------------------------------

def add_modal_hit(
    out: List[float],
    start_s: float,
    modes: Sequence[Tuple[float, float, float]],
    gain: float = 1.0,
    attack_ms: float = 1.2,
    pitch_mult: float = 1.0,
) -> None:
    """Superpose damped inharmonic sinusoids: modes = [(freq_hz, amp, decay_s)]."""
    n = len(out)
    start = int(start_s * SR)
    if start >= n:
        return
    atk_n = max(4, int(attack_ms * 0.001 * SR))
    inv_atk = 1.0 / atk_n
    sin = math.sin
    exp = math.exp
    for freq, amp, dec in modes:
        f = freq * pitch_mult
        if f >= SR * 0.46 or f <= 5.0:
            continue
        length = min(n - start, int(dec * 6.5 * SR))
        if length <= 0:
            continue
        w = TWO_PI_OVER_SR * f
        d_rate = -1.0 / max(0.0005, dec * SR)
        a_scale = amp * gain
        decay_step = exp(d_rate)
        env = 1.0
        for j in range(length):
            idx = start + j
            e = env * (j * inv_atk if j < atk_n else 1.0)
            out[idx] += sin(w * j) * e * a_scale
            env *= decay_step


def add_noise_burst(
    out: List[float],
    start_s: float,
    dur_s: float,
    rng: random.Random,
    kind: str = "bp",
    fc: float = 1200.0,
    q: float = 1.2,
    gain: float = 0.5,
    attack_ms: float = 1.0,
    decay_pow: float = 2.6,
    use_pink: bool = True,
) -> None:
    n = len(out)
    start = int(start_s * SR)
    length = min(n - start, max(8, int(dur_s * SR)))
    if start >= n or length <= 0:
        return
    src = pink_noise(length, rng) if use_pink else white_noise(length, rng)
    if kind:
        src = biquad_filter(src, kind, fc, q)
    atk_n = max(2, min(length // 2, int(attack_ms * 0.001 * SR)))
    inv_len = 1.0 / max(1, length - 1)
    for j in range(length):
        if j < atk_n:
            env = j / atk_n
        else:
            t = (j - atk_n) / max(1, length - atk_n)
            env = (1.0 - t) ** decay_pow
        out[start + j] += src[j] * env * gain


def add_droplet_plink(
    out: List[float],
    start_s: float,
    f0: float,
    f1: float,
    dur_s: float,
    gain: float = 0.5,
) -> None:
    """Minnaert bubble resonance chirp characteristic of water droplets."""
    n = len(out)
    start = int(start_s * SR)
    length = min(n - start, int(dur_s * SR))
    if start >= n or length <= 0:
        return
    phase = 0.0
    sin = math.sin
    exp = math.exp
    for j in range(length):
        t = j / max(1, length - 1)
        f = f0 + (f1 - f0) * (1.0 - exp(-t * 5.2))
        phase += TWO_PI_OVER_SR * f
        atk = min(1.0, j / max(1.0, 0.002 * SR))
        env = atk * exp(-t * 5.8)
        out[start + j] += sin(phase) * env * gain


def add_buffers(dst: List[float], src: Sequence[float], gain: float = 1.0, offset: int = 0) -> None:
    n = len(dst)
    end = min(n, offset + len(src))
    for i in range(max(0, offset), end):
        dst[i] += src[i - offset] * gain


def mix_layers(n: int, *layers: Tuple[Sequence[float], float]) -> List[float]:
    out = [0.0] * n
    for buf, gain in layers:
        m = min(n, len(buf))
        for i in range(m):
            out[i] += buf[i] * gain
    return out


# ---------------------------------------------------------------------------
# Seamless Equal-Power Loop Overlap-Add
# ---------------------------------------------------------------------------

def overlap_loop_mono(raw: Sequence[float], target_n: int, overlap_n: int) -> List[float]:
    """Fold tail [target_n : target_n + overlap_n] into head [0 : overlap_n] equal-power."""
    if len(raw) < target_n + overlap_n:
        raise ValueError(f"Buffer too short for seamless loop: {len(raw)} < {target_n + overlap_n}")
    out = list(raw[:target_n])
    cos = math.cos
    sin = math.sin
    inv = HALF_PI / overlap_n
    for i in range(overlap_n):
        ang = i * inv
        out[i] = raw[i] * sin(ang) + raw[target_n + i] * cos(ang)
    return out


def overlap_loop_stereo(
    raw_l: Sequence[float], raw_r: Sequence[float], target_n: int, overlap_n: int
) -> Tuple[List[float], List[float]]:
    return (
        overlap_loop_mono(raw_l, target_n, overlap_n),
        overlap_loop_mono(raw_r, target_n, overlap_n),
    )


# ---------------------------------------------------------------------------
# Vocal Formant / FM / Glottal-Fry Synthesizer (for organic Zombies)
# ---------------------------------------------------------------------------

def synth_vocal_phrase(
    dur_s: float,
    rng: random.Random,
    pitch_fn: Callable[[float], float],
    amp_fn: Callable[[float], float],
    formants_fn: Callable[[float], Tuple[float, float, float]],
    breath_fn: Callable[[float], float],
    fry_mix: float = 0.35,
    fm_rate_hz: float = 24.0,
    fm_depth: float = 0.14,
    formant_q: Tuple[float, float, float] = (5.5, 6.5, 7.5),
    formant_gains: Tuple[float, float, float] = (1.0, 0.72, 0.36),
    rasp_gain: float = 0.45,
    reverb_wet: float = 0.24,
) -> List[float]:
    n = int(dur_s * SR)
    inv_n = 1.0 / max(1, n - 1)
    glottal = [0.0] * n
    rasp_src = biquad_filter(pink_noise(n, rng), "bp", 1350.0, 0.85)
    hi_hiss = biquad_filter(white_noise(n, rng), "bp", 3100.0, 1.3)

    # Low-frequency organic jitter source
    jitter_raw = one_pole_lp(white_noise(n, rng), 18.0)

    phase = 0.0
    sub_phase = 0.0
    fm_phase = 0.0
    sin = math.sin
    tanh = math.tanh

    for i in range(n):
        t = i * inv_n
        base_f = max(24.0, pitch_fn(t))
        jitter = 1.0 + jitter_raw[i] * 0.22
        fm_phase += TWO_PI_OVER_SR * (fm_rate_hz * (0.9 + 0.2 * jitter_raw[i]))
        throat_mod = 1.0 + fm_depth * sin(fm_phase)
        f = base_f * jitter * throat_mod
        phase += TWO_PI_OVER_SR * f
        sub_phase += TWO_PI_OVER_SR * (f * 0.5)
        if phase >= TAU:
            phase -= TAU
        if sub_phase >= TAU:
            sub_phase -= TAU

        # Saw-like glottal pulse with vocal fry sub-harmonic roughness
        p_norm = phase / TAU
        pulse = (1.0 - 2.0 * p_norm)
        # Soft asymmetric glottal wave
        voiced = tanh((pulse + 0.55 * sin(phase) - 0.32 * sin(2.0 * phase)) * 1.45)
        sub_p = sub_phase / TAU
        sub_fry = tanh((1.0 - 2.0 * sub_p) * 2.2) * (0.55 + 0.45 * sin(fm_phase))
        a = max(0.0, amp_fn(t))
        b = max(0.0, breath_fn(t))
        exc = (voiced * (1.0 - fry_mix) + sub_fry * fry_mix) * a
        # Couple breathy rasp with glottal pulse envelope so voice sounds wet/ragged
        g_mod = 0.45 + 0.55 * max(0.0, sin(phase))
        glottal[i] = exc + (rasp_src[i] * rasp_gain * g_mod + hi_hiss[i] * 0.24) * b

    f1 = biquad_swept(glottal, "bp", lambda t: formants_fn(t)[0], q=formant_q[0], update_every=24)
    f2 = biquad_swept(glottal, "bp", lambda t: formants_fn(t)[1], q=formant_q[1], update_every=24)
    f3 = biquad_swept(glottal, "bp", lambda t: formants_fn(t)[2], q=formant_q[2], update_every=24)

    g1, g2, g3 = formant_gains
    out = [
        f1[i] * g1 + f2[i] * g2 + f3[i] * g3 + rasp_src[i] * max(0.0, breath_fn(i * inv_n)) * 0.22
        for i in range(n)
    ]
    if reverb_wet > 0.0:
        out = apply_reverb(out, wet=reverb_wet, room=0.72, damp=0.48, delays_ms=(23.3, 31.7, 41.9))
    return out


# ---------------------------------------------------------------------------
# Mastering: DC removal, gentle fade, tanh soft-limit, peak scale, PCM16 write
# ---------------------------------------------------------------------------

def finalize_channels(
    channels: List[List[float]],
    target_peak_db: float = -1.2,
    soft_drive: float = 1.25,
    fade_in_ms: float = 0.0,
    fade_out_ms: float = 0.0,
    is_loop: bool = False,
) -> List[List[float]]:
    target_peak = min(DBFS_NEG1, db_to_lin(target_peak_db))
    n = len(channels[0])
    # Sanitize NaN/Inf & remove DC offset
    cleaned: List[List[float]] = []
    for ch in channels:
        s = 0.0
        for v in ch:
            if not math.isfinite(v):
                raise ValueError("Non-finite sample detected during synthesis")
            s += v
        mean = s / max(1, len(ch))
        cleaned.append([v - mean for v in ch])

    # Optional de-click fades on one-shots
    if not is_loop:
        fi = min(n // 4, int(fade_in_ms * 0.001 * SR))
        fo = min(n // 3, int(fade_out_ms * 0.001 * SR))
        for ch in cleaned:
            if fi > 0:
                for i in range(fi):
                    ch[i] *= 0.5 * (1.0 - math.cos(PI * i / fi))
            if fo > 0:
                start = n - fo
                for i in range(fo):
                    ch[start + i] *= 0.5 * (1.0 + math.cos(PI * i / fo))

    # Measure RMS/peak and normalize before soft-clipping for consistent loudness
    max_abs = 0.0
    for ch in cleaned:
        m = max((abs(v) for v in ch), default=0.0)
        if m > max_abs:
            max_abs = m
    if max_abs < 1e-9:
        raise ValueError("Silent buffer generated!")

    inv_peak = 1.0 / max_abs
    tanh = math.tanh
    norm_t = 1.0 / tanh(soft_drive) if soft_drive > 0.05 else 1.0
    out_chs: List[List[float]] = []
    for ch in cleaned:
        if soft_drive > 0.05:
            out_chs.append([tanh(v * inv_peak * soft_drive) * norm_t * target_peak for v in ch])
        else:
            out_chs.append([v * inv_peak * target_peak for v in ch])

    # Re-remove any tiny residual DC introduced by asymmetric soft-limiting (keep loop seam clean)
    for ch in out_chs:
        mean = sum(ch) / max(1, len(ch))
        if abs(mean) > 1e-5:
            for i in range(len(ch)):
                ch[i] -= mean

    # Strict final ceiling safety check (<= -1.0 dBFS, never clip)
    final_max = max(max(abs(v) for v in ch) for ch in out_chs)
    if final_max > DBFS_NEG1:
        scale = (DBFS_NEG1 * 0.998) / final_max
        for ch in out_chs:
            for i in range(len(ch)):
                ch[i] *= scale

    return out_chs


def write_wav_pcm16(path: Path, channels: Sequence[Sequence[float]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    nch = len(channels)
    nframes = len(channels[0])
    if nch == 1:
        data = struct.pack(
            f"<{nframes}h",
            *[int(clamp(round(s * MAX_PCM), -MAX_PCM + 1, MAX_PCM - 1)) for s in channels[0]],
        )
    elif nch == 2:
        l, r = channels[0], channels[1]
        interleaved = [0] * (nframes * 2)
        for i in range(nframes):
            interleaved[i * 2] = int(clamp(round(l[i] * MAX_PCM), -MAX_PCM + 1, MAX_PCM - 1))
            interleaved[i * 2 + 1] = int(clamp(round(r[i] * MAX_PCM), -MAX_PCM + 1, MAX_PCM - 1))
        data = struct.pack(f"<{nframes * 2}h", *interleaved)
    else:
        raise ValueError(f"Unsupported channel count: {nch}")

    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(nch)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(data)


# ===========================================================================
# 1. AMBIENCE (8 clips)
# ===========================================================================

def gen_rain_glass(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 10.0
    ov = 1.6
    n = int(dur * SR)
    on = int(ov * SR)
    tot = n + on

    # Window-muffled steady tropical rain (decorrelated stereo pink + low interior resonance)
    pl = biquad_filter(biquad_filter(pink_noise(tot, rng), "lp", 1080.0, 0.72), "hp", 115.0, 0.7)
    pr = biquad_filter(biquad_filter(pink_noise(tot, rng), "lp", 1220.0, 0.72), "hp", 115.0, 0.7)
    bl = biquad_filter(brown_noise(tot, rng, 0.990), "bp", 220.0, 0.85)
    br = biquad_filter(brown_noise(tot, rng, 0.990), "bp", 240.0, 0.85)

    out_l = mix_layers(tot, (pl, 0.85), (bl, 0.30))
    out_r = mix_layers(tot, (pr, 0.85), (br, 0.30))

    # Subtle gentle rain-sheet surge (integer cycles in 10s)
    f_mod = quantize_loop_freq(0.20, dur)
    f_mod2 = quantize_loop_freq(0.30, dur)
    sin = math.sin
    for i in range(tot):
        t = i / SR
        ml = 0.86 + 0.14 * sin(TAU * f_mod * t)
        mr = 0.86 + 0.14 * sin(TAU * f_mod2 * t + 1.1)
        out_l[i] *= ml
        out_r[i] *= mr

    # Individual glass raindrop taps & ticks across stereo window pane
    drop_count = int((dur + ov) * 42)
    for _ in range(drop_count):
        ts = rng.uniform(0.0, dur + ov - 0.04)
        pan = rng.uniform(0.08, 0.92)
        gain = rng.uniform(0.04, 0.17)
        fc = rng.uniform(950.0, 2900.0)
        modes = [(fc, 0.8, rng.uniform(0.004, 0.011)), (fc * 1.82, 0.35, 0.004)]
        add_modal_hit(out_l, ts, modes, gain=gain * (1.0 - pan))
        add_modal_hit(out_r, ts, modes, gain=gain * pan)
        if rng.random() < 0.35:
            add_noise_burst(out_l, ts, 0.012, rng, "bp", fc * 1.2, 1.8, gain * 0.6 * (1.0 - pan), 0.5, 3.0)
            add_noise_burst(out_r, ts, 0.012, rng, "bp", fc * 1.2, 1.8, gain * 0.6 * pan, 0.5, 3.0)

    # Extra faint high-pane trickle shimmer (gently low-passed for smooth loop seam)
    sl = biquad_filter(biquad_filter(white_noise(tot, rng), "bp", 3100.0, 0.9), "lp", 5200.0, 0.7)
    sr_ = biquad_filter(biquad_filter(white_noise(tot, rng), "bp", 3400.0, 0.9), "lp", 5200.0, 0.7)
    add_buffers(out_l, sl, 0.032)
    add_buffers(out_r, sr_, 0.032)

    ll, lr = overlap_loop_stereo(out_l, out_r, n, on)
    # Apply tiny 3-sample seam smoothing to guarantee zero micro-step on broadband rain
    ll = biquad_filter(ll + ll, "lp", 4800.0, 0.7071)[n:]
    lr = biquad_filter(lr + lr, "lp", 4800.0, 0.7071)[n:]
    return [ll, lr], dict(target_peak_db=-3.2, soft_drive=1.15, is_loop=True)


def gen_rain_storm(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 10.0
    ov = 1.6
    n = int(dur * SR)
    on = int(ov * SR)
    tot = n + on

    # Wide roaring monsoon downpour with sweeping wind gusts
    fg1 = quantize_loop_freq(0.18, dur)
    fg2 = quantize_loop_freq(0.31, dur)
    pl_raw = biquad_filter(pink_noise(tot, rng), "hp", 85.0, 0.7)
    pr_raw = biquad_filter(pink_noise(tot, rng), "hp", 85.0, 0.7)
    wl = biquad_swept(pl_raw, "lp", lambda p: 2100.0 + 1350.0 * math.sin(TAU * fg1 * (p * (dur + ov))), q=0.75, update_every=64)
    wr = biquad_swept(pr_raw, "lp", lambda p: 2250.0 + 1300.0 * math.sin(TAU * fg2 * (p * (dur + ov)) + 1.4), q=0.75, update_every=64)

    # Wind howl resonant roar layer (terrazzo balcony railing)
    bl = biquad_swept(brown_noise(tot, rng, 0.985), "bp", lambda p: 300.0 + 180.0 * math.sin(TAU * fg1 * (p * (dur + ov)) + 0.5), q=2.6, update_every=64)
    br = biquad_swept(brown_noise(tot, rng, 0.985), "bp", lambda p: 340.0 + 195.0 * math.sin(TAU * fg2 * (p * (dur + ov)) + 2.1), q=2.6, update_every=64)

    # Balcony ledge splash bed (tamed top-end to avoid harsh digital fizz)
    hl = biquad_filter(biquad_filter(white_noise(tot, rng), "bp", 3600.0, 0.8), "lp", 5800.0, 0.7)
    hr = biquad_filter(biquad_filter(white_noise(tot, rng), "bp", 3900.0, 0.8), "lp", 5800.0, 0.7)

    out_l = mix_layers(tot, (wl, 0.88), (bl, 0.54), (hl, 0.085))
    out_r = mix_layers(tot, (wr, 0.88), (br, 0.54), (hr, 0.085))

    # Heavy pelting splashes on concrete/terrazzo balcony (keep transients softly rounded)
    for _ in range(int((dur + ov) * 64)):
        ts = rng.uniform(0.0, dur + ov - 0.06)
        pan = rng.uniform(0.05, 0.95)
        gain = rng.uniform(0.06, 0.22)
        fc = rng.uniform(1000.0, 3800.0)
        add_noise_burst(out_l, ts, rng.uniform(0.018, 0.048), rng, "bp", fc, 1.4, gain * (1.0 - pan), 1.5, 2.6, use_pink=True)
        add_noise_burst(out_r, ts, rng.uniform(0.018, 0.048), rng, "bp", fc, 1.4, gain * pan, 1.5, 2.6, use_pink=True)

    ll, lr = overlap_loop_stereo(out_l, out_r, n, on)
    # Circular lowpass at 5.2 kHz matches outdoor tropical rain roll-off and guarantees ultra-smooth loop seam
    ll = biquad_filter(ll + ll, "lp", 5200.0, 0.7071)[n:]
    lr = biquad_filter(lr + lr, "lp", 5200.0, 0.7071)[n:]
    return [ll, lr], dict(target_peak_db=-2.8, soft_drive=1.35, is_loop=True)


def gen_thunder(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 6.0
    n = int(dur * SR)
    out_l = zeros(n)
    out_r = zeros(n)

    # Initial lightning snap crack + cloud discharge tear
    add_noise_burst(out_l, 0.06, 0.34, rng, "bp", 1650.0, 0.85, 1.05, 2.5, 2.4, use_pink=False)
    add_noise_burst(out_r, 0.075, 0.34, rng, "bp", 1420.0, 0.85, 0.98, 2.5, 2.4, use_pink=False)
    add_noise_burst(out_l, 0.14, 0.25, rng, "hp", 2200.0, 0.8, 0.35, 1.5, 3.0, use_pink=False)
    add_noise_burst(out_r, 0.18, 0.28, rng, "hp", 1900.0, 0.8, 0.35, 1.5, 3.0, use_pink=False)

    # Deep rolling boom waves (multi-reflection over Hau River / Cần Thơ skyline)
    raw_l = mix_layers(n, (brown_noise(n, rng, 0.996), 0.95), (pink_noise(n, rng), 0.55))
    raw_r = mix_layers(n, (brown_noise(n, rng, 0.996), 0.95), (pink_noise(n, rng), 0.55))
    rum_l = biquad_swept(raw_l, "lp", lambda p: 280.0 * math.exp(-p * 2.2) + 62.0 + 42.0 * math.sin(p * 18.0), q=0.95, update_every=64)
    rum_r = biquad_swept(raw_r, "lp", lambda p: 260.0 * math.exp(-p * 2.0) + 58.0 + 45.0 * math.sin(p * 16.5 + 0.9), q=0.95, update_every=64)

    waves = [(0.06, 0.95, 1.0), (0.58, 0.72, 0.72), (1.35, 1.15, 0.56), (2.45, 1.45, 0.36)]
    exp = math.exp
    for i in range(n):
        t = i / SR
        el = 0.0
        er = 0.0
        for t0, wd, amp in waves:
            dt = t - t0
            if dt > 0:
                atk = 1.0 - exp(-dt * 18.0)
                el += amp * atk * exp(-dt / wd)
            dtr = t - (t0 + 0.065)
            if dtr > 0:
                atkr = 1.0 - exp(-dtr * 15.0)
                er += amp * atkr * exp(-dtr / (wd * 1.06))
        out_l[i] += rum_l[i] * el
        out_r[i] += rum_r[i] * er

    out_l = apply_reverb(out_l, wet=0.38, room=0.88, damp=0.62, delays_ms=(43.1, 59.3, 73.7, 97.1))
    out_r = apply_reverb(out_r, wet=0.38, room=0.88, damp=0.62, delays_ms=(47.7, 61.9, 79.3, 103.3))
    return [out_l, out_r], dict(target_peak_db=-1.2, soft_drive=1.45, fade_in_ms=4.0, fade_out_ms=260.0)


def gen_hum_fluorescent(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 6.0
    ov = 1.0
    n = int(dur * SR)
    on = int(ov * SR)
    tot = n + on

    # Exact integer cycles per 6.0s for zero-beat seamless loop (Vietnam 50 Hz mains -> 100 Hz ballast)
    f1 = quantize_loop_freq(100.0, dur)
    f2 = f1 * 2.0
    f3 = f1 * 3.0
    f4 = f1 * 4.0
    f5 = f1 * 5.0
    f6 = f1 * 6.0
    f_lfo = quantize_loop_freq(0.5, dur)
    sin = math.sin

    tone_l = zeros(n)
    tone_r = zeros(n)
    for i in range(n):
        t = i / SR
        wob = 0.90 + 0.10 * sin(TAU * f_lfo * t)
        # Subtle phase spread between L/R tubes
        vl = (
            0.52 * sin(TAU * f1 * t)
            + 0.28 * sin(TAU * f2 * t + 0.3)
            + 0.14 * sin(TAU * f3 * t + 1.1)
            + 0.08 * sin(TAU * f4 * t + 0.6)
            + 0.05 * sin(TAU * f5 * t)
            + 0.03 * sin(TAU * f6 * t + 0.8)
        )
        vr = (
            0.52 * sin(TAU * f1 * t + 0.38)
            + 0.27 * sin(TAU * f2 * t + 0.72)
            + 0.15 * sin(TAU * f3 * t + 1.45)
            + 0.07 * sin(TAU * f4 * t + 1.05)
            + 0.05 * sin(TAU * f5 * t + 0.4)
            + 0.03 * sin(TAU * f6 * t + 1.1)
        )
        tone_l[i] = vl * wob
        tone_r[i] = vr * (0.91 + 0.09 * sin(TAU * f_lfo * t + 0.8))

    # Subtle glass tube hiss & starter buzz
    nz_l = biquad_filter(white_noise(tot, rng), "bp", 2400.0, 2.2)
    nz_r = biquad_filter(white_noise(tot, rng), "bp", 2650.0, 2.2)
    for ts in (1.35, 3.82, 4.91):
        add_noise_burst(nz_l, ts, 0.045, rng, "bp", 3800.0, 3.0, 0.9, 1.0, 2.5, use_pink=False)
        add_noise_burst(nz_r, ts + 0.004, 0.045, rng, "bp", 4100.0, 3.0, 0.85, 1.0, 2.5, use_pink=False)
    nz_ll, nz_lr = overlap_loop_stereo(nz_l, nz_r, n, on)

    # Brief tube flicker dips placed safely inside loop interior (not at seam!)
    flicker = [1.0] * n
    for t0, wd, depth in ((1.35, 0.055, 0.42), (3.82, 0.035, 0.30), (4.91, 0.070, 0.50)):
        s0 = int(t0 * SR)
        ln = int(wd * SR)
        for j in range(ln):
            if s0 + j < n:
                flicker[s0 + j] *= 1.0 - depth * math.sin(PI * j / ln)

    out_l = [(tone_l[i] * 0.72 + nz_ll[i] * 0.14) * flicker[i] for i in range(n)]
    out_r = [(tone_r[i] * 0.72 + nz_lr[i] * 0.14) * flicker[i] for i in range(n)]
    return [out_l, out_r], dict(target_peak_db=-6.4, soft_drive=1.18, is_loop=True)


def gen_blackout_drone(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 10.0
    ov = 1.6
    n = int(dur * SR)
    on = int(ov * SR)
    tot = n + on

    # Integer-cycle detuned sub-bass & dissonant bowed metallic overtones
    fl_sub = quantize_loop_freq(36.7, dur)   # 367 cycles
    fr_sub = quantize_loop_freq(36.9, dur)   # 369 cycles -> 0.2 Hz eerie beating
    f_5th = quantize_loop_freq(55.0, dur)
    f_tri = quantize_loop_freq(103.8, dur)   # G#2/Ab2 tritone edge over D1
    f_min = quantize_loop_freq(146.8, dur)   # D3 hollow
    f_dis = quantize_loop_freq(155.6, dur)   # Eb3 subtle minor-2nd tension
    f_lfo1 = quantize_loop_freq(0.10, dur)
    f_lfo2 = quantize_loop_freq(0.20, dur)
    sin = math.sin

    tonal_l = zeros(n)
    tonal_r = zeros(n)
    for i in range(n):
        t = i / SR
        swell = 0.72 + 0.28 * sin(TAU * f_lfo1 * t)
        swell2 = 0.65 + 0.35 * sin(TAU * f_lfo2 * t + 1.3)
        sub_l = 0.62 * sin(TAU * fl_sub * t) + 0.25 * sin(TAU * f_5th * t)
        sub_r = 0.62 * sin(TAU * fr_sub * t + 0.4) + 0.25 * sin(TAU * f_5th * t + 0.2)
        bow_l = (0.12 * sin(TAU * f_tri * t + 0.5 * sin(TAU * f_lfo2 * t)) + 0.08 * sin(TAU * f_min * t)) * swell
        bow_r = (0.11 * sin(TAU * f_dis * t + 0.4 * sin(TAU * f_lfo1 * t)) + 0.09 * sin(TAU * f_min * t + 0.7)) * swell2
        tonal_l[i] = sub_l + bow_l
        tonal_r[i] = sub_r + bow_r

    # Filtered cavernous building-groan air texture
    al = biquad_swept(brown_noise(tot, rng, 0.995), "bp", lambda p: 135.0 + 75.0 * sin(TAU * f_lfo1 * p * (dur + ov)), q=1.8, update_every=64)
    ar = biquad_swept(brown_noise(tot, rng, 0.995), "bp", lambda p: 155.0 + 82.0 * sin(TAU * f_lfo1 * p * (dur + ov) + 1.1), q=1.8, update_every=64)
    shl = biquad_filter(pink_noise(tot, rng), "bp", 640.0, 2.5)
    shr = biquad_filter(pink_noise(tot, rng), "bp", 710.0, 2.5)

    nl = mix_layers(tot, (al, 0.55), (shl, 0.08))
    nr = mix_layers(tot, (ar, 0.55), (shr, 0.08))
    nl_l, nr_l = overlap_loop_stereo(nl, nr, n, on)

    out_l = [tonal_l[i] * 0.72 + nl_l[i] * 0.50 for i in range(n)]
    out_r = [tonal_r[i] * 0.72 + nr_l[i] * 0.50 for i in range(n)]
    return [out_l, out_r], dict(target_peak_db=-5.2, soft_drive=1.25, is_loop=True)


def gen_b1_drip(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 1.6
    n = int(dur * SR)
    out = zeros(n)

    # Primary resonant droplet plink + micro water splash
    add_noise_burst(out, 0.025, 0.014, rng, "bp", 2400.0, 1.8, 0.42, 0.5, 3.0, use_pink=False)
    add_droplet_plink(out, 0.026, 980.0, 1760.0, 0.075, gain=0.95)
    # Tiny secondary bounce droplet
    add_droplet_plink(out, 0.115, 1340.0, 2080.0, 0.045, gain=0.30)
    # Subtle low puddle surface ripple thump
    add_modal_hit(out, 0.026, [(210.0, 0.18, 0.04)], gain=0.6)

    # Cavernous concrete B1 parking garage tail
    out = apply_reverb(out, wet=0.52, room=0.86, damp=0.36, delays_ms=(31.3, 43.7, 57.1, 71.9))
    return [out], dict(target_peak_db=-2.8, soft_drive=1.2, fade_in_ms=2.0, fade_out_ms=140.0)


def gen_menu_rain_drone(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 12.0
    ov = 1.8
    n = int(dur * SR)
    on = int(ov * SR)
    tot = n + on

    # Gentle warm rainy Cần Thơ balcony bed (softer than storm, leaves space for cello pad)
    rl = biquad_filter(biquad_filter(pink_noise(tot, rng), "lp", 1350.0, 0.65), "hp", 140.0, 0.7)
    rr = biquad_filter(biquad_filter(pink_noise(tot, rng), "lp", 1480.0, 0.65), "hp", 140.0, 0.7)
    for _ in range(int((dur + ov) * 24)):
        ts = rng.uniform(0.0, dur + ov - 0.04)
        pan = rng.uniform(0.1, 0.9)
        g = rng.uniform(0.03, 0.10)
        fc = rng.uniform(1100.0, 2600.0)
        add_modal_hit(rl, ts, [(fc, 0.7, 0.008)], gain=g * (1.0 - pan))
        add_modal_hit(rr, ts, [(fc, 0.7, 0.008)], gain=g * pan)
    rl_l, rr_l = overlap_loop_stereo(rl, rr, n, on)

    # Haunting dark cello-like pad chord in D minor add9 (all integer cycles in 12s!)
    notes_l = [
        (quantize_loop_freq(73.42, dur), 0.34, 0.0),    # D2
        (quantize_loop_freq(110.00, dur), 0.22, 0.4),   # A2
        (quantize_loop_freq(164.81, dur), 0.14, 1.1),   # E3 (add9 melancholy)
        (quantize_loop_freq(174.61, dur), 0.16, 0.8),   # F3 (minor 3rd)
    ]
    notes_r = [
        (quantize_loop_freq(73.50, dur), 0.34, 0.3),
        (quantize_loop_freq(109.92, dur), 0.22, 0.9),
        (quantize_loop_freq(164.90, dur), 0.14, 1.6),
        (quantize_loop_freq(174.50, dur), 0.16, 0.2),
    ]
    vib_f = quantize_loop_freq(0.25, dur)
    sw_f = quantize_loop_freq(1.0 / 12.0, dur)
    sin = math.sin

    pad_l = zeros(n)
    pad_r = zeros(n)
    for i in range(n):
        t = i / SR
        swell = 0.74 + 0.26 * sin(TAU * sw_f * t - 0.5)
        vib = 0.08 * sin(TAU * vib_f * t)
        vl = 0.0
        for f, a, ph in notes_l:
            p = TAU * f * t + ph + vib
            # Rich bowed triangle/warm saw blend
            vl += a * (sin(p) + 0.34 * sin(2.0 * p) + 0.16 * sin(3.0 * p) + 0.07 * sin(4.0 * p))
        vr = 0.0
        for f, a, ph in notes_r:
            p = TAU * f * t + ph - vib
            vr += a * (sin(p) + 0.34 * sin(2.0 * p) + 0.16 * sin(3.0 * p) + 0.07 * sin(4.0 * p))
        pad_l[i] = vl * swell
        pad_r[i] = vr * (0.76 + 0.24 * sin(TAU * sw_f * t + 0.6))

    # Double-length warm LP pass so filter has exact steady state at seam
    pad_l = biquad_filter(pad_l + pad_l, "lp", 520.0, 0.85)[n:]
    pad_r = biquad_filter(pad_r + pad_r, "lp", 560.0, 0.85)[n:]

    # Subtle circular reverb by wrapping doubled buffer and taking second half
    pad_l = apply_reverb(pad_l + pad_l, wet=0.36, room=0.80, damp=0.52, delays_ms=(31.7, 43.3, 55.1, 67.9))[n:]
    pad_r = apply_reverb(pad_r + pad_r, wet=0.36, room=0.80, damp=0.52, delays_ms=(35.3, 47.9, 59.7, 73.1))[n:]

    out_l = [rl_l[i] * 0.48 + pad_l[i] * 0.68 for i in range(n)]
    out_r = [rr_l[i] * 0.48 + pad_r[i] * 0.68 for i in range(n)]
    return [out_l, out_r], dict(target_peak_db=-2.8, soft_drive=1.22, is_loop=True)


def gen_distant_city_siren(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 10.0
    ov = 1.6
    n = int(dur * SR)
    on = int(ov * SR)
    tot = n + on

    # Muffled Cần Thơ night rain & distant river city wash
    rl = biquad_filter(biquad_filter(pink_noise(tot, rng), "lp", 880.0, 0.7), "hp", 90.0, 0.7)
    rr = biquad_filter(biquad_filter(pink_noise(tot, rng), "lp", 940.0, 0.7), "hp", 90.0, 0.7)
    rl_l, rr_l = overlap_loop_stereo(rl, rr, n, on)

    # Distant Vietnamese emergency ambulance wail (integer cycles in 10s, periodic Doppler drift)
    wail_f = quantize_loop_freq(0.40, dur)   # 4 full wails across 10s
    doppler_f = quantize_loop_freq(0.10, dur)
    sin = math.sin
    tanh = math.tanh

    # Integrate exact periodic phase so siren loops seamlessly
    siren_mono = zeros(n)
    base_f = quantize_loop_freq(705.0, dur)
    # Build instantaneous frequency delta whose integral over [0, dur) is 0
    phase = 0.0
    for i in range(n):
        t = i / SR
        wail = sin(TAU * wail_f * t)
        doppler = 1.0 - 0.045 * sin(TAU * doppler_f * t)
        f = base_f * doppler + 145.0 * wail
        phase += TWO_PI_OVER_SR * f
        tone = tanh((sin(phase) + 0.35 * sin(2.0 * phase) + 0.12 * sin(3.0 * phase)) * 1.35)
        # Distance fade envelope so siren rises subtly from behind buildings then recedes
        dist_env = 0.48 + 0.52 * (0.5 - 0.5 * math.cos(TAU * doppler_f * t))
        siren_mono[i] = tone * dist_env

    # Heavy atmospheric absorption & circular reverb
    siren_l = biquad_filter(siren_mono + siren_mono, "lp", 1120.0, 0.72)[n:]
    siren_r = biquad_filter(siren_mono + siren_mono, "lp", 1040.0, 0.72)[n:]
    siren_l = apply_reverb(siren_l + siren_l, wet=0.55, room=0.84, damp=0.58, delays_ms=(37.3, 51.7, 67.1, 83.9))[n:]
    siren_r = apply_reverb(siren_r + siren_r, wet=0.55, room=0.84, damp=0.58, delays_ms=(41.1, 55.9, 71.3, 89.7))[n:]

    out_l = zeros(n)
    out_r = zeros(n)
    for i in range(n):
        t = i / SR
        # Gentle pan left-to-right-to-left across rainy horizon
        pan = 0.36 + 0.28 * sin(TAU * doppler_f * t)
        out_l[i] = rl_l[i] * 0.58 + siren_l[i] * 0.52 * (1.0 - pan)
        out_r[i] = rr_l[i] * 0.58 + siren_r[i] * 0.52 * pan
    return [out_l, out_r], dict(target_peak_db=-3.8, soft_drive=1.18, is_loop=True)


# ===========================================================================
# 2. FOOTSTEPS (18 clips, mono, 0.25–0.45s)
# ===========================================================================

def _footstep_wood(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = [0.29, 0.33, 0.31][variant]
    pm = [0.95, 1.04, 0.99][variant]
    n = int(dur * SR)
    out = zeros(n)
    # Hollow apartment wood plank heel + toe roll
    modes = [(112.0, 0.95, 0.055), (192.0, 0.65, 0.042), (318.0, 0.48, 0.032), (510.0, 0.26, 0.022), (890.0, 0.14, 0.015)]
    add_modal_hit(out, 0.008, modes, gain=0.95, pitch_mult=pm)
    add_noise_burst(out, 0.006, 0.035, rng, "bp", 560.0 * pm, 1.1, 0.48, 1.0, 3.0)
    toe_t = [0.072, 0.088, 0.064][variant]
    add_modal_hit(out, toe_t, modes, gain=0.45, pitch_mult=pm * 1.14)
    add_noise_burst(out, toe_t - 0.004, 0.065, rng, "bp", 1250.0 * pm, 1.2, 0.28, 3.0, 2.2)
    # Subtle wood creak on variant 1
    if variant == 1:
        add_modal_hit(out, 0.095, [(680.0, 0.08, 0.12), (1120.0, 0.05, 0.09)], gain=0.45)
    out = apply_reverb(out, wet=0.14, room=0.45, damp=0.55, delays_ms=(13.7, 21.1, 29.3))
    return [out], dict(target_peak_db=-3.8, soft_drive=1.22, fade_in_ms=2.0, fade_out_ms=30.0)


def _footstep_tile(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = [0.26, 0.30, 0.28][variant]
    pm = [0.96, 1.06, 1.00][variant]
    n = int(dur * SR)
    out = zeros(n)
    # Hard porcelain / gach bong hallway click-clack
    modes = [(165.0, 0.55, 0.025), (790.0, 0.62, 0.022), (1480.0, 0.54, 0.016), (2420.0, 0.38, 0.012), (3850.0, 0.24, 0.008)]
    add_modal_hit(out, 0.006, modes, gain=0.95, attack_ms=0.6, pitch_mult=pm)
    add_noise_burst(out, 0.005, 0.022, rng, "bp", 2600.0 * pm, 1.5, 0.62, 0.5, 3.6, use_pink=False)
    toe_t = [0.068, 0.082, 0.060][variant]
    add_modal_hit(out, toe_t, modes, gain=0.42, attack_ms=0.7, pitch_mult=pm * 1.12)
    add_noise_burst(out, toe_t, 0.036, rng, "bp", 3100.0 * pm, 1.6, 0.34, 1.2, 2.8, use_pink=False)
    # Brief bright apartment corridor slap
    out = apply_reverb(out, wet=0.22, room=0.58, damp=0.35, delays_ms=(17.3, 27.7, 37.9))
    return [out], dict(target_peak_db=-3.5, soft_drive=1.20, fade_in_ms=1.5, fade_out_ms=26.0)


def _footstep_terrazzo(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = [0.28, 0.32, 0.30][variant]
    pm = [0.94, 1.05, 0.99][variant]
    n = int(dur * SR)
    out = zeros(n)
    # Dense polished balcony stone + slight wet grit
    modes = [(135.0, 0.72, 0.032), (430.0, 0.55, 0.024), (990.0, 0.42, 0.018), (1860.0, 0.28, 0.012), (3150.0, 0.16, 0.008)]
    add_modal_hit(out, 0.007, modes, gain=0.92, attack_ms=0.8, pitch_mult=pm)
    add_noise_burst(out, 0.006, 0.042, rng, "bp", 1950.0 * pm, 1.2, 0.48, 1.0, 2.8)
    toe_t = [0.070, 0.084, 0.065][variant]
    add_modal_hit(out, toe_t, modes, gain=0.44, pitch_mult=pm * 1.1)
    add_noise_burst(out, toe_t, 0.055, rng, "hp", 2400.0, 0.9, 0.25, 1.5, 2.6, use_pink=False)
    out = apply_reverb(out, wet=0.16, room=0.48, damp=0.42, delays_ms=(15.1, 24.7))
    return [out], dict(target_peak_db=-3.6, soft_drive=1.22, fade_in_ms=2.0, fade_out_ms=28.0)


def _footstep_concrete(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = [0.34, 0.38, 0.35][variant]
    pm = [0.92, 1.04, 0.98][variant]
    n = int(dur * SR)
    out = zeros(n)
    # Heavy B1 dusty concrete boot stomp + sandy grit scuff
    modes = [(92.0, 1.0, 0.052), (168.0, 0.56, 0.036), (340.0, 0.32, 0.022)]
    add_modal_hit(out, 0.008, modes, gain=1.0, attack_ms=1.2, pitch_mult=pm)
    add_noise_burst(out, 0.006, 0.065, rng, "bp", 1450.0 * pm, 0.9, 0.56, 1.0, 2.4)
    # Loose grit crunch pebbles
    for _ in range(5):
        gt = rng.uniform(0.015, 0.09)
        add_noise_burst(out, gt, rng.uniform(0.006, 0.016), rng, "bp", rng.uniform(2200.0, 4800.0), 2.2, rng.uniform(0.10, 0.24), 0.4, 3.2, use_pink=False)
    toe_t = [0.078, 0.092, 0.070][variant]
    add_modal_hit(out, toe_t, modes, gain=0.48, pitch_mult=pm * 1.12)
    add_noise_burst(out, toe_t, 0.075, rng, "bp", 1900.0 * pm, 1.0, 0.32, 2.0, 2.3)
    out = apply_reverb(out, wet=0.28, room=0.72, damp=0.42, delays_ms=(22.3, 34.1, 47.7))
    return [out], dict(target_peak_db=-3.2, soft_drive=1.25, fade_in_ms=2.0, fade_out_ms=36.0)


def _footstep_puddle(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = [0.39, 0.43, 0.40][variant]
    pm = [0.94, 1.06, 0.99][variant]
    n = int(dur * SR)
    out = zeros(n)
    # Submerged boot thud + sparkling splash spray
    add_modal_hit(out, 0.008, [(105.0, 0.72, 0.045), (185.0, 0.38, 0.032)], gain=0.85, pitch_mult=pm)
    add_noise_burst(out, 0.009, 0.24, rng, "bp", 1750.0 * pm, 0.72, 0.85, 3.5, 2.0, use_pink=True)
    add_noise_burst(out, 0.015, 0.29, rng, "hp", 3400.0 * pm, 0.8, 0.42, 6.0, 2.2, use_pink=False)
    for _ in range(9):
        dt = rng.uniform(0.03, 0.27)
        f0 = rng.uniform(850.0, 2100.0) * pm
        add_droplet_plink(out, dt, f0, f0 * rng.uniform(1.35, 1.75), rng.uniform(0.025, 0.055), gain=rng.uniform(0.08, 0.22))
    out = apply_reverb(out, wet=0.24, room=0.66, damp=0.38, delays_ms=(19.7, 31.3, 43.9))
    return [out], dict(target_peak_db=-3.0, soft_drive=1.22, fade_in_ms=2.0, fade_out_ms=45.0)


def _footstep_metal(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = [0.34, 0.40, 0.36][variant]
    pm = [0.93, 1.07, 1.01][variant]
    n = int(dur * SR)
    out = zeros(n)
    # Stairwell iron grating step — rich inharmonic plate modes + rattle
    modes = [
        (238.0, 0.78, 0.095), (492.0, 0.54, 0.072), (768.0, 0.44, 0.058),
        (1195.0, 0.36, 0.044), (1890.0, 0.25, 0.032), (2760.0, 0.17, 0.024),
    ]
    add_modal_hit(out, 0.006, modes, gain=0.92, attack_ms=0.7, pitch_mult=pm)
    add_noise_burst(out, 0.005, 0.035, rng, "bp", 2800.0 * pm, 1.3, 0.58, 0.6, 3.0, use_pink=False)
    toe_t = [0.076, 0.095, 0.068][variant]
    add_modal_hit(out, toe_t, modes, gain=0.45, pitch_mult=pm * 1.15)
    # Grating micro-rattle
    add_modal_hit(out, toe_t + 0.048, [(540.0, 0.20, 0.035), (1410.0, 0.14, 0.026)], gain=0.55, pitch_mult=pm)
    out = apply_reverb(out, wet=0.26, room=0.70, damp=0.35, delays_ms=(21.1, 32.9, 44.3))
    return [out], dict(target_peak_db=-3.0, soft_drive=1.28, fade_in_ms=1.5, fade_out_ms=42.0)


# ===========================================================================
# 3. COMBAT (14 clips, mono)
# ===========================================================================

def gen_melee_swing(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.38
    n = int(dur * SR)
    nz = pink_noise(n, rng)
    whoosh = biquad_swept(nz, "bp", lambda t: 240.0 + 1080.0 * math.sin(PI * clamp(t * 1.18, 0.0, 1.0)) ** 1.4, q=1.35, update_every=24)
    air = biquad_swept(white_noise(n, rng), "bp", lambda t: 620.0 + 2100.0 * math.sin(PI * clamp(t * 1.12, 0.0, 1.0)) ** 1.7, q=1.6, update_every=24)
    out = zeros(n)
    for i in range(n):
        t = i / max(1, n - 1)
        env = math.sin(PI * clamp((t - 0.04) / 0.86, 0.0, 1.0)) ** 1.65
        out[i] = (whoosh[i] * 0.95 + air[i] * 0.32) * env
    return [out], dict(target_peak_db=-2.8, soft_drive=1.25, fade_in_ms=4.0, fade_out_ms=35.0)


def gen_melee_hit_flesh(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.34
    n = int(dur * SR)
    out = zeros(n)
    # Heavy punchy sub-body drop
    phase = 0.0
    for i in range(int(0.18 * SR)):
        t = i / SR
        f = 48.0 + 118.0 * math.exp(-t * 28.0)
        phase += TWO_PI_OVER_SR * f
        out[i] += math.sin(phase) * math.exp(-t * 18.0) * 1.15
    # Wet slap + crunch transients (articulate on both headphones & phone speakers)
    add_noise_burst(out, 0.004, 0.095, rng, "bp", 1050.0, 0.90, 1.35, 0.7, 2.7)
    for bt, fc, g in ((0.007, 2150.0, 0.92), (0.020, 2900.0, 0.72), (0.037, 1700.0, 0.58)):
        add_noise_burst(out, bt, 0.045, rng, "bp", fc, 1.5, g, 0.5, 2.9, use_pink=False)
    out = apply_reverb(out, wet=0.14, room=0.45, damp=0.58, delays_ms=(13.1, 21.7))
    return [out], dict(target_peak_db=-1.4, soft_drive=1.50, fade_in_ms=1.5, fade_out_ms=36.0)


def gen_melee_clang_metal(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.78
    n = int(dur * SR)
    out = zeros(n)
    # Hard skillet / crowbar metallic strike
    modes = [
        (382.0, 0.85, 0.24), (792.0, 0.72, 0.21), (1168.0, 0.62, 0.17),
        (1694.0, 0.50, 0.14), (2415.0, 0.38, 0.11), (3382.0, 0.26, 0.08), (4520.0, 0.16, 0.055),
    ]
    add_modal_hit(out, 0.004, modes, gain=0.88, attack_ms=0.5)
    add_noise_burst(out, 0.003, 0.032, rng, "hp", 2000.0, 0.9, 0.95, 0.4, 3.8, use_pink=False)
    add_modal_hit(out, 0.004, [(145.0, 0.55, 0.04)], gain=0.9)
    out = apply_reverb(out, wet=0.22, room=0.62, damp=0.32, delays_ms=(19.3, 29.9, 41.7))
    return [out], dict(target_peak_db=-1.4, soft_drive=1.40, fade_in_ms=1.0, fade_out_ms=70.0)


def gen_melee_hit_wood(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.36
    n = int(dur * SR)
    out = zeros(n)
    modes = [(138.0, 0.95, 0.068), (268.0, 0.72, 0.050), (426.0, 0.52, 0.036), (712.0, 0.35, 0.025), (1280.0, 0.20, 0.016)]
    add_modal_hit(out, 0.005, modes, gain=0.98, attack_ms=0.8)
    add_noise_burst(out, 0.004, 0.052, rng, "bp", 880.0, 1.0, 0.85, 0.6, 3.0)
    add_noise_burst(out, 0.012, 0.038, rng, "bp", 2400.0, 1.4, 0.35, 0.5, 3.2, use_pink=False)
    out = apply_reverb(out, wet=0.16, room=0.50, damp=0.48, delays_ms=(14.9, 23.7))
    return [out], dict(target_peak_db=-1.6, soft_drive=1.35, fade_in_ms=1.5, fade_out_ms=36.0)


def gen_melee_break(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.68
    n = int(dur * SR)
    out = zeros(n)
    # Sharp tensile wood snap + flying splinters + clatter on floor
    add_noise_burst(out, 0.006, 0.055, rng, "bp", 1900.0, 0.9, 1.25, 0.4, 3.4, use_pink=False)
    add_modal_hit(out, 0.006, [(195.0, 0.85, 0.045), (520.0, 0.65, 0.035), (940.0, 0.42, 0.026)], gain=0.9)
    for bt in (0.042, 0.075, 0.115, 0.165):
        add_noise_burst(out, bt, rng.uniform(0.018, 0.040), rng, "bp", rng.uniform(1300.0, 3600.0), 1.6, rng.uniform(0.32, 0.58), 0.4, 3.2, use_pink=False)
        add_modal_hit(out, bt, [(rng.uniform(320.0, 740.0), 0.32, 0.028)], gain=0.6)
    # Falling handle bounce
    for bt, g in ((0.29, 0.55), (0.41, 0.32), (0.49, 0.18)):
        add_modal_hit(out, bt, [(240.0, 0.6, 0.035), (610.0, 0.35, 0.022), (1180.0, 0.2, 0.015)], gain=g)
    out = apply_reverb(out, wet=0.20, room=0.58, damp=0.45, delays_ms=(18.3, 27.1, 39.5))
    return [out], dict(target_peak_db=-1.5, soft_drive=1.40, fade_in_ms=1.0, fade_out_ms=55.0)


def gen_can_throw(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.29
    n = int(dur * SR)
    # Quick toss air zip + faint thin aluminum finger-flick ping
    nz = biquad_swept(pink_noise(n, rng), "bp", lambda t: 500.0 + 1600.0 * math.sin(PI * t), q=1.5, update_every=24)
    out = [nz[i] * (math.sin(PI * (i / max(1, n - 1))) ** 1.4) * 0.95 for i in range(n)]
    add_modal_hit(out, 0.018, [(1680.0, 0.16, 0.026), (2940.0, 0.10, 0.018)], gain=0.7)
    return [out], dict(target_peak_db=-3.8, soft_drive=1.18, fade_in_ms=3.0, fade_out_ms=26.0)


def _can_bounce(variant: int, rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.56 if variant == 0 else 0.64
    n = int(dur * SR)
    out = zeros(n)
    if variant == 0:
        modes = [(1120.0, 0.72, 0.068), (1795.0, 0.58, 0.054), (2680.0, 0.45, 0.040), (3840.0, 0.30, 0.028), (5210.0, 0.18, 0.020)]
        hits = [(0.008, 1.0, 1.0), (0.145, 0.62, 1.04), (0.258, 0.36, 0.98), (0.342, 0.19, 1.07)]
    else:
        modes = [(985.0, 0.74, 0.072), (1620.0, 0.56, 0.056), (2495.0, 0.44, 0.042), (3510.0, 0.30, 0.028), (4880.0, 0.19, 0.020)]
        hits = [(0.006, 0.95, 0.98), (0.118, 0.68, 1.06), (0.212, 0.48, 0.96), (0.305, 0.30, 1.09), (0.388, 0.18, 1.02)]
    for t0, g, pm in hits:
        add_modal_hit(out, t0, modes, gain=g, attack_ms=0.4, pitch_mult=pm)
        add_noise_burst(out, t0, 0.014, rng, "hp", 2600.0, 0.9, 0.42 * g, 0.3, 3.6, use_pink=False)
    # Light concrete roll scrape
    add_noise_burst(out, 0.32, 0.18, rng, "bp", 2100.0, 1.8, 0.14, 15.0, 1.8, use_pink=False)
    out = apply_reverb(out, wet=0.25, room=0.68, damp=0.35, delays_ms=(19.1, 29.7, 43.3))
    return [out], dict(target_peak_db=-2.0, soft_drive=1.28, fade_in_ms=1.0, fade_out_ms=55.0)


def gen_pccc_spray(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 1.18
    n = int(dur * SR)
    out = zeros(n)
    # Valve pin/handle trigger clack
    add_modal_hit(out, 0.012, [(620.0, 0.55, 0.024), (1850.0, 0.40, 0.016)], gain=0.8)
    # Pressurized CO2 / dry-chemical powder roar
    nz1 = biquad_filter(pink_noise(n, rng), "bp", 1550.0, 0.65)
    nz2 = biquad_filter(white_noise(n, rng), "bp", 4200.0, 0.85)
    turb = one_pole_lp(white_noise(n, rng), 24.0)
    for i in range(n):
        t = i / SR
        if t < 0.025:
            env = 0.0
        elif t < 0.075:
            env = (t - 0.025) / 0.050
        elif t < 0.84:
            env = 0.96 + 0.08 * math.sin(TAU * 9.5 * t) + 0.42 * turb[i]
        else:
            env = max(0.0, math.exp(-(t - 0.84) * 9.5))
        out[i] += (nz1[i] * 0.95 + nz2[i] * 0.52) * max(0.0, env)
    # Trigger release click
    add_modal_hit(out, 0.84, [(540.0, 0.35, 0.020), (1480.0, 0.25, 0.014)], gain=0.7)
    out = apply_reverb(out, wet=0.18, room=0.58, damp=0.45, delays_ms=(17.9, 27.3, 38.7))
    return [out], dict(target_peak_db=-1.6, soft_drive=1.35, fade_in_ms=2.0, fade_out_ms=65.0)


def gen_flashlight_click(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.14
    n = int(dur * SR)
    out = zeros(n)
    # Dual-stage tactile thumb switch snap
    add_modal_hit(out, 0.008, [(1450.0, 0.85, 0.006), (3150.0, 0.72, 0.004), (620.0, 0.55, 0.010)], gain=0.95, attack_ms=0.3)
    add_noise_burst(out, 0.007, 0.012, rng, "hp", 2400.0, 0.8, 0.90, 0.2, 4.0, use_pink=False)
    # Second latch catch
    add_modal_hit(out, 0.044, [(1920.0, 0.55, 0.005), (3820.0, 0.42, 0.004), (480.0, 0.35, 0.009)], gain=0.75, attack_ms=0.3)
    add_noise_burst(out, 0.043, 0.009, rng, "bp", 3100.0, 1.4, 0.55, 0.2, 4.0, use_pink=False)
    return [out], dict(target_peak_db=-3.6, soft_drive=1.20, fade_in_ms=0.8, fade_out_ms=14.0)


def gen_pickup(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.32
    n = int(dur * SR)
    out = zeros(n)
    # Subtle cloth rustle + tactile wood/bag grab + delicate muted brass chime
    add_noise_burst(out, 0.008, 0.11, rng, "bp", 1600.0, 0.9, 0.48, 8.0, 2.2)
    add_modal_hit(out, 0.030, [(210.0, 0.42, 0.028), (440.0, 0.25, 0.020)], gain=0.8)
    add_modal_hit(out, 0.048, [(587.33, 0.45, 0.12), (880.0, 0.30, 0.14)], gain=0.65, attack_ms=2.5)
    add_modal_hit(out, 0.115, [(880.0, 0.36, 0.14), (1174.66, 0.18, 0.16)], gain=0.55, attack_ms=3.0)
    return [out], dict(target_peak_db=-3.8, soft_drive=1.15, fade_in_ms=2.0, fade_out_ms=32.0)


def gen_heal(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.96
    n = int(dur * SR)
    out = zeros(n)
    # Medkit latch click + zipper rip + gauze wrap sweeps + warm soothing chord
    add_modal_hit(out, 0.015, [(780.0, 0.42, 0.016), (1950.0, 0.28, 0.010)], gain=0.7)
    # Zipper burst
    zip_n = biquad_swept(white_noise(int(0.18 * SR), rng), "bp", lambda t: 1800.0 + 2600.0 * t, q=2.8, update_every=16)
    for j, v in enumerate(zip_n):
        env = math.sin(PI * j / len(zip_n)) * (0.55 + 0.45 * math.sin(j * 0.42))
        out[int(0.06 * SR) + j] += v * env * 0.55
    # Sterile cloth wraps
    add_noise_burst(out, 0.28, 0.24, rng, "bp", 1350.0, 0.85, 0.45, 25.0, 1.8)
    add_noise_burst(out, 0.52, 0.26, rng, "bp", 1120.0, 0.9, 0.38, 25.0, 2.0)
    # Warm reassuring soft low harmonic shimmer (D3 - A3 - F#4)
    add_modal_hit(out, 0.30, [(146.83, 0.28, 0.36), (220.0, 0.22, 0.38), (369.99, 0.16, 0.42)], gain=0.65, attack_ms=45.0)
    return [out], dict(target_peak_db=-3.2, soft_drive=1.18, fade_in_ms=2.0, fade_out_ms=80.0)


def gen_drink(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.86
    n = int(dur * SR)
    out = zeros(n)
    # Plastic bottle cap twist & pop
    add_noise_burst(out, 0.015, 0.065, rng, "bp", 2600.0, 2.2, 0.38, 3.0, 2.5, use_pink=False)
    add_modal_hit(out, 0.072, [(520.0, 0.48, 0.022), (1180.0, 0.25, 0.014)], gain=0.75)
    # Three realistic gulping swallows with bubble glugs
    for gt, f0 in ((0.18, 230.0), (0.37, 255.0), (0.56, 220.0)):
        add_droplet_plink(out, gt, f0, f0 * 1.95, 0.085, gain=0.72)
        add_droplet_plink(out, gt + 0.055, f0 * 1.35, f0 * 2.35, 0.060, gain=0.45)
        add_noise_burst(out, gt, 0.11, rng, "bp", 680.0, 1.5, 0.36, 10.0, 2.2)
    # Tiny relieved breath exhale
    add_noise_burst(out, 0.69, 0.14, rng, "bp", 1250.0, 1.0, 0.22, 18.0, 2.0)
    return [out], dict(target_peak_db=-3.4, soft_drive=1.18, fade_in_ms=2.0, fade_out_ms=45.0)


def gen_battery_swap(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.64
    n = int(dur * SR)
    out = zeros(n)
    # Cover slide open
    add_noise_burst(out, 0.012, 0.045, rng, "bp", 2200.0, 1.6, 0.45, 1.5, 2.6, use_pink=False)
    add_modal_hit(out, 0.020, [(640.0, 0.45, 0.020), (1420.0, 0.30, 0.012)], gain=0.7)
    # Old AA cell rattle out
    add_modal_hit(out, 0.12, [(880.0, 0.40, 0.018), (2120.0, 0.32, 0.012)], gain=0.75)
    # Two crisp spring-contact snaps inserting new cells
    for st, pm in ((0.24, 1.0), (0.34, 1.08)):
        add_modal_hit(out, st, [(1120.0, 0.62, 0.018), (2880.0, 0.48, 0.014), (420.0, 0.35, 0.022)], gain=0.82, pitch_mult=pm)
    # Cover snap shut
    add_modal_hit(out, 0.46, [(920.0, 0.78, 0.016), (2350.0, 0.55, 0.010), (360.0, 0.50, 0.022)], gain=0.9)
    # Faint capacitor power-on whine
    p = 0.0
    start = int(0.49 * SR)
    for j in range(min(n - start, int(0.12 * SR))):
        t = j / SR
        p += TWO_PI_OVER_SR * (1800.0 + 1600.0 * t)
        out[start + j] += math.sin(p) * math.exp(-t * 18.0) * 0.10
    return [out], dict(target_peak_db=-3.2, soft_drive=1.22, fade_in_ms=1.5, fade_out_ms=30.0)


# ===========================================================================
# 4. ZOMBIES (7 clips, mono, formant/FM/glottal-fry vocal synthesis)
# ===========================================================================

def _lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * clamp(t, 0.0, 1.0)


def gen_zombie_groan_01(rng: random.Random) -> Tuple[List[List[float]], dict]:
    out = synth_vocal_phrase(
        1.65, rng,
        pitch_fn=lambda t: 92.0 - 26.0 * t + 8.0 * math.sin(t * 7.5),
        amp_fn=lambda t: math.sin(PI * clamp(t / 0.92, 0.0, 1.0)) ** 0.75,
        formants_fn=lambda t: (_lerp(520.0, 680.0, t), _lerp(940.0, 1140.0, t), _lerp(2250.0, 2480.0, t)),
        breath_fn=lambda t: 0.45 * math.sin(PI * clamp(t, 0.0, 1.0)) ** 0.8 + (0.28 * (1.0 - t) if t > 0.55 else 0.0),
        fry_mix=0.40, fm_rate_hz=23.0, fm_depth=0.16, rasp_gain=0.48, reverb_wet=0.28,
    )
    return [out], dict(target_peak_db=-1.8, soft_drive=1.40, fade_in_ms=15.0, fade_out_ms=95.0)


def gen_zombie_groan_02(rng: random.Random) -> Tuple[List[List[float]], dict]:
    out = synth_vocal_phrase(
        1.85, rng,
        pitch_fn=lambda t: 78.0 + 18.0 * math.sin(t * 4.2) - 22.0 * (t ** 1.3),
        amp_fn=lambda t: (math.sin(PI * clamp(t / 0.95, 0.0, 1.0)) ** 0.7) * (0.82 + 0.18 * math.sin(t * 14.0)),
        formants_fn=lambda t: (_lerp(420.0, 610.0, math.sin(PI * t)), _lerp(800.0, 1080.0, t), _lerp(2150.0, 2400.0, t)),
        breath_fn=lambda t: 0.50 * math.sin(PI * clamp(t, 0.0, 1.0)) ** 0.9,
        fry_mix=0.48, fm_rate_hz=19.5, fm_depth=0.19, rasp_gain=0.55, reverb_wet=0.30,
    )
    return [out], dict(target_peak_db=-1.8, soft_drive=1.45, fade_in_ms=18.0, fade_out_ms=110.0)


def gen_zombie_alert(rng: random.Random) -> Tuple[List[List[float]], dict]:
    # Sharp gasp-intake transitioning into alarmed rising snarl-bark
    out = synth_vocal_phrase(
        1.25, rng,
        pitch_fn=lambda t: 70.0 + 135.0 * (t / 0.35) if t < 0.35 else 205.0 - 75.0 * ((t - 0.35) / 0.65),
        amp_fn=lambda t: 0.15 if t < 0.16 else math.sin(PI * clamp((t - 0.14) / 0.80, 0.0, 1.0)) ** 0.55,
        formants_fn=lambda t: (_lerp(490.0, 780.0, t * 1.4), _lerp(1200.0, 1680.0, math.sin(PI * t)), 2600.0),
        breath_fn=lambda t: 0.95 * math.sin(PI * clamp(t / 0.24, 0.0, 1.0)) if t < 0.24 else 0.60 * math.sin(PI * clamp((t - 0.18) / 0.80, 0.0, 1.0)),
        fry_mix=0.32, fm_rate_hz=28.0, fm_depth=0.20, rasp_gain=0.62, reverb_wet=0.26,
    )
    return [out], dict(target_peak_db=-1.4, soft_drive=1.50, fade_in_ms=8.0, fade_out_ms=70.0)


def gen_zombie_chase(rng: random.Random) -> Tuple[List[List[float]], dict]:
    # Fierce tearing shriek-roar with double surge
    out = synth_vocal_phrase(
        1.70, rng,
        pitch_fn=lambda t: 155.0 + 120.0 * math.sin(PI * clamp(t * 1.8, 0.0, 1.0)) + 48.0 * math.sin(t * 16.0),
        amp_fn=lambda t: math.sin(PI * clamp(t / 0.94, 0.0, 1.0)) ** 0.45 * (0.78 + 0.22 * math.sin(t * 12.0)),
        formants_fn=lambda t: (_lerp(660.0, 880.0, math.sin(PI * t)), _lerp(1320.0, 1880.0, t), 2750.0),
        breath_fn=lambda t: 0.72 * math.sin(PI * clamp(t, 0.0, 1.0)) ** 0.6,
        fry_mix=0.36, fm_rate_hz=33.0, fm_depth=0.24, rasp_gain=0.72, reverb_wet=0.30,
    )
    return [out], dict(target_peak_db=-1.2, soft_drive=1.60, fade_in_ms=6.0, fade_out_ms=90.0)


def gen_zombie_attack(rng: random.Random) -> Tuple[List[List[float]], dict]:
    # Violent lunging bark + jaw-snap swipe
    out = synth_vocal_phrase(
        0.88, rng,
        pitch_fn=lambda t: 255.0 * math.exp(-t * 1.45) + 45.0,
        amp_fn=lambda t: math.sin(PI * clamp(t / 0.88, 0.0, 1.0)) ** 0.40,
        formants_fn=lambda t: (_lerp(820.0, 480.0, t), _lerp(1650.0, 980.0, t), 2550.0),
        breath_fn=lambda t: 0.82 * (1.0 - t) ** 0.7,
        fry_mix=0.42, fm_rate_hz=31.0, fm_depth=0.26, rasp_gain=0.78, reverb_wet=0.22,
    )
    # Jaw snap / claw tear transient
    add_noise_burst(out, 0.09, 0.085, rng, "bp", 2100.0, 1.1, 0.65, 1.0, 2.8, use_pink=False)
    add_modal_hit(out, 0.14, [(520.0, 0.35, 0.015), (1480.0, 0.25, 0.010)], gain=0.8)
    return [out], dict(target_peak_db=-1.2, soft_drive=1.55, fade_in_ms=4.0, fade_out_ms=60.0)


def gen_zombie_stagger(rng: random.Random) -> Tuple[List[List[float]], dict]:
    # Choked recoil grunt-cough upon melee hit
    out = synth_vocal_phrase(
        0.82, rng,
        pitch_fn=lambda t: 138.0 * math.exp(-t * 2.1) + 42.0,
        amp_fn=lambda t: (math.sin(PI * clamp(t / 0.48, 0.0, 1.0)) if t < 0.48 else 0.45 * math.sin(PI * clamp((t - 0.44) / 0.50, 0.0, 1.0))),
        formants_fn=lambda t: (_lerp(560.0, 420.0, t), _lerp(1080.0, 860.0, t), 2280.0),
        breath_fn=lambda t: 0.68 * (1.0 - t) ** 0.9,
        fry_mix=0.52, fm_rate_hz=26.0, fm_depth=0.22, rasp_gain=0.68, reverb_wet=0.22,
    )
    return [out], dict(target_peak_db=-1.6, soft_drive=1.45, fade_in_ms=3.0, fade_out_ms=55.0)


def gen_zombie_death(rng: random.Random) -> Tuple[List[List[float]], dict]:
    # Long decaying death-rattle collapse + heavy body thud onto concrete
    out = synth_vocal_phrase(
        2.10, rng,
        pitch_fn=lambda t: 118.0 * math.exp(-t * 2.4) + 32.0,
        amp_fn=lambda t: math.exp(-t * 2.3) * math.sin(PI * clamp(t / 0.92, 0.0, 1.0)) ** 0.35,
        formants_fn=lambda t: (_lerp(640.0, 360.0, t), _lerp(1160.0, 740.0, t), _lerp(2400.0, 1950.0, t)),
        breath_fn=lambda t: 0.58 * math.exp(-t * 1.4),
        fry_mix=0.62, fm_rate_hz=17.5, fm_depth=0.25, rasp_gain=0.60, reverb_wet=0.30,
    )
    # Heavy limp body collapse thud onto floor at 1.48s
    add_modal_hit(out, 1.48, [(72.0, 0.85, 0.09), (128.0, 0.55, 0.06)], gain=0.95)
    add_noise_burst(out, 1.48, 0.16, rng, "lp", 520.0, 0.8, 0.72, 3.0, 2.5)
    return [out], dict(target_peak_db=-1.4, soft_drive=1.45, fade_in_ms=6.0, fade_out_ms=130.0)


# ===========================================================================
# 5. STORY (9 clips, mono)
# ===========================================================================

def gen_door_iron_creak(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 2.05
    n = int(dur * SR)
    exc = zeros(n)

    # Latch release clack at start (balanced under sustained creak)
    latch = zeros(n)
    add_modal_hit(latch, 0.025, [(320.0, 0.52, 0.045), (940.0, 0.36, 0.028), (1860.0, 0.24, 0.018)], gain=0.68)
    add_noise_burst(latch, 0.024, 0.032, rng, "bp", 2100.0, 1.4, 0.38, 0.5, 3.2, use_pink=False)

    # Stick-slip rusted hinge impulse train driving resonant iron door screech
    t_cur = 0.11
    while t_cur < 1.72:
        p = (t_cur - 0.11) / 1.61
        rate = 16.0 + 26.0 * math.sin(PI * p) + rng.uniform(-3.0, 4.0)
        idx = int(t_cur * SR)
        if idx < n:
            exc[idx] += rng.uniform(0.55, 1.0) * math.sin(PI * p) ** 0.45
        t_cur += 1.0 / max(10.0, rate)

    # Parallel high-Q metallic screech resonators
    r1 = biquad_swept(exc, "bp", lambda t: 620.0 + 180.0 * math.sin(t * 5.2), q=14.0, update_every=32)
    r2 = biquad_swept(exc, "bp", lambda t: 1240.0 + 340.0 * math.sin(t * 4.4 + 0.7), q=16.0, update_every=32)
    r3 = biquad_swept(exc, "bp", lambda t: 2180.0 + 480.0 * math.sin(t * 6.1 + 1.2), q=18.0, update_every=32)
    body = biquad_filter(exc, "bp", 138.0, 4.5)
    scrape = biquad_filter(pink_noise(n, rng), "bp", 780.0, 1.2)

    out = zeros(n)
    for i in range(n):
        t = i / SR
        env = math.sin(PI * clamp((t - 0.10) / 1.64, 0.0, 1.0)) ** 0.55 if 0.10 < t < 1.74 else 0.0
        out[i] = latch[i] + (r1[i] * 3.1 + r2[i] * 2.7 + r3[i] * 1.75 + body[i] * 3.6 + scrape[i] * 0.11) * env

    out = apply_reverb(out, wet=0.34, room=0.76, damp=0.38, delays_ms=(23.9, 36.7, 51.3, 67.7))
    return [out], dict(target_peak_db=-1.6, soft_drive=1.65, fade_in_ms=2.0, fade_out_ms=110.0)


def gen_breaker_pop(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.96
    n = int(dur * SR)
    out = zeros(n)

    # Electrical short arc burst + 100 Hz buzz spike
    add_noise_burst(out, 0.015, 0.16, rng, "hp", 1800.0, 0.7, 1.25, 0.3, 3.0, use_pink=False)
    for ts in (0.018, 0.036, 0.062, 0.095, 0.130):
        add_noise_burst(out, ts, 0.018, rng, "bp", rng.uniform(2400.0, 5800.0), 1.4, rng.uniform(0.55, 1.05), 0.2, 4.0, use_pink=False)
    # Heavy mechanical spring breaker clack-thunk
    add_modal_hit(out, 0.022, [(125.0, 1.0, 0.055), (360.0, 0.72, 0.035), (890.0, 0.50, 0.022), (1780.0, 0.35, 0.014)], gain=1.0)
    # Power-down dying fluorescent/inverter pitch drop
    phase = 0.0
    start = int(0.03 * SR)
    for j in range(min(n - start, int(0.75 * SR))):
        t = j / SR
        f = 150.0 + 1850.0 * math.exp(-t * 5.2)
        phase += TWO_PI_OVER_SR * f
        out[start + j] += math.sin(phase) * math.exp(-t * 4.5) * 0.22
    out = apply_reverb(out, wet=0.22, room=0.58, damp=0.45, delays_ms=(19.7, 31.1, 43.3))
    return [out], dict(target_peak_db=-1.2, soft_drive=1.50, fade_in_ms=1.0, fade_out_ms=80.0)


def gen_peephole_latch(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.48
    n = int(dur * SR)
    out = zeros(n)
    # Brass peephole cover pivot friction + metallic flick ting + quiet wood door damp
    add_noise_burst(out, 0.016, 0.042, rng, "bp", 3200.0, 2.2, 0.32, 2.0, 2.4, use_pink=False)
    add_modal_hit(out, 0.055, [(2480.0, 0.65, 0.038), (4120.0, 0.48, 0.025), (142.0, 0.32, 0.028)], gain=0.85, attack_ms=0.4)
    # Settling tap on door wood
    add_modal_hit(out, 0.145, [(185.0, 0.48, 0.028), (1180.0, 0.32, 0.018), (3050.0, 0.25, 0.014)], gain=0.65, attack_ms=0.5)
    out = apply_reverb(out, wet=0.14, room=0.40, damp=0.50, delays_ms=(11.3, 18.7))
    return [out], dict(target_peak_db=-3.2, soft_drive=1.20, fade_in_ms=1.5, fade_out_ms=35.0)


def gen_basau_knock(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 1.55
    n = int(dur * SR)
    out = zeros(n)
    # Urgent desperate neighbor knock pattern: KNOCK-KNOCK-KNOCK ... KNOCK
    door_modes = [(92.0, 1.0, 0.068), (168.0, 0.72, 0.048), (288.0, 0.48, 0.034), (520.0, 0.28, 0.022)]
    for t0, g, pm in ((0.05, 0.92, 0.98), (0.31, 1.0, 1.02), (0.56, 0.88, 0.99), (1.02, 0.96, 1.04)):
        add_modal_hit(out, t0, door_modes, gain=g, attack_ms=0.7, pitch_mult=pm)
        add_noise_burst(out, t0, 0.028, rng, "bp", 620.0 * pm, 1.2, 0.55 * g, 0.5, 3.2)
    # Hallway reverb behind apartment door
    out = apply_reverb(out, wet=0.28, room=0.66, damp=0.48, delays_ms=(21.7, 33.9, 47.1))
    return [out], dict(target_peak_db=-1.6, soft_drive=1.35, fade_in_ms=2.0, fade_out_ms=85.0)


def gen_alarm_siren(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 3.20
    n = int(dur * SR)
    out = zeros(n)
    # Vietnamese motorbike piezo anti-theft alarm echoing inside B1 garage
    # Pulsing alternating dual-tone chirp (4 bursts)
    phase = 0.0
    sin = math.sin
    tanh = math.tanh
    for i in range(n):
        t = i / SR
        cycle = t % 0.80
        if cycle < 0.62:
            tone_idx = int((cycle / 0.155)) % 2
            f = 1640.0 if tone_idx == 0 else 2190.0
            # Slight sub-envelope sharpness per beep
            sub = (cycle % 0.155) / 0.155
            env = min(1.0, sub * 20.0) * min(1.0, (1.0 - sub) * 14.0)
            phase += TWO_PI_OVER_SR * f
            s = tanh((sin(phase) + 0.55 * sin(2.0 * phase) + 0.30 * sin(3.0 * phase)) * 1.65)
            out[i] = s * env * 0.68
        else:
            phase += TWO_PI_OVER_SR * 1640.0
    # Slight metallic horn grit + heavy B1 parking garage concrete reflection
    out = biquad_filter(out, "bp", 1920.0, 0.85)
    out = apply_reverb(out, wet=0.46, room=0.84, damp=0.34, delays_ms=(29.3, 41.9, 57.7, 74.1))
    return [out], dict(target_peak_db=-2.2, soft_drive=1.40, fade_in_ms=3.0, fade_out_ms=160.0)


def gen_padlock_pry(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 1.38
    n = int(dur * SR)
    out = zeros(n)
    # Metal crowbar scrape & strained tension groan
    add_noise_burst(out, 0.04, 0.42, rng, "bp", 2200.0, 2.2, 0.48, 25.0, 1.4, use_pink=False)
    exc = zeros(n)
    tc = 0.06
    while tc < 0.64:
        idx = int(tc * SR)
        if idx < n:
            exc[idx] += rng.uniform(0.5, 1.0)
        tc += 1.0 / rng.uniform(22.0, 48.0)
    groan = biquad_swept(exc, "bp", lambda t: 920.0 + 750.0 * t, q=13.0, update_every=24)
    for i in range(int(0.66 * SR)):
        out[i] += groan[i] * 1.35
    # Sudden rusted shackle snap!
    add_modal_hit(out, 0.68, [(460.0, 0.90, 0.14), (1180.0, 0.78, 0.12), (2420.0, 0.65, 0.09), (3890.0, 0.45, 0.06)], gain=1.0, attack_ms=0.4)
    add_noise_burst(out, 0.68, 0.045, rng, "hp", 2000.0, 0.9, 1.05, 0.3, 3.6, use_pink=False)
    # Padlock dangling clink against iron door/chain
    add_modal_hit(out, 0.94, [(1420.0, 0.45, 0.065), (2710.0, 0.32, 0.048)], gain=0.68)
    add_modal_hit(out, 1.08, [(1510.0, 0.25, 0.050), (2880.0, 0.18, 0.036)], gain=0.48)
    out = apply_reverb(out, wet=0.28, room=0.72, damp=0.38, delays_ms=(23.1, 35.3, 49.7))
    return [out], dict(target_peak_db=-1.4, soft_drive=1.42, fade_in_ms=2.0, fade_out_ms=90.0)


def gen_siphon_glug(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 1.85
    n = int(dur * SR)
    out = zeros(n)
    # Continuous thin petrol stream hitting hollow 5L plastic jerrycan
    stream = biquad_swept(pink_noise(n, rng), "bp", lambda t: 520.0 + 420.0 * t, q=1.8, update_every=48)
    for i in range(n):
        t = i / SR
        env = min(1.0, t * 8.0) * min(1.0, (dur - t) * 4.0)
        out[i] += stream[i] * env * 0.42
    # Rhythmic rising bubble glugs as liquid level climbs
    gt = 0.06
    while gt < dur - 0.12:
        prog = gt / dur
        f0 = 185.0 + 210.0 * prog + rng.uniform(-18.0, 22.0)
        add_droplet_plink(out, gt, f0, f0 * rng.uniform(1.6, 2.05), rng.uniform(0.065, 0.115), gain=rng.uniform(0.55, 0.88))
        add_noise_burst(out, gt + 0.01, 0.055, rng, "bp", f0 * 2.2, 2.2, 0.25, 4.0, 2.4)
        gt += rng.uniform(0.11, 0.21)
    # Subtle hollow plastic jug resonance
    out = biquad_filter(out, "peak", 320.0, 2.2, gain_db=5.0)
    out = apply_reverb(out, wet=0.16, room=0.52, damp=0.45, delays_ms=(17.3, 27.1))
    return [out], dict(target_peak_db=-2.8, soft_drive=1.22, fade_in_ms=8.0, fade_out_ms=90.0)


def gen_h08_sputter(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 2.20
    n = int(dur * SR)
    out = zeros(n)
    # Weak starter-motor crank + uneven misfiring dry-tank combustion chugs
    phase_s = 0.0
    phase_e = 0.0
    nz = biquad_filter(brown_noise(n, rng, 0.985), "lp", 520.0, 0.9)
    chug_times = [0.24, 0.44, 0.68, 0.96, 1.32, 1.66]
    sin = math.sin
    tanh = math.tanh
    for i in range(n):
        t = i / SR
        # Struggling starter whine slowly sagging
        s_env = math.sin(PI * clamp(t / 1.55, 0.0, 1.0)) * (0.45 + 0.35 * sin(TAU * (8.5 - 2.5 * t) * t)) if t < 1.55 else 0.0
        s_freq = 145.0 - 48.0 * clamp(t / 1.55, 0.0, 1.0)
        phase_s += TWO_PI_OVER_SR * s_freq
        starter = sin(phase_s) * max(0.0, s_env) * 0.24

        # Dry engine combustion chugs
        chug = 0.0
        for ct in chug_times:
            dt = t - ct
            if 0.0 <= dt < 0.22:
                ef = 44.0 + 38.0 * math.exp(-dt * 12.0)
                phase_e += TWO_PI_OVER_SR * ef
                ce = math.exp(-dt * 12.0) * (1.0 - math.exp(-dt * 65.0))
                chug += tanh((sin(phase_e) + 0.6 * sin(2.0 * phase_e) + nz[i] * 1.6) * 1.8) * ce * 0.95
        out[i] = starter + chug
    # Dying metallic tick/whir down
    add_modal_hit(out, 1.82, [(420.0, 0.28, 0.03), (1180.0, 0.16, 0.02)], gain=0.6)
    add_modal_hit(out, 1.98, [(390.0, 0.18, 0.025)], gain=0.5)
    out = apply_reverb(out, wet=0.30, room=0.76, damp=0.42, delays_ms=(26.3, 39.7, 55.1))
    return [out], dict(target_peak_db=-1.6, soft_drive=1.45, fade_in_ms=8.0, fade_out_ms=110.0)


def gen_h08_start(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 2.80
    n = int(dur * SR)
    out = zeros(n)
    nz = biquad_filter(pink_noise(n, rng), "lp", 680.0, 0.85)
    p_st = 0.0
    p_en = 0.0
    sin = math.sin
    tanh = math.tanh
    for i in range(n):
        t = i / SR
        # Brief starter motor crank (0.04 - 0.56s)
        st = 0.0
        if 0.04 < t < 0.58:
            se = math.sin(PI * (t - 0.04) / 0.54) * (0.65 + 0.35 * sin(TAU * 9.0 * t))
            p_st += TWO_PI_OVER_SR * (150.0 + 40.0 * t)
            st = (sin(p_st) + 0.3 * sin(2.0 * p_st)) * se * 0.28

        # Ignition catch surge -> strong rev -> confident steady idle in B1 garage
        eng = 0.0
        if t > 0.44:
            dt = t - 0.44
            if dt < 0.52:
                rpm_f = 38.0 + 78.0 * (dt / 0.52) ** 0.7
                gain_e = 0.65 + 0.45 * (dt / 0.52)
            elif dt < 1.28:
                u = (dt - 0.52) / 0.76
                rpm_f = 116.0 - 52.0 * (u ** 0.85)
                gain_e = 1.10 - 0.32 * u
            else:
                rpm_f = 64.0 + 2.5 * sin(TAU * 3.1 * dt)
                gain_e = 0.78
            p_en += TWO_PI_OVER_SR * rpm_f
            cyl = (
                sin(p_en)
                + 0.65 * sin(2.0 * p_en + 0.3)
                + 0.40 * sin(3.0 * p_en + 0.8)
                + 0.22 * sin(4.0 * p_en)
            )
            pulse = 0.65 + 0.35 * max(0.0, sin(p_en))
            eng = tanh((cyl * 0.65 + nz[i] * 1.45 * pulse) * 1.65) * gain_e * 0.82
        out[i] = st + eng
    # Catch thump boom at 0.48s
    add_modal_hit(out, 0.48, [(58.0, 0.8, 0.14), (112.0, 0.5, 0.09)], gain=0.9)
    out = apply_reverb(out, wet=0.34, room=0.80, damp=0.40, delays_ms=(29.1, 43.3, 59.7, 76.1))
    return [out], dict(target_peak_db=-1.2, soft_drive=1.50, fade_in_ms=6.0, fade_out_ms=220.0)


# ===========================================================================
# 6. UI (8 clips, stereo 2D)
# ===========================================================================

def gen_ui_hover(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.095
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Ultra-subtle brushed-slate / aged-brass tick
    add_modal_hit(l, 0.004, [(780.0, 0.42, 0.012), (1920.0, 0.24, 0.008)], gain=0.75, attack_ms=0.8)
    add_modal_hit(r, 0.005, [(805.0, 0.42, 0.012), (1960.0, 0.24, 0.008)], gain=0.75, attack_ms=0.8)
    add_noise_burst(l, 0.003, 0.018, rng, "bp", 3100.0, 2.0, 0.22, 0.8, 3.0, use_pink=False)
    add_noise_burst(r, 0.003, 0.018, rng, "bp", 3250.0, 2.0, 0.22, 0.8, 3.0, use_pink=False)
    return [l, r], dict(target_peak_db=-8.0, soft_drive=1.10, fade_in_ms=1.0, fade_out_ms=18.0)


def gen_ui_click(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.145
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Crisp tactile dark-brass mechanical click
    modes_l = [(280.0, 0.65, 0.022), (860.0, 0.55, 0.015), (2180.0, 0.35, 0.010)]
    modes_r = [(284.0, 0.65, 0.022), (875.0, 0.55, 0.015), (2210.0, 0.35, 0.010)]
    add_modal_hit(l, 0.004, modes_l, gain=0.9, attack_ms=0.5)
    add_modal_hit(r, 0.004, modes_r, gain=0.9, attack_ms=0.5)
    add_noise_burst(l, 0.003, 0.016, rng, "bp", 2600.0, 1.5, 0.42, 0.4, 3.6, use_pink=False)
    add_noise_burst(r, 0.003, 0.016, rng, "bp", 2720.0, 1.5, 0.42, 0.4, 3.6, use_pink=False)
    return [l, r], dict(target_peak_db=-4.8, soft_drive=1.15, fade_in_ms=1.0, fade_out_ms=22.0)


def gen_ui_confirm(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.44
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Warm aged-brass resonant dyad (D4 -> A4 gentle shimmer)
    add_modal_hit(l, 0.008, [(293.66, 0.62, 0.14), (587.33, 0.28, 0.11), (880.0, 0.15, 0.09)], gain=0.82, attack_ms=3.0)
    add_modal_hit(r, 0.010, [(294.40, 0.62, 0.14), (588.10, 0.28, 0.11), (878.8, 0.15, 0.09)], gain=0.82, attack_ms=3.0)
    add_modal_hit(l, 0.088, [(440.00, 0.56, 0.16), (880.0, 0.24, 0.13), (1318.5, 0.12, 0.10)], gain=0.85, attack_ms=3.0)
    add_modal_hit(r, 0.090, [(440.80, 0.56, 0.16), (881.2, 0.24, 0.13), (1316.0, 0.12, 0.10)], gain=0.85, attack_ms=3.0)
    l = apply_reverb(l, wet=0.20, room=0.56, damp=0.45, delays_ms=(19.3, 31.1))
    r = apply_reverb(r, wet=0.20, room=0.56, damp=0.45, delays_ms=(21.7, 33.9))
    return [l, r], dict(target_peak_db=-3.8, soft_drive=1.15, fade_in_ms=2.0, fade_out_ms=65.0)


def gen_ui_cancel(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.30
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Soft downward two-note step (F4 -> C4 muted wood/slate pluck)
    add_modal_hit(l, 0.008, [(349.23, 0.60, 0.075), (698.46, 0.18, 0.045)], gain=0.80, attack_ms=2.0)
    add_modal_hit(r, 0.010, [(349.80, 0.60, 0.075), (699.40, 0.18, 0.045)], gain=0.80, attack_ms=2.0)
    add_modal_hit(l, 0.092, [(261.63, 0.66, 0.090), (523.25, 0.18, 0.052)], gain=0.80, attack_ms=2.0)
    add_modal_hit(r, 0.094, [(262.10, 0.66, 0.090), (524.10, 0.18, 0.052)], gain=0.80, attack_ms=2.0)
    return [l, r], dict(target_peak_db=-4.2, soft_drive=1.15, fade_in_ms=2.0, fade_out_ms=45.0)


def gen_ui_objective(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 1.12
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Atmospheric D-minor mission cue: low gong swell + delicate brass/glass fifth
    add_modal_hit(l, 0.015, [(146.83, 0.55, 0.38), (220.0, 0.36, 0.34), (587.33, 0.25, 0.30)], gain=0.78, attack_ms=14.0)
    add_modal_hit(r, 0.018, [(147.20, 0.55, 0.38), (219.6, 0.36, 0.34), (588.10, 0.25, 0.30)], gain=0.78, attack_ms=14.0)
    add_modal_hit(l, 0.16, [(698.46, 0.34, 0.32), (880.0, 0.28, 0.36), (1396.9, 0.14, 0.28)], gain=0.72, attack_ms=6.0)
    add_modal_hit(r, 0.165, [(697.80, 0.34, 0.32), (881.2, 0.28, 0.36), (1395.0, 0.14, 0.28)], gain=0.72, attack_ms=6.0)
    add_noise_burst(l, 0.012, 0.22, rng, "bp", 900.0, 1.2, 0.18, 25.0, 2.0)
    add_noise_burst(r, 0.012, 0.22, rng, "bp", 960.0, 1.2, 0.18, 25.0, 2.0)
    l = apply_reverb(l, wet=0.36, room=0.76, damp=0.45, delays_ms=(29.3, 43.1, 57.7))
    r = apply_reverb(r, wet=0.36, room=0.76, damp=0.45, delays_ms=(33.7, 47.9, 61.3))
    return [l, r], dict(target_peak_db=-3.0, soft_drive=1.20, fade_in_ms=4.0, fade_out_ms=160.0)


def gen_heartbeat(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.96
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Realistic muffled tense "lub-dub" double thump
    for t0, f_hi, f_lo, dur_p, g in ((0.05, 62.0, 32.0, 0.22, 1.0), (0.31, 78.0, 38.0, 0.19, 0.78)):
        ph = 0.0
        s0 = int(t0 * SR)
        ln = int(dur_p * SR)
        for j in range(min(n - s0, ln)):
            t = j / SR
            f = f_lo + (f_hi - f_lo) * math.exp(-t * 20.0)
            ph += TWO_PI_OVER_SR * f
            env = math.sin(PI * clamp(t / dur_p, 0.0, 1.0)) ** 0.75 * math.exp(-t * 9.0)
            v = (math.sin(ph) + 0.55 * math.sin(2.0 * ph) + 0.18 * math.sin(3.0 * ph)) * env * g
            l[s0 + j] += v
            r[s0 + j] += v
    # Subtle pulsing blood-rush body noise
    add_noise_burst(l, 0.05, 0.20, rng, "lp", 180.0, 0.8, 0.35, 18.0, 2.0)
    add_noise_burst(r, 0.05, 0.20, rng, "lp", 185.0, 0.8, 0.35, 18.0, 2.0)
    add_noise_burst(l, 0.31, 0.18, rng, "lp", 210.0, 0.8, 0.28, 16.0, 2.2)
    add_noise_burst(r, 0.31, 0.18, rng, "lp", 215.0, 0.8, 0.28, 16.0, 2.2)
    return [l, r], dict(target_peak_db=-2.0, soft_drive=1.35, fade_in_ms=6.0, fade_out_ms=90.0)


def gen_sting(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 2.40
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Dramatic survival-horror discovery sting: sub drop + dissonant bowed-metal tritone swell
    ph_sub = 0.0
    for i in range(n):
        t = i / SR
        f_sub = 30.0 + 62.0 * math.exp(-t * 3.8)
        ph_sub += TWO_PI_OVER_SR * f_sub
        e_sub = min(1.0, t / 0.028) * math.exp(-t * 1.4)
        l[i] += math.sin(ph_sub) * e_sub * 0.65
        r[i] += math.sin(ph_sub + 0.06) * e_sub * 0.65
    # Dissonant metallic cluster (D3, G#3, A4, Bb4) with FM scrape
    freqs_l = [(146.83, 0.42), (207.65, 0.36), (440.0, 0.28), (466.16, 0.24), (882.0, 0.16)]
    freqs_r = [(147.60, 0.42), (206.90, 0.36), (441.5, 0.28), (464.80, 0.24), (878.0, 0.16)]
    sin = math.sin
    tanh = math.tanh
    for i in range(n):
        t = i / SR
        env = min(1.0, (t / 0.065) ** 0.7) * math.exp(-t * 1.28)
        mod = 0.9 * math.exp(-t * 2.2) * sin(TAU * 43.0 * t)
        vl = sum(a * sin(TAU * f * t + mod * 0.6) for f, a in freqs_l)
        vr = sum(a * sin(TAU * f * t - mod * 0.6) for f, a in freqs_r)
        l[i] += tanh(vl * 1.4) * env * 0.62
        r[i] += tanh(vr * 1.4) * env * 0.62
    add_noise_burst(l, 0.012, 0.42, rng, "bp", 1600.0, 1.0, 0.42, 6.0, 2.2, use_pink=False)
    add_noise_burst(r, 0.016, 0.42, rng, "bp", 1780.0, 1.0, 0.42, 6.0, 2.2, use_pink=False)
    l = apply_reverb(l, wet=0.44, room=0.84, damp=0.40, delays_ms=(33.1, 47.9, 63.7, 81.1))
    r = apply_reverb(r, wet=0.44, room=0.84, damp=0.40, delays_ms=(37.7, 51.3, 67.9, 87.3))
    return [l, r], dict(target_peak_db=-1.2, soft_drive=1.45, fade_in_ms=3.0, fade_out_ms=220.0)


def gen_ping_chime(rng: random.Random) -> Tuple[List[List[float]], dict]:
    dur = 0.56
    n = int(dur * SR)
    l = zeros(n)
    r = zeros(n)
    # Crisp co-op tactical radar/brass ping (E5 + B5 harmonic shimmer)
    add_modal_hit(l, 0.008, [(659.25, 0.72, 0.16), (1318.51, 0.34, 0.12), (1975.53, 0.18, 0.09)], gain=0.82, attack_ms=2.0)
    add_modal_hit(r, 0.012, [(660.10, 0.72, 0.16), (1319.80, 0.34, 0.12), (1973.80, 0.18, 0.09)], gain=0.82, attack_ms=2.0)
    add_modal_hit(l, 0.078, [(987.77, 0.56, 0.18), (1975.53, 0.22, 0.14)], gain=0.72, attack_ms=3.0)
    add_modal_hit(r, 0.082, [(988.90, 0.56, 0.18), (1977.00, 0.22, 0.14)], gain=0.72, attack_ms=3.0)
    l = apply_reverb(l, wet=0.26, room=0.62, damp=0.40, delays_ms=(23.3, 35.1))
    r = apply_reverb(r, wet=0.26, room=0.62, damp=0.40, delays_ms=(26.7, 38.9))
    return [l, r], dict(target_peak_db=-3.4, soft_drive=1.15, fade_in_ms=2.0, fade_out_ms=65.0)


# ===========================================================================
# Clip Registry (64 distinct WAVs)
# ===========================================================================

ClipSpec = Tuple[str, Callable[[random.Random], Tuple[List[List[float]], dict]], bool, bool, str]
# (rel_path, generator_fn, is_streaming_loop, is_3d, description)

def build_manifest() -> List[ClipSpec]:
    items: List[ClipSpec] = [
        # Ambience (8)
        ("Ambience/rain_glass.wav", gen_rain_glass, True, False, "10s stereo seamless loop — window-muffled rain + glass droplet taps"),
        ("Ambience/rain_storm.wav", gen_rain_storm, True, False, "10s stereo seamless loop — heavy balcony monsoon downpour + wind gusts"),
        ("Ambience/thunder.wav", gen_thunder, False, False, "6s stereo one-shot — distant lightning crack + rolling river-valley echo"),
        ("Ambience/hum_fluorescent.wav", gen_hum_fluorescent, True, False, "6s stereo seamless loop — 100 Hz (50 Hz VN mains) ballast hum + tube flicker"),
        ("Ambience/blackout_drone.wav", gen_blackout_drone, True, False, "10s stereo seamless loop — eerie sub-bass beating + dissonant dark ambient pad"),
        ("Ambience/b1_drip.wav", gen_b1_drip, False, True, "1.6s mono one-shot — Minnaert bubble plink + cavernous B1 concrete reverb"),
        ("Ambience/menu_rain_drone.wav", gen_menu_rain_drone, True, False, "12s stereo seamless loop — rainy balcony bed + D-minor add9 dark cello pad"),
        ("Ambience/distant_city_siren.wav", gen_distant_city_siren, True, False, "10s stereo seamless loop — faint Doppler-muffled VN emergency siren behind rain"),
    ]

    # Footsteps (18)
    for surface, fn, desc in [
        ("wood", _footstep_wood, "apartment parquet/wood plank"),
        ("tile", _footstep_tile, "hallway porcelain/gach bong tile"),
        ("terrazzo", _footstep_terrazzo, "balcony dense wet terrazzo stone"),
        ("concrete", _footstep_concrete, "B1 garage dusty concrete + grit"),
        ("puddle", _footstep_puddle, "wet puddle splash + bubble droplets"),
        ("metal", _footstep_metal, "stairwell iron grating + rattle"),
    ]:
        for idx in range(3):
            items.append((
                f"Footsteps/footstep_{surface}_{idx + 1:02d}.wav",
                (lambda r, _fn=fn, _i=idx: _fn(_i, r)),
                False,
                True,
                f"mono footstep variant {idx + 1} — {desc}",
            ))

    # Combat (14)
    items.extend([
        ("Combat/melee_swing.wav", gen_melee_swing, False, True, "mono weapon swing whoosh"),
        ("Combat/melee_hit_flesh.wav", gen_melee_hit_flesh, False, True, "mono visceral thud + wet crunch impact"),
        ("Combat/melee_clang_metal.wav", gen_melee_clang_metal, False, True, "mono metallic skillet/crowbar clang"),
        ("Combat/melee_hit_wood.wav", gen_melee_hit_wood, False, True, "mono blunt wooden impact"),
        ("Combat/melee_break.wav", gen_melee_break, False, True, "mono handle snap + splinter clatter"),
        ("Combat/can_throw.wav", gen_can_throw, False, True, "mono light toss air zip + aluminum flick"),
        ("Combat/can_bounce_01.wav", lambda r: _can_bounce(0, r), False, True, "mono empty beer can bounce variant 1"),
        ("Combat/can_bounce_02.wav", lambda r: _can_bounce(1, r), False, True, "mono empty beer can skitter bounce variant 2"),
        ("Combat/pccc_spray.wav", gen_pccc_spray, False, True, "mono fire extinguisher valve + pressurized blast"),
        ("Combat/flashlight_click.wav", gen_flashlight_click, False, True, "mono dual-stage tactile thumb switch click"),
        ("Combat/pickup.wav", gen_pickup, False, True, "mono rustle + muted confirmation tap"),
        ("Combat/heal.wav", gen_heal, False, True, "mono medkit latch, zipper, gauze wraps, soft swell"),
        ("Combat/drink.wav", gen_drink, False, True, "mono bottle cap pop + 3 water gulps"),
        ("Combat/battery_swap.wav", gen_battery_swap, False, True, "mono battery cover slide, AA spring snaps, capacitor whine"),
    ])

    # Zombies (7)
    items.extend([
        ("Zombies/zombie_groan_01.wav", gen_zombie_groan_01, False, True, "mono formant/fry undead groan variant 1"),
        ("Zombies/zombie_groan_02.wav", gen_zombie_groan_02, False, True, "mono deeper guttural undead moan variant 2"),
        ("Zombies/zombie_alert.wav", gen_zombie_alert, False, True, "mono startled gasp-intake + rising snarl"),
        ("Zombies/zombie_chase.wav", gen_zombie_chase, False, True, "mono aggressive tearing shriek-roar"),
        ("Zombies/zombie_attack.wav", gen_zombie_attack, False, True, "mono lunging bark + jaw-snap swipe"),
        ("Zombies/zombie_stagger.wav", gen_zombie_stagger, False, True, "mono choked impact recoil grunt-cough"),
        ("Zombies/zombie_death.wav", gen_zombie_death, False, True, "mono decaying rattle + concrete collapse thud"),
    ])

    # Story (9)
    items.extend([
        ("Story/door_iron_creak.wav", gen_door_iron_creak, False, True, "mono stairwell iron latch + stick-slip rusted creak"),
        ("Story/breaker_pop.wav", gen_breaker_pop, False, True, "mono electrical short arc + spring breaker clack + power drop"),
        ("Story/peephole_latch.wav", gen_peephole_latch, False, True, "mono brass door peephole pivot + flick"),
        ("Story/basau_knock.wav", gen_basau_knock, False, True, "mono urgent 3+1 apartment wooden door knock"),
        ("Story/alarm_siren.wav", gen_alarm_siren, False, True, "mono echoing VN motorbike piezo anti-theft alarm"),
        ("Story/padlock_pry.wav", gen_padlock_pry, False, True, "mono crowbar scrape, tension groan, shackle snap, clink"),
        ("Story/siphon_glug.wav", gen_siphon_glug, False, True, "mono rising petrol bubble glugs + 5L plastic jug resonance"),
        ("Story/h08_sputter.wav", gen_h08_sputter, False, True, "mono weak starter crank + dry-tank misfires"),
        ("Story/h08_start.wav", gen_h08_start, False, True, "mono starter crank + ignition roar + B1 garage idle"),
    ])

    # UI (8)
    items.extend([
        ("UI/ui_hover.wav", gen_ui_hover, False, False, "stereo subtle dark-slate micro-tick"),
        ("UI/ui_click.wav", gen_ui_click, False, False, "stereo crisp tactile dark-brass click"),
        ("UI/ui_confirm.wav", gen_ui_confirm, False, False, "stereo warm aged-brass D4->A4 confirmation"),
        ("UI/ui_cancel.wav", gen_ui_cancel, False, False, "stereo muted downward F4->C4 cancel step"),
        ("UI/ui_objective.wav", gen_ui_objective, False, False, "stereo D-minor atmospheric mission cue"),
        ("UI/heartbeat.wav", gen_heartbeat, False, False, "stereo tense lub-dub heartbeat"),
        ("UI/sting.wav", gen_sting, False, False, "stereo dissonant horror discovery sting + sub drop"),
        ("UI/ping_chime.wav", gen_ping_chime, False, False, "stereo co-op tactical radar/brass ping"),
    ])

    assert len(items) == 64, f"Expected 64 clips, got {len(items)}"
    return items


# ===========================================================================
# Unity .meta generation (deterministic, collision-free across ALL Assets/)
# ===========================================================================

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


def collect_existing_guids(exclude_paths: Set[Path]) -> Set[str]:
    guids: Set[str] = set()
    for meta in ASSETS_ROOT.rglob("*.meta"):
        if meta.resolve() in exclude_paths:
            continue
        text = meta.read_text(encoding="utf-8", errors="ignore")
        m = GUID_RE.search(text)
        if m:
            guids.add(m.group(1))
    return guids


def deterministic_guid(asset_rel_posix: str, used: Set[str]) -> str:
    salt = 0
    while True:
        key = f"vcl-guid-v1:{asset_rel_posix}" if salt == 0 else f"vcl-guid-v1:{asset_rel_posix}#{salt}"
        g = hashlib.sha256(key.encode("utf-8")).hexdigest()[:32]
        if g not in used:
            used.add(g)
            return g
        salt += 1


def folder_meta_yaml(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def text_meta_yaml(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "TextScriptImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def wav_meta_yaml(guid: str, is_streaming_loop: bool, is_3d: bool) -> str:
    load_type = 2 if is_streaming_loop else 0
    preload = 0 if is_streaming_loop else 1
    load_bg = 1 if is_streaming_loop else 0
    flag_3d = 1 if is_3d else 0
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "AudioImporter:\n"
        "  externalObjects: {}\n"
        "  serializedVersion: 8\n"
        "  defaultSettings:\n"
        "    serializedVersion: 2\n"
        f"    loadType: {load_type}\n"
        "    sampleRateSetting: 0\n"
        "    sampleRateOverride: 44100\n"
        "    compressionFormat: 1\n"
        "    quality: 1\n"
        "    conversionMode: 0\n"
        f"    preloadAudioData: {preload}\n"
        "  platformSettingOverrides: {}\n"
        "  forceToMono: 0\n"
        "  normalize: 1\n"
        f"  loadInBackground: {load_bg}\n"
        "  ambisonic: 0\n"
        f"  3D: {flag_3d}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def write_licenses_md(manifest: Sequence[ClipSpec]) -> None:
    lines = [
        "# Audio Asset Provenance & Licenses — Vùng Cách Ly",
        "",
        "## Newly Generated Vertical Slice Audio Library (64 WAV files)",
        "",
        "- **Author / Source:** 100% original procedural synthesis generated locally by `Tools/generate_unity_audio.py` (pure Python 3.12 standard library).",
        "- **Third-Party Samples:** **None.** Zero copyrighted recordings, external sound libraries, or downloaded samples are used.",
        "- **License:** Project-owned original work (free for commercial and non-commercial distribution inside *Vùng Cách Ly*).",
        "- **Technical Format:** 44,100 Hz, 16-bit signed PCM WAV (`compressionFormat: 1` Vorbis in Unity import settings, `loadType: 2` Streaming + `loadInBackground: 1` for long stereo loops `>3s` in `Ambience/`, `loadType: 0` DecompressOnLoad + `preloadAudioData: 1` for one-shots/SFX/UI).",
        "- **Determinism:** Every clip uses a deterministic SHA-256-derived PRNG seed; re-running `python3 Tools/generate_unity_audio.py` reproduces identical byte-for-byte WAVs and `.meta` files.",
        "",
        "| Path | Channels | Mode | Synthesis Notes |",
        "|---|---|---|---|",
    ]
    for rel, _, is_loop, is_3d, desc in manifest:
        ch = "Mono" if is_3d else "Stereo"
        mode = "Stream Loop" if is_loop else "Decompress One-Shot"
        lines.append(f"| `Assets/VungCachLy/Audio/{rel}` | {ch} | {mode} | {desc} |")

    lines.extend([
        "",
        "## Preserved Pre-Existing Apartment 0603 Clips (9 WAV files — unmodified)",
        "",
        "The following legacy mono 22,050 Hz 16-bit PCM clips pre-existed in the repository and are preserved byte-for-byte alongside their original `.meta` files (referenced by `Assets/VungCachLy/Editor/VCLHomeFurnishings.cs`):",
        "",
        "| Path | Preserved? | Notes |",
        "|---|---|---|",
        "| `Assets/VungCachLy/Audio/Home/Chime.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Drawer.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Fan.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Flush.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Fridge.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Latch.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Switch.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Tap.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "| `Assets/VungCachLy/Audio/Home/Water.wav` | Yes (byte-identical) | Pre-existing repo asset |",
        "",
    ])
    (AUDIO_ROOT / "LICENSES.md").write_text("\n".join(lines), encoding="utf-8")


# ===========================================================================
# Main entry point
# ===========================================================================

def main() -> int:
    t0 = time.perf_counter()
    manifest = build_manifest()
    folders = ["Ambience", "Footsteps", "Combat", "Zombies", "Story", "UI"]

    # Determine which .meta files we own so reruns are idempotent & self-consistent
    owned_metas: Set[Path] = {(AUDIO_ROOT / f"{folder}.meta").resolve() for folder in folders}
    owned_metas.add((AUDIO_ROOT / "LICENSES.md.meta").resolve())
    for rel, _, _, _, _ in manifest:
        owned_metas.add((AUDIO_ROOT / f"{rel}.meta").resolve())

    used_guids = collect_existing_guids(exclude_paths=owned_metas)

    # Create folders & folder .meta files
    for folder in folders:
        (AUDIO_ROOT / folder).mkdir(parents=True, exist_ok=True)
        rel_posix = f"Assets/VungCachLy/Audio/{folder}"
        g = deterministic_guid(rel_posix, used_guids)
        (AUDIO_ROOT / f"{folder}.meta").write_text(folder_meta_yaml(g), encoding="utf-8")

    # Synthesize all 64 WAV clips
    hashes: Dict[str, str] = {}
    for idx, (rel, gen_fn, is_loop, is_3d, _) in enumerate(manifest, start=1):
        rng = random.Random(seed_for(rel))
        channels, master_kw = gen_fn(rng)
        mastered = finalize_channels(channels, **master_kw)
        out_path = AUDIO_ROOT / rel
        write_wav_pcm16(out_path, mastered)

        # Deterministic AudioImporter .meta
        g = deterministic_guid(f"Assets/VungCachLy/Audio/{rel}", used_guids)
        (AUDIO_ROOT / f"{rel}.meta").write_text(wav_meta_yaml(g, is_loop, is_3d), encoding="utf-8")

        digest = hashlib.sha256(out_path.read_bytes()).hexdigest()
        if digest in hashes:
            raise RuntimeError(f"Duplicate WAV hash detected: {rel} == {hashes[digest]}")
        hashes[digest] = rel
        if idx % 16 == 0 or idx == len(manifest):
            print(f"[{idx:2d}/{len(manifest)}] Generated {rel} ({out_path.stat().st_size} bytes)")

    # Generate LICENSES.md + .meta
    write_licenses_md(manifest)
    lic_guid = deterministic_guid("Assets/VungCachLy/Audio/LICENSES.md", used_guids)
    (AUDIO_ROOT / "LICENSES.md.meta").write_text(text_meta_yaml(lic_guid), encoding="utf-8")

    elapsed = time.perf_counter() - t0
    print(f"Done: {len(manifest)} unique WAVs + {len(folders)} folder metas + LICENSES.md in {elapsed:.1f}s")
    return 0


if __name__ == "__main__":
    sys.exit(main())
