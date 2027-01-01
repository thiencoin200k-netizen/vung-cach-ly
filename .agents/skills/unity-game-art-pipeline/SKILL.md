---
name: unity-game-art-pipeline
description: >-
  Guides creation and visual QA of physically accurate characters, props, PBR textures,
  and cohesive environments for Unity 6 URP using Blender 4.0.2 headless and glTF 2.0.
  Use when creating, remodeling, texturing, baking, optimizing, lighting, or reviewing
  3D models, characters, weapons, or environment art assets in Vùng Cách Ly.
---

# Unity Game Art Pipeline (Blender 4.0.2 → glTF 2.0 → Unity 6 URP)

Follow this workflow whenever creating, upgrading, or auditing 3D assets, characters, PBR materials, or environment lighting. Load [pbr-and-modeling-tables.md](./references/pbr-and-modeling-tables.md) whenever you need exact numerical ranges, UV padding values, glTF extensions, or URP configuration details.

## Phase 1 — Blender 4.0.2 Environment & Rig Contract Setup
1. Verify Blender is installed (`blender --version`); on Ubuntu 24.04 cloud VMs install via `sudo apt-get update && sudo apt-get install -y blender` if missing.
2. Build **brand-new character scenes from scratch** via headless Python scripts (`blender --background --python <script.py>`) and save clean `.blend` masters in `SourceArt/`. Do **not** inherit or modify the retired `SourceArt/IT-Survivor-Locomotion.blend`.
3. Define a fresh humanoid `Armature` matching Unity contracts:
   - Forward facing Unity `+Z` (applying glTF export convention), scale `1 unit = 1 m`.
   - Required bone names: `Hips`, `Thigh.L`, `Thigh.R`, `Shin.L`, `Shin.R` (each with foot/ankle child bone), `UpperArm.L`, `UpperArm.R`, `Forearm.L`, `Forearm.R`, `Hand.L`, `Hand.R`.
   - Required animation clip names: full-body `Idle`, `Walk`, `Run`, `Jump` (+ `Crouch`/`Action`, >= 6 clips for Thiên/Mỹ); FPS arms `FP_Idle`, `FP_Walk`, `FP_Run`, `FP_Hold`, `FP_Push`; infected (`tụi nhiễm bệnh`) `Idle`, `Shamble`, `Chase`, `Attack`, `Stagger`, `Down`.
   - Required renderer names: lower-body visibility tags (`trousers`, `boot`, `sole`) for FPS leg view, and Thiên's `SM_Face` + `Glasses • bridge` for `VCLControllerChecks.cs`.

## Phase 2 — Modeling & Topology (Brand-New Characters & Hard-Surface)
1. **Proportions & silhouette first:** Block out real-world dimensions in meters and verify from front, side, 3/4, and back angles before adding micro-detail.
   - Anatomical ratios: **~7.5 heads** for Thiên (`1.77 m`), **~7.0 heads** for Mỹ (`1.53 m`), `1.62–1.78 m` for civilian archetypes (`Bà Sáu`, `tụi nhiễm bệnh`).
2. **Characters (built fresh in Blender `bpy`):**
   - Author manifold quad-based body & face geometry using `Subdivision Surface` and sculpted facial planes (brow ridge, eye sockets, nose bridge, cheekbones, jaw, lips, ears) — **never** bare stacked primitives.
   - Build clean edge loops around deforming joints (shoulders, elbows, wrists, hips, knees, ankles, neck) with balanced automatic/painted vertex weights onto the fresh humanoid `Armature`.
   - Model separated layered garments with `Solidify` thickness plus sculpted cloth folds/creases, collar/cuff rims, seams, zippers, and accessories (glasses frame, shoes with treaded sole).
   - Construct structured hair volume/layered strands (hair cards or sculpted layered locks) matching approved concept silhouettes. Zero non-manifold holes on visible angles.
3. **Hard-surface props & architecture:**
   - Apply `Bevel` (1–2 segments, slightly wider than real life for distant highlight readability) plus `Weighted Normal` modifier (`Face-Weighted Normals`) for crisp flat panels.
   - Apply the `45°` rule: mark sharp edges `> 45°` and place UV seams on every sharp edge.
4. **Triangulation & mirroring:** Triangulate before baking with symmetric quad diagonals; keep full welded mesh during baking and offset mirrored UV islands by `+1.0 U`.

## Phase 3 — UVs, Texel Density & PBR Texture Layering
1. Unwrap with consistent texel density (`10.24 px/cm` FPS/hero/weapons, `5.12 px/cm` mid-ground props, `2.56 px/cm` distant architecture) and minimum gutter width (`16 px` @ 1K, `32 px` @ 2K).
2. Bake from high-poly in **Blender Cycles**: tangent-space Normal map with neutral background `(128, 128, 255)`, linear non-color Ambient Occlusion, and Curvature/Roughness masks.
3. Build materials using the **6-layer realism stack** (honoring the Chapter 1 Timeline Decay rule — modern/clean Day 1–2 surfaces, localized fresh disturbance):
   1. Base material calibrated to Adobe PBR sRGB/F0 ranges (per ID mask).
   2. Macro color & roughness breakup (noise/grunge variation — never flat uniform roughness).
   3. Curvature edge highlights/wear at high-contact handles, door edges, and corners.
   4. Localized chipped paint/scratches with paired Height/Normal edge rim.
   5. Crevice AO & grime with **glossy vs. matte roughness contrast** (wet grease/oil vs. matte dust).
   6. Story decals/Vietnamese signage integrated with subtle wear so labels do not float overly clean.
4. Pack textures for Unity 6 URP when authoring custom assets (`R=Metallic, G=AO, B=0, A=Smoothness = 1 - Roughness`, `sRGB` **OFF**), or export standard glTF 2.0 `ORM` (`R=AO, G=Roughness, B=Metallic`) when exporting directly to glTFast.

## Phase 4 — glTF 2.0 Export & Unity 6 URP Integration
1. Export GLBs from Blender (`bpy.ops.export_scene.gltf`) with: Y-up enabled, tangents/normals exported, modifiers applied, animations baked cleanly, embedded PNG textures, zero external URIs.
2. Convert coordinates strictly using project convention (`glTF (gx, gy, gz) = (-ux, uy, uz)`).
3. In Unity 6 URP (`VCLTextureImporter.cs`, `VCLHomeVisualUpgrade.cs`):
   - Wire `_OcclusionMap`, disable unused Lit shader keywords to preserve SRP Batcher compatibility.
   - Configure **Box-Projected Reflection Probes** aligned per room/corridor (`Blend Distance <= 0.5 × min box dimension`).
   - Balance chiaroscuro lighting (60–70% moody shadow values, 30% motivated light pools) with ACES tonemapping (`SampleSceneProfile.asset`).

## Phase 5 — Verification & Visual QA Gate
1. Run `python3 Tools/generate_unity_metas.py` to generate valid `.meta` files for every new/updated asset.
2. Run E2E checks:
   - `python3 Tools/VCLE2E/run_e2e.py` (confirm `glb.integrity`, `char.*` rig/clip/height checks, spatial bounds, shaders, and zero regressions).
   - `dotnet run --project Tools/VCLCompileCheck/VCLCompileCheck.csproj --nologo`.
3. Capture multi-angle renders (front, 3/4, side, back, close-up face/material shot) via Blender Cycles/EEVEE and inspect silhouettes, joint deformations, UV seams, specular edge response, and texel density consistency before reporting done.
