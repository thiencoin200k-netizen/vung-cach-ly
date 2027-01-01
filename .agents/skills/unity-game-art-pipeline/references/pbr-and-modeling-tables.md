# PBR, Modeling, glTF 2.0 & Unity 6 URP Reference Tables

Authoritative numerical reference compiled from primary documentation:
- Adobe Substance 3D — *The PBR Guide Part 2*: https://www.adobe.com/learn/substance-3d-designer/web/the-pbr-guide-part-2
- Polycount Wiki — *Normal Map Modeling*, *Texture Baking*, *Face Weighted Normals*, *Edge Padding*, *Modular Environments*, *Units*, *MultiTexture*: https://wiki.polycount.com/wiki/Normal_Map_Modeling | https://wiki.polycount.com/wiki/Modular_environments
- Khronos Group — *Physically Based Rendering in glTF*: https://www.khronos.org/gltf/pbr/
- Unity 6 URP Docs — *Lit Shader*, *Channel-Packed Texture*, *Reflection Probes*: https://docs.unity3d.com/6000.2/Documentation/Manual/urp/lit-shader.html | https://docs.unity3d.com/6000.1/Documentation/Manual/urp/lighting/reflection-probes.html
- 80 Level — *Texturing A Realistic Rusted Stove*: https://80.lv/articles/how-to-texture-an-authentic-old-stove-with-substance-3d-painter

## 1. Adobe PBR Metallic/Roughness Value Ranges

| Property / Material Class | Linear Range | sRGB (0–255) Range | Key Rules |
| --- | --- | --- | --- |
| Dielectric Albedo (Base Color) | ~0.009–0.028 min to 0.875 max | **30–50** min (30 tolerant, 50 strict) to **240** max | Never `#000` black or `#FFF` white; no baked light/macro AO. |
| Common Dielectric F0 | **0.02–0.05** (default **0.04**) | **40–75** | Hardcoded to 4% in standard Metal/Roughness; `specularLevel` maps `0.0–0.08` linear to `0.0–1.0`. |
| Dielectric F0 (Liquids / Gems) | Liquids **0.02–0.04**; Gems **0.05–0.17** | — | Exceptions requiring override. |
| Raw Metal Reflectance (Base Color) | **0.70–1.00** (70–100%) | **180–255** | Lower reflectance when covered by dirt or oxidation. |
| Metallic Map | **0.0** (dielectric) / **1.0** (raw metal) | **0** / **235–255** | Paint & rust = **0.0**. If gray `< 235 sRGB`, lower Base Color to avoid white edge fringe. |
| Roughness Map | **0.0** (mirror) to **1.0** (matte) | **0–255** (linear) | Conserves energy via GGX BRDF; invert (`1 - roughness`) for Unity Smoothness. |

- **AO rule:** Attenuates diffuse ambient/environment light only; never occlude specular reflections.
- **Height vs. Normal:** Blur Height map slightly for macro silhouette displacement; keep high-frequency surface detail in tangent-space Normal map.

## 2. UV Edge Padding & Gutter Widths (Polycount)

| Resolution | Min Edge Padding | Min Gutter Width (2×) |
| --- | --- | --- |
| 256 × 256 | 2 px | 4 px |
| 512 × 512 | 4 px | 8 px |
| 1024 × 1024 | **8 px** | **16 px** |
| 2048 × 2048 | **16 px** | **32 px** |

- Neutral flat tangent-space normal color: **`(128, 128, 255)`** (never `(127, 127, 255)`).
- Texel density targets: **10.24 px/cm** (FPS/weapons/hero close-up), **5.12 px/cm** (mid-ground props & room interiors), **2.56 px/cm** (distant exterior facades).

## 3. Channel Packing Comparison (glTF 2.0 ORM vs. Unity 6 URP Mask Map)

| Channel | Khronos glTF 2.0 (`occlusionTexture` + `metallicRoughnessTexture`) | Unity 6 URP Lit Packed Texture (`sRGB` OFF) |
| --- | --- | --- |
| **R** | Ambient Occlusion (`0–1`) | **Metallic** (`0–1`) |
| **G** | **Roughness** (`0–1`) | **Occlusion** (`0–1`) |
| **B** | **Metallic** (`0–1`) | Unused |
| **A** | Unused | **Smoothness** (`1 − Roughness`, `0–1`) |

## 4. Notable Khronos glTF 2.0 PBR Extensions
- `KHR_materials_clearcoat`: car paint, wet varnished wood, coated plastic.
- `KHR_materials_transmission` + `KHR_materials_volume`: rain glass, water puddles, bottles (`ior` default `1.5`).
- `KHR_materials_sheen`: cotton shirts, curtains, upholstered sofa fabric.
- `KHR_materials_anisotropy`: brushed stainless steel (sink, kettle, mop shaft).
- `KHR_materials_iridescence`: thin oil film on Basement B1 puddles.
- `KHR_materials_emissive_strength`: HDR neon/screen/EXIT sign glow (tune carefully with ACES bloom).

## 5. Unity 6 URP Reflection Probe Rules
- Evaluated **per pixel** in URP (indirect draw calls require **Forward+**).
- Max **2 probes** blend per GameObject, prioritized by: (1) highest `Importance`, (2) smallest `Box Size`, (3) largest overlap area.
- **Box Projection** must be enabled in **both the URP Asset and each Reflection Probe Inspector**.
- Boxes are strictly world-axis-aligned (`X, Y, Z`); multi-segment angled corridors need stepped probes.
- `Blend Distance` is measured inward from each face: if `Blend Distance > 0.5 × box width`, the probe **never reaches 100%** inside the volume (remaining weight falls back to skybox cubemap).
- Realtime `Time Slicing`: `All Faces At Once` (9 frames), `Individual Faces` (14 frames), `No Time Slicing` (1 frame).
