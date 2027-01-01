#!/usr/bin/env node
/**
 * Build Assets/VungCachLy/Art/Chapter1-BasementB1.glb directly for Unity 6 (glTFast 6.21.0).
 *
 * Milestone M3 upgrades:
 *   1. Room 0405 shifted cleanly inside Floor 4 South Wing:
 *      Unity X[-6.42, -0.10], Z[0.14, 4.62], zero Y=10.30 connector z-fighting,
 *      porcelain inlay Y[10.304, 10.318] + metal threshold, ceiling Y[13.03, 13.12],
 *      framed east window opening, separated mop, articulated slumped resident ("chú").
 *   2. B1_StairEntry directly under Stair A F1:
 *      Unity X[-8.28, -6.08], Z[-6.70, -1.90], 18 concrete steps descending flush from
 *      Y=-0.02 to Y=-3.40, steel handrails, bottom vestibule opening east + emerald EXIT sign.
 *   3. B1_ExitRamp anchored flush at Y=-3.40 (zero lip), extending East past X=24.09/25.50
 *      along Z[-8.50, -3.50] to exterior rain apron X[25.60, 32.0], Y[-0.25, -0.10].
 *      Retaining walls <= -0.25 under building/base, +1.05m parapets strictly outside X>=25.60.
 *      Floor guide arrows from (14.6, -2.0) into ramp mouth.
 *   4. B1_Sedan1 shifted to ux=-1.6 (clear of I08/I07); B1_Sedan4 shifted to (-10.8, -8.5).
 *      All 4 sedans & 4 VN scooters upgraded to high-craft silhouettes (exact bike coords kept!).
 *   5. B1_GeneratorRoom upgraded with concrete plinth, 3 ribbed 200L diesel drums, wall breaker
 *      panel + conduits, coiled power cables, overhead cable tray, oil drip tray & grime decals,
 *      ventilation louver grille.
 *   6. KHR_materials_emissive_strength removed (emissiveFactor clamped [0,1]) for 0 glTFast warnings.
 *      Unique node/mesh names (_matN suffix when multi-material).
 *      Chapter1-BasementB1.glb.meta GUID preserved untouched.
 *
 * Coordinate convention: Unity left-handed (ux, uy, uz) -> glTF right-handed (-ux, uy, uz).
 * All PlaneGeometry UVs flip v -> 1 - v for glTF top-left origin.
 */
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath, pathToFileURL } from 'node:url';

const NM = process.env.THREE_NM || path.resolve(path.dirname(fileURLToPath(import.meta.url)), 'node_modules');
const loadMod = (rel) => import(pathToFileURL(path.join(NM, rel)).href);
const THREE = await loadMod('three/build/three.module.js');
const { RoundedBoxGeometry } = await loadMod('three/examples/jsm/geometries/RoundedBoxGeometry.js');
const { mergeGeometries } = await loadMod('three/examples/jsm/utils/BufferGeometryUtils.js');

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const ROOT = path.resolve(__dirname, '..');
const TEX_DIR = path.join(ROOT, 'Assets/VungCachLy/Textures/PBR');
const CACHE_DIR = path.join(ROOT, 'Tools/.cache');
const GLB_CACHE_DIR = path.join(CACHE_DIR, 'glb');
const HERO_CACHE_NAMES = new Set(['WoodFloor', 'PlasterWall', 'WalnutWood', 'ConcreteRain', 'QuartzCounter', 'BrushedMetal']);
const OUT_GLB = path.join(ROOT, 'Assets/VungCachLy/Art/Chapter1-BasementB1.glb');
const OUT_META = OUT_GLB + '.meta';

const u2g = (ux, uy, uz) => [-ux, uy, uz];
const F4 = 10.30;   // Floor 4 structural slab top in Hien-Nam-Optimized.glb
const F4I = 10.318; // Room 0405 porcelain tile inlay top (+18mm above F4 -> zero z-fighting)
const FB = -3.40;   // Basement B1 floor surface in Unity
const B_H = 3.15;   // Basement ceiling clear height

class GLBBuilder {
  constructor() {
    this.chunks = [];
    this.byteLen = 0;
    this.bufferViews = [];
    this.accessors = [];
    this.images = [];
    this.textures = [];
    this.samplers = [{ magFilter: 9729, minFilter: 9987, wrapS: 10497, wrapT: 10497 }];
    this.materials = [];
    this.meshes = [];
    this.nodes = [];
    this.imgCache = new Map();
    this.texCache = new Map();
    this.matCache = new Map();
    this.batches = new Map();
  }
  _pad4() {
    const rem = this.byteLen & 3;
    if (rem) {
      const pad = 4 - rem;
      this.chunks.push(Buffer.alloc(pad));
      this.byteLen += pad;
    }
  }
  _addView(buf, target) {
    this._pad4();
    const view = { buffer: 0, byteOffset: this.byteLen, byteLength: buf.length };
    if (target) view.target = target;
    this.bufferViews.push(view);
    this.chunks.push(buf);
    this.byteLen += buf.length;
    return this.bufferViews.length - 1;
  }
  _pngTex(filePath, clamp = false) {
    const key = filePath + (clamp ? '|C' : '|R');
    if (this.texCache.has(key)) return this.texCache.get(key);
    let imgIdx = this.imgCache.get(filePath);
    if (imgIdx === undefined) {
      const buf = fs.readFileSync(filePath);
      const bv = this._addView(buf);
      imgIdx = this.images.length;
      this.images.push({ bufferView: bv, mimeType: 'image/png', name: path.basename(filePath, '.png') });
      this.imgCache.set(filePath, imgIdx);
    }
    let samplerIdx = 0;
    if (clamp) {
      if (this.samplers.length < 2) {
        this.samplers.push({ magFilter: 9729, minFilter: 9987, wrapS: 33071, wrapT: 33071 });
      }
      samplerIdx = 1;
    }
    const texIdx = this.textures.length;
    this.textures.push({ source: imgIdx, sampler: samplerIdx });
    this.texCache.set(key, texIdx);
    return texIdx;
  }
  mat(name, cfg = {}) {
    if (this.matCache.has(name)) return this.matCache.get(name);
    const pbr = {
      baseColorFactor: cfg.color ?? [1, 1, 1, cfg.alpha ?? 1],
      metallicFactor: cfg.metal ?? 0.0,
      roughnessFactor: cfg.rough ?? 0.65,
    };
    if (cfg.baseMap) pbr.baseColorTexture = { index: this._pngTex(cfg.baseMap, !!cfg.clamp) };
    if (cfg.mrMap) {
      pbr.metallicRoughnessTexture = { index: this._pngTex(cfg.mrMap, !!cfg.clamp) };
      pbr.metallicFactor = cfg.metal ?? 1.0;
      pbr.roughnessFactor = cfg.rough ?? 1.0;
    }
    const m = { name, pbrMetallicRoughness: pbr };
    if (cfg.normalMap) {
      m.normalTexture = { index: this._pngTex(cfg.normalMap, !!cfg.clamp), scale: cfg.normalScale ?? 1.0 };
    }
    if (cfg.emissiveMap) {
      m.emissiveTexture = { index: this._pngTex(cfg.emissiveMap, !!cfg.clamp) };
      m.emissiveFactor = (cfg.emissive ?? [1, 1, 1]).map((v) => Math.max(0, Math.min(1, v)));
    } else if (cfg.emissive) {
      m.emissiveFactor = cfg.emissive.map((v) => Math.max(0, Math.min(1, v)));
    }
    if (cfg.alphaMode) m.alphaMode = cfg.alphaMode;
    if (cfg.doubleSided) m.doubleSided = true;
    // KHR_materials_emissive_strength intentionally omitted for glTFast 6.21.0 (0 warnings).
    // Original emissiveStrength values documented in handoff.md for M2 URP _EmissionColor boost.
    const idx = this.materials.length;
    this.materials.push(m);
    this.matCache.set(name, idx);
    return idx;
  }
  _pushRawGeo(matIdx, g, opts = {}) {
    for (const k of Object.keys(g.attributes)) {
      if (k !== 'position' && k !== 'normal' && k !== 'uv') g.deleteAttribute(k);
    }
    if (!g.attributes.normal) g.computeVertexNormals();
    if (!g.attributes.uv) {
      g.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2));
    }
    if (opts.uvScale) {
      const su = Array.isArray(opts.uvScale) ? opts.uvScale[0] : opts.uvScale;
      const sv = Array.isArray(opts.uvScale) ? opts.uvScale[1] : opts.uvScale;
      const pos = g.attributes.position;
      const uv = g.attributes.uv;
      const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3(), n = new THREE.Vector3();
      for (let i = 0; i < pos.count; i += 3) {
        a.fromBufferAttribute(pos, i);
        b.fromBufferAttribute(pos, i + 1);
        c.fromBufferAttribute(pos, i + 2);
        n.subVectors(c, b).cross(a.clone().sub(b)).normalize();
        const ax = Math.abs(n.x), ay = Math.abs(n.y), az = Math.abs(n.z);
        for (let k = 0; k < 3; k++) {
          const x = pos.getX(i + k), y = pos.getY(i + k), z = pos.getZ(i + k);
          let u, v;
          if (ay >= ax && ay >= az) { u = x; v = -z; }
          else if (ax >= az) { u = n.x > 0 ? -z : z; v = y; }
          else { u = n.z > 0 ? x : -x; v = y; }
          uv.setXY(i + k, u / su, v / sv);
        }
      }
    } else if (opts.uvRepeat) {
      const [ru, rv] = opts.uvRepeat;
      const uv = g.attributes.uv;
      for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * ru, uv.getY(i) * rv);
    }
    const groupKey = opts.node ? `${opts.node}|${matIdx}` : `M_${matIdx}`;
    let batch = this.batches.get(groupKey);
    if (!batch) {
      batch = { name: opts.node || this.materials[matIdx].name, matIdx, geos: [] };
      this.batches.set(groupKey, batch);
    }
    batch.geos.push(g);
  }
  addGeo(matIdx, geo, ux, uy, uz, opts = {}) {
    let g = geo.index ? geo.toNonIndexed() : geo.clone();
    const sx = opts.sx ?? opts.s ?? 1;
    const sy = opts.sy ?? opts.s ?? 1;
    const sz = opts.sz ?? opts.s ?? 1;
    const rx = opts.rx ?? 0;
    const ry = -(opts.ry ?? 0);
    const rz = -(opts.rz ?? 0);
    const [gx, gy, gz] = u2g(ux, uy, uz);
    const m = new THREE.Matrix4().compose(
      new THREE.Vector3(gx, gy, gz),
      new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz, 'YXZ')),
      new THREE.Vector3(sx, sy, sz),
    );
    g.applyMatrix4(m);
    this._pushRawGeo(matIdx, g, opts);
  }
  box(matIdx, w, h, d, ux, uy, uz, opts = {}) {
    const geo = opts.r
      ? new RoundedBoxGeometry(w, h, d, opts.rs ?? 1, Math.min(opts.r, w * 0.45, h * 0.45, d * 0.45))
      : new THREE.BoxGeometry(w, h, d);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  cyl(matIdx, rt, rb, h, ux, uy, uz, opts = {}) {
    const geo = new THREE.CylinderGeometry(rt, rb, h, opts.seg || 14, 1, !!opts.open);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  sph(matIdx, r, ux, uy, uz, opts = {}) {
    const geo = new THREE.SphereGeometry(r, opts.ws || 12, opts.hs || 8, 0, Math.PI * 2, 0, opts.tl || Math.PI);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  torus(matIdx, R, r, ux, uy, uz, opts = {}) {
    const geo = new THREE.TorusGeometry(R, r, opts.rs || 7, opts.ts || 16, opts.arc || Math.PI * 2);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  plane(matIdx, w, h, ux, uy, uz, opts = {}) {
    const geo = new THREE.PlaneGeometry(w, h);
    const uv = geo.attributes.uv;
    for (let i = 0; i < uv.count; i++) uv.setY(i, 1 - uv.getY(i));
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  lathe(matIdx, pts, ux, uy, uz, opts = {}) {
    const geo = new THREE.LatheGeometry(pts.map(([x, y]) => new THREE.Vector2(x, y)), opts.seg || 16);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  tube(matIdx, ptsUnity, r, opts = {}) {
    const curve = new THREE.CatmullRomCurve3(ptsUnity.map(([x, y, z]) => new THREE.Vector3(...u2g(x, y, z))));
    const geo = new THREE.TubeGeometry(curve, opts.seg || 14, r, opts.rs || 8, false);
    const g = geo.index ? geo.toNonIndexed() : geo.clone();
    geo.dispose();
    this._pushRawGeo(matIdx, g, opts);
  }
  /**
   * Exact sloped prism slab along Unity X from (x0, yTop0) to (x1, yTop1) spanning [z0, z1]
   * with vertical thickness `thick` below the top face. Zero rotation rounding lip!
   */
  slopeSlabX(matIdx, x0, y0, x1, y1, z0, z1, thick, opts = {}) {
    // Define 8 vertices directly in glTF coords (gx = -ux)
    // In glTF: gx0 = -x0 (larger gx), gx1 = -x1 (smaller gx)
    const p = (ux, uy, uz) => u2g(ux, uy, uz);
    const v = [
      p(x0, y0, z0),         // 0: start top north
      p(x0, y0, z1),         // 1: start top south
      p(x1, y1, z1),         // 2: end top south
      p(x1, y1, z0),         // 3: end top north
      p(x0, y0 - thick, z0), // 4: start bot north
      p(x0, y0 - thick, z1), // 5: start bot south
      p(x1, y1 - thick, z1), // 6: end bot south
      p(x1, y1 - thick, z0), // 7: end bot north
    ];
    // Outward CCW faces in right-handed glTF space:
    // Top normal should point (+Y, slightly +gx)
    const tris = [
      [0, 3, 2], [0, 2, 1], // top
      [4, 5, 6], [4, 6, 7], // bottom
      [0, 1, 5], [0, 5, 4], // x0 end (-gx -> +gx outward!) wait check with cross
      [3, 7, 6], [3, 6, 2], // x1 end
      [0, 4, 7], [0, 7, 3], // z0 north side
      [1, 2, 6], [1, 6, 5], // z1 south side
    ];
    const pos = [];
    const uv = [];
    // Compute exact outward winding check per quad using centroid reference
    const cen = v.reduce((a, b) => [a[0] + b[0] / 8, a[1] + b[1] / 8, a[2] + b[2] / 8], [0, 0, 0]);
    for (const [i0, i1, i2] of tris) {
      const a = v[i0], b = v[i1], c = v[i2];
      const e1 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]];
      const e2 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
      const n = [
        e1[1] * e2[2] - e1[2] * e2[1],
        e1[2] * e2[0] - e1[0] * e2[2],
        e1[0] * e2[1] - e1[1] * e2[0],
      ];
      const fc = [(a[0] + b[0] + c[0]) / 3 - cen[0], (a[1] + b[1] + c[1]) / 3 - cen[1], (a[2] + b[2] + c[2]) / 3 - cen[2]];
      const dot = n[0] * fc[0] + n[1] * fc[1] + n[2] * fc[2];
      const ord = dot >= 0 ? [a, b, c] : [a, c, b];
      for (const pt of ord) {
        pos.push(pt[0], pt[1], pt[2]);
        uv.push(0, 0);
      }
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
    geo.computeVertexNormals();
    this._pushRawGeo(matIdx, geo, opts);
  }
  /**
   * Exact sloped quad prism with variable top/bottom heights along X (for retaining walls).
   */
  quadWallZ(matIdx, x0, x1, yBot0, yBot1, yTop0, yTop1, zCenter, thick, opts = {}) {
    const z0 = zCenter - thick * 0.5, z1 = zCenter + thick * 0.5;
    const p = (ux, uy, uz) => u2g(ux, uy, uz);
    const v = [
      p(x0, yTop0, z0), p(x0, yTop0, z1), p(x1, yTop1, z1), p(x1, yTop1, z0),
      p(x0, yBot0, z0), p(x0, yBot0, z1), p(x1, yBot1, z1), p(x1, yBot1, z0),
    ];
    const tris = [
      [0, 3, 2], [0, 2, 1], [4, 5, 6], [4, 6, 7],
      [0, 1, 5], [0, 5, 4], [3, 7, 6], [3, 6, 2],
      [0, 4, 7], [0, 7, 3], [1, 2, 6], [1, 6, 5],
    ];
    const pos = [], uv = [];
    const cen = v.reduce((a, b) => [a[0] + b[0] / 8, a[1] + b[1] / 8, a[2] + b[2] / 8], [0, 0, 0]);
    for (const [i0, i1, i2] of tris) {
      const a = v[i0], b = v[i1], c = v[i2];
      const e1 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]];
      const e2 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]];
      const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
      const fc = [(a[0] + b[0] + c[0]) / 3 - cen[0], (a[1] + b[1] + c[1]) / 3 - cen[1], (a[2] + b[2] + c[2]) / 3 - cen[2]];
      const ord = (n[0] * fc[0] + n[1] * fc[1] + n[2] * fc[2]) >= 0 ? [a, b, c] : [a, c, b];
      for (const pt of ord) { pos.push(pt[0], pt[1], pt[2]); uv.push(0, 0); }
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
    geo.computeVertexNormals();
    this._pushRawGeo(matIdx, geo, opts);
  }
  buildGLB() {
    // Append _matN when a logical node spans multiple material batches
    const nameCounts = new Map();
    for (const [, batch] of this.batches) {
      nameCounts.set(batch.name, (nameCounts.get(batch.name) || 0) + 1);
    }
    const nameIdx = new Map();
    for (const [, batch] of this.batches) {
      const merged = mergeGeometries(batch.geos, false);
      batch.geos.forEach((g) => g.dispose());
      if (!merged) continue;
      let outName = batch.name;
      if (nameCounts.get(batch.name) > 1) {
        const k = nameIdx.get(batch.name) || 0;
        nameIdx.set(batch.name, k + 1);
        outName = `${batch.name}_mat${k}`;
      }
      const rawPos = merged.attributes.position.array;
      const rawNrm = merged.attributes.normal.array;
      const rawUv = merged.attributes.uv.array;
      const rawCount = rawPos.length / 3;
      const idxMap = new Map();
      const posL = [], nrmL = [], uvL = [], idxL = [];
      for (let i = 0; i < rawCount; i++) {
        const px = rawPos[i * 3], py = rawPos[i * 3 + 1], pz = rawPos[i * 3 + 2];
        const nx = rawNrm[i * 3], ny = rawNrm[i * 3 + 1], nz = rawNrm[i * 3 + 2];
        const u = rawUv[i * 2], v = rawUv[i * 2 + 1];
        const key = `${Math.round(px * 1500)},${Math.round(py * 1500)},${Math.round(pz * 1500)},${Math.round(nx * 100)},${Math.round(ny * 100)},${Math.round(nz * 100)},${Math.round(u * 500)},${Math.round(v * 500)}`;
        let vi = idxMap.get(key);
        if (vi === undefined) {
          vi = posL.length / 3;
          idxMap.set(key, vi);
          posL.push(px, py, pz);
          nrmL.push(nx, ny, nz);
          uvL.push(u, v);
        }
        idxL.push(vi);
      }
      const posArr = new Float32Array(posL);
      const nrmArr = new Float32Array(nrmL);
      const uvArr = new Float32Array(uvL);
      const count = posArr.length / 3;
      const useU16 = count <= 65535;
      const idxArr = useU16 ? new Uint16Array(idxL) : new Uint32Array(idxL);
      const min = [Infinity, Infinity, Infinity], max = [-Infinity, -Infinity, -Infinity];
      for (let i = 0; i < count; i++) {
        const x = posArr[i * 3], y = posArr[i * 3 + 1], z = posArr[i * 3 + 2];
        if (x < min[0]) min[0] = x; if (x > max[0]) max[0] = x;
        if (y < min[1]) min[1] = y; if (y > max[1]) max[1] = y;
        if (z < min[2]) min[2] = z; if (z > max[2]) max[2] = z;
      }
      const bvPos = this._addView(Buffer.from(posArr.buffer), 34962);
      const bvNrm = this._addView(Buffer.from(nrmArr.buffer), 34962);
      const bvUv = this._addView(Buffer.from(uvArr.buffer), 34962);
      const bvIdx = this._addView(Buffer.from(idxArr.buffer), 34963);
      const aPos = this.accessors.push({ bufferView: bvPos, componentType: 5126, count, type: 'VEC3', min, max }) - 1;
      const aNrm = this.accessors.push({ bufferView: bvNrm, componentType: 5126, count, type: 'VEC3' }) - 1;
      const aUv = this.accessors.push({ bufferView: bvUv, componentType: 5126, count, type: 'VEC2' }) - 1;
      const aIdx = this.accessors.push({ bufferView: bvIdx, componentType: useU16 ? 5123 : 5125, count: idxArr.length, type: 'SCALAR' }) - 1;
      const meshIdx = this.meshes.push({
        name: outName,
        primitives: [{ attributes: { POSITION: aPos, NORMAL: aNrm, TEXCOORD_0: aUv }, indices: aIdx, material: batch.matIdx }],
      }) - 1;
      this.nodes.push({ name: outName, mesh: meshIdx });
      merged.dispose();
    }
    this._pad4();
    const binBuf = Buffer.concat(this.chunks);
    const gltf = {
      asset: { version: '2.0', generator: 'VCL Unity Chapter1 BasementB1 Builder' },
      scene: 0,
      scenes: [{ name: 'Chapter1_BasementB1', nodes: this.nodes.map((_, i) => i) }],
      nodes: this.nodes,
      meshes: this.meshes,
      materials: this.materials,
      textures: this.textures,
      images: this.images,
      samplers: this.samplers,
      accessors: this.accessors,
      bufferViews: this.bufferViews,
      buffers: [{ byteLength: binBuf.length }],
    };
    let jsonBuf = Buffer.from(JSON.stringify(gltf), 'utf8');
    const jpad = (4 - (jsonBuf.length & 3)) & 3;
    if (jpad) jsonBuf = Buffer.concat([jsonBuf, Buffer.alloc(jpad, 0x20)]);
    const totalLen = 12 + 8 + jsonBuf.length + 8 + binBuf.length;
    const header = Buffer.alloc(12);
    header.write('glTF', 0, 'ascii');
    header.writeUInt32LE(2, 4);
    header.writeUInt32LE(totalLen, 8);
    const jHdr = Buffer.alloc(8);
    jHdr.writeUInt32LE(jsonBuf.length, 0);
    jHdr.writeUInt32LE(0x4E4F534A, 4);
    const bHdr = Buffer.alloc(8);
    bHdr.writeUInt32LE(binBuf.length, 0);
    bHdr.writeUInt32LE(0x004E4942, 4);
    return Buffer.concat([header, jHdr, jsonBuf, bHdr, binBuf]);
  }
}

const b = new GLBBuilder();
const tx = (f) => path.join(TEX_DIR, f);
const mr = (f) => path.join(CACHE_DIR, f);
const pbr = (name) => {
  const gAlb = path.join(GLB_CACHE_DIR, `${name}_Albedo.png`);
  const gNrm = path.join(GLB_CACHE_DIR, `${name}_Normal.png`);
  const gMr = path.join(GLB_CACHE_DIR, `${name}_MR.png`);
  const useCache = HERO_CACHE_NAMES.has(name) && fs.existsSync(gAlb) && fs.existsSync(gNrm) && fs.existsSync(gMr);
  return {
    baseMap: useCache ? gAlb : tx(`${name}_Albedo.png`),
    normalMap: useCache ? gNrm : tx(`${name}_Normal.png`),
    mrMap: useCache ? gMr : mr(`${name}_MR.png`),
  };
};

// ---------- Shared PBR Materials ----------
const mConcrete = b.mat('B1_ConcreteFloor', { ...pbr('ConcreteRain'), normalScale: 1.15, color: [0.82, 0.84, 0.86, 1] });
const mConcreteWall = b.mat('B1_Wall', { ...pbr('ConcreteRain'), normalScale: 0.72, color: [0.88, 0.90, 0.89, 1] });
const mWainscot = b.mat('B1_GreenWainscot', { color: [0.16, 0.34, 0.25, 1], rough: 0.62 });
const mCeiling = b.mat('B1_Ceiling', { color: [0.34, 0.36, 0.39, 1], rough: 0.88 });
const mPlaster = b.mat('R0405_Plaster', { ...pbr('PlasterWall'), normalScale: 0.75, color: [0.94, 0.92, 0.88, 1] });
const mTile0405 = b.mat('R0405_TileFloor', { ...pbr('PorcelainTile'), normalScale: 0.9 });
const mWalnut = b.mat('VCL_Walnut', { ...pbr('WalnutWood'), normalScale: 0.9 });
const mMetal = b.mat('B1_BrushedMetal', { ...pbr('BrushedMetal'), normalScale: 0.7 });
const mDarkSteel = b.mat('B1_DarkSteel', { color: [0.14, 0.16, 0.19, 1], metal: 0.82, rough: 0.42 });
const mChrome = b.mat('B1_Chrome', { color: [0.84, 0.87, 0.90, 1], metal: 0.94, rough: 0.16 });
const mPipeRed = b.mat('B1_PCCC_PipeRed', { color: [0.68, 0.11, 0.10, 1], metal: 0.35, rough: 0.36 });
const mYellow = b.mat('B1_HazardYellow', { color: [0.88, 0.68, 0.08, 1], rough: 0.45 });
const mBlackRubber = b.mat('B1_Rubber', { color: [0.06, 0.06, 0.07, 1], rough: 0.88 });
const mPlasticDark = b.mat('B1_PlasticDark', { color: [0.12, 0.13, 0.15, 1], rough: 0.56 });
const mWhitePaint = b.mat('B1_LineWhite', { color: [0.86, 0.88, 0.86, 1], rough: 0.72 });
const mPlateWhite = b.mat('B1_LicensePlate', { color: [0.92, 0.93, 0.90, 1], metal: 0.15, rough: 0.42 });
const mRedPlastic = b.mat('B1_RedPlastic', { color: [0.76, 0.10, 0.09, 1], rough: 0.34 });
const mDrumBlue = b.mat('B1_DrumBlue', { color: [0.10, 0.30, 0.56, 1], metal: 0.45, rough: 0.46 });
const mDrumRust = b.mat('B1_DrumRust', { color: [0.46, 0.21, 0.12, 1], metal: 0.32, rough: 0.72 });
const mBreakerGrey = b.mat('B1_BreakerGrey', { color: [0.46, 0.49, 0.52, 1], metal: 0.62, rough: 0.44 });
const mOilGrime = b.mat('B1_OilGrime', { color: [0.07, 0.06, 0.05, 0.68], metal: 0.15, rough: 0.22, alphaMode: 'BLEND' });
const mHoseAmber = b.mat('B1_SiphonHose', { color: [0.92, 0.74, 0.24, 1], rough: 0.28, emissive: [0.24, 0.16, 0.03] });
const mMedkitWhite = b.mat('B1_MedkitWhite', { color: [0.93, 0.94, 0.92, 1], rough: 0.38 });
const mPuddle = b.mat('B1_WetPuddle', { color: [0.09, 0.13, 0.16, 0.80], metal: 0.25, rough: 0.06, alphaMode: 'BLEND' });
const mMeshWire = b.mat('B1_WireMesh', { color: [0.28, 0.32, 0.36, 0.42], metal: 0.85, rough: 0.42, alphaMode: 'BLEND', doubleSided: true });
const mKraft = b.mat('R0405_KraftBag', { color: [0.62, 0.48, 0.30, 1], rough: 0.92 });
const mOrange = b.mat('R0405_Orange', { color: [0.88, 0.48, 0.12, 1], rough: 0.48 });
// Victim ("chú") respectful muted clothing & skin palette
const mVictimShirt = b.mat('R0405_VictimShirt', { color: [0.26, 0.34, 0.42, 1], rough: 0.90 });
const mVictimPants = b.mat('R0405_VictimPants', { color: [0.18, 0.19, 0.22, 1], rough: 0.92 });
const mVictimSkin = b.mat('R0405_VictimSkin', { color: [0.66, 0.56, 0.48, 1], rough: 0.78 });
const mVictimHair = b.mat('R0405_VictimHair', { color: [0.14, 0.12, 0.10, 1], rough: 0.88 });
const mVictimSandal = b.mat('R0405_VictimSandal', { color: [0.36, 0.24, 0.17, 1], rough: 0.76 });
const mVictimBlanket = b.mat('R0405_VictimBlanket', { color: [0.31, 0.39, 0.34, 1], rough: 0.94 });

const mPhoneGlow = b.mat('R0405_PhoneScreen', {
  baseMap: tx('Screen_Phone_Emission.png'),
  emissiveMap: tx('Screen_Phone_Emission.png'),
  emissive: [1.0, 1.0, 1.0],
  clamp: true,
});
const mSign0405 = b.mat('R0405_Sign', { baseMap: tx('Sign_Room0405_Albedo.png'), clamp: true, rough: 0.35, metal: 0.2 });
const mPillarH08 = b.mat('B1_PillarH08', { baseMap: tx('Pillar_H08_Albedo.png'), clamp: true, rough: 0.72 });
const mPillarH07 = b.mat('B1_PillarH07', { baseMap: tx('Pillar_H07_Albedo.png'), clamp: true, rough: 0.72 });
const mSignGen = b.mat('B1_SignGenerator', { baseMap: tx('Sign_Generator_Albedo.png'), clamp: true, rough: 0.38 });
const mSignExit = b.mat('B1_SignBasementExit', {
  baseMap: tx('Sign_BasementExit_Emission.png'),
  emissiveMap: tx('Sign_BasementExit_Emission.png'),
  emissive: [1.0, 1.0, 1.0],
  clamp: true,
});
const mFluoroOn = b.mat('B1_FluoroOn', { color: [0.92, 0.97, 1.0, 1], emissive: [0.85, 0.94, 1.0] });
const mFluoroOff = b.mat('B1_FluoroOff', { color: [0.24, 0.27, 0.30, 1], rough: 0.45 });
const mAmberLed = b.mat('B1_AmberBlink', { color: [1.0, 0.56, 0.08, 1], emissive: [1.0, 0.52, 0.05] });
const mGreenLed = b.mat('B1_LedGreen', { color: [0.16, 0.90, 0.42, 1], emissive: [0.14, 0.88, 0.40] });
const mRedLed = b.mat('B1_LedRed', { color: [0.95, 0.16, 0.12, 1], emissive: [0.92, 0.12, 0.08] });
const mHeadlight = b.mat('B1_HeadlightGlow', { color: [1.0, 0.94, 0.80, 1], emissive: [1.0, 0.92, 0.72] });
const mTailLight = b.mat('B1_TailLightGlow', { color: [0.96, 0.14, 0.10, 1], emissive: [0.96, 0.10, 0.08] });
const mCarGlass = b.mat('B1_CarGlass', { color: [0.09, 0.14, 0.19, 1], metal: 0.25, rough: 0.08 });
const mBikeHero = b.mat('B1_BikeHeroBody', { color: [0.14, 0.34, 0.42, 1], metal: 0.48, rough: 0.26 });
const mBikeAlarm = b.mat('B1_BikeAlarmBody', { color: [0.18, 0.30, 0.54, 1], metal: 0.42, rough: 0.28 });
const mBikeSiphon1 = b.mat('B1_BikeSiphon1', { color: [0.66, 0.18, 0.15, 1], metal: 0.40, rough: 0.32 });
const mBikeSiphon2 = b.mat('B1_BikeSiphon2', { color: [0.76, 0.76, 0.74, 1], metal: 0.40, rough: 0.30 });
const mSedanColors = [
  b.mat('B1_SedanNavy', { color: [0.13, 0.18, 0.29, 1], metal: 0.58, rough: 0.26 }),
  b.mat('B1_SedanSilver', { color: [0.58, 0.61, 0.65, 1], metal: 0.70, rough: 0.24 }),
  b.mat('B1_SedanPearl', { color: [0.80, 0.80, 0.78, 1], metal: 0.38, rough: 0.22 }),
  b.mat('B1_SedanGraphite', { color: [0.22, 0.24, 0.26, 1], metal: 0.54, rough: 0.28 }),
];

// =====================================================================
// 1. ROOM 0405 — Strictly inside Floor 4 South Wing shell:
//    Outer footprint: Unity X[-6.42, -0.10], Z[0.14, 4.62]
//    Clears Vách hành lang.058 (-6.515), Kính mặt tiền (-0.018), Lam đất nung (-0.040),
//    and ceiling clears Sàn • 13.001 bottom (13.150)!
// =====================================================================
{
  const node = 'Room0405';
  const rx0 = -6.42, rx1 = -0.10, rz0 = 0.14, rz1 = 4.62;
  const cx = (rx0 + rx1) / 2, cz = (rz0 + rz1) / 2; // -3.26, 2.38
  const rw = rx1 - rx0, rd = rz1 - rz0;             // 6.32, 4.48
  const wt = 0.14;
  const wallTop = 13.030;
  const rh = wallTop - F4I; // 2.712

  // Thin finished porcelain inlay slab Y[10.304, 10.318] (no redundant Y=10.30 connector slab -> ZERO z-fighting!)
  b.box(mTile0405, rw, 0.014, rd, cx, F4I - 0.007, cz, { node, uvScale: 1.4 });
  // Beveled brushed-metal doorway threshold strip across uX[-2.35, -1.25] at Z=0.14
  b.box(mMetal, 1.14, 0.020, 0.22, -1.80, F4 + 0.011, rz0 + 0.02, { node, r: 0.005 });

  // Ceiling slab Y[13.03, 13.12] (clears Sàn • 13.001 bottom at 13.150 by 0.03m)
  b.box(mCeiling, rw, 0.09, rd, cx, 13.075, cz, { node });

  // Perimeter walls inset cleanly inside [rx0, rx1] x [rz0, rz1]
  // South wall: Z[4.48, 4.62]
  b.box(mPlaster, rw, rh, wt, cx, F4I + rh / 2, rz1 - wt / 2, { node, uvScale: 2.2 });
  // West wall: X[-6.42, -6.28] (full height, inner face -6.28)
  b.box(mPlaster, wt, rh, rd - wt, rx0 + wt / 2, F4I + rh / 2, cz - wt / 2, { node, uvScale: 2.2 });
  // East wall: X[-0.24, -0.10] with framed window opening uZ[1.10, 4.00], Y[11.05, 12.68]
  const ex = rx1 - wt / 2; // -0.17
  b.box(mPlaster, wt, 11.05 - F4I, 2.90, ex, (F4I + 11.05) / 2, 2.55, { node, uvScale: 2.0 }); // spandrel below
  b.box(mPlaster, wt, wallTop - 12.68, 2.90, ex, (12.68 + wallTop) / 2, 2.55, { node, uvScale: 2.0 }); // header above
  b.box(mPlaster, wt, rh, 1.10 - (rz0 + wt), ex, F4I + rh / 2, (rz0 + wt + 1.10) / 2, { node, uvScale: 2.0 }); // north pier
  b.box(mPlaster, wt, rh, (rz1 - wt) - 4.00, ex, F4I + rh / 2, (4.00 + rz1 - wt) / 2, { node, uvScale: 2.0 }); // south pier
  // Window frame + sill + vertical mullion (lets rainy courtyard daylight across phone & victim)
  b.box(mDarkSteel, 0.16, 0.06, 2.94, ex, 11.06, 2.55, { node });
  b.box(mDarkSteel, 0.16, 0.06, 2.94, ex, 12.67, 2.55, { node });
  b.box(mDarkSteel, 0.16, 1.66, 0.06, ex, 11.865, 1.10, { node });
  b.box(mDarkSteel, 0.16, 1.66, 0.06, ex, 11.865, 4.00, { node });
  b.box(mDarkSteel, 0.10, 1.62, 0.05, ex, 11.865, 2.55, { node });
  b.box(mWalnut, 0.22, 0.032, 2.98, ex - 0.04, 11.05, 2.55, { node, r: 0.005 });

  // North wall Z[0.14, 0.28], split around doorway uX[-2.35, -1.25]
  const nz = rz0 + wt / 2; // 0.21
  b.box(mPlaster, (-2.35) - (rx0 + wt), rh, wt, (rx0 + wt + -2.35) / 2, F4I + rh / 2, nz, { node, uvScale: 2.0 });
  b.box(mPlaster, (rx1 - wt) - (-1.25), rh, wt, (-1.25 + rx1 - wt) / 2, F4I + rh / 2, nz, { node, uvScale: 2.0 });
  b.box(mPlaster, 1.14, wallTop - 12.438, wt, -1.80, (12.438 + wallTop) / 2, nz, { node, uvScale: 2.0 });
  // Door frame & plate 0405 facing -Z (toward Stair A F4 landing)
  b.box(mDarkSteel, 0.07, 2.12, 0.18, -2.35, F4I + 1.06, nz, { node });
  b.box(mDarkSteel, 0.07, 2.12, 0.18, -1.25, F4I + 1.06, nz, { node });
  b.box(mDarkSteel, 1.18, 0.07, 0.18, -1.80, F4I + 2.12, nz, { node });
  b.plane(mSign0405, 0.42, 0.21, -2.72, F4I + 1.62, rz0 - 0.008, { node, ry: Math.PI });

  // Ajar wooden door leaf (hinged at -2.31, 0.28, swung inward ~42 deg)
  b.box(mWalnut, 0.96, 2.06, 0.045, -1.96, F4I + 1.03, rz0 + 0.48, { node: 'Room0405_Door', ry: 0.72 });
  b.box(mMetal, 0.11, 0.03, 0.09, -1.62, F4I + 1.00, rz0 + 0.70, { node: 'Room0405_Door', ry: 0.72 });

  // Baseboards cleanly inside perimeter
  b.box(mDarkSteel, rw - 0.28, 0.10, 0.028, cx, F4I + 0.05, rz1 - wt - 0.015, { node });
  b.box(mDarkSteel, 0.028, 0.10, rd - 0.28, rx0 + wt + 0.015, F4I + 0.05, cz, { node });
  b.box(mDarkSteel, 0.028, 0.10, rd - 0.28, rx1 - wt - 0.015, F4I + 0.05, cz, { node });

  // Grocery bag & spilled red bottle wedged beside doorway east jamb
  b.box(mKraft, 0.28, 0.36, 0.18, -1.04, F4I + 0.18, rz0 + 0.44, { node: 'Room0405_Props', ry: 0.22, r: 0.02 });
  b.cyl(mRedPlastic, 0.036, 0.036, 0.18, -0.86, F4I + 0.036, rz0 + 0.56, { node: 'Room0405_Props', rx: Math.PI / 2, rz: 0.45 });

  // Skewed walnut dining table (shifted cleanly west into room center)
  const tx0 = -3.75, tz0 = 2.55;
  b.box(mWalnut, 1.35, 0.045, 0.78, tx0, F4I + 0.75, tz0, { node: 'Room0405_Table', ry: -0.18, r: 0.01 });
  for (const [lx, lz] of [[-0.56, -0.30], [0.56, -0.30], [-0.56, 0.30], [0.56, 0.30]]) {
    const cs = Math.cos(-0.18), sn = Math.sin(-0.18);
    b.box(mDarkSteel, 0.045, 0.74, 0.045, tx0 + lx * cs - lz * sn, F4I + 0.37, tz0 + lx * sn + lz * cs, { node: 'Room0405_Table', ry: -0.18 });
  }
  // Medkit on table edge
  b.box(mMedkitWhite, 0.28, 0.11, 0.20, tx0 - 0.32, F4I + 0.83, tz0 - 0.12, { node: 'Room0405_Medkit', ry: 0.2, r: 0.015 });
  b.box(mRedPlastic, 0.10, 0.02, 0.032, tx0 - 0.32, F4I + 0.89, tz0 - 0.12, { node: 'Room0405_Medkit', ry: 0.2 });
  b.box(mRedPlastic, 0.032, 0.02, 0.10, tx0 - 0.32, F4I + 0.89, tz0 - 0.12, { node: 'Room0405_Medkit', ry: 0.2 });

  // Tipped wooden chair well clear of doorway & table
  b.box(mWalnut, 0.44, 0.04, 0.42, -5.05, F4I + 0.22, 2.15, { node: 'Room0405_Props', rz: 1.48, ry: 0.42 });
  b.box(mWalnut, 0.44, 0.46, 0.035, -5.26, F4I + 0.23, 2.32, { node: 'Room0405_Props', rz: 1.48, ry: 0.42 });
  for (const [ox, oz] of [[-0.18, -0.16], [0.18, -0.16], [-0.18, 0.16], [0.18, 0.16]]) {
    b.box(mDarkSteel, 0.032, 0.42, 0.032, -4.84 + ox * 0.2, F4I + 0.21 + ox * 0.9, 2.15 + oz, { node: 'Room0405_Props', rz: 1.48, ry: 0.42 });
  }

  // Glowing cracked smartphone on floor (bright landmark visible right through open doorway!)
  b.box(mDarkSteel, 0.09, 0.016, 0.18, -2.02, F4I + 0.008, 1.48, { node: 'Room0405_Phone', ry: 0.52, r: 0.005 });
  b.plane(mPhoneGlow, 0.082, 0.168, -2.02, F4I + 0.018, 1.48, { node: 'Room0405_Phone', rx: -Math.PI / 2, ry: 0.52 });

  // Fallen mop (CayLauNha) — separated completely from Room0405_Table (> 1.4m clear!)
  b.cyl(mMetal, 0.014, 0.014, 1.38, -1.25, F4I + 0.02, 1.78, { node: 'Room0405_Mop', rx: Math.PI / 2, rz: -0.58 });
  b.box(mMedkitWhite, 0.34, 0.055, 0.10, -0.85, F4I + 0.03, 1.24, { node: 'Room0405_Mop', ry: 0.58 });

  // Articulated slumped resident ("chú") seated respectfully against far SE corner wall
  // Lit softly by overcast courtyard rain light through the east window frame!
  {
    const vn = 'Room0405_Victim';
    const vx = -0.82, vz = 3.92;
    const yaw = -2.25; // facing roughly NW toward doorway & room center
    const cs = Math.cos(yaw), sn = Math.sin(yaw);
    const pt = (lx, ly, lz) => [vx + lx * cs - lz * sn, F4I + ly, vz + lx * sn + lz * cs];

    // Pelvis / hips seated flush on tile
    b.box(mVictimPants, 0.36, 0.16, 0.28, ...pt(0, 0.09, 0), { node: vn, ry: yaw, r: 0.055 });
    // Torso (collared shirt/jacket) leaning back against corner wall & slumping slightly left
    b.box(mVictimShirt, 0.39, 0.50, 0.25, ...pt(0.02, 0.38, -0.07), { node: vn, ry: yaw, rx: -0.26, rz: 0.12, r: 0.07 });
    // Shirt collar / shoulders
    b.box(mVictimShirt, 0.44, 0.12, 0.22, ...pt(0.04, 0.58, -0.11), { node: vn, ry: yaw, rz: 0.12, r: 0.045 });
    b.cyl(mVictimShirt, 0.085, 0.095, 0.07, ...pt(0.05, 0.65, -0.11), { node: vn, ry: yaw, rz: 0.14, seg: 10 });
    // Neck & bowed head tilted softly down toward chest
    b.cyl(mVictimSkin, 0.052, 0.058, 0.10, ...pt(0.05, 0.69, -0.07), { node: vn, ry: yaw, rx: 0.42, seg: 10 });
    b.sph(mVictimSkin, 0.105, ...pt(0.06, 0.77, 0.00), { node: vn, sx: 0.92, sy: 1.08, sz: 0.98, rx: 0.55, ry: yaw, ws: 12, hs: 10 });
    // Dark short hair cap
    b.sph(mVictimHair, 0.108, ...pt(0.06, 0.80, -0.02), { node: vn, sx: 0.95, sy: 0.92, sz: 1.02, tl: Math.PI * 0.62, rx: 0.42, ry: yaw, ws: 12, hs: 8 });
    // Subtle folded light-olive draped jacket corner over shoulder
    b.box(mVictimBlanket, 0.28, 0.06, 0.26, ...pt(-0.10, 0.22, 0.10), { node: vn, ry: yaw + 0.25, rx: 0.18, r: 0.025 });

    // Left arm: upper sleeve dropping along side, forearm bent onto floor beside hip
    b.cyl(mVictimShirt, 0.062, 0.055, 0.29, ...pt(-0.24, 0.46, -0.04), { node: vn, ry: yaw, rz: 0.34, rx: 0.25, seg: 10 });
    b.cyl(mVictimShirt, 0.052, 0.044, 0.27, ...pt(-0.30, 0.22, 0.10), { node: vn, ry: yaw, rx: 1.12, rz: 0.15, seg: 10 });
    b.sph(mVictimSkin, 0.042, ...pt(-0.33, 0.06, 0.24), { node: vn, sx: 0.85, sy: 0.55, sz: 1.35, ry: yaw, ws: 8, hs: 6 });
    // Right arm: upper sleeve angled inward, forearm resting relaxed over thigh/lap
    b.cyl(mVictimShirt, 0.062, 0.055, 0.29, ...pt(0.24, 0.47, -0.02), { node: vn, ry: yaw, rz: -0.32, rx: 0.35, seg: 10 });
    b.cyl(mVictimShirt, 0.052, 0.044, 0.26, ...pt(0.14, 0.26, 0.16), { node: vn, ry: yaw + 0.72, rx: 1.32, seg: 10 });
    b.sph(mVictimSkin, 0.042, ...pt(0.02, 0.19, 0.23), { node: vn, sx: 0.85, sy: 0.55, sz: 1.35, ry: yaw + 0.6, ws: 8, hs: 6 });

    // Bent trousers / thighs, knees, shins & feet in sandals resting naturally forward
    for (const [side, kneeH, spread, footFwd] of [[-0.11, 0.21, -0.05, 0.60], [0.12, 0.16, 0.08, 0.64]]) {
      b.cyl(mVictimPants, 0.082, 0.068, 0.36, ...pt(side, 0.14, 0.18), { node: vn, ry: yaw + spread, rx: 1.28, seg: 10 });
      b.sph(mVictimPants, 0.070, ...pt(side * 1.15, kneeH, 0.35), { node: vn, ws: 8, hs: 6 });
      b.cyl(mVictimPants, 0.064, 0.050, 0.34, ...pt(side * 1.25, kneeH * 0.52, 0.48), { node: vn, ry: yaw + spread, rx: -1.16, seg: 10 });
      // Foot + rubber sandal strap
      b.box(mVictimSkin, 0.088, 0.052, 0.16, ...pt(side * 1.32, 0.036, footFwd), { node: vn, ry: yaw + spread * 1.5, r: 0.018 });
      b.box(mVictimSandal, 0.10, 0.018, 0.21, ...pt(side * 1.32, 0.009, footFwd + 0.01), { node: vn, ry: yaw + spread * 1.5, r: 0.005 });
      b.box(mVictimSandal, 0.098, 0.028, 0.045, ...pt(side * 1.32, 0.036, footFwd + 0.01), { node: vn, ry: yaw + spread * 1.5, r: 0.006 });
    }

    // Fallen kraft grocery bag & spilled orange beside chú
    b.box(mKraft, 0.24, 0.16, 0.32, -1.36, F4I + 0.08, 3.68, { node: vn, ry: 0.45, rz: 0.2, r: 0.02 });
    b.sph(mOrange, 0.040, -1.52, F4I + 0.040, 3.52, { node: vn, ws: 8, hs: 6 });
  }
}

// =====================================================================
// 2. BASEMENT B1 (Y = -3.40, uX in [-14, 16], uZ in [-12, 14])
// =====================================================================
{
  const node = 'B1_Shell';
  const bx0 = -14.0, bx1 = 16.0, bz0 = -12.0, bz1 = 14.0;
  const cx = (bx0 + bx1) / 2, cz = (bz0 + bz1) / 2;
  const bw = bx1 - bx0, bd = bz1 - bz0;
  // Floor & Ceiling
  b.box(mConcrete, bw, 0.24, bd, cx, FB - 0.12, cz, { node, uvScale: 2.8 });
  b.box(mCeiling, bw, 0.24, bd, cx, FB + B_H + 0.12, cz, { node });
  // Perimeter walls
  b.box(mConcreteWall, bw, B_H, 0.30, cx, FB + B_H / 2, bz0, { node, uvScale: 3.5 });
  b.box(mConcreteWall, bw, B_H, 0.30, cx, FB + B_H / 2, bz1, { node, uvScale: 3.5 });
  b.box(mConcreteWall, 0.30, B_H, bd, bx0, FB + B_H / 2, cz, { node, uvScale: 3.5 });
  // East wall split cleanly around ExitRamp opening Z[-8.50, -3.50]
  b.box(mConcreteWall, 0.30, B_H, 3.50, bx1, FB + B_H / 2, -10.25, { node, uvScale: 3.5 }); // Z[-12.0, -8.50]
  b.box(mConcreteWall, 0.30, B_H, 17.50, bx1, FB + B_H / 2, 5.25, { node, uvScale: 3.5 });  // Z[-3.50, 14.0]
  // Green lower wainscot band
  b.box(mWainscot, bw - 0.34, 1.05, 0.04, cx, FB + 0.525, bz0 + 0.17, { node });
  b.box(mWainscot, bw - 0.34, 1.05, 0.04, cx, FB + 0.525, bz1 - 0.17, { node });
  b.box(mWainscot, 0.04, 1.05, bd - 0.34, bx0 + 0.17, FB + 0.525, cz, { node });

  // -------------------------------------------------------------------
  // B1_StairEntry — Directly under Stair A F1 west flight:
  //   Unity X[-8.28, -6.08], Z[-6.70, -1.90], 18 concrete steps descending
  //   flush from Y=-0.02 (Z=-1.90) to Y=-3.40 (Z=-6.70), steel handrails,
  //   bottom vestibule opening East to drive aisle + emerald EXIT sign.
  // -------------------------------------------------------------------
  const stairNode = 'B1_StairEntry';
  const sxMin = -8.28, sxMax = -6.08, sxMid = (sxMin + sxMax) * 0.5; // -7.18, width 2.20m
  const szTop = -1.90, szBot = -6.70;
  const numSteps = 18;
  const stepRise = (3.40 - 0.02) / numSteps; // 0.18778m (< 0.25m stepOffset!)
  const stepRun = (szTop - szBot) / numSteps; // 0.26667m
  for (let i = 0; i < numSteps; i++) {
    const yTop = -0.02 - i * stepRise;
    const zC = szTop - (i + 0.5) * stepRun;
    const blockH = Math.max(0.24, yTop - FB);
    // Solid tread resting down to FB on the lower side? Keep step thickness crisp 0.28m with sloped waist underneath
    b.box(mConcrete, 2.20, Math.min(0.28, blockH), stepRun + 0.015, sxMid, yTop - Math.min(0.28, blockH) * 0.5, zC, { node: stairNode, uvScale: 2.0 });
    // Subtle dark rubberized anti-slip nosing strip on every tread
    b.box(mDarkSteel, 2.16, 0.018, 0.045, sxMid, yTop + 0.002, zC - stepRun * 0.44, { node: stairNode });
  }
  // Dual sloped steel waist stringers underneath steps
  for (const wx of [sxMin + 0.10, sxMax - 0.10]) {
    b.tube(mConcreteWall, [[wx, -0.18, szTop], [wx, -1.86, (szTop + szBot) * 0.5], [wx, -3.40, szBot]], 0.14, { seg: 4, rs: 6, node: stairNode });
  }
  // Dual dark steel handrails + stanchions
  for (const hx of [sxMin + 0.14, sxMax - 0.14]) {
    b.tube(mDarkSteel, [[hx, 0.86, szTop], [hx, -0.83, (szTop + szBot) * 0.5], [hx, -2.50, szBot]], 0.026, { seg: 6, rs: 8, node: stairNode });
    for (let k = 0; k <= 4; k++) {
      const f = k / 4;
      const py = -0.02 - f * 3.38;
      const pz = szTop - f * (szTop - szBot);
      b.cyl(mDarkSteel, 0.018, 0.018, 0.88, hx, py + 0.44, pz, { seg: 6, node: stairNode });
    }
  }
  // Vestibule concrete walls wrapping shaft below B1 ceiling (top <= -0.25, clears Sàn đại sảnh!)
  b.box(mConcreteWall, 0.16, B_H, 6.90, -8.36, FB + B_H / 2, -5.35, { node: stairNode, uvScale: 3.0 }); // west Z[-8.80, -1.90]
  b.box(mConcreteWall, 2.48, B_H, 0.16, sxMid, FB + B_H / 2, -8.80, { node: stairNode, uvScale: 3.0 }); // north back wall
  b.box(mConcreteWall, 0.16, B_H, 4.95, -6.00, FB + B_H / 2, -4.375, { node: stairNode, uvScale: 3.0 }); // east stair wall Z[-6.85, -1.90]
  // Fire-door frame + emerald EXIT sign opening EAST onto bottom landing Z[-8.65, -6.85]
  b.box(mDarkSteel, 0.18, 2.24, 0.10, -6.00, FB + 1.12, -6.85, { node: stairNode });
  b.box(mDarkSteel, 0.18, 2.24, 0.10, -6.00, FB + 1.12, -8.65, { node: stairNode });
  b.box(mDarkSteel, 0.18, 0.12, 1.90, -6.00, FB + 2.24, -7.75, { node: stairNode });
  b.box(mDarkSteel, 0.14, 0.42, 1.00, -5.94, FB + 2.58, -7.75, { node: stairNode });
  b.plane(mSignExit, 0.92, 0.34, -5.86, FB + 2.58, -7.75, { node: stairNode, ry: Math.PI / 2 });
  b.plane(mSignExit, 0.92, 0.34, -6.02, FB + 2.58, -7.75, { node: stairNode, ry: -Math.PI / 2 });

  // Painted white parking lines, Hero H08 bay box & ExitRamp guide arrows
  const markNode = 'B1_FloorMarkings';
  const yM = FB + 0.008;
  // Hero bay H08 centered around (3.2, 2.5)
  b.box(mWhitePaint, 0.08, 0.01, 3.0, 1.9, yM, 2.5, { node: markNode });
  b.box(mWhitePaint, 0.08, 0.01, 3.0, 4.5, yM, 2.5, { node: markNode });
  b.box(mWhitePaint, 2.68, 0.01, 0.08, 3.2, yM, 4.0, { node: markNode });
  // Other bay lines
  for (const bx of [-3.4, 0.2, 5.2, 7.8, 10.4]) {
    b.box(mWhitePaint, 0.07, 0.01, 4.6, bx, yM, -5.8, { node: markNode });
  }
  // Center drive aisle dashed lines heading +X toward ExitRamp
  for (let dx = -7.0; dx <= 11.0; dx += 3.0) {
    b.box(mYellow, 1.4, 0.01, 0.09, dx, yM, -1.8, { node: markNode });
  }
  // Yellow pedestrian stripe from StairEntry east door (-5.6, -7.75) toward main aisle
  b.box(mYellow, 1.2, 0.01, 0.14, -5.1, yM, -7.75, { node: markNode });
  b.box(mYellow, 0.14, 0.01, 4.8, -4.1, yM, -5.2, { node: markNode });

  // Painted floor guide arrows curving from (14.6, -2.0) straight into ExitRamp mouth (16.2, -6.0)
  const addFloorArrow = (ax, az, yaw) => {
    const cs = Math.cos(yaw), sn = Math.sin(yaw);
    const p = (lx, lz) => [ax + lx * cs - lz * sn, yM + 0.002, az + lx * sn + lz * cs];
    b.box(mYellow, 0.18, 0.01, 0.72, ...p(0, 0), { node: markNode, ry: yaw });
    b.box(mYellow, 0.44, 0.01, 0.16, ...p(-0.12, 0.30), { node: markNode, ry: yaw - 0.75 });
    b.box(mYellow, 0.44, 0.01, 0.16, ...p(0.12, 0.30), { node: markNode, ry: yaw + 0.75 });
  };
  addFloorArrow(14.5, -2.0, -2.95); // points north-east toward ramp mouth
  addFloorArrow(14.9, -4.0, -2.70);
  addFloorArrow(15.3, -5.8, Math.PI * 0.5); // points straight East (+X) into ramp mouth

  // Wet puddles & oil sheen patches
  const pudNode = 'B1_Puddles';
  for (const [px, pz, pw, pd] of [
    [-6.2, -0.8, 2.8, 1.9],
    [-2.4, 5.4, 3.2, 2.1],
    [3.8, -1.2, 2.6, 1.8],
    [7.2, -4.6, 2.2, 1.6],
    [1.8, 8.8, 3.0, 2.2],
    [11.4, -2.0, 2.5, 2.4],
  ]) {
    b.box(mPuddle, pw, 0.006, pd, px, FB + 0.004, pz, { node: pudNode, r: 0.002 });
  }

  // 8 Square Pillars (H08 & H07 with signage textures + yellow-black bumper bands)
  const pillars = [
    { name: 'H08', x: 1.5, z: 1.2, tex: mPillarH08, ext: true },
    { name: 'H07', x: -4.8, z: 1.2, tex: mPillarH07, ext: true },
    { name: 'I07', x: -4.8, z: -5.8, tex: null, ext: false },
    { name: 'I08', x: 1.5, z: -5.8, tex: null, ext: false },
    { name: 'G07', x: -4.8, z: 7.6, tex: null, ext: true },
    { name: 'G08', x: 1.5, z: 7.6, tex: null, ext: false },
    { name: 'H09', x: 8.4, z: 1.2, tex: null, ext: false },
    { name: 'G09', x: 8.4, z: 7.6, tex: null, ext: false },
  ];
  for (const p of pillars) {
    const pn = `B1_Pillar_${p.name}`;
    b.box(mConcreteWall, 0.62, B_H, 0.62, p.x, FB + B_H / 2, p.z, { node: pn, uvScale: 2.0 });
    b.box(mYellow, 0.65, 0.56, 0.65, p.x, FB + 0.52, p.z, { node: pn });
    b.box(mDarkSteel, 0.66, 0.14, 0.66, p.x, FB + 0.34, p.z, { node: pn });
    b.box(mDarkSteel, 0.66, 0.14, 0.66, p.x, FB + 0.62, p.z, { node: pn });
    if (p.tex) {
      b.plane(p.tex, 0.60, 0.60, p.x, FB + 1.55, p.z - 0.318, { node: pn, ry: Math.PI });
      b.plane(p.tex, 0.60, 0.60, p.x - 0.318, FB + 1.55, p.z, { node: pn, ry: -Math.PI / 2 });
      b.plane(p.tex, 0.60, 0.60, p.x + 0.318, FB + 1.55, p.z, { node: pn, ry: Math.PI / 2 });
      b.plane(p.tex, 0.60, 0.60, p.x, FB + 1.55, p.z + 0.318, { node: pn });
    }
    if (p.ext) {
      b.cyl(mRedPlastic, 0.08, 0.08, 0.44, p.x, FB + 1.06, p.z - 0.40, { node: pn, seg: 12 });
      b.cyl(mDarkSteel, 0.03, 0.04, 0.09, p.x, FB + 1.31, p.z - 0.40, { node: pn, seg: 10 });
    }
  }

  // Overhead Red PCCC Fire Sprinkler Pipes & Cable Trays
  const pipeNode = 'B1_OverheadMEP';
  for (const pz of [-2.4, 4.4, 10.6]) {
    b.cyl(mPipeRed, 0.065, 0.065, bw - 0.8, cx, FB + 2.82, pz, { node: pipeNode, rz: Math.PI / 2, seg: 10 });
    for (let px = -11; px <= 13; px += 6) {
      b.box(mDarkSteel, 0.06, 0.34, 0.16, px, FB + 2.98, pz, { node: pipeNode });
    }
  }
  b.box(mDarkSteel, bw - 0.8, 0.06, 0.42, cx, FB + 2.66, -1.5, { node: pipeNode });

  // Ceiling Linear Fluorescent Fixtures
  const fixCoords = [
    [-7.5, -2.0, true], [-1.5, -2.0, false], [4.8, -2.0, true], [11.2, -2.0, true],
    [-7.5, 5.2, false], [-1.5, 5.2, true], [4.8, 5.2, false], [11.2, 5.2, false],
  ];
  for (const [fx, fz, on] of fixCoords) {
    b.box(mDarkSteel, 1.36, 0.05, 0.16, fx, FB + B_H - 0.06, fz, { node: pipeNode });
    b.box(on ? mFluoroOn : mFluoroOff, 1.24, 0.035, 0.09, fx, FB + B_H - 0.10, fz, { node: pipeNode });
  }

  // Hanging Green Exit Signs leading +X toward ExitRamp mouth
  for (const [sx, sz] of [[-1.5, -1.9], [6.2, -1.9], [14.2, -5.8]]) {
    b.cyl(mDarkSteel, 0.015, 0.015, 0.45, sx - 0.42, FB + 2.92, sz, { node: pipeNode, seg: 6 });
    b.cyl(mDarkSteel, 0.015, 0.015, 0.45, sx + 0.42, FB + 2.92, sz, { node: pipeNode, seg: 6 });
    b.box(mDarkSteel, 1.12, 0.44, 0.08, sx, FB + 2.52, sz, { node: pipeNode });
    b.plane(mSignExit, 1.06, 0.38, sx, FB + 2.52, sz - 0.045, { node: pipeNode, ry: Math.PI });
    b.plane(mSignExit, 1.06, 0.38, sx, FB + 2.52, sz + 0.045, { node: pipeNode });
  }

  // -------------------------------------------------------------------
  // B1_ExitRamp (underground X[15.65, 25.55], Y <= -0.25, strictly below Nền cánh nhà)
  // + B1_ExteriorApron (surface exit X[25.55, 32.00], strictly outside Nền cánh nhà X<=24.00)
  // -------------------------------------------------------------------
  const rampNode = 'B1_ExitRamp';
  const apronNode = 'B1_ExteriorApron';
  const ySplit = -3.40 + ((25.55 - 16.00) / (28.60 - 16.00)) * (3.30); // -0.8988m (well below -0.24!)
  // Underground sloped ramp section (Y in [-3.68, -0.89])
  b.slopeSlabX(mConcrete, 16.00, -3.40, 25.55, ySplit, -8.50, -3.50, 0.28, { node: rampNode, uvScale: 2.5 });
  b.slopeSlabX(mYellow, 16.00, -3.388, 25.55, ySplit + 0.012, -8.42, -8.28, 0.015, { node: rampNode });
  b.slopeSlabX(mYellow, 16.00, -3.388, 25.55, ySplit + 0.012, -3.72, -3.58, 0.015, { node: rampNode });

  // Retaining walls strictly <= -0.25 under building/site base (X[15.85, 25.55])
  for (const wz of [-8.62, -3.38]) {
    b.quadWallZ(mConcreteWall, 15.85, 25.55, -3.68, ySplit - 0.28, -0.25, -0.25, wz, 0.24, { node: rampNode, uvScale: 3.0 });
  }
  // Red-white boom barrier cleanly framing ramp mouth (X=15.65, Z[-8.2, -3.8], Y <= -2.28)
  b.box(mYellow, 0.34, 1.12, 0.34, 15.65, FB + 0.56, -8.15, { node: rampNode });
  for (let i = 0; i < 6; i++) {
    b.box(i % 2 === 0 ? mRedPlastic : mWhitePaint, 0.12, 0.11, 0.68, 15.65, FB + 1.05, -7.60 + i * 0.68, { node: rampNode });
  }

  // Exterior surface continuation strictly outside X >= 25.55 (0.0m overlap with Nền cánh nhà!)
  b.slopeSlabX(mConcrete, 25.55, ySplit, 28.60, -0.10, -8.50, -3.50, 0.28, { node: apronNode, uvScale: 2.5 });
  b.slopeSlabX(mYellow, 25.55, ySplit + 0.012, 28.60, -0.088, -8.42, -8.28, 0.015, { node: apronNode });
  b.slopeSlabX(mYellow, 25.55, ySplit + 0.012, 28.60, -0.088, -3.72, -3.58, 0.015, { node: apronNode });
  b.box(mConcrete, 3.40, 0.15, 5.60, 30.30, -0.175, -6.00, { node: apronNode, uvScale: 2.5 });
  b.box(mConcrete, 3.00, 0.15, 0.30, 27.10, -0.175, -8.65, { node: apronNode, uvScale: 2.0 });
  b.box(mConcrete, 3.00, 0.15, 0.30, 27.10, -0.175, -3.35, { node: apronNode, uvScale: 2.0 });
  b.box(mDarkSteel, 0.22, 0.018, 4.90, 28.72, -0.098, -6.00, { node: apronNode });
  for (const wz of [-8.62, -3.38]) {
    b.box(mConcreteWall, 6.40, 1.30, 0.24, 28.80, 0.40, wz, { node: apronNode, uvScale: 3.0 });
    b.box(mYellow, 6.44, 0.08, 0.28, 28.80, 1.09, wz, { node: apronNode });
  }
  for (const bz of [-8.18, -3.82]) {
    b.cyl(mYellow, 0.11, 0.12, 0.85, 29.80, 0.325, bz, { node: apronNode, seg: 8 });
    b.cyl(mDarkSteel, 0.115, 0.115, 0.14, 29.80, 0.56, bz, { node: apronNode, seg: 8 });
  }
}

// =====================================================================
// 2B. FLOOR 3 ZOMBIE-FLOODED STAIR A BARRICADE (Y = 7.25, detour to Stair B)
//     Clear of VCLVerification F6-F7 stairwell route (Y >= 16.40)
// =====================================================================
{
  const f3n = 'Floor3_DetourBarricade';
  const F3 = 7.25;
  // Overturned hallway bench + stacked moving cartons jamming Stair A descent below Floor 3
  b.box(mWalnut, 1.45, 0.07, 0.48, -6.45, F3 + 0.34, -2.55, { node: f3n, rx: 0.92, ry: 0.24 });
  b.box(mDarkSteel, 0.06, 0.46, 0.44, -7.02, F3 + 0.24, -2.50, { node: f3n, rx: 0.92, ry: 0.24 });
  b.box(mDarkSteel, 0.06, 0.46, 0.44, -5.88, F3 + 0.24, -2.62, { node: f3n, rx: 0.92, ry: 0.24 });
  b.box(mKraft, 0.62, 0.54, 0.52, -7.45, F3 + 0.27, -2.95, { node: f3n, ry: -0.35 });
  b.box(mKraft, 0.54, 0.46, 0.48, -7.35, F3 + 0.76, -2.92, { node: f3n, ry: 0.18 });
  b.box(mKraft, 0.58, 0.48, 0.46, -5.42, F3 + 0.24, -2.85, { node: f3n, ry: 0.42 });
  // Red-white hazard barricade rail across Stair A south mouth
  b.box(mYellow, 0.12, 0.96, 0.12, -7.85, F3 + 0.48, -2.18, { node: f3n });
  b.box(mYellow, 0.12, 0.96, 0.12, -5.05, F3 + 0.48, -2.18, { node: f3n });
  for (let i = 0; i < 6; i++) {
    b.box(i % 2 === 0 ? mRedPlastic : mWhitePaint, 0.46, 0.12, 0.06, -7.60 + i * 0.46, F3 + 0.86, -2.18, { node: f3n });
  }
  // Emergency glowing EXIT detour sign on Floor 3 wall pointing toward Stair B west hallway
  b.box(mDarkSteel, 0.96, 0.36, 0.07, -5.15, F3 + 2.15, -1.62, { node: f3n });
  b.plane(mSignExit, 0.90, 0.30, -5.15, F3 + 2.15, -1.58, { node: f3n });
}

// =====================================================================
// 3. GENERATOR / UTILITY ROOM B1 (uX in [-13.8, -9.0], uZ in [4.8, 10.4])
//    Crisp steel wire-mesh cage bars (replaces hazy translucent pane)
// =====================================================================
{
  const gn = 'B1_GeneratorRoom';
  // North & South concrete walls
  b.box(mConcreteWall, 4.9, B_H, 0.22, -11.4, FB + B_H / 2, 4.8, { node: gn, uvScale: 2.5 });
  b.box(mConcreteWall, 4.9, B_H, 0.22, -11.4, FB + B_H / 2, 10.4, { node: gn, uvScale: 2.5 });
  // East steel frame posts + crisp wire-mesh cage bars (clear sightline into generator!)
  b.box(mDarkSteel, 0.08, B_H, 0.12, -9.0, FB + B_H / 2, 4.88, { node: gn });
  b.box(mDarkSteel, 0.08, B_H, 0.12, -9.0, FB + B_H / 2, 6.56, { node: gn });
  b.box(mDarkSteel, 0.08, B_H, 0.12, -9.0, FB + B_H / 2, 8.04, { node: gn });
  b.box(mDarkSteel, 0.08, B_H, 0.12, -9.0, FB + B_H / 2, 10.32, { node: gn });
  const addCageBars = (nodeName, z0, z1, y0, y1) => {
    const nV = Math.max(3, Math.round((z1 - z0) / 0.28));
    for (let i = 1; i < nV; i++) {
      const z = z0 + ((z1 - z0) * i) / nV;
      b.box(mDarkSteel, 0.016, y1 - y0, 0.016, -9.0, (y0 + y1) * 0.5, z, { node: nodeName });
    }
    const nH = Math.max(2, Math.round((y1 - y0) / 0.38));
    for (let j = 1; j < nH; j++) {
      const y = y0 + ((y1 - y0) * j) / nH;
      b.box(mDarkSteel, 0.016, 0.016, z1 - z0, -9.0, y, (z0 + z1) * 0.5, { node: nodeName });
    }
  };
  addCageBars(gn, 4.92, 6.52, FB + 0.08, FB + B_H - 0.08);
  addCageBars(gn, 8.08, 10.28, FB + 0.08, FB + B_H - 0.08);
  addCageBars(gn, 6.60, 8.00, FB + 2.18, FB + B_H - 0.08);
  // Locked mesh door leaf (named separately for gameplay swing/open!)
  b.box(mDarkSteel, 0.06, 2.15, 0.08, -9.0, FB + 1.075, 6.66, { node: 'B1_GeneratorDoor' });
  b.box(mDarkSteel, 0.06, 2.15, 0.08, -9.0, FB + 1.075, 7.94, { node: 'B1_GeneratorDoor' });
  b.box(mDarkSteel, 0.06, 0.08, 1.36, -9.0, FB + 2.12, 7.30, { node: 'B1_GeneratorDoor' });
  b.box(mDarkSteel, 0.06, 0.08, 1.36, -9.0, FB + 0.08, 7.30, { node: 'B1_GeneratorDoor' });
  addCageBars('B1_GeneratorDoor', 6.70, 7.90, FB + 0.12, FB + 2.08);
  b.box(mYellow, 0.09, 0.14, 0.10, -8.92, FB + 1.04, 7.82, { node: 'B1_GeneratorDoor' });
  // Warning sign facing +X toward basement aisle
  b.plane(mSignGen, 0.96, 0.48, -8.90, FB + 1.66, 5.72, { node: gn, ry: Math.PI / 2 });

  // Raised concrete plinth curb under diesel generator
  b.box(mConcrete, 2.25, 0.14, 3.05, -12.3, FB + 0.07, 7.55, { node: gn, uvScale: 1.8 });
  b.box(mDarkSteel, 1.98, 0.03, 2.68, -12.3, FB + 0.155, 7.55, { node: gn });
  b.box(mOilGrime, 1.45, 0.008, 1.85, -11.4, FB + 0.005, 7.25, { node: gn });
  b.box(mOilGrime, 0.95, 0.008, 0.90, -12.6, FB + 0.005, 9.65, { node: gn });

  // Diesel Backup Generator on plinth
  b.box(mYellow, 1.85, 1.28, 2.55, -12.3, FB + 0.78, 7.55, { node: gn, r: 0.04 });
  b.box(mDarkSteel, 1.90, 0.14, 2.60, -12.3, FB + 0.22, 7.55, { node: gn });
  for (let i = 0; i < 6; i++) {
    b.box(mDarkSteel, 0.04, 0.04, 0.78, -11.35, FB + 0.48 + i * 0.11, 8.32, { node: gn });
  }
  b.box(mDarkSteel, 0.06, 0.56, 0.72, -11.34, FB + 1.02, 7.45, { node: gn });
  b.box(mAmberLed, 0.04, 0.06, 0.06, -11.30, FB + 1.16, 7.24, { node: gn });
  b.box(mGreenLed, 0.04, 0.04, 0.04, -11.30, FB + 1.05, 7.24, { node: gn });
  b.cyl(mDarkSteel, 0.12, 0.12, 0.58, -12.8, FB + 1.72, 6.55, { node: gn, seg: 10 });
  b.cyl(mMetal, 0.08, 0.08, 1.12, -12.8, FB + 2.54, 6.55, { node: gn, seg: 8 });

  // Ventilation louver grille mounted on north wall (Z=4.93)
  b.box(mDarkSteel, 1.28, 0.62, 0.08, -12.6, FB + 2.38, 4.94, { node: gn });
  for (let s = 0; s < 5; s++) {
    b.box(mMetal, 1.18, 0.04, 0.09, -12.6, FB + 2.18 + s * 0.10, 4.95, { node: gn, rx: 0.42 });
  }

  // Wall electrical breaker panel + indicator lamps + vertical steel conduits
  b.box(mBreakerGrey, 0.84, 1.08, 0.24, -10.4, FB + 1.62, 5.02, { node: gn, r: 0.01 });
  b.box(mDarkSteel, 0.04, 0.22, 0.04, -10.08, FB + 1.60, 5.15, { node: gn });
  b.box(mRedLed, 0.04, 0.04, 0.03, -10.65, FB + 1.98, 5.15, { node: gn });
  b.box(mGreenLed, 0.04, 0.04, 0.03, -10.55, FB + 1.98, 5.15, { node: gn });
  b.box(mYellow, 0.18, 0.16, 0.02, -10.28, FB + 1.92, 5.15, { node: gn });
  for (const cx of [-10.62, -10.40, -10.18]) {
    b.cyl(mMetal, 0.022, 0.022, 0.98, cx, FB + 2.62, 4.98, { node: gn, seg: 6 });
  }

  // Power cables (optimized segs)
  b.tube(mBlackRubber, [
    [-11.35, FB + 0.36, 6.80],
    [-10.85, FB + 0.08, 6.20],
    [-10.40, FB + 0.08, 5.40],
    [-10.40, FB + 1.12, 5.06],
  ], 0.034, { seg: 8, rs: 6, node: gn });
  b.tube(mBlackRubber, [
    [-11.35, FB + 0.30, 7.05],
    [-10.65, FB + 0.06, 6.45],
    [-10.15, FB + 0.06, 5.45],
    [-10.15, FB + 1.12, 5.06],
  ], 0.026, { seg: 8, rs: 6, node: gn });
  b.torus(mBlackRubber, 0.28, 0.036, -10.55, FB + 0.036, 5.75, { node: gn, rx: Math.PI / 2, rs: 5, ts: 12 });
  b.torus(mBlackRubber, 0.22, 0.032, -10.55, FB + 0.078, 5.75, { node: gn, rx: Math.PI / 2, rs: 5, ts: 12 });
  b.box(mDarkSteel, 0.38, 0.06, 4.20, -10.40, FB + 2.66, 3.00, { node: gn });
  b.box(mDarkSteel, 0.04, 0.12, 4.20, -10.59, FB + 2.71, 3.00, { node: gn });
  b.box(mDarkSteel, 0.04, 0.12, 4.20, -10.21, FB + 2.71, 3.00, { node: gn });

  // 3 Ribbed 200L Diesel Drums (optimized seg=12, ts=12)
  const addDrum = (ux, uz, mat) => {
    const h = 0.88, r = 0.29;
    b.cyl(mat, r, r, h, ux, FB + h * 0.5, uz, { node: gn, seg: 12 });
    for (const ry of [0.30, 0.58]) {
      b.torus(mat, r + 0.008, 0.014, ux, FB + ry, uz, { node: gn, rx: Math.PI / 2, rs: 5, ts: 12 });
    }
    b.cyl(mDarkSteel, 0.035, 0.035, 0.04, ux + 0.12, FB + h + 0.015, uz + 0.08, { node: gn, seg: 6 });
    b.cyl(mMetal, 0.024, 0.024, 0.035, ux - 0.12, FB + h + 0.012, uz - 0.08, { node: gn, seg: 6 });
  };
  addDrum(-13.15, 9.65, mDrumBlue);
  addDrum(-12.48, 9.75, mDrumBlue);
  addDrum(-12.95, 5.65, mDrumRust);

  // Steel shelf & loot (Red 5L jerrycan + coiled siphon hose + medkit)
  b.box(mDarkSteel, 0.68, 0.04, 1.65, -10.55, FB + 0.86, 9.45, { node: gn });
  for (const [lx, lz] of [[-0.3, -0.78], [0.3, -0.78], [-0.3, 0.78], [0.3, 0.78]]) {
    b.box(mDarkSteel, 0.04, 0.86, 0.04, -10.55 + lx, FB + 0.43, 9.45 + lz, { node: gn });
  }
  b.box(mRedPlastic, 0.24, 0.36, 0.32, -10.52, FB + 1.06, 9.02, { node: 'B1_Jerrycan', r: 0.025 });
  b.cyl(mYellow, 0.04, 0.04, 0.08, -10.48, FB + 1.28, 9.10, { node: 'B1_Jerrycan', seg: 8 });
  b.torus(mHoseAmber, 0.20, 0.024, -10.48, FB + 0.92, 9.65, { node: 'B1_SiphonHose', rx: Math.PI / 2, rs: 5, ts: 12 });
  b.torus(mHoseAmber, 0.14, 0.022, -10.48, FB + 0.95, 9.65, { node: 'B1_SiphonHose', rx: Math.PI / 2, rs: 5, ts: 12 });
  b.box(mMedkitWhite, 0.26, 0.11, 0.20, -10.52, FB + 0.94, 10.05, { node: 'B1_Medkit', r: 0.015 });
  b.box(mRedPlastic, 0.09, 0.02, 0.03, -10.52, FB + 1.00, 10.05, { node: 'B1_Medkit' });
}

// =====================================================================
// 4. UPGRADED VN SCOOTERS (Honda Wave / Vision / Lead silhouettes)
//    EXACT original coordinates preserved untouched!
// =====================================================================
function addMotorbike(nodeName, bodyMat, ux, uz, yawRad, opts = {}) {
  const cs = Math.cos(yawRad), sn = Math.sin(yawRad);
  const tr = (lx, ly, lz) => [ux + lx * cs - lz * sn, FB + ly, uz + lx * sn + lz * cs];
  const lean = opts.lean ?? 0;

  // Spoked alloy wheels (tire torus + rim + 5 spokes + brake hub)
  for (const lz of [-0.66, 0.68]) {
    const [wx, wy, wz] = tr(0, 0.28, lz);
    b.torus(mBlackRubber, 0.225, 0.055, wx, wy, wz, { node: nodeName, ry: yawRad + Math.PI / 2, rs: 8, ts: 18 });
    b.torus(mMetal, 0.175, 0.018, wx, wy, wz, { node: nodeName, ry: yawRad + Math.PI / 2, rs: 6, ts: 16 });
    b.cyl(mDarkSteel, 0.058, 0.058, 0.075, wx, wy, wz, { node: nodeName, ry: yawRad, rz: Math.PI / 2, seg: 10 });
    for (let s = 0; s < 5; s++) {
      const a = (s / 5) * Math.PI * 2;
      b.box(mMetal, 0.03, 0.34, 0.018, wx, wy, wz, { node: nodeName, ry: yawRad, rx: a });
    }
  }

  // Dual telescopic front fork tubes + curved front mudguard
  for (const fxOff of [-0.075, 0.075]) {
    b.cyl(mChrome, 0.019, 0.019, 0.56, ...tr(fxOff, 0.52, 0.56), { node: nodeName, ry: yawRad, rx: -0.34, rz: lean, seg: 8 });
  }
  b.box(bodyMat, 0.15, 0.06, 0.34, ...tr(0, 0.55, 0.68), { node: nodeName, ry: yawRad, rx: -0.18, rz: lean, r: 0.025 });

  // Step-through low floorboard & rubberized foot mat
  b.box(mPlasticDark, 0.36, 0.09, 0.48, ...tr(0, 0.30, 0.14), { node: nodeName, ry: yawRad, rz: lean, r: 0.025 });
  b.box(bodyMat, 0.40, 0.11, 0.50, ...tr(0, 0.28, 0.14), { node: nodeName, ry: yawRad, rz: lean, r: 0.03 });

  // Sculpted rear side fairings tapering toward tail + dark under-chassis engine shroud
  b.box(mDarkSteel, 0.28, 0.24, 0.46, ...tr(0, 0.34, -0.36), { node: nodeName, ry: yawRad, rz: lean, r: 0.04 });
  b.box(bodyMat, 0.42, 0.34, 0.72, ...tr(0, 0.62, -0.34), { node: nodeName, ry: yawRad, rx: 0.08, rz: lean, r: 0.075 });
  b.box(bodyMat, 0.34, 0.24, 0.28, ...tr(0, 0.72, -0.64), { node: nodeName, ry: yawRad, rx: 0.24, rz: lean, r: 0.05 });

  // Curved raked front leg shield / apron + inner dark glovebox panel
  b.box(bodyMat, 0.44, 0.62, 0.22, ...tr(0, 0.66, 0.43), { node: nodeName, ry: yawRad, rx: -0.28, rz: lean, r: 0.065 });
  b.box(mPlasticDark, 0.36, 0.46, 0.10, ...tr(0, 0.64, 0.32), { node: nodeName, ry: yawRad, rx: -0.28, rz: lean, r: 0.03 });

  // Handlebar fairing cowl, steel bar, rubber grips & mirrors
  b.box(bodyMat, 0.42, 0.15, 0.18, ...tr(0, 1.03, 0.41), { node: nodeName, ry: yawRad, rz: lean, r: 0.05 });
  b.cyl(mDarkSteel, 0.018, 0.018, 0.66, ...tr(0, 1.03, 0.37), { node: nodeName, ry: yawRad, rz: Math.PI / 2, seg: 8 });
  for (const side of [-0.29, 0.29]) {
    b.cyl(mBlackRubber, 0.022, 0.022, 0.12, ...tr(side, 1.03, 0.37), { node: nodeName, ry: yawRad, rz: Math.PI / 2, seg: 8 });
    b.cyl(mChrome, 0.007, 0.007, 0.22, ...tr(side * 0.85, 1.15, 0.39), { node: nodeName, ry: yawRad, rz: side > 0 ? -0.25 : 0.25, seg: 6 });
    b.box(mDarkSteel, 0.115, 0.072, 0.022, ...tr(side * 0.96, 1.25, 0.40), { node: nodeName, ry: yawRad, r: 0.015 });
  }

  // Headlight bezel & lens
  b.box(mDarkSteel, 0.24, 0.13, 0.04, ...tr(0, 0.98, 0.50), { node: nodeName, ry: yawRad, r: 0.02 });
  b.box(opts.headlight ? mHeadlight : mMetal, 0.19, 0.095, 0.045, ...tr(0, 0.98, 0.51), { node: nodeName, ry: yawRad, r: 0.015 });
  // Lower apron accent lights
  for (const sx of [-0.14, 0.14]) {
    b.box(mMetal, 0.07, 0.10, 0.03, ...tr(sx, 0.72, 0.52), { node: nodeName, ry: yawRad, rx: -0.28, r: 0.01 });
  }

  // Under-seat bucket & seat (hinged upright open on SiphonBike1/2!)
  if (opts.openSeat) {
    // Dark recessed storage bucket + exposed red fuel cap
    b.box(mBlackRubber, 0.28, 0.10, 0.48, ...tr(0, 0.76, -0.22), { node: nodeName, ry: yawRad, r: 0.02 });
    b.cyl(mRedPlastic, 0.056, 0.056, 0.052, ...tr(0, 0.80, -0.34), { node: nodeName, seg: 10 });
    // Hinged seat propped open forward ~52 deg
    b.box(mBlackRubber, 0.34, 0.075, 0.70, ...tr(0, 1.04, 0.02), { node: nodeName, ry: yawRad, rx: -0.88, r: 0.028 });
  } else {
    b.box(mBlackRubber, 0.35, 0.088, 0.72, ...tr(0, 0.82, -0.24), { node: nodeName, ry: yawRad, rz: lean, r: 0.032 });
  }

  // Rear passenger grab rail (arched chrome bar behind seat)
  b.tube(mChrome, [
    tr(-0.15, 0.79, -0.50),
    tr(-0.13, 0.86, -0.74),
    tr(0.0, 0.87, -0.79),
    tr(0.13, 0.86, -0.74),
    tr(0.15, 0.79, -0.50),
  ], 0.014, { seg: 8, rs: 6, node: nodeName });

  // Chrome exhaust pipe + angled muffler + brushed heat shield on right side (+X)
  b.cyl(mChrome, 0.022, 0.022, 0.42, ...tr(0.19, 0.24, -0.20), { node: nodeName, ry: yawRad, rx: Math.PI / 2 - 0.14, seg: 8 });
  b.cyl(mDarkSteel, 0.048, 0.052, 0.48, ...tr(0.22, 0.33, -0.54), { node: nodeName, ry: yawRad, rx: Math.PI / 2 - 0.24, seg: 10 });
  b.box(mMetal, 0.018, 0.085, 0.36, ...tr(0.27, 0.34, -0.52), { node: nodeName, ry: yawRad, rx: -0.24, r: 0.008 });

  // Taillight, rear fender & Cần Thơ license plate
  b.box(mTailLight, 0.18, 0.075, 0.045, ...tr(0, 0.76, -0.76), { node: nodeName, ry: yawRad, r: 0.01 });
  b.box(mPlasticDark, 0.14, 0.24, 0.035, ...tr(0, 0.56, -0.82), { node: nodeName, ry: yawRad, rx: 0.35 });
  b.box(mPlateWhite, 0.15, 0.11, 0.012, ...tr(0, 0.62, -0.84), { node: nodeName, ry: yawRad, rx: 0.35 });

  // Angled steel kickstand touching FB = -3.40
  b.cyl(mDarkSteel, 0.010, 0.010, 0.32, ...tr(-0.18, 0.13, -0.05), { node: nodeName, ry: yawRad, rz: 0.52, rx: -0.20, seg: 6 });

  if (opts.blinker) {
    for (const side of [-0.21, 0.21]) {
      b.box(mAmberLed, 0.058, 0.048, 0.048, ...tr(side, 0.88, 0.50), { node: 'B1_AlarmBlinkers', ry: yawRad });
      b.box(mAmberLed, 0.058, 0.048, 0.048, ...tr(side, 0.75, -0.74), { node: 'B1_AlarmBlinkers', ry: yawRad });
    }
  }
}

addMotorbike('B1_HeroBikeH08', mBikeHero, 3.2, 2.5, Math.PI * 0.5, { headlight: true });
addMotorbike('B1_MotorbikeAlarm', mBikeAlarm, -4.5, 6.2, -0.55, { lean: 0.14, blinker: true });
addMotorbike('B1_SiphonBike1', mBikeSiphon1, 8.5, -3.2, 0.35, { openSeat: true });
addMotorbike('B1_SiphonBike2', mBikeSiphon2, -1.2, 10.0, -1.15, { openSeat: true });

// =====================================================================
// 5. FOUR UPGRADED PARKED SEDANS (Stealth cover, zero pillar overlap!)
// =====================================================================
function addSedan(nodeName, bodyMat, ux, uz, yawRad) {
  const cs = Math.cos(yawRad), sn = Math.sin(yawRad);
  const tr = (lx, ly, lz) => [ux + lx * cs - lz * sn, FB + ly, uz + lx * sn + lz * cs];

  // Sculpted lower chassis + rocker skirt + slightly tapered hood & trunk deck
  b.box(bodyMat, 1.80, 0.50, 4.18, ...tr(0, 0.50, 0), { node: nodeName, ry: yawRad, r: 0.08 });
  b.box(mPlasticDark, 1.82, 0.10, 3.92, ...tr(0, 0.24, 0), { node: nodeName, ry: yawRad, r: 0.02 });
  // Hood bevel sloping gently forward (+Z) & trunk deck bevel (-Z)
  b.box(bodyMat, 1.72, 0.16, 1.18, ...tr(0, 0.76, 1.38), { node: nodeName, ry: yawRad, rx: 0.10, r: 0.06 });
  b.box(bodyMat, 1.72, 0.16, 0.88, ...tr(0, 0.79, -1.48), { node: nodeName, ry: yawRad, rx: -0.06, r: 0.06 });

  // Cabin greenhouse roof + pillars + sloped windshield & rear back glass
  b.box(bodyMat, 1.48, 0.10, 1.62, ...tr(0, 1.36, -0.22), { node: nodeName, ry: yawRad, r: 0.05 });
  b.box(mCarGlass, 1.46, 0.44, 1.56, ...tr(0, 1.09, -0.22), { node: nodeName, ry: yawRad, r: 0.04 });
  // Sloped windshield (+Z) & rear glass (-Z)
  b.box(mCarGlass, 1.40, 0.56, 0.06, ...tr(0, 1.08, 0.74), { node: nodeName, ry: yawRad, rx: -0.78 });
  b.box(mCarGlass, 1.38, 0.54, 0.06, ...tr(0, 1.10, -1.16), { node: nodeName, ry: yawRad, rx: 0.82 });
  // A / B / C roof pillars
  for (const sx of [-0.71, 0.71]) {
    b.box(bodyMat, 0.09, 0.56, 0.08, ...tr(sx, 1.10, 0.72), { node: nodeName, ry: yawRad, rx: -0.78 });
    b.box(mPlasticDark, 0.06, 0.46, 0.10, ...tr(sx, 1.10, -0.14), { node: nodeName, ry: yawRad });
    b.box(bodyMat, 0.10, 0.54, 0.16, ...tr(sx, 1.10, -1.12), { node: nodeName, ry: yawRad, rx: 0.82 });
    // Wing mirrors
    b.box(bodyMat, 0.22, 0.11, 0.14, ...tr(sx * 1.34, 0.90, 0.58), { node: nodeName, ry: yawRad, r: 0.03 });
    // Subtle door seam accents & handles
    b.box(mDarkSteel, 0.015, 0.03, 0.14, ...tr(sx * 1.28, 0.74, -0.02), { node: nodeName, ry: yawRad });
    b.box(mDarkSteel, 0.015, 0.03, 0.14, ...tr(sx * 1.28, 0.74, -0.86), { node: nodeName, ry: yawRad });
    b.box(mDarkSteel, 0.012, 0.44, 0.018, ...tr(sx * 1.27, 0.56, -0.14), { node: nodeName, ry: yawRad });
  }
  // Roof shark-fin antenna
  b.box(bodyMat, 0.04, 0.10, 0.16, ...tr(0, 1.44, -0.84), { node: nodeName, ry: yawRad, rx: -0.35, r: 0.01 });

  // Front & rear sculpted bumpers + recessed grille + Cần Thơ plates
  b.box(bodyMat, 1.80, 0.26, 0.22, ...tr(0, 0.36, 2.08), { node: nodeName, ry: yawRad, r: 0.06 });
  b.box(bodyMat, 1.80, 0.28, 0.22, ...tr(0, 0.38, -2.08), { node: nodeName, ry: yawRad, r: 0.06 });
  b.box(mBlackRubber, 0.92, 0.20, 0.08, ...tr(0, 0.50, 2.13), { node: nodeName, ry: yawRad, r: 0.02 });
  b.box(mChrome, 0.88, 0.028, 0.09, ...tr(0, 0.52, 2.14), { node: nodeName, ry: yawRad });
  b.box(mPlateWhite, 0.46, 0.12, 0.02, ...tr(0, 0.34, 2.20), { node: nodeName, ry: yawRad });
  b.box(mPlateWhite, 0.42, 0.12, 0.02, ...tr(0, 0.62, -2.14), { node: nodeName, ry: yawRad });

  // Wheel arch flares, dark recessed wells, rubber tires, alloy rims & 5 spokes
  for (const [wx0, wz0] of [[-0.84, -1.32], [0.84, -1.32], [-0.84, 1.32], [0.84, 1.32]]) {
    const outX = wx0 > 0 ? 1 : -1;
    // Wheel arch flare
    b.torus(bodyMat, 0.37, 0.048, ...tr(wx0 + outX * 0.03, 0.34, wz0), { node: nodeName, ry: yawRad + Math.PI / 2, arc: Math.PI, rs: 6, ts: 14 });
    // Tire + alloy rim + 5 spokes
    b.cyl(mBlackRubber, 0.32, 0.32, 0.23, ...tr(wx0, 0.32, wz0), { node: nodeName, ry: yawRad, rz: Math.PI / 2, seg: 16 });
    b.cyl(mMetal, 0.20, 0.20, 0.245, ...tr(wx0, 0.32, wz0), { node: nodeName, ry: yawRad, rz: Math.PI / 2, seg: 12 });
    b.cyl(mDarkSteel, 0.06, 0.06, 0.258, ...tr(wx0, 0.32, wz0), { node: nodeName, ry: yawRad, rz: Math.PI / 2, seg: 8 });
    for (let s = 0; s < 5; s++) {
      const a = (s / 5) * Math.PI * 2;
      b.box(mChrome, 0.255, 0.034, 0.34, ...tr(wx0, 0.32, wz0), { node: nodeName, ry: yawRad, rx: a });
    }
  }

  // Headlight & taillight clusters
  for (const sx of [-0.62, 0.62]) {
    b.box(mDarkSteel, 0.42, 0.16, 0.06, ...tr(sx, 0.62, 2.09), { node: nodeName, ry: yawRad, r: 0.02 });
    b.box(mWhitePaint, 0.34, 0.10, 0.055, ...tr(sx, 0.62, 2.11), { node: nodeName, ry: yawRad, r: 0.015 });
    b.box(mDarkSteel, 0.44, 0.15, 0.06, ...tr(sx, 0.66, -2.09), { node: nodeName, ry: yawRad, r: 0.02 });
    b.box(mTailLight, 0.36, 0.10, 0.055, ...tr(sx, 0.66, -2.11), { node: nodeName, ry: yawRad, r: 0.01 });
  }
}

addSedan('B1_Sedan1', mSedanColors[0], -1.6, -5.6, Math.PI * 0.5); // Shifted west clear of I08 & I07!
addSedan('B1_Sedan2', mSedanColors[1], 6.4, 5.2, 0.06);
addSedan('B1_Sedan3', mSedanColors[2], 11.8, 1.5, Math.PI * 0.5);
addSedan('B1_Sedan4', mSedanColors[3], -10.8, -8.5, -0.05);        // Shifted west clear of B1_StairEntry!

// Write GLB & preserve existing Unity glTFast .meta untouched
const glbBuf = b.buildGLB();
fs.writeFileSync(OUT_GLB, glbBuf);

if (!fs.existsSync(OUT_META)) {
  const guid = crypto.randomBytes(16).toString('hex');
  const meta = `fileFormatVersion: 2
guid: ${guid}
ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 2
  userData: 
  assetBundleName: 
  assetBundleVariant: 
  script: {fileID: 11500000, guid: 715df9372183c47e389bb6e19fbc3b52, type: 3}
  editorImportSettings:
    generateSecondaryUVSet: 0
  importSettings:
    nodeNameMethod: 1
    animationMethod: 2
    generateMipMaps: 1
    texturesReadable: 0
    defaultMinFilterMode: 9729
    defaultMagFilterMode: 9729
    anisotropicFilterLevel: 8
  instantiationSettings:
    mask: -1
    layer: 0
    skinUpdateWhenOffscreen: 1
    lightIntensityFactor: 1
    sceneObjectCreation: 2
  assetDependencies: []
  reportItems: []
`;
  fs.writeFileSync(OUT_META, meta);
}

console.log(`Built ${OUT_GLB}`);
console.log(`  Size: ${(glbBuf.length / 1024).toFixed(1)} KB (${(glbBuf.length / 1048576).toFixed(2)} MB)`);
console.log(`  Nodes: ${b.nodes.length}, Meshes: ${b.meshes.length}, Materials: ${b.materials.length}, Images: ${b.images.length}`);
