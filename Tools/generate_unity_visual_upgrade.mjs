#!/usr/bin/env node
/**
 * Build Assets/VungCachLy/Art/Home0603-VisualUpgrade.glb directly for Unity 6 (glTFast 6.21.0).
 *
 * Uses Three.js geometry generators in glTF coordinates (gx = -ux, gy = uy, gz = uz)
 * and writes a strict binary GLB 2.0 file embedding the PNG PBR/emission textures from
 * Assets/VungCachLy/Textures/PBR/ and Tools/.cache/.
 *
 * Run with:
 *   NODE_PATH=<path-to-node_modules> node Tools/generate_unity_visual_upgrade.mjs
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
const OUT_GLB = path.join(ROOT, 'Assets/VungCachLy/Art/Home0603-VisualUpgrade.glb');
const OUT_META = OUT_GLB + '.meta';

// ---------- Unity -> glTF coordinate helpers ----------
// Unity left-handed (ux, uy, uz) <-> glTF right-handed (-ux, uy, uz)
const u2g = (ux, uy, uz) => [-ux, uy, uz];
const FY = 16.435; // Floor 6 surface in Unity

// ---------- Lightweight GLB 2.0 Builder ----------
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
    this.batches = new Map(); // matIdx -> { name, geos: [] }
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
    if (cfg.baseMap) {
      pbr.baseColorTexture = { index: this._pngTex(cfg.baseMap, !!cfg.clamp) };
    }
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
    // Note: KHR_materials_emissive_strength intentionally omitted for glTFast 6.21.0 compatibility (0 warnings).
    // Original emissiveStrength multipliers are documented in handoff.md for M2 URP _EmissionColor boosts.
    const idx = this.materials.length;
    this.materials.push(m);
    this.matCache.set(name, idx);
    return idx;
  }
  addGeo(matIdx, geo, ux, uy, uz, opts = {}) {
    let g = geo.index ? geo.toNonIndexed() : geo.clone();
    for (const k of Object.keys(g.attributes)) {
      if (k !== 'position' && k !== 'normal' && k !== 'uv') g.deleteAttribute(k);
    }
    if (!g.attributes.normal) g.computeVertexNormals();
    if (!g.attributes.uv) {
      g.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2));
    }
    // Transform in Unity coordinates first? Better: build transform in glTF coordinates directly.
    // Unity yaw -> glTF rotY = -yaw; Unity rx -> glTF rx; Unity rz -> glTF -rz
    const sx = opts.sx ?? opts.s ?? 1;
    const sy = opts.sy ?? opts.s ?? 1;
    const sz = opts.sz ?? opts.s ?? 1;
    const rx = opts.rx ?? 0;
    const ry = -(opts.ry ?? 0); // convert Unity Y rot to glTF
    const rz = -(opts.rz ?? 0);
    const [gx, gy, gz] = u2g(ux, uy, uz);
    const m = new THREE.Matrix4().compose(
      new THREE.Vector3(gx, gy, gz),
      new THREE.Quaternion().setFromEuler(new THREE.Euler(rx, ry, rz, 'YXZ')),
      new THREE.Vector3(sx, sy, sz),
    );
    g.applyMatrix4(m);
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
  box(matIdx, w, h, d, ux, uy, uz, opts = {}) {
    const rs = opts.rs ?? (Math.max(w, h, d) < 0.12 ? 1 : 1);
    const geo = opts.r
      ? new RoundedBoxGeometry(w, h, d, rs, Math.min(opts.r, w * 0.45, h * 0.45, d * 0.45))
      : new THREE.BoxGeometry(w, h, d);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  cyl(matIdx, rt, rb, h, ux, uy, uz, opts = {}) {
    const geo = new THREE.CylinderGeometry(rt, rb, h, opts.seg || 12, 1, !!opts.open);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  sph(matIdx, r, ux, uy, uz, opts = {}) {
    const geo = new THREE.SphereGeometry(r, opts.ws || 9, opts.hs || 7, 0, Math.PI * 2, 0, opts.tl || Math.PI);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  torus(matIdx, R, r, ux, uy, uz, opts = {}) {
    const geo = new THREE.TorusGeometry(R, r, opts.rs || 8, opts.ts || 14, opts.arc || Math.PI * 2);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  plane(matIdx, w, h, ux, uy, uz, opts = {}) {
    const geo = new THREE.PlaneGeometry(w, h);
    // glTF UV origin is top-left (v=0 at top), whereas Three.js PlaneGeometry has v=1 at top.
    const uv = geo.attributes.uv;
    for (let i = 0; i < uv.count; i++) uv.setY(i, 1 - uv.getY(i));
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  lathe(matIdx, pts, ux, uy, uz, opts = {}) {
    const geo = new THREE.LatheGeometry(pts.map(([x, y]) => new THREE.Vector2(x, y)), opts.seg || 18);
    this.addGeo(matIdx, geo, ux, uy, uz, opts);
    geo.dispose();
  }
  tube(matIdx, ptsUnity, r, opts = {}) {
    const curve = new THREE.CatmullRomCurve3(ptsUnity.map(([x, y, z]) => new THREE.Vector3(...u2g(x, y, z))));
    const geo = new THREE.TubeGeometry(curve, opts.seg || 18, r, opts.rs || 8, false);
    // Already in glTF coords
    let g = geo.index ? geo.toNonIndexed() : geo.clone();
    geo.dispose();
    for (const k of Object.keys(g.attributes)) {
      if (k !== 'position' && k !== 'normal' && k !== 'uv') g.deleteAttribute(k);
    }
    if (!g.attributes.normal) g.computeVertexNormals();
    const groupKey = opts.node ? `${opts.node}|${matIdx}` : `M_${matIdx}`;
    let batch = this.batches.get(groupKey);
    if (!batch) {
      batch = { name: opts.node || this.materials[matIdx].name, matIdx, geos: [] };
      this.batches.set(groupKey, batch);
    }
    batch.geos.push(g);
  }
  buildGLB() {
    // Disambiguate node/mesh names when a logical node spans multiple materials (_mat0, _mat1, ...)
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
        const key = `${Math.round(px*2000)},${Math.round(py*2000)},${Math.round(pz*2000)},${Math.round(nx*100)},${Math.round(ny*100)},${Math.round(nz*100)},${Math.round(u*500)},${Math.round(v*500)}`;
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
      asset: { version: '2.0', generator: 'VCL Unity VisualUpgrade Builder' },
      scene: 0,
      scenes: [{ name: 'Home0603_VisualUpgrade', nodes: this.nodes.map((_, i) => i) }],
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
    jHdr.writeUInt32LE(0x4e4f534a, 4);
    const bHdr = Buffer.alloc(8);
    bHdr.writeUInt32LE(binBuf.length, 0);
    bHdr.writeUInt32LE(0x004e4942, 4);
    return Buffer.concat([header, jHdr, jsonBuf, bHdr, binBuf]);
  }
}

const GLB_CACHE_DIR = path.join(CACHE_DIR, 'glb');
const HERO_CACHE_NAMES = new Set(['WoodFloor', 'PlasterWall', 'WalnutWood', 'ConcreteRain', 'QuartzCounter', 'BrushedMetal']);
const pbr = (name) => {
  const gAlb = path.join(GLB_CACHE_DIR, `${name}_Albedo.png`);
  const gNrm = path.join(GLB_CACHE_DIR, `${name}_Normal.png`);
  const gMr = path.join(GLB_CACHE_DIR, `${name}_MR.png`);
  const useCache = HERO_CACHE_NAMES.has(name) && fs.existsSync(gAlb) && fs.existsSync(gNrm) && fs.existsSync(gMr);
  return {
    baseMap: useCache ? gAlb : path.join(TEX_DIR, `${name}_Albedo.png`),
    normalMap: useCache ? gNrm : path.join(TEX_DIR, `${name}_Normal.png`),
    mrMap: useCache ? gMr : path.join(CACHE_DIR, `${name}_MR.png`),
  };
};

function linColor(hex) {
  const c = new THREE.Color(hex);
  return [c.r, c.g, c.b, 1];
}
function linRGB(hex) {
  const c = new THREE.Color(hex);
  return [c.r, c.g, c.b];
}

// ---------- Build scene upgrade ----------
const B = new GLBBuilder();

const M = {
  walnut: B.mat('VCL_Walnut', { ...pbr('WalnutWood'), normalScale: 1.1 }),
  woodFloor: B.mat('VCL_WoodFloor', { ...pbr('WoodFloor'), normalScale: 1.1 }),
  metal: B.mat('VCL_BrushedMetal', { ...pbr('BrushedMetal'), normalScale: 0.7 }),
  darkAlum: B.mat('VCL_DarkAlum', { color: linColor(0x1f252c), metal: 0.78, rough: 0.34 }),
  matteBlack: B.mat('VCL_MatteBlack', { color: linColor(0x15181d), metal: 0.12, rough: 0.62 }),
  graphite: B.mat('VCL_Graphite', { color: linColor(0x2d333b), metal: 0.1, rough: 0.55 }),
  keyLight: B.mat('VCL_KeyLight', { color: linColor(0xcdd3d8), metal: 0.0, rough: 0.55 }),
  keyDark: B.mat('VCL_KeyDark', { color: linColor(0x3a4048), metal: 0.0, rough: 0.52 }),
  keyCoral: B.mat('VCL_KeyCoral', { color: linColor(0xd9483b), metal: 0.0, rough: 0.45 }),
  keyTeal: B.mat('VCL_KeyTeal', { color: linColor(0x16988e), metal: 0.0, rough: 0.45 }),
  keyCyan: B.mat('VCL_KeyCyan', { color: linColor(0x38bdf8), metal: 0.0, rough: 0.42 }),
  deskMat: B.mat('VCL_DeskMat', { ...pbr('FabricSofa'), color: linColor(0x222830), normalScale: 1.3 }),
  glassDark: B.mat('VCL_GlassDark', { color: [0.06, 0.09, 0.12, 0.42], metal: 0.1, rough: 0.08, alphaMode: 'BLEND', doubleSided: true }),
  glassClear: B.mat('VCL_GlassClear', { color: [0.76, 0.88, 0.90, 0.36], metal: 0.05, rough: 0.05, alphaMode: 'BLEND', doubleSided: true }),
  rgbCyan: B.mat('VCL_RGB_Cyan', { color: linColor(0x22d3ee), emissive: linRGB(0x22d3ee), emissiveStrength: 2.2, rough: 0.2 }),
  rgbAmber: B.mat('VCL_RGB_Amber', { color: linColor(0xff9e3d), emissive: linRGB(0xff9e3d), emissiveStrength: 2.0, rough: 0.2 }),
  rgbGreen: B.mat('VCL_RGB_Green', { color: linColor(0x10b981), emissive: linRGB(0x10b981), emissiveStrength: 2.0, rough: 0.2 }),
  ledWarm: B.mat('VCL_LED_Warm', { color: linColor(0xffe1ad), emissive: linRGB(0xffb866), emissiveStrength: 2.6, rough: 0.2 }),
  ledCool: B.mat('VCL_LED_Cool', { color: linColor(0xcffafe), emissive: linRGB(0x7dd3fc), emissiveStrength: 2.1, rough: 0.2 }),
  ledRed: B.mat('VCL_LED_Red', { color: linColor(0xef4444), emissive: linRGB(0xef4444), emissiveStrength: 2.4, rough: 0.2 }),
  subway: B.mat('VCL_SubwayTile', { ...pbr('SubwayTile'), normalScale: 1.5 }),
  fabricSofa: B.mat('VCL_FabricSofa', { ...pbr('FabricSofa'), normalScale: 1.2 }),
  fabricLinen: B.mat('VCL_FabricLinen', { ...pbr('FabricLinen'), normalScale: 1.2 }),
  fabricTeal: B.mat('VCL_FabricTeal', { ...pbr('FabricTeal'), normalScale: 1.2 }),
  terracotta: B.mat('VCL_Terracotta', { color: linColor(0xb0543b), metal: 0.0, rough: 0.78 }),
  mustard: B.mat('VCL_Mustard', { color: linColor(0xc9963b), metal: 0.0, rough: 0.85 }),
  ceramicWhite: B.mat('VCL_CeramicWhite', { color: linColor(0xebe7de), metal: 0.0, rough: 0.24 }),
  coffeeDark: B.mat('VCL_CoffeeDark', { color: linColor(0x2d180c), metal: 0.0, rough: 0.14 }),
  milkSweet: B.mat('VCL_MilkSweet', { color: linColor(0xeadac0), metal: 0.0, rough: 0.35 }),
  waterBlue: B.mat('VCL_WaterBlue', { color: [0.32, 0.65, 0.88, 0.62], metal: 0.05, rough: 0.08, alphaMode: 'BLEND', doubleSided: true }),
  puddleDark: B.mat('VCL_Puddle', { color: [0.18, 0.24, 0.28, 0.42], metal: 0.15, rough: 0.04, alphaMode: 'BLEND' }),
  leafGreen: B.mat('VCL_LeafGreen', { color: linColor(0x2f6b3e), metal: 0.0, rough: 0.88, doubleSided: true }),
  leafBright: B.mat('VCL_LeafBright', { color: linColor(0x4c8a47), metal: 0.0, rough: 0.86, doubleSided: true }),
  soil: B.mat('VCL_Soil', { color: linColor(0x3a2a1e), metal: 0.0, rough: 0.96 }),
  pcccRed: B.mat('VCL_PCCC_Red', { color: linColor(0xb91c1c), metal: 0.25, rough: 0.36 }),
  helmetMat: B.mat('VCL_Helmet', { color: linColor(0x26323f), metal: 0.15, rough: 0.22 }),
  fruitOrange: B.mat('VCL_FruitOrange', { color: linColor(0xe67e22), metal: 0.0, rough: 0.45 }),
  fruitMango: B.mat('VCL_FruitMango', { color: linColor(0xeab308), metal: 0.0, rough: 0.38 }),
  sauceAmber: B.mat('VCL_SauceAmber', { color: linColor(0x6b2c10), metal: 0.0, rough: 0.18 }),
  oilGold: B.mat('VCL_OilGold', { color: [0.85, 0.68, 0.18, 0.78], metal: 0.0, rough: 0.12, alphaMode: 'BLEND' }),
  acWhite: B.mat('VCL_AC_White', { color: linColor(0xdfdfda), metal: 0.08, rough: 0.36 }),
  gypsum: B.mat('VCL_Gypsum', { ...pbr('PlasterWall'), color: linColor(0xf0ece4), normalScale: 0.5 }),
  screenPC: B.mat('VCL_Screen_PC', {
    color: [0.06, 0.08, 0.1, 1],
    emissiveMap: path.join(TEX_DIR, 'Screen_PC_Main_Emission.png'),
    emissive: [1, 1, 1],
    emissiveStrength: 1.55,
    rough: 0.16,
    clamp: true,
  }),
  screenLaptop: B.mat('VCL_Screen_Laptop', {
    color: [0.06, 0.08, 0.1, 1],
    emissiveMap: path.join(TEX_DIR, 'Screen_Laptop_Emission.png'),
    emissive: [1, 1, 1],
    emissiveStrength: 1.45,
    rough: 0.18,
    clamp: true,
  }),
  screenTV: B.mat('VCL_Screen_TV', {
    color: [0.05, 0.06, 0.08, 1],
    emissiveMap: path.join(TEX_DIR, 'Screen_TV_Emission.png'),
    emissive: [1, 1, 1],
    emissiveStrength: 1.35,
    rough: 0.16,
    clamp: true,
  }),
  screenPhone: B.mat('VCL_Screen_Phone', {
    color: [0.05, 0.06, 0.08, 1],
    emissiveMap: path.join(TEX_DIR, 'Screen_Phone_Emission.png'),
    emissive: [1, 1, 1],
    emissiveStrength: 1.4,
    rough: 0.15,
    clamp: true,
  }),
  signExit: B.mat('VCL_Sign_Exit', {
    color: [0.05, 0.25, 0.14, 1],
    emissiveMap: path.join(TEX_DIR, 'Sign_Exit_Emission.png'),
    emissive: [1, 1, 1],
    emissiveStrength: 2.3,
    rough: 0.25,
    clamp: true,
  }),
  artCanTho: B.mat('VCL_Art_CanTho', {
    baseMap: path.join(TEX_DIR, 'Art_CanTho_Albedo.png'),
    rough: 0.55,
    clamp: true,
  }),
  photoFamily: B.mat('VCL_Photo_Family', {
    baseMap: path.join(TEX_DIR, 'Photo_Family_Albedo.png'),
    rough: 0.35,
    clamp: true,
  }),
  cityFacade: B.mat('VCL_CityFacade', {
    baseMap: path.join(TEX_DIR, 'CityFacade_Albedo.png'),
    mrMap: path.join(CACHE_DIR, 'CityFacade_MR.png'),
    emissiveMap: path.join(TEX_DIR, 'CityFacade_Emission.png'),
    emissive: [1, 1, 1],
    emissiveStrength: 1.5,
  }),
  concrete: B.mat('VCL_ConcreteRain', { ...pbr('ConcreteRain'), normalScale: 1.2 }),
  rug: B.mat('VCL_Rug', { ...pbr('RugIndochine'), normalScale: 1.3, clamp: true }),
  bookRed: B.mat('VCL_BookRed', { color: linColor(0x9b3b34), rough: 0.72 }),
  bookBlue: B.mat('VCL_BookBlue', { color: linColor(0x2d4f73), rough: 0.72 }),
  bookGreen: B.mat('VCL_BookGreen', { color: linColor(0x366655), rough: 0.72 }),
  bookOchre: B.mat('VCL_BookOchre', { color: linColor(0xc49545), rough: 0.72 }),
  bookCream: B.mat('VCL_BookCream', { color: linColor(0xd9ceb8), rough: 0.76 }),
  barkBrown: B.mat('VCL_BarkBrown', { color: linColor(0x4d3a2c), rough: 0.94 }),
  leafDeep: B.mat('VCL_LeafDeep', { color: linColor(0x214a2b), rough: 0.90, doubleSided: true }),
  leafOlive: B.mat('VCL_LeafOlive', { color: linColor(0x3a6435), rough: 0.88, doubleSided: true }),
  bridgeConcrete: B.mat('VCL_BridgeConcrete', { color: linColor(0xcfd6dc), emissive: [0.16, 0.19, 0.22], rough: 0.62 }),
  bridgeCable: B.mat('VCL_BridgeCable', { color: linColor(0xb2bec8), emissive: [0.12, 0.15, 0.18], metal: 0.35, rough: 0.45 }),
  riverWater: B.mat('VCL_HauRiver', { color: [0.10, 0.18, 0.25, 0.94], metal: 0.25, rough: 0.14, alphaMode: 'BLEND', doubleSided: true }),
  riverMist: B.mat('VCL_RiverMist', { color: [0.76, 0.84, 0.90, 0.28], emissive: [0.32, 0.38, 0.44], rough: 1.0, alphaMode: 'BLEND', doubleSided: true }),
  cardboard: B.mat('VCL_Cardboard', { color: linColor(0x9e7a52), rough: 0.88 }),
  cardboardDark: B.mat('VCL_CardboardDark', { color: linColor(0x7c5d3d), rough: 0.90 }),
  tapeBeige: B.mat('VCL_PackingTape', { color: linColor(0xcab686), rough: 0.42 }),
  paperNotice: B.mat('VCL_PaperNotice', { color: linColor(0xebe6d6), rough: 0.92 }),
  paperAlert: B.mat('VCL_PaperAlert', { color: linColor(0xecdca2), rough: 0.90 }),
  grimeDark: B.mat('VCL_WallGrime', { color: [0.16, 0.14, 0.12, 0.16], rough: 0.96, alphaMode: 'BLEND' }),
  bucketBlue: B.mat('VCL_BucketBlue', { color: linColor(0x2867a8), rough: 0.38 }),
  basketGreen: B.mat('VCL_BasketGreen', { color: linColor(0x2d7b66), rough: 0.62 }),
  basketCream: B.mat('VCL_BasketCream', { color: linColor(0xdad1bb), rough: 0.72 }),
  slipperLilac: B.mat('VCL_SlipperLilac', { color: linColor(0x7d5d75), rough: 0.78 }),
  slipperBrown: B.mat('VCL_SlipperBrown', { color: linColor(0x5b3d29), rough: 0.70 }),
  doormatCoir: B.mat('VCL_DoormatCoir', { color: linColor(0x785d40), rough: 0.96 }),
};

// =========================================================================
// 1. GÓC MÁY TÍNH IT (THIÊN) — Desk at X ∈ [-5.98, -4.12], Z ∈ [16.14, 16.90], top Y = 17.165
// =========================================================================
const DESK_Y = 17.165;

// Acoustic walnut slat wall panel behind desk (against north wall Z = 16.08)
for (let i = 0; i < 22; i++) {
  const sx = -5.88 + i * 0.08;
  B.box(M.walnut, 0.042, 0.96, 0.022, sx, DESK_Y + 0.50, 16.10, { uvScale: 0.8, node: 'VU_IT_SlatWall' });
}
B.box(M.matteBlack, 1.78, 0.98, 0.012, -5.04, DESK_Y + 0.50, 16.088, { node: 'VU_IT_SlatBack' });
// Warm/cyan LED bias strips flanking behind desk
B.box(M.ledWarm, 1.76, 0.012, 0.014, -5.04, DESK_Y + 0.98, 16.10, { node: 'VU_IT_BiasLED' });
B.box(M.rgbCyan, 1.76, 0.010, 0.012, -5.04, DESK_Y + 0.01, 16.13, { node: 'VU_IT_BiasLED' });

// Upgraded Main PC Monitor at (-4.70, 17.545, 16.455), facing +Z
B.box(M.darkAlum, 0.65, 0.39, 0.026, -4.70, 17.545, 16.432, { r: 0.006, node: 'VU_PC_Monitor' });
B.box(M.matteBlack, 0.634, 0.368, 0.006, -4.70, 17.548, 16.448, { node: 'VU_PC_Monitor' });
B.plane(M.screenPC, 0.616, 0.348, -4.70, 17.550, 16.462, { node: 'VU_PC_Monitor_Screen' });
// Chin power LED + brushed V-stand
B.box(M.rgbCyan, 0.018, 0.004, 0.004, -4.45, 17.362, 16.455, { node: 'VU_PC_Monitor' });
B.box(M.metal, 0.055, 0.24, 0.035, -4.70, 17.31, 16.39, { r: 0.005, node: 'VU_PC_Monitor' });
B.box(M.metal, 0.22, 0.014, 0.024, -4.78, DESK_Y + 0.007, 16.44, { ry: -0.45, r: 0.004, node: 'VU_PC_Monitor' });
B.box(M.metal, 0.22, 0.014, 0.024, -4.62, DESK_Y + 0.007, 16.44, { ry: 0.45, r: 0.004, node: 'VU_PC_Monitor' });
// Rear LED bias glow bar
B.box(M.rgbCyan, 0.46, 0.014, 0.012, -4.70, 17.56, 16.416, { node: 'VU_PC_Monitor' });

// Upgraded Laptop Screen facing +Z (matches original Laptop • màn at -5.22, 17.316, 16.499)
B.box(M.darkAlum, 0.356, 0.248, 0.010, -5.22, 17.32, 16.498, { r: 0.004, node: 'VU_Laptop_Upgrade' });
B.plane(M.screenLaptop, 0.336, 0.214, -5.22, 17.324, 16.520, { node: 'VU_Laptop_Screen' });
// Laptop touchpad + edge strip
B.box(M.darkAlum, 0.11, 0.003, 0.068, -5.22, 17.204, 16.735, { r: 0.001, node: 'VU_Laptop_Upgrade' });

// Large stitched Desk Mat covering keyboard & mouse area
B.box(M.deskMat, 0.86, 0.004, 0.36, -4.64, DESK_Y + 0.002, 16.68, { r: 0.002, uvScale: 0.4, node: 'VU_PC_DeskMat' });
B.box(M.rgbCyan, 0.862, 0.002, 0.003, -4.64, DESK_Y + 0.004, 16.86, { node: 'VU_PC_DeskMat' });

// Sculpted 65% Mechanical Keyboard at (-4.68, DESK_Y, 16.69) — 61+ individual 3D keycaps + RGB underglow!
const kbX = -4.68, kbZ = 16.69, kbY = DESK_Y + 0.014;
B.box(M.darkAlum, 0.34, 0.022, 0.126, kbX, kbY, kbZ, { r: 0.004, rx: -0.09, node: 'VU_PC_Keyboard' });
// RGB underglow strips
B.box(M.rgbCyan, 0.336, 0.005, 0.004, kbX, DESK_Y + 0.007, kbZ + 0.062, { node: 'VU_PC_Keyboard' });
B.box(M.rgbAmber, 0.336, 0.005, 0.004, kbX, DESK_Y + 0.007, kbZ - 0.062, { node: 'VU_PC_Keyboard' });
// Sculpted keycap rows (note: Unity +X is left when looking from +Z toward -Z, so Esc is at +X = -4.68+...)
const kbRows = [
  { z: -0.044, h: 0.012, keys: [[1, M.keyCoral], ...Array(12).fill([1, M.keyLight]), [2, M.keyDark]] },
  { z: -0.023, h: 0.011, keys: [[1.4, M.keyDark], ...Array(12).fill([1, M.keyLight]), [1.6, M.keyDark]] },
  { z: -0.002, h: 0.011, keys: [[1.7, M.keyDark], [1, M.keyCyan], [1, M.keyCyan], [1, M.keyCyan], ...Array(8).fill([1, M.keyLight]), [2.3, M.keyTeal]] },
  { z: 0.019, h: 0.011, keys: [[2.1, M.keyDark], ...Array(10).fill([1, M.keyLight]), [1.9, M.keyDark], [1, M.keyCyan]] },
  { z: 0.040, h: 0.011, keys: [[1.25, M.keyDark], [1.25, M.keyDark], [1.25, M.keyDark], [6.25, M.keyLight], [1, M.keyDark], [1, M.keyDark], [1, M.keyCyan], [1, M.keyCyan], [1, M.keyCyan]] },
];
const uKey = 0.0205;
for (const row of kbRows) {
  let cursor = -0.153;
  // Build from viewer left (+X in Unity) to viewer right (-X in Unity)
  for (const [units, matId] of row.keys) {
    const kw = units * uKey - 0.0025;
    const cx = kbX - (cursor + units * uKey * 0.5);
    const tiltY = kbY + 0.013 - row.z * Math.sin(0.09);
    B.box(matId, kw, row.h, 0.017, cx, tiltY, kbZ + row.z, { r: 0.002, rx: -0.09, node: 'VU_PC_Keyboard' });
    cursor += units * uKey;
  }
}

// Sculpted Ergonomic Mouse at (-4.34, DESK_Y, 16.69)
const msX = -4.34, msZ = 16.69, msY = DESK_Y + 0.004;
B.sph(M.matteBlack, 0.032, msX, msY + 0.012, msZ + 0.005, { sx: 1.0, sy: 0.68, sz: 1.75, ws: 16, hs: 10, node: 'VU_PC_Mouse' });
B.box(M.graphite, 0.026, 0.008, 0.048, msX + 0.014, msY + 0.024, msZ - 0.022, { r: 0.003, rx: 0.16, node: 'VU_PC_Mouse' });
B.box(M.graphite, 0.026, 0.008, 0.048, msX - 0.014, msY + 0.024, msZ - 0.022, { r: 0.003, rx: 0.16, node: 'VU_PC_Mouse' });
// Glowing cyan scroll wheel + DPI strip + side buttons
B.cyl(M.rgbCyan, 0.006, 0.006, 0.008, msX, msY + 0.029, msZ - 0.028, { rz: Math.PI / 2, seg: 12, node: 'VU_PC_Mouse' });
B.box(M.rgbCyan, 0.006, 0.003, 0.016, msX, msY + 0.029, msZ + 0.015, { node: 'VU_PC_Mouse' });
B.box(M.darkAlum, 0.005, 0.007, 0.014, msX + 0.030, msY + 0.016, msZ - 0.008, { node: 'VU_PC_Mouse' });
B.box(M.darkAlum, 0.005, 0.007, 0.014, msX + 0.030, msY + 0.016, msZ + 0.012, { node: 'VU_PC_Mouse' });

// Gaming/Workstation PC Tower on the desk right side (-3.84, FY, 16.48), tempered glass faces -X (into room!)
// Wait: viewer standing at (-4.8, 17.6, 18.0) looks toward -Z -> tower is to viewer's RIGHT (-3.84 > -4.70).
// So the tower face facing viewer/desk is the -X side! Let's put tempered glass on -X AND 3 RGB intake rings on +Z front.
const pcX = -3.86, pcZ = 16.48, pcW = 0.23, pcH = 0.49, pcD = 0.46;
// Feet
for (const dx of [-0.08, 0.08]) for (const dz of [-0.18, 0.18]) {
  B.cyl(M.matteBlack, 0.02, 0.022, 0.024, pcX + dx, FY + 0.012, pcZ + dz, { seg: 12, node: 'VU_PC_Tower' });
}
const pcY = FY + 0.024 + pcH * 0.5;
// Case chassis walls (open on -X for tempered glass view!)
B.box(M.darkAlum, 0.016, pcH, pcD, pcX + pcW * 0.5 - 0.008, pcY, pcZ, { r: 0.004, node: 'VU_PC_Tower' }); // +X solid wall
B.box(M.darkAlum, pcW, 0.022, pcD, pcX, pcY + pcH * 0.5 - 0.011, pcZ, { r: 0.004, node: 'VU_PC_Tower' }); // top
B.box(M.darkAlum, pcW, 0.026, pcD, pcX, pcY - pcH * 0.5 + 0.013, pcZ, { r: 0.004, node: 'VU_PC_Tower' }); // bottom
B.box(M.darkAlum, pcW, pcH, 0.018, pcX, pcY, pcZ - pcD * 0.5 + 0.009, { node: 'VU_PC_Tower' }); // rear
// Front mesh bezel (+Z) with 3 RGB glowing intake fan rings
B.box(M.matteBlack, pcW, pcH, 0.022, pcX, pcY, pcZ + pcD * 0.5 - 0.011, { r: 0.006, node: 'VU_PC_Tower' });
for (let i = 0; i < 3; i++) {
  const fy = pcY - 0.13 + i * 0.135;
  B.torus(i === 1 ? M.rgbAmber : M.rgbCyan, 0.052, 0.007, pcX, fy, pcZ + pcD * 0.5 + 0.004, { ts: 20, node: 'VU_PC_Tower' });
  B.cyl(M.matteBlack, 0.018, 0.018, 0.008, pcX, fy, pcZ + pcD * 0.5 + 0.001, { rx: Math.PI / 2, seg: 10, node: 'VU_PC_Tower' });
}
// Internal components visible through tempered glass on -X
B.box(M.graphite, 0.02, 0.28, 0.24, pcX + 0.06, pcY + 0.05, pcZ - 0.04, { node: 'VU_PC_Tower' }); // motherboard
B.cyl(M.rgbCyan, 0.036, 0.036, 0.04, pcX + 0.02, pcY + 0.09, pcZ - 0.04, { rz: Math.PI / 2, seg: 16, node: 'VU_PC_Tower' }); // AIO CPU block
B.box(M.matteBlack, 0.12, 0.046, 0.28, pcX - 0.01, pcY - 0.05, pcZ - 0.01, { r: 0.005, node: 'VU_PC_Tower' }); // GPU
B.box(M.rgbAmber, 0.008, 0.010, 0.25, pcX - 0.068, pcY - 0.04, pcZ - 0.01, { node: 'VU_PC_Tower' }); // GPU RGB bar
B.box(M.rgbCyan, 0.008, 0.07, 0.008, pcX + 0.02, pcY + 0.09, pcZ + 0.02, { node: 'VU_PC_Tower' }); // RAM sticks
B.box(M.matteBlack, 0.19, 0.08, 0.42, pcX + 0.01, pcY - pcH * 0.5 + 0.06, pcZ - 0.01, { node: 'VU_PC_Tower' }); // PSU shroud
// Tempered glass panel on -X
B.plane(M.glassDark, pcD - 0.03, pcH - 0.03, pcX - pcW * 0.5 - 0.002, pcY, pcZ, { ry: -Math.PI / 2, node: 'VU_PC_Tower_Glass' });
// Top power button + USB ports
B.cyl(M.rgbCyan, 0.008, 0.008, 0.004, pcX - 0.04, pcY + pcH * 0.5 + 0.002, pcZ + 0.18, { seg: 12, node: 'VU_PC_Tower' });
// Also elevate a sleek secondary Display cable curving from PC to desk
B.tube(M.matteBlack, [
  [pcX, pcY + 0.04, pcZ - pcD * 0.5 - 0.01],
  [-4.05, 16.90, 16.20],
  [-4.45, 17.12, 16.20],
  [-4.70, 17.42, 16.38],
], 0.007, { node: 'VU_PC_Cables' });

// Compact studio soundbar under monitor + ceramic coffee mug + headphones on stand
B.box(M.matteBlack, 0.44, 0.052, 0.062, -4.70, DESK_Y + 0.026, 16.40, { r: 0.008, node: 'VU_PC_Soundbar' });
B.box(M.rgbCyan, 0.04, 0.004, 0.004, -4.70, DESK_Y + 0.014, 16.432, { node: 'VU_PC_Soundbar' });
// Studio speakers flanking desk neatly (avoiding DeskLamp at -4.27, 16.37 and Router at -5.72, 16.40)
B.box(M.matteBlack, 0.11, 0.175, 0.12, -5.54, DESK_Y + 0.088, 16.36, { r: 0.008, ry: -0.25, node: 'VU_PC_Speakers' });
B.cyl(M.graphite, 0.036, 0.036, 0.01, -5.525, DESK_Y + 0.065, 16.418, { rx: Math.PI / 2, ry: -0.25, seg: 16, node: 'VU_PC_Speakers' });
B.cyl(M.mustard, 0.016, 0.016, 0.012, -5.525, DESK_Y + 0.132, 16.418, { rx: Math.PI / 2, ry: -0.25, seg: 12, node: 'VU_PC_Speakers' });
B.box(M.matteBlack, 0.11, 0.175, 0.12, -4.17, DESK_Y + 0.088, 16.58, { r: 0.008, ry: 0.42, node: 'VU_PC_Speakers' });
B.cyl(M.graphite, 0.036, 0.036, 0.01, -4.19, DESK_Y + 0.065, 16.632, { rx: Math.PI / 2, ry: 0.42, seg: 16, node: 'VU_PC_Speakers' });
B.cyl(M.mustard, 0.016, 0.016, 0.012, -4.19, DESK_Y + 0.132, 16.632, { rx: Math.PI / 2, ry: 0.42, seg: 12, node: 'VU_PC_Speakers' });

// Ceramic coffee mug on desk
B.lathe(M.ceramicWhite, [[0, 0], [0.034, 0], [0.038, 0.008], [0.039, 0.088], [0.034, 0.090], [0.034, 0.012], [0, 0.012]], -4.46, DESK_Y, 16.48, { node: 'VU_PC_Mug' });
B.cyl(M.coffeeDark, 0.033, 0.033, 0.004, -4.46, DESK_Y + 0.072, 16.48, { seg: 14, node: 'VU_PC_Mug' });
B.torus(M.ceramicWhite, 0.022, 0.005, -4.422, DESK_Y + 0.048, 16.48, { arc: Math.PI, rz: -Math.PI / 2, node: 'VU_PC_Mug' });

// Headphone stand + over-ear headphones at (-5.58, DESK_Y, 16.70)
B.cyl(M.darkAlum, 0.055, 0.06, 0.012, -5.62, DESK_Y + 0.006, 16.68, { seg: 16, node: 'VU_PC_Headphones' });
B.cyl(M.darkAlum, 0.008, 0.008, 0.25, -5.62, DESK_Y + 0.13, 16.68, { seg: 12, node: 'VU_PC_Headphones' });
B.torus(M.matteBlack, 0.075, 0.014, -5.62, DESK_Y + 0.195, 16.68, { arc: Math.PI, node: 'VU_PC_Headphones' });
B.cyl(M.graphite, 0.038, 0.038, 0.032, -5.695, DESK_Y + 0.16, 16.68, { rz: Math.PI / 2, seg: 14, node: 'VU_PC_Headphones' });
B.cyl(M.graphite, 0.038, 0.038, 0.032, -5.545, DESK_Y + 0.16, 16.68, { rz: Math.PI / 2, seg: 14, node: 'VU_PC_Headphones' });

// Floating wall bookshelf above IT desk (Y = 18.28, Z = 16.18) with colored books & small trailing plant
B.box(M.walnut, 1.56, 0.034, 0.24, -5.04, 18.28, 16.20, { r: 0.005, uvScale: 0.9, node: 'VU_IT_Shelf' });
B.box(M.darkAlum, 0.022, 0.09, 0.18, -5.62, 18.22, 16.17, { node: 'VU_IT_Shelf' });
B.box(M.darkAlum, 0.022, 0.09, 0.18, -4.46, 18.22, 16.17, { node: 'VU_IT_Shelf' });
B.box(M.ledWarm, 1.44, 0.008, 0.012, -5.04, 18.26, 16.14, { node: 'VU_IT_Shelf' });
const bookMats = [M.bookRed, M.bookBlue, M.bookGreen, M.bookOchre, M.bookCream];
let bx = -5.70;
for (let i = 0; i < 12; i++) {
  const bw = 0.028 + (i % 3) * 0.009;
  const bh = 0.20 + (i % 4) * 0.025;
  B.box(bookMats[i % 5], bw, bh, 0.16, bx + bw * 0.5, 18.297 + bh * 0.5, 16.20, { r: 0.002, node: 'VU_IT_Books' });
  bx += bw + 0.005;
}
// Small plant pot + drooping leaves on right side of shelf
B.lathe(M.terracotta, [[0, 0], [0.055, 0], [0.072, 0.12], [0.068, 0.13], [0.058, 0.12], [0.052, 0.01]], -4.44, 18.297, 16.22, { node: 'VU_IT_Shelf' });
for (let i = 0; i < 9; i++) {
  const ang = (i / 9) * Math.PI * 2;
  B.sph(i % 2 ? M.leafGreen : M.leafBright, 0.045, -4.44 + Math.cos(ang) * 0.055, 18.43 + (i % 2) * 0.02, 16.22 + Math.sin(ang) * 0.055, { sx: 0.55, sy: 1.35, sz: 0.25, rx: 0.45, ry: -ang, node: 'VU_IT_Shelf' });
}
// Crisp framed photo overlay on existing Photo frame (-5.76, 17.31, 16.458)
B.plane(M.photoFamily, 0.168, 0.212, -5.76, 17.31, 16.462, { node: 'VU_Photo_Family' });

// Upgrade IT Chair armrests & wheel casters around (-5.06, FY, 17.22)
for (const dx of [-0.25, 0.25]) {
  B.box(M.darkAlum, 0.032, 0.20, 0.04, -5.06 + dx, 17.01, 17.22, { r: 0.005, node: 'VU_IT_Chair' });
  B.box(M.matteBlack, 0.062, 0.026, 0.24, -5.06 + dx, 17.12, 17.20, { r: 0.008, node: 'VU_IT_Chair' });
}
for (let i = 0; i < 5; i++) {
  const a = (i / 5) * Math.PI * 2 + 0.3;
  B.cyl(M.matteBlack, 0.024, 0.024, 0.024, -5.06 + Math.cos(a) * 0.24, FY + 0.026, 17.22 + Math.sin(a) * 0.24, { rx: Math.PI / 2, seg: 10, node: 'VU_IT_Chair' });
}

// =========================================================================
// 2. PHÒNG KHÁCH — TV at (-3.27, 17.52, 17.64) facing -X, Sofa at (-6.02, 16.39, 18.52) facing +X
// =========================================================================
// Walnut wood slat feature wall behind TV (against bedroom partition X = -2.98, facing -X)
B.box(M.matteBlack, 0.015, 2.70, 2.26, -3.058, FY + 1.35, 17.64, { node: 'VU_LV_SlatWall' });
for (let i = 0; i < 24; i++) {
  const sz = 16.56 + i * 0.092;
  B.box(M.walnut, 0.028, 2.68, 0.046, -3.078, FY + 1.35, sz, { uvScale: 1.0, node: 'VU_LV_SlatWall' });
}
B.box(M.ledWarm, 0.014, 2.66, 0.014, -3.08, FY + 1.35, 16.51, { node: 'VU_LV_SlatWall' });
B.box(M.ledWarm, 0.014, 2.66, 0.014, -3.08, FY + 1.35, 18.77, { node: 'VU_LV_SlatWall' });

// Crisp TV glowing screen overlay facing -X (just in front of rotated TV • màn at X = -3.31)
B.box(M.darkAlum, 0.032, 0.75, 1.30, -3.30, 17.524, 17.64, { r: 0.006, node: 'VU_LV_TV_Upgrade' });
B.plane(M.screenTV, 1.24, 0.70, -3.324, 17.524, 17.64, { ry: -Math.PI / 2, node: 'VU_LV_TV_Screen' });
// Soundbar under TV on Media stand top (X=-3.27, Y=17.01)
B.box(M.matteBlack, 0.075, 0.062, 0.92, -3.38, 17.042, 17.64, { r: 0.012, node: 'VU_LV_Soundbar' });
B.box(M.ledWarm, 0.004, 0.008, 0.045, -3.418, 17.042, 17.64, { node: 'VU_LV_Soundbar' });

// Cà phê sữa đá on coffee table (-4.54, 16.84, 18.58)
const cfX = -4.54, cfY = 16.84, cfZ = 18.58;
B.lathe(M.glassClear, [[0, 0], [0.032, 0], [0.038, 0.115], [0.035, 0.115], [0.030, 0.012], [0, 0.012]], cfX, cfY, cfZ, { node: 'VU_LV_Coffee' });
B.cyl(M.milkSweet, 0.029, 0.027, 0.026, cfX, cfY + 0.022, cfZ, { seg: 12, node: 'VU_LV_Coffee' });
B.cyl(M.coffeeDark, 0.032, 0.029, 0.062, cfX, cfY + 0.064, cfZ, { seg: 12, node: 'VU_LV_Coffee' });
B.box(M.glassClear, 0.022, 0.022, 0.022, cfX + 0.006, cfY + 0.082, cfZ - 0.005, { ry: 0.5, rx: 0.3, node: 'VU_LV_Coffee' });
B.cyl(M.keyCoral, 0.004, 0.004, 0.155, cfX - 0.009, cfY + 0.086, cfZ + 0.004, { rz: 0.18, seg: 8, node: 'VU_LV_Coffee' });
// Phone screen crisp overlay facing +Y on coffee table (Phone at -4.76, 16.86, 18.39 moved with coffee table)
B.plane(M.screenPhone, 0.066, 0.132, -4.76, 16.862, 18.39, { rx: -Math.PI / 2, node: 'VU_Phone_Screen' });

// Decorative accent throw pillows + folded blanket on Sofa (-6.02, 16.39, 18.52)
B.box(M.terracotta, 0.14, 0.34, 0.36, -6.10, 17.08, 17.78, { r: 0.055, rz: -0.22, ry: 0.25, node: 'VU_LV_SofaDecor' });
B.box(M.mustard, 0.14, 0.32, 0.34, -6.12, 17.07, 19.22, { r: 0.055, rz: -0.20, ry: -0.22, node: 'VU_LV_SofaDecor' });
B.box(M.fabricTeal, 0.48, 0.06, 0.62, -5.85, 16.95, 19.16, { r: 0.025, ry: 0.08, node: 'VU_LV_SofaDecor' });

// Framed Can Tho Bridge artwork hanging above sofa on west wall (X = -6.50, facing +X)
B.box(M.walnut, 0.04, 0.86, 1.18, -6.49, 18.04, 18.52, { r: 0.006, node: 'VU_LV_Artwork' });
B.plane(M.artCanTho, 1.08, 0.76, -6.466, 18.04, 18.52, { ry: Math.PI / 2, node: 'VU_LV_Artwork_Canvas' });

// Floor arc lamp near corner (-6.02, FY, 17.28)
B.cyl(M.matteBlack, 0.16, 0.17, 0.032, -6.08, FY + 0.016, 17.22, { seg: 20, node: 'VU_LV_FloorLamp' });
B.tube(M.metal, [[-6.08, FY + 0.03, 17.22], [-6.08, 17.95, 17.22], [-5.90, 18.24, 17.42], [-5.58, 18.18, 17.64]], 0.012, { node: 'VU_LV_FloorLamp' });
B.lathe(M.fabricLinen, [[0.09, 0.18], [0.15, 0], [0.145, 0], [0.085, 0.175]], -5.58, 18.01, 17.64, { seg: 20, node: 'VU_LV_FloorLamp' });
B.sph(M.ledWarm, 0.045, -5.58, 18.09, 17.64, { node: 'VU_LV_FloorLamp' });

// Living room split AC wall unit on bedroom partition (facing -X, high at Y = 18.78)
B.box(M.acWhite, 0.22, 0.28, 0.88, -3.14, 18.78, 18.60, { r: 0.025, node: 'VU_LV_AC' });
B.box(M.matteBlack, 0.018, 0.045, 0.78, -3.252, 18.69, 18.60, { node: 'VU_LV_AC' });
B.box(M.ledCool, 0.008, 0.016, 0.042, -3.254, 18.77, 18.92, { node: 'VU_LV_AC' });

// Gypsum drop ceiling cove border + warm recessed LED strips (living area ceiling Y = 19.185)
const cY = 19.12;
B.box(M.gypsum, 0.36, 0.12, 5.20, -6.34, cY, 18.80, { node: 'VU_CeilingCove' });
B.box(M.gypsum, 0.36, 0.12, 5.20, -3.16, cY, 18.80, { node: 'VU_CeilingCove' });
B.box(M.gypsum, 2.86, 0.12, 0.36, -4.75, cY, 16.36, { node: 'VU_CeilingCove' });
B.box(M.gypsum, 2.86, 0.12, 0.36, -4.75, cY, 21.22, { node: 'VU_CeilingCove' });
B.box(M.ledWarm, 0.025, 0.018, 4.48, -6.14, cY + 0.03, 18.80, { node: 'VU_CeilingCove_LED' });
B.box(M.ledWarm, 0.025, 0.018, 4.48, -3.36, cY + 0.03, 18.80, { node: 'VU_CeilingCove_LED' });
B.box(M.ledWarm, 2.76, 0.018, 0.025, -4.75, cY + 0.03, 16.56, { node: 'VU_CeilingCove_LED' });
B.box(M.ledWarm, 2.76, 0.018, 0.025, -4.75, cY + 0.03, 21.02, { node: 'VU_CeilingCove_LED' });

// Helmet on shoe cabinet (-6.28, 17.02, 19.45) + Wet umbrella & rain puddle by front door (Z = 20.52)
B.sph(M.helmetMat, 0.13, -6.28, 17.13, 19.45, { sx: 1.0, sy: 0.88, sz: 1.12, tl: Math.PI * 0.65, node: 'VU_Entry_Props' });
B.box(M.glassDark, 0.16, 0.085, 0.06, -6.16, 17.12, 19.45, { r: 0.015, node: 'VU_Entry_Props' });
// Folded wet umbrella standing by door frame
B.cyl(M.fabricTeal, 0.026, 0.042, 0.68, -6.34, FY + 0.34, 20.52, { rz: 0.14, seg: 12, node: 'VU_Entry_Props' });
B.cyl(M.metal, 0.008, 0.008, 0.14, -6.29, FY + 0.72, 20.52, { rz: 0.14, seg: 8, node: 'VU_Entry_Props' });
B.torus(M.walnut, 0.032, 0.010, -6.26, FY + 0.78, 20.52, { arc: Math.PI, node: 'VU_Entry_Props' });
B.cyl(M.puddleDark, 0.22, 0.24, 0.004, -6.22, FY + 0.003, 20.56, { seg: 18, node: 'VU_Entry_Props' });
// Smart door lock keypad glow on ApartmentDoor frame (-6.54, 17.46, 20.82)
B.box(M.matteBlack, 0.036, 0.22, 0.072, -6.54, 17.46, 20.82, { r: 0.005, node: 'VU_Entry_Props' });
B.box(M.rgbCyan, 0.006, 0.09, 0.046, -6.52, 17.50, 20.82, { node: 'VU_Entry_Props' });

// Snake plant (sansevieria) pot near living balcony transition (-0.75, FY, 20.42)
B.lathe(M.ceramicWhite, [[0, 0], [0.13, 0], [0.17, 0.28], [0.16, 0.29], [0.14, 0.28], [0.12, 0.02]], -0.75, FY, 20.42, { node: 'VU_LV_Plant' });
B.cyl(M.soil, 0.14, 0.14, 0.02, -0.75, FY + 0.26, 20.42, { seg: 14, node: 'VU_LV_Plant' });
for (let i = 0; i < 11; i++) {
  const a = (i / 11) * Math.PI * 2;
  const h = 0.42 + (i % 3) * 0.12;
  B.box(i % 2 ? M.leafGreen : M.leafBright, 0.055, h, 0.009, -0.75 + Math.cos(a) * 0.06, FY + 0.26 + h * 0.5, 20.42 + Math.sin(a) * 0.06, { ry: -a, rz: (i % 2 ? 0.14 : -0.10), node: 'VU_LV_Plant' });
}

// =========================================================================
// 3. BẾP & BÀN ĂN — Counter along Z = 23.55, X ∈ [-3.95, -0.76], top Y = 17.33
// =========================================================================
const K_Y = 17.33;
// Subway tile beveled backsplash wall + warm under-cabinet LED bar
B.box(M.subway, 3.22, 0.88, 0.018, -2.36, K_Y + 0.44, 23.86, { uvScale: 0.65, node: 'VU_KT_Backsplash' });
B.box(M.ledWarm, 3.00, 0.012, 0.018, -2.36, 18.21, 23.58, { node: 'VU_KT_LED' });

// Cast-iron pan & stainless pot on induction hob (-2.61 & -2.90, K_Y, 23.52)
B.lathe(M.matteBlack, [[0, 0], [0.115, 0], [0.132, 0.048], [0.126, 0.050], [0.110, 0.010], [0, 0.010]], -2.61, K_Y + 0.028, 23.52, { node: 'VU_KT_Cookware' });
B.box(M.walnut, 0.026, 0.018, 0.17, -2.61, K_Y + 0.065, 23.33, { r: 0.005, rx: 0.12, node: 'VU_KT_Cookware' });
B.lathe(M.metal, [[0, 0], [0.105, 0], [0.110, 0.125], [0.116, 0.130], [0.102, 0.128], [0.100, 0.008], [0, 0.008]], -2.90, K_Y + 0.028, 23.52, { node: 'VU_KT_Cookware' });
B.cyl(M.glassClear, 0.108, 0.108, 0.012, -2.90, K_Y + 0.158, 23.52, { seg: 18, node: 'VU_KT_Cookware' });
B.sph(M.matteBlack, 0.018, -2.90, K_Y + 0.176, 23.52, { node: 'VU_KT_Cookware' });

// Electric kettle (-3.32, K_Y, 23.58), fish sauce & cooking oil bottles (-2.18, K_Y, 23.72)
B.lathe(M.metal, [[0, 0], [0.072, 0], [0.080, 0.04], [0.066, 0.18], [0.058, 0.21], [0, 0.21]], -3.32, K_Y + 0.005, 23.58, { node: 'VU_KT_Props' });
B.torus(M.matteBlack, 0.046, 0.009, -3.255, K_Y + 0.115, 23.58, { arc: Math.PI, rz: -Math.PI / 2, node: 'VU_KT_Props' });
B.lathe(M.sauceAmber, [[0, 0], [0.032, 0], [0.034, 0.14], [0.014, 0.21], [0.014, 0.24], [0, 0.24]], -2.18, K_Y + 0.002, 23.72, { node: 'VU_KT_Props' });
B.lathe(M.oilGold, [[0, 0], [0.038, 0], [0.038, 0.15], [0.016, 0.23], [0.016, 0.26], [0, 0.26]], -2.08, K_Y + 0.002, 23.70, { node: 'VU_KT_Props' });

// Dish rack near sink (-1.12, K_Y, 23.62)
B.box(M.metal, 0.36, 0.016, 0.24, -1.12, K_Y + 0.008, 23.64, { node: 'VU_KT_DishRack' });
for (let i = 0; i < 4; i++) {
  B.cyl(M.ceramicWhite, 0.105, 0.105, 0.012, -1.24 + i * 0.048, K_Y + 0.10, 23.64, { rz: Math.PI / 2 - 0.18, seg: 16, node: 'VU_KT_DishRack' });
}
// 20L Water dispenser beside kitchen (-0.56, FY, 22.85)
B.box(M.ceramicWhite, 0.32, 0.88, 0.32, -0.56, FY + 0.44, 22.85, { r: 0.018, node: 'VU_KT_Dispenser' });
B.lathe(M.waterBlue, [[0, 0], [0.125, 0], [0.132, 0.30], [0.10, 0.38], [0.036, 0.42], [0.036, 0.46], [0, 0.46]], -0.56, FY + 0.88, 22.85, { seg: 18, node: 'VU_KT_Dispenser' });
// Fruit bowl on dining table (-1.92, 17.17, 21.74)
B.lathe(M.walnut, [[0, 0], [0.07, 0], [0.14, 0.068], [0.132, 0.072], [0.068, 0.016], [0, 0.016]], -1.92, 17.17, 21.74, { node: 'VU_KT_Fruit' });
B.sph(M.fruitOrange, 0.042, -1.95, 17.22, 21.72, { node: 'VU_KT_Fruit' });
B.sph(M.fruitOrange, 0.040, -1.87, 17.22, 21.76, { node: 'VU_KT_Fruit' });
B.sph(M.fruitMango, 0.042, -1.92, 17.23, 21.69, { sx: 1.35, sy: 0.85, sz: 0.88, ry: 0.4, node: 'VU_KT_Fruit' });
// Fridge magnets
B.box(M.keyCoral, 0.008, 0.03, 0.03, -3.39, 17.42, 21.92, { r: 0.004, node: 'VU_KT_Magnets' });
B.box(M.mustard, 0.008, 0.03, 0.03, -3.39, 17.34, 22.05, { r: 0.004, node: 'VU_KT_Magnets' });

// =========================================================================
// 4. PHÒNG NGỦ — Bed at (-1.23, FY, 17.2), nightstand (-2.32, FY, 16.43), wardrobe (-0.825, FY, 19.09)
// =========================================================================
// Tufted upholstered headboard cushions facing +Z
for (let i = 0; i < 4; i++) {
  B.box(M.fabricSofa, 0.36, 0.56, 0.06, -1.78 + i * 0.37, FY + 0.68, 16.22, { r: 0.025, node: 'VU_BR_Decor' });
}
// Warm bedside lamp glow bulb + woven rug beside bed
B.sph(M.ledWarm, 0.052, -2.32, FY + 0.74, 16.43, { node: 'VU_BR_LampGlow' });
B.box(M.rug, 0.78, 0.012, 1.35, -2.36, FY + 0.006, 17.48, { uvRepeat: [1, 1], node: 'VU_BR_Rug' });
// Tactical flashlight on nightstand (-2.22, FY+0.475, 16.58)
B.cyl(M.matteBlack, 0.018, 0.016, 0.16, -2.22, FY + 0.494, 16.58, { rx: Math.PI / 2, ry: 0.35, seg: 14, node: 'VU_BR_Flashlight' });
B.cyl(M.metal, 0.023, 0.018, 0.036, -2.195, FY + 0.494, 16.655, { rx: Math.PI / 2, ry: 0.35, seg: 14, node: 'VU_BR_Flashlight' });
B.cyl(M.ledCool, 0.019, 0.019, 0.005, -2.189, FY + 0.494, 16.672, { rx: Math.PI / 2, ry: 0.35, seg: 12, node: 'VU_BR_Flashlight' });
// Backpack resting against wardrobe (-1.70, FY, 19.04)
B.box(M.fabricTeal, 0.30, 0.42, 0.18, -1.70, FY + 0.21, 19.05, { r: 0.055, rx: -0.15, node: 'VU_BR_Backpack' });
B.box(M.graphite, 0.24, 0.18, 0.06, -1.70, FY + 0.15, 18.95, { r: 0.02, rx: -0.15, node: 'VU_BR_Backpack' });
// Bedroom AC unit + framed artwork above bed
B.box(M.acWhite, 0.22, 0.26, 0.80, -2.81, 18.78, 17.55, { r: 0.025, node: 'VU_BR_AC' });
B.box(M.ledCool, 0.008, 0.014, 0.038, -2.695, 18.77, 17.85, { node: 'VU_BR_AC' });
B.box(M.walnut, 0.96, 0.62, 0.035, -1.23, 18.14, 16.10, { r: 0.006, node: 'VU_BR_Art' });
B.plane(M.artCanTho, 0.88, 0.54, -1.23, 18.14, 16.122, { node: 'VU_BR_Art_Canvas' });

// =========================================================================
// 5. WC — Vanity mirror at (-6.39, 17.90, 22.47), shower at (-4.63, 18.49, 23.68)
// =========================================================================
B.box(M.ledCool, 0.012, 0.72, 0.012, -6.38, 17.90, 22.13, { node: 'VU_WC_MirrorLED' });
B.box(M.ledCool, 0.012, 0.72, 0.012, -6.38, 17.90, 22.81, { node: 'VU_WC_MirrorLED' });
B.box(M.ledCool, 0.012, 0.012, 0.68, -6.38, 18.26, 22.47, { node: 'VU_WC_MirrorLED' });
B.cyl(M.ceramicWhite, 0.034, 0.038, 0.14, -6.28, 17.32, 22.68, { seg: 12, node: 'VU_WC_Props' });
B.cyl(M.fabricTeal, 0.032, 0.032, 0.10, -6.28, 17.30, 22.28, { seg: 12, node: 'VU_WC_Props' });
B.cyl(M.metal, 0.125, 0.125, 0.014, -4.63, 18.46, 23.56, { seg: 20, node: 'VU_WC_RainShower' });

// =========================================================================
// 6. BAN CÔNG MƯA & SKYLINE CẦN THƠ — Balcony X ∈ [0, 1.40], Z ∈ [16.04, 23.94]
// =========================================================================
// AC outdoor condenser unit at (0.55, FY, 16.50)
B.box(M.acWhite, 0.76, 0.58, 0.34, 0.55, FY + 0.32, 16.46, { r: 0.018, node: 'VU_BAL_AC' });
B.cyl(M.matteBlack, 0.21, 0.21, 0.02, 0.42, FY + 0.33, 16.635, { rx: Math.PI / 2, seg: 20, node: 'VU_BAL_AC' });
B.torus(M.darkAlum, 0.16, 0.006, 0.42, FY + 0.33, 16.645, { ts: 18, node: 'VU_BAL_AC' });
B.torus(M.darkAlum, 0.09, 0.006, 0.42, FY + 0.33, 16.645, { ts: 16, node: 'VU_BAL_AC' });
// Balcony wall sconce glow (aligns with Balcony opal diffuser at 0.103, 18.365, 23.25)
B.box(M.ledWarm, 0.06, 0.14, 0.10, 0.11, 18.365, 23.25, { node: 'VU_BAL_Sconce' });
// Lush tropical balcony planters (adds life & depth against rainy city)
for (const [px, pz, sc] of [[0.86, 23.28, 1.0], [0.84, 19.72, 0.85]]) {
  B.lathe(M.terracotta, [[0, 0], [0.16 * sc, 0], [0.22 * sc, 0.36 * sc], [0.20 * sc, 0.38 * sc], [0.17 * sc, 0.36 * sc]], px, FY, pz, { node: 'VU_BAL_Plants' });
  B.cyl(M.soil, 0.18 * sc, 0.18 * sc, 0.02, px, FY + 0.34 * sc, pz, { seg: 12, node: 'VU_BAL_Plants' });
  for (let i = 0; i < 10; i++) {
    const a = (i / 10) * Math.PI * 2 + sc;
    const h = (0.48 + (i % 4) * 0.16) * sc;
    B.sph(i % 2 ? M.leafGreen : M.leafBright, 0.095 * sc, px + Math.cos(a) * 0.16 * sc, FY + 0.38 * sc + h * 0.48, pz + Math.sin(a) * 0.16 * sc, {
      sx: 0.45, sy: 1.9, sz: 0.16, rx: 0.35 + (i % 3) * 0.14, ry: -a, node: 'VU_BAL_Plants',
    });
  }
}
// Folding balcony stool + rain-swept railing planter tray
B.box(M.walnut, 0.36, 0.032, 0.28, 0.68, FY + 0.44, 21.85, { r: 0.005, node: 'VU_BAL_Stool' });
for (const dx of [-0.14, 0.14]) {
  B.box(M.darkAlum, 0.024, 0.48, 0.024, 0.68 + dx, FY + 0.22, 21.85, { rx: 0.28, node: 'VU_BAL_Stool' });
  B.box(M.darkAlum, 0.024, 0.48, 0.024, 0.68 + dx, FY + 0.22, 21.85, { rx: -0.28, node: 'VU_BAL_Stool' });
}

// Can Tho Rainy Skyline Towers — framed North & South so the Hau River mist & Can Tho Bridge
// emerge straight East (+X) through Apartment 0603's balcony sliders!
const towers = [
  // North bank framing towers (Z < 15)
  [44, 6, 12, 26, 12], [58, 4, 15, 40, 14], [76, -2, 16, 48, 16],
  [46, -10, 15, 28, 12], [68, -16, 14, 34, 16], [90, -4, 18, 44, 16],
  [104, 2, 16, 36, 14],
  // South bank framing towers (Z > 48)
  [46, 56, 13, 30, 13], [60, 62, 15, 42, 14], [78, 60, 16, 48, 16],
  [94, 58, 18, 38, 15], [108, 56, 16, 44, 16], [36, 54, 14, 22, 12],
  // Low waterfront mid-rises pushed to flanks so Hau River mist & bridge piers stay open!
  [48, 17, 11, 10, 11], [52, 46, 11, 11, 11],
];
for (const [tx, tz, tw, th, td] of towers) {
  B.box(M.cityFacade, tw, th, td, tx, th * 0.5 - 2, tz, { uvScale: 16, node: 'VU_City_Skyline' });
  B.box(M.concrete, tw + 0.6, 1.0, td + 0.6, tx, th - 1.5, tz, { uvScale: 6, node: 'VU_City_Skyline' });
  if (th >= 34) {
    B.cyl(M.darkAlum, 0.14, 0.22, 4.0, tx, th + 0.8, tz, { seg: 8, node: 'VU_City_Skyline' });
    B.sph(M.ledRed, 0.42, tx, th + 2.9, tz, { ws: 8, hs: 6, node: 'VU_City_Beacons' });
  }
}

// Layered multi-tier tropical trees & riverside palms — pushed STRICTLY outside building/courtyard/road
// East grove: X >= 30.0 & Z >= 2.0; South belt: Z >= 30.0 (zero overlap with Hien-Nam-Optimized.glb!)
function addTropicalTree(tx, tz, scale, seed, isPalm = false) {
  const leafMats = [M.leafDeep, M.leafGreen, M.leafOlive, M.leafBright];
  if (isPalm) {
    // Slender curved Mekong coconut/royal palm
    const h = 9.0 + (seed % 4) * 1.4;
    const leanX = ((seed % 3) - 1) * 0.9;
    const leanZ = (((seed * 7) % 3) - 1) * 0.9;
    const topX = tx + leanX, topZ = tz + leanZ;
    B.tube(M.barkBrown, [
      [tx, -0.3, tz],
      [tx + leanX * 0.3, h * 0.35, tz + leanZ * 0.3],
      [tx + leanX * 0.72, h * 0.72, tz + leanZ * 0.72],
      [topX, h, topZ],
    ], 0.26 * scale, { seg: 6, rs: 5, node: 'VU_City_Trees' });
    for (let f = 0; f < 6; f++) {
      const a = (f / 9) * Math.PI * 2 + seed * 0.5;
      const fr = (2.8 + (f % 3) * 0.35) * scale;
      const midX = topX + Math.cos(a) * fr * 0.52;
      const midZ = topZ + Math.sin(a) * fr * 0.52;
      const endX = topX + Math.cos(a) * fr;
      const endZ = topZ + Math.sin(a) * fr;
      B.sph(f % 2 ? M.leafBright : M.leafGreen, 0.95 * scale, midX, h + 0.30 * scale, midZ, {
        sx: 1.55, sy: 0.11, sz: 0.28, ry: -a, rz: -0.20, ws: 7, hs: 4, node: 'VU_City_Trees',
      });
      B.sph(f % 2 ? M.leafOlive : M.leafDeep, 0.80 * scale, endX, h - 0.62 * scale, endZ, {
        sx: 1.40, sy: 0.09, sz: 0.20, ry: -a, rz: -0.72, ws: 7, hs: 4, node: 'VU_City_Trees',
      });
    }
    return;
  }
  // Multi-tier tropical rain tree / banyan silhouette
  const th = (5.4 + (seed % 3) * 1.4) * scale;
  B.cyl(M.barkBrown, 0.24 * scale, 0.52 * scale, th, tx, th * 0.5 - 0.3, tz, { seg: 8, node: 'VU_City_Trees' });
  // Forked secondary limbs
  for (let b = 0; b < 3; b++) {
    const ba = (b / 3) * Math.PI * 2 + seed * 0.9;
    const bl = 1.6 * scale;
    B.cyl(M.barkBrown, 0.10 * scale, 0.20 * scale, bl, tx + Math.cos(ba) * bl * 0.35, th - 0.5, tz + Math.sin(ba) * bl * 0.35, {
      rx: Math.sin(ba) * 0.55, rz: -Math.cos(ba) * 0.55, seg: 6, node: 'VU_City_Trees',
    });
  }
  // Layered flat-tiered tropical canopy clusters (varied offsets, heights & shades)
  const tiers = [
    [0, th + 0.2, 0, 2.55, 0.95, 2.40, leafMats[seed % 2]],
    [-1.4, th - 0.35, 0.9, 1.95, 0.80, 1.85, leafMats[(seed + 1) % 3]],
    [1.35, th - 0.1, -0.85, 2.05, 0.82, 1.90, leafMats[(seed + 2) % 4]],
    [0.25, th + 1.25, 0.35, 1.85, 0.78, 1.75, leafMats[3]],
    [-0.4, th + 0.85, -1.0, 1.55, 0.70, 1.50, leafMats[1]],
  ];
  for (let k = 0; k < tiers.length; k++) {
    const [ox, oy, oz, sx, sy, sz, lm] = tiers[k];
    const rot = seed * 0.7 + k * 0.9;
    const cs = Math.cos(rot), sn = Math.sin(rot);
    const rx = (ox * cs - oz * sn) * scale;
    const rz = (ox * sn + oz * cs) * scale;
    B.sph(lm, 1.0 * scale, tx + rx, oy, tz + rz, {
      sx: sx * 0.88, sy: sy * 0.85, sz: sz * 0.88, ws: 9, hs: 6, node: 'VU_City_Trees',
    });
  }
}

const treeCoords = [
  // East riverside grove (strictly X >= 35.5, Z >= 7.0 -> canopy stays X >= 30.9, Z >= 2.4!)
  [36.5, 9.0, 1.05, 1, false], [38.5, 16.5, 1.12, 2, false], [36.0, 24.5, 0.95, 3, true],
  [39.5, 31.5, 1.15, 4, false], [37.0, 39.0, 1.00, 5, true], [41.0, 47.0, 1.12, 6, false],
  [45.5, 12.5, 1.08, 7, true], [47.0, 29.0, 0.96, 8, false], [48.5, 43.0, 1.05, 9, false],
  [54.5, 8.5, 1.15, 10, false], [56.5, 18.0, 1.00, 11, true], [57.0, 27.5, 1.04, 12, false],
  [58.0, 36.5, 1.10, 13, true], [59.5, 46.5, 1.08, 14, false], [61.5, 55.0, 1.02, 15, false],
  [42.0, 59.5, 1.12, 16, false], [52.0, 64.0, 1.05, 17, true],
  // South roadside belt (strictly Z >= 35.5 -> canopy stays Z >= 30.9!)
  [6.0, 36.5, 1.00, 18, false], [15.5, 37.5, 1.08, 19, true], [24.5, 36.0, 1.04, 20, false],
  [10.5, 44.5, 1.10, 21, false], [21.0, 46.0, 0.98, 22, true], [31.5, 44.0, 1.12, 23, false],
  [34.5, 52.0, 1.05, 24, false],
];
for (const [tx, tz, sc, sd, palm] of treeCoords) {
  addTropicalTree(tx, tz, sc, sd, palm);
}

// Hau River water sheet & layered atmospheric mist ribbons (Unity X[70,120], Z[4,72], Y[-1,8])
B.plane(M.riverWater, 84, 78, 112, -0.25, 39, { rx: -Math.PI / 2, node: 'VU_HauRiver' });
const mistBands = [
  [76, 0.4, 38, 10, 66],
  [88, 2.2, 36, 16, 62],
  [98, 4.1, 38, 14, 60],
  [109, 6.0, 37, 16, 58],
  [114, 7.2, 38, 9, 54],
];
for (const [mx, my, mz, mw, md] of mistBands) {
  B.plane(M.riverMist, mw, md, mx, my, mz, { rx: -Math.PI / 2, node: 'VU_HauRiver_Mist' });
}
// Vertical wispy haze curtains hovering over the water toward the bridge (strictly Y[-1,8])
for (const [mx, my, mz, h, len, ry] of [
  [78, 3.6, 36, 7.6, 62, 0.08],
  [92, 4.1, 38, 7.6, 64, -0.06],
  [104, 4.4, 37, 7.2, 60, 0.04],
  [114, 4.6, 37, 6.6, 56, -0.03],
]) {
  B.plane(M.riverMist, len, h, mx, my, mz, { ry: Math.PI / 2 + ry, node: 'VU_HauRiver_Mist' });
}

// Distant Can Tho Bridge cable-stayed twin A-pylon silhouette (strictly X[115,145], Z[18,52], Y[0,58])
{
  const brNode = 'VU_CanTho_Bridge';
  const deckY = 17.5;
  const p1 = { x: 127.0, z: 25.5 };
  const p2 = { x: 132.5, z: 44.5 };
  const angle = Math.atan2(p2.x - p1.x, p2.z - p1.z); // slight slant across eastern view
  const spanLen = 31.8;
  const midX = (p1.x + p2.x) * 0.5;
  const midZ = (p1.z + p2.z) * 0.5;

  // Main stayed deck + underside truss girder + subtle edge rails
  B.box(M.bridgeConcrete, 6.6, 1.35, spanLen, midX, deckY, midZ, { ry: angle, node: brNode });
  B.box(M.darkAlum, 5.8, 0.65, spanLen - 0.6, midX, deckY - 0.9, midZ, { ry: angle, node: brNode });
  B.box(M.bridgeCable, 0.25, 0.65, spanLen, midX - Math.cos(angle) * 3.1, deckY + 0.95, midZ + Math.sin(angle) * 3.1, { ry: angle, node: brNode });
  B.box(M.bridgeCable, 0.25, 0.65, spanLen, midX + Math.cos(angle) * 3.1, deckY + 0.95, midZ - Math.sin(angle) * 3.1, { ry: angle, node: brNode });

  // Warm deck streetlights along bridge silhouette
  for (let s = -4; s <= 4; s++) {
    const t = s * 3.4;
    const lx = midX + Math.sin(angle) * t;
    const lz = midZ + Math.cos(angle) * t;
    B.sph(M.ledWarm, 0.34, lx - Math.cos(angle) * 2.8, deckY + 1.5, lz + Math.sin(angle) * 2.8, { ws: 6, hs: 4, node: 'VU_CanTho_Bridge_Lights' });
    B.sph(M.ledWarm, 0.34, lx + Math.cos(angle) * 2.8, deckY + 1.5, lz - Math.sin(angle) * 2.8, { ws: 6, hs: 4, node: 'VU_CanTho_Bridge_Lights' });
  }

  // Twin iconic A-pylons + crossbeams + fan stay cables + aviation beacons
  const addCable = (ax, ay, az, bx, by, bz, r = 0.085) => {
    const dx = bx - ax, dy = by - ay, dz = bz - az;
    const len = Math.hypot(dx, dy, dz);
    const yaw = Math.atan2(dx, dz);
    const pitch = Math.acos(Math.max(-1, Math.min(1, dy / len)));
    // Use thin TubeGeometry along straight pair for exact orientation in glTF coords
    B.tube(M.bridgeCable, [[ax, ay, az], [(ax + bx) * 0.5, (ay + by) * 0.5, (az + bz) * 0.5], [bx, by, bz]], r, { seg: 2, rs: 5, node: brNode });
  };

  for (const p of [p1, p2]) {
    const perpX = Math.cos(angle), perpZ = -Math.sin(angle);
    const fwdX = Math.sin(angle), fwdZ = Math.cos(angle);
    // River pier caisson
    B.box(M.concrete, 11.4, 3.6, 3.8, p.x, 1.8, p.z, { ry: angle, node: brNode });
    // Tapered A-pylon legs rising from Y=2.0 (spread +-4.8m) to Y=55.5 apex
    for (const side of [-1, 1]) {
      B.tube(M.bridgeConcrete, [
        [p.x + perpX * side * 4.8, 1.5, p.z + perpZ * side * 4.8],
        [p.x + perpX * side * 3.1, 20.0, p.z + perpZ * side * 3.1],
        [p.x + perpX * side * 1.15, 41.0, p.z + perpZ * side * 1.15],
        [p.x + perpX * side * 0.25, 55.2, p.z + perpZ * side * 0.25],
      ], 0.86, { seg: 4, rs: 8, node: brNode });
    }
    // Lower deck crossbeam & upper tie crossbeam
    B.box(M.bridgeConcrete, 8.8, 1.5, 1.8, p.x, deckY - 0.6, p.z, { ry: angle, node: brNode });
    B.box(M.bridgeConcrete, 3.6, 1.25, 1.5, p.x, 38.5, p.z, { ry: angle, node: brNode });
    // Red aviation warning beacon at apex (Y <= 57.5 < 58)
    B.cyl(M.darkAlum, 0.14, 0.22, 1.6, p.x, 56.0, p.z, { seg: 6, node: brNode });
    B.sph(M.ledRed, 0.48, p.x, 57.0, p.z, { ws: 8, hs: 6, node: 'VU_CanTho_Bridge_Lights' });
    // Fanned stay cables both directions along Z deck edge (clamped cleanly within deck span!)
    for (let k = 0; k < 6; k++) {
      const topY = 40.0 + k * 2.45;
      const dist = 2.8 + k * 1.6;
      for (const dir of [-1, 1]) {
        const dz = p.z + fwdZ * dir * dist;
        if (dz < 18.8 || dz > 51.2) continue;
        const dx = p.x + fwdX * dir * dist;
        for (const side of [-1, 1]) {
          addCable(
            p.x + perpX * side * (1.2 - k * 0.14), topY, p.z + perpZ * side * (1.2 - k * 0.14),
            dx + perpX * side * 2.9, deckY + 0.5, dz + perpZ * side * 2.9,
            0.09,
          );
        }
      }
    }
  }
}

// =========================================================================
// 7. HÀNH LANG TẦNG 6, SẢNH THANG MÁY & THANG BỘ (X ≈ -7.69, Z ∈ [-7.5, 23.0])
// =========================================================================
// Glowing Vietnamese EXIT signs ("LỐI THOÁT · EXIT")
const exitSpots = [
  [-7.69, 18.88, 16.50, 0],     // Hallway facing 0603 door
  [-7.69, 18.88, 4.20, 0],      // Hallway toward lobby
  [-6.40, 18.62, -1.62, 0],     // Stair A door approach (clear under lintel)
  [-4.40, 18.86, -4.45, Math.PI / 2], // Elevator lobby
];
for (const [ex, ey, ez, ry] of exitSpots) {
  B.box(M.darkAlum, 0.44, 0.19, 0.055, ex, ey, ez, { ry, r: 0.008, node: 'VU_Hall_Exit' });
  B.plane(M.signExit, 0.40, 0.15, ex + Math.sin(ry) * 0.03, ey, ez + Math.cos(ry) * 0.03, { ry, node: 'VU_Hall_Exit_Glow' });
  B.plane(M.signExit, 0.40, 0.15, ex - Math.sin(ry) * 0.03, ey, ez - Math.cos(ry) * 0.03, { ry: ry + Math.PI, node: 'VU_Hall_Exit_Glow' });
}

// Red PCCC fire safety cabinet near elevator lobby (-8.62, FY, 2.2)
B.box(M.pcccRed, 0.24, 1.38, 0.72, -8.56, FY + 0.69, 1.95, { r: 0.012, node: 'VU_Hall_PCCC' });
B.box(M.glassDark, 0.015, 0.86, 0.56, -8.435, FY + 0.78, 1.95, { node: 'VU_Hall_PCCC' });
// Fire hose reel inside cabinet
B.torus(M.pcccRed, 0.16, 0.032, -8.50, FY + 0.92, 1.95, { ry: Math.PI / 2, ts: 16, node: 'VU_Hall_PCCC' });
// Two standing fire extinguishers beside cabinet
for (const ez of [1.38, 1.15]) {
  B.cyl(M.pcccRed, 0.072, 0.072, 0.44, -8.50, FY + 0.22, ez, { seg: 14, node: 'VU_Hall_PCCC' });
  B.sph(M.pcccRed, 0.072, -8.50, FY + 0.44, ez, { tl: Math.PI * 0.5, node: 'VU_Hall_PCCC' });
  B.box(M.matteBlack, 0.05, 0.06, 0.03, -8.50, FY + 0.52, ez, { node: 'VU_Hall_PCCC' });
}

// Linear recessed LED fixtures along hallway ceiling (Y = 19.21)
for (const hz of [19.8, 15.6, 11.4, 7.2, 3.0, -1.2]) {
  B.box(M.darkAlum, 0.16, 0.025, 1.15, -7.69, 19.21, hz, { node: 'VU_Hall_Lights' });
  B.box(M.ledCool, 0.10, 0.012, 1.08, -7.69, 19.195, hz, { node: 'VU_Hall_Lights_Glow' });
}

// Storytelling chaos props in hallway — moved STRICTLY into safe west strip X[-8.89, -8.22]
// (completely clear of VCLVerification.cs route lane X[-8.15, -7.15]!)
{
  // Abandoned rolling suitcase resting against west wall at (-8.56, FY, 14.55)
  const sx = -8.56, sz = 14.55;
  B.box(M.fabricSofa, 0.24, 0.42, 0.56, sx, FY + 0.12, sz, { r: 0.03, rz: 1.57, ry: 0.08, node: 'VU_Hall_Chaos' });
  B.box(M.darkAlum, 0.024, 0.02, 0.26, sx, FY + 0.24, sz, { ry: 0.08, node: 'VU_Hall_Chaos' });
  // Telescoping pull handle extended slightly + tiny caster wheels
  B.cyl(M.metal, 0.008, 0.008, 0.28, sx - 0.06, FY + 0.14, sz + 0.39, { rx: Math.PI / 2, seg: 6, node: 'VU_Hall_Chaos' });
  B.cyl(M.metal, 0.008, 0.008, 0.28, sx + 0.06, FY + 0.14, sz + 0.39, { rx: Math.PI / 2, seg: 6, node: 'VU_Hall_Chaos' });
  B.box(M.matteBlack, 0.16, 0.026, 0.032, sx, FY + 0.14, sz + 0.53, { r: 0.006, node: 'VU_Hall_Chaos' });
  for (const wx of [-0.14, 0.14]) {
    B.cyl(M.matteBlack, 0.026, 0.026, 0.022, sx + wx, FY + 0.04, sz - 0.29, { rz: Math.PI / 2, seg: 8, node: 'VU_Hall_Chaos' });
  }
  // Spilled water bottle neatly in west strip
  B.cyl(M.waterBlue, 0.035, 0.035, 0.20, -8.40, FY + 0.036, 15.22, { rx: 1.57, ry: 0.62, seg: 10, node: 'VU_Hall_Chaos' });
}

// =========================================================================
// 7b. F6 NEIGHBOR STORYTELLING PROPS (0601 / 0602 / 0604 Ba Sau / 0605 / 0606)
//     Strictly inside safe edge strips:
//       - South Wing East: X[-7.12, -6.69] (avoiding door swings)
//       - South Wing West: X[-8.89, -8.22] (avoiding VU_Hall_PCCC Z[1.15,2.31])
//       - North Wing Door edge: Z[-7.12, -6.69]; North Wall edge: Z[-8.89, -8.28]
//     Keeps VCLVerification lane X[-8.15,-7.15] & 0603 door Z[20.4,22.0] 100% clear!
// =========================================================================
{
  const propNode = 'VU_Hall_Neighbors';
  const addShoeRack = (ux, uz, ry = 0) => {
    const cs = Math.cos(ry), sn = Math.sin(ry);
    const p = (lx, ly, lz) => [ux + lx * cs - lz * sn, FY + ly, uz + lx * sn + lz * cs];
    // Compact 2-tier walnut slatted shoe rack (depth 0.28m, width 0.68m)
    for (const ty of [0.09, 0.28]) {
      B.box(M.walnut, 0.28, 0.022, 0.68, ...p(0, ty, 0), { ry, r: 0.003, node: propNode });
    }
    for (const [lx, lz] of [[-0.12, -0.31], [0.12, -0.31], [-0.12, 0.31], [0.12, 0.31]]) {
      B.box(M.darkAlum, 0.022, 0.34, 0.022, ...p(lx, 0.17, lz), { ry, node: propNode });
    }
    // 2 pairs of neat slippers/shoes
    for (const [lz, mat] of [[-0.16, M.slipperBrown], [-0.07, M.slipperBrown], [0.10, M.slipperLilac], [0.19, M.slipperLilac]]) {
      B.box(mat, 0.21, 0.036, 0.072, ...p(0, 0.31, lz), { ry, r: 0.012, node: propNode });
    }
  };
  const addParcel = (ux, uz, w, h, d, ry = 0) => {
    B.box(M.cardboard, w, h, d, ux, FY + h * 0.5, uz, { ry, r: 0.005, node: propNode });
    B.box(M.tapeBeige, 0.038, 0.004, d + 0.004, ux, FY + h + 0.001, uz, { ry, node: propNode });
    B.box(M.tapeBeige, 0.038, h * 0.45, 0.004, ux, FY + h * 0.77, uz + d * 0.5, { ry, node: propNode });
  };
  const addDoorNotice = (ux, uy, uz, ry, mat = M.paperNotice) => {
    B.box(mat, 0.006, 0.26, 0.19, ux, uy, uz, { ry, node: propNode });
    const sx = Math.sin(ry), cx = Math.cos(ry);
    const dir = (ux < -6.0) ? -1 : 1; // South wing faces -X; North wing faces -Z
    B.box(M.tapeBeige, 0.008, 0.022, 0.065, ux - cx * 0.002, uy + 0.12, uz + sx * 0.002, { ry, node: propNode });
    // Printed header bar & text lines so notices read unmistakably as flyers
    const nx = (Math.abs(cx) > 0.5) ? ux + dir * 0.004 : ux;
    const nz = (Math.abs(cx) > 0.5) ? uz : uz - 0.004;
    B.box(M.pcccRed, 0.003, 0.028, 0.14, nx, uy + 0.082, nz, { ry, node: propNode });
    for (let ln = 0; ln < 5; ln++) {
      const lw = ln === 4 ? 0.085 : (ln % 2 ? 0.135 : 0.15);
      B.box(M.graphite, 0.003, 0.008, lw, nx, uy + 0.036 - ln * 0.028, nz, { ry, node: propNode });
    }
  };
  const addUmbrellaStand = (ux, uz) => {
    B.lathe(M.ceramicWhite, [[0, 0], [0.10, 0], [0.12, 0.24], [0.11, 0.44], [0.095, 0.44], [0.095, 0.03], [0, 0.03]], ux, FY, uz, { seg: 14, node: propNode });
    B.cyl(M.fabricTeal, 0.020, 0.032, 0.64, ux - 0.03, FY + 0.34, uz + 0.02, { rz: 0.14, seg: 10, node: propNode });
    B.cyl(M.matteBlack, 0.018, 0.028, 0.60, ux + 0.03, FY + 0.32, uz - 0.02, { rx: 0.12, seg: 10, node: propNode });
  };
  const addMopBucket = (ux, uz, ry = 0) => {
    B.box(M.bucketBlue, 0.28, 0.24, 0.36, ux, FY + 0.12, uz, { ry, r: 0.02, node: propNode });
    B.box(M.darkAlum, 0.16, 0.06, 0.18, ux, FY + 0.26, uz - 0.06, { ry, node: propNode });
    B.cyl(M.metal, 0.011, 0.011, 1.24, ux + Math.sin(ry) * 0.06, FY + 0.62, uz + Math.cos(ry) * 0.04, { rz: 0.18, seg: 8, node: propNode });
    B.box(M.paperNotice, 0.22, 0.05, 0.08, ux, FY + 0.18, uz + 0.02, { ry, node: propNode });
  };
  const addBasket = (ux, uz, ry = 0) => {
    // Classic Vietnamese woven plastic market shopping basket (Bà Sáu hint!)
    B.box(M.basketGreen, 0.28, 0.26, 0.38, ux, FY + 0.13, uz, { ry, r: 0.025, node: propNode });
    B.box(M.basketCream, 0.286, 0.05, 0.386, ux, FY + 0.12, uz, { ry, node: propNode });
    B.box(M.basketCream, 0.286, 0.04, 0.386, ux, FY + 0.21, uz, { ry, node: propNode });
    B.torus(M.basketGreen, 0.11, 0.012, ux - 0.05, FY + 0.26, uz, { ry: ry + Math.PI / 2, arc: Math.PI, node: propNode });
    B.torus(M.basketGreen, 0.11, 0.012, ux + 0.05, FY + 0.26, uz, { ry: ry + Math.PI / 2, arc: Math.PI, node: propNode });
    // Oranges & wrapped bundle peeking inside
    B.sph(M.fruitOrange, 0.044, ux - 0.04, FY + 0.25, uz - 0.06, { ws: 8, hs: 6, node: propNode });
    B.sph(M.fruitOrange, 0.040, ux + 0.05, FY + 0.25, uz + 0.04, { ws: 8, hs: 6, node: propNode });
    B.sph(M.leafBright, 0.065, ux - 0.02, FY + 0.26, uz + 0.09, { sx: 1.0, sy: 0.65, sz: 1.2, ws: 8, hs: 6, node: propNode });
  };
  const addGrime = (ux, uy, uz, w, h, d, ry = 0) => {
    // Subtle layered damp baseboard scuff hugging the bottom edge (not a hard grey block!)
    B.box(M.grimeDark, w, Math.min(0.11, h * 0.3), d, ux, FY + 0.055, uz, { ry, node: propNode });
    B.box(M.grimeDark, w, Math.min(0.20, h * 0.55), d * 0.72, ux, FY + 0.10, uz, { ry, node: propNode });
  };

  // --- SOUTH WING: Unit 0605 (Cửa căn hộ.031 at X=-6.62, Z[4.75, 5.75]) ---
  addShoeRack(-6.87, 4.10, 0);
  B.box(M.doormatCoir, 0.36, 0.014, 0.66, -6.90, FY + 0.007, 5.25, { r: 0.003, node: propNode });
  addParcel(-6.88, 6.22, 0.30, 0.24, 0.36, 0.08);
  addParcel(-6.89, 6.22, 0.22, 0.16, 0.24, -0.18);
  addDoorNotice(-6.70, 17.78, 4.56, 0, M.paperAlert);
  addGrime(-6.70, FY + 0.22, 7.60, 0.012, 0.44, 1.45);
  // Mop bucket along safe WEST strip (clear of VU_Hall_PCCC Z[1.15, 2.31])
  addMopBucket(-8.58, 5.30, 0.25);
  // Flattened cardboard stack + forgotten basket along safe WEST strip
  addParcel(-8.56, 9.55, 0.44, 0.07, 0.56, 0.12);
  addParcel(-8.54, 9.60, 0.38, 0.06, 0.48, -0.06);
  addUmbrellaStand(-6.88, 11.78);

  // --- SOUTH WING: Unit 0606 (Cửa căn hộ.040 at X=-6.62, Z[12.75, 13.75]) ---
  addShoeRack(-6.87, 14.32, 0);
  B.box(M.doormatCoir, 0.36, 0.014, 0.66, -6.90, FY + 0.007, 13.25, { r: 0.003, node: propNode });
  addDoorNotice(-6.70, 17.74, 12.56, 0, M.paperNotice);
  addDoorNotice(-6.70, 17.92, 13.92, 0, M.paperAlert);
  addParcel(-6.88, 17.65, 0.32, 0.28, 0.42, -0.05);
  addParcel(-6.89, 17.66, 0.24, 0.18, 0.30, 0.22);
  addGrime(-6.70, FY + 0.20, 16.40, 0.012, 0.40, 1.35);
  addGrime(-8.87, FY + 0.24, 18.80, 0.012, 0.48, 1.60);
  // Wet closed umbrella leaning against west wall near 0603 approach (safe strip X[-8.89,-8.22])
  B.cyl(M.fabricTeal, 0.022, 0.036, 0.72, -8.72, FY + 0.35, 18.85, { rz: -0.18, seg: 10, node: propNode });

  // --- NORTH WING: Unit 0604 — BÀ SÁU (Cửa căn hộ.022 at X[2.25, 3.25], Z=-6.62 facing -Z) ---
  addBasket(1.78, -6.90, 0.18);
  // Pair of Bà Sáu's worn lilac slippers left slightly askew outside ajar-note door
  B.box(M.slipperLilac, 0.09, 0.036, 0.22, 2.38, FY + 0.018, -6.93, { ry: 0.25, r: 0.012, node: propNode });
  B.box(M.slipperLilac, 0.09, 0.036, 0.22, 2.52, FY + 0.018, -6.96, { ry: -0.35, r: 0.012, node: propNode });
  // Low walnut stool + taped door note from Bà Sáu
  B.box(M.walnut, 0.32, 0.032, 0.26, 1.36, FY + 0.34, -6.88, { r: 0.005, node: propNode });
  B.box(M.darkAlum, 0.28, 0.33, 0.22, 1.36, FY + 0.165, -6.88, { node: propNode });
  addDoorNotice(3.40, 17.76, -6.70, Math.PI / 2, M.paperAlert);
  addGrime(2.75, FY + 0.18, -8.87, 1.40, 0.36, 0.012);

  // --- NORTH WING: Unit 0602 (Cửa căn hộ.013 at X[10.25, 11.25], Z=-6.62 facing -Z) ---
  addShoeRack(9.62, -6.87, Math.PI / 2);
  addDoorNotice(11.42, 17.76, -6.70, Math.PI / 2, M.paperNotice);
  addParcel(11.78, -6.90, 0.36, 0.26, 0.28, 0.06);
  addUmbrellaStand(10.80, -8.62);
  addGrime(10.75, FY + 0.20, -8.87, 1.55, 0.40, 0.012);

  // --- NORTH WING: Unit 0601 (Cửa căn hộ.004 at X[18.25, 19.25], Z=-6.62 facing -Z) ---
  addParcel(19.65, -6.90, 0.34, 0.30, 0.30, -0.10);
  addDoorNotice(19.45, 17.78, -6.70, Math.PI / 2, M.paperAlert);
  // Abandoned upright suitcase near 0601 door edge
  B.box(M.graphite, 0.44, 0.56, 0.24, 17.65, FY + 0.28, -6.88, { ry: 0.14, r: 0.03, node: propNode });
  B.box(M.darkAlum, 0.16, 0.18, 0.024, 17.65, FY + 0.64, -6.88, { ry: 0.14, node: propNode });
  addMopBucket(16.40, -8.60, 0.4);
  addGrime(18.75, FY + 0.20, -8.87, 1.45, 0.40, 0.012);
}

// Write GLB + Unity glTFast .meta
const glb = B.buildGLB();
fs.writeFileSync(OUT_GLB, glb);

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

console.log(
  `Wrote ${OUT_GLB} (${(glb.length / 1024).toFixed(1)} KB) — ` +
  `${B.nodes.length} nodes, ${B.materials.length} mats, ${B.images.length} embedded PNGs`
);
