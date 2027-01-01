# Vùng Cách Ly — Bundled OFL Vietnamese Fonts

All fonts in this directory are genuine, unmodified TrueType binaries downloaded from the official `google/fonts` GitHub repository (`https://github.com/google/fonts`), licensed under the **SIL Open Font License, Version 1.1** (see `OFL.txt`, `BeVietnamPro-OFL.txt`, and `BarlowCondensed-OFL.txt`).

## Families & Weights

| File | Family (`nameID 1` / `16`) | Weight (`OS/2`) | Bytes | Codepoints | VN Diacritics | Source URL |
|---|---|---:|---:|---:|---:|---|
| `BeVietnamPro-Regular.ttf` | `Be Vietnam Pro` | 400 | 132,948 | 459 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/bevietnampro/BeVietnamPro-Regular.ttf` |
| `BeVietnamPro-Medium.ttf` | `Be Vietnam Pro Medium` / `Be Vietnam Pro` | 500 | 135,980 | 459 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/bevietnampro/BeVietnamPro-Medium.ttf` |
| `BeVietnamPro-SemiBold.ttf` | `Be Vietnam Pro SemiBold` / `Be Vietnam Pro` | 600 | 136,736 | 459 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/bevietnampro/BeVietnamPro-SemiBold.ttf` |
| `BeVietnamPro-Bold.ttf` | `Be Vietnam Pro` (Bold) | 700 | 140,300 | 459 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/bevietnampro/BeVietnamPro-Bold.ttf` |
| `BarlowCondensed-Regular.ttf` | `Barlow Condensed` | 400 | 102,480 | 525 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/barlowcondensed/BarlowCondensed-Regular.ttf` |
| `BarlowCondensed-SemiBold.ttf` | `Barlow Condensed SemiBold` / `Barlow Condensed` | 600 | 109,428 | 525 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/barlowcondensed/BarlowCondensed-SemiBold.ttf` |
| `BarlowCondensed-Bold.ttf` | `Barlow Condensed` (Bold) | 700 | 109,912 | 525 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/barlowcondensed/BarlowCondensed-Bold.ttf` |
| `BarlowCondensed-ExtraBold.ttf` | `Barlow Condensed ExtraBold` / `Barlow Condensed` | 800 | 110,296 | 525 | **134/134** | `https://raw.githubusercontent.com/google/fonts/main/ofl/barlowcondensed/BarlowCondensed-ExtraBold.ttf` |

### Intended Role
- **Barlow Condensed** (`Regular`, `SemiBold`, `Bold`, `ExtraBold`): Titles, logo lockups, headers, enamel floor plaques, numeric HUD readouts.
- **Be Vietnam Pro** (`Regular`, `Medium`, `SemiBold`, `Bold`): Body copy, HUD labels, interaction prompts, subtitles, journal entries, settings UI.

## Critical Glyph Coverage Caveats
- **Vietnamese precomposed diacritics:** **134/134** verified present in all 8 files (`àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ` and uppercase equivalents), plus `• — – · › » … “ ” ×`.
- **Missing arrow & UI symbols in BOTH OFL families:** Neither `Be Vietnam Pro` nor `Barlow Condensed` includes **`→` (`U+2192`)**, `←` (`U+2190`), `↑` (`U+2191`), `↓` (`U+2193`), `↗`, `▸`, `►`, `▶`, `✓`, `✕`, `■`, `●`, `○`, `◆`, `◇`, `★`.
- **Missing Vietnamese Dong sign in Barlow Condensed:** **`₫` (`U+20AB`)** is present in `Be Vietnam Pro` (all 4 weights) but **absent in `Barlow Condensed`** (all 4 weights).

### Required Fallback Strategy
1. **`Assets/VungCachLy/Resources/VCLMenuFont.ttf` is intentionally preserved byte-for-byte** (SHA-256 `8134dbcd09e7b123c9a7f229d49cffbcb01352cc72ea5e1076b65d0dca9f73cd`) as the legacy symbol/arrow fallback font (`→ ← ↑ ↓ ↗ ► ■ ● ○ ₫` mapped across 3,996 glyphs).
2. For UI widgets/buttons rendered directly with `BeVietnamPro` or `BarlowCondensed` without a fallback font table, use `›` / `»` OR display the bundled sprite **`Assets/VungCachLy/Textures/UI/icon_hud_arrow_right.png`**.

## Licenses
- `BeVietnamPro-OFL.txt`: Copyright 2021 The Be Vietnam Pro Project Authors (`https://github.com/bettergui/BeVietnamPro`) — SIL Open Font License v1.1.
- `BarlowCondensed-OFL.txt`: Copyright 2017 The Barlow Project Authors (`https://github.com/jpt/barlow`) — SIL Open Font License v1.1.
- `OFL.txt`: Combined verbatim copy of both licenses.
