import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import * as SkeletonUtils from 'three/addons/utils/SkeletonUtils.js';
import { ASSET_BASE, FLOOR_HEIGHTS, INFECTED_SPAWNS, INTERACTABLES, u2g } from './data.js';

export class VCLWorld {
  constructor(canvas) {
    this.canvas = canvas;
    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x1e2c35);
    this.scene.fog = new THREE.FogExp2(0x23333d, 0.015);

    this.camera = new THREE.PerspectiveCamera(78, window.innerWidth / window.innerHeight, 0.08, 220);
    this.scene.add(this.camera);

    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    this.renderer.setSize(window.innerWidth, window.innerHeight);
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5));
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.28;
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;

    this.gltfLoader = new GLTFLoader();
    this.texLoader = new THREE.TextureLoader();

    this.collidableMeshes = [];
    this.wallColliders = [];
    this.doorObjects = new Map();
    this.genDoorMeshes = [];
    this.doorOpenState = {};
    this.interiorLights = [];
    this.hallLights = [];
    this.f5EmergencyLights = [];
    this.b1Lights = [];
    this.activeFloorLights = '';
    this.markerMeshes = new Map();
    this.raycaster = new THREE.Raycaster();
    this.tmpV = new THREE.Vector3();

    this.fpsArms = null;
    this.fpsMixer = null;
    this.fpsActions = {};
    this.fpsWeaponSlot = new THREE.Group();
    this.fpsWeaponMeshes = new Map();
    this.swingAnim = 0;

    this.myActor = null;
    this.myMixer = null;
    this.myActions = {};
    this.baSauActor = null;
    this.infectedActors = new Map();
    this.activeProjectiles = [];
    this.activeRipples = [];

    this.rainPoints = null;
    this.blackout = false;
    this.flashlightOn = false;
    this.f5Power = false;
    this.menuCamTime = 0;
    this.streamingDone = false;

    this.setupLighting();
    this.setupFlashlight();
    this.setupRain();
    this.setupInteractMarkers();

    window.addEventListener('resize', () => this.onResize());
  }

  onResize() {
    const w = window.innerWidth;
    const h = window.innerHeight;
    this.camera.aspect = w / Math.max(1, h);
    this.camera.updateProjectionMatrix();
    this.renderer.setSize(w, h);
  }

  setQuality(tier) {
    const isMobile = /Android|iPhone|iPad/i.test(navigator.userAgent);
    if (tier === 0) {
      this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 0.85));
      this.renderer.shadowMap.enabled = false;
    } else if (tier === 1) {
      this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, isMobile ? 1.1 : 1.25));
      this.renderer.shadowMap.enabled = true;
      this.renderer.shadowMap.type = THREE.PCFShadowMap;
    } else {
      this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.8));
      this.renderer.shadowMap.enabled = true;
      this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    }
    this.onResize();
  }

  setupLighting() {
    this.hemi = new THREE.HemisphereLight(0xaad0e8, 0x3b352d, 1.55);
    this.scene.add(this.hemi);

    this.sun = new THREE.DirectionalLight(0xcce2f2, 1.25);
    this.sun.position.set(-22, 34, 28);
    this.sun.castShadow = true;
    this.sun.shadow.mapSize.set(1024, 1024);
    this.sun.shadow.camera.near = 2;
    this.sun.shadow.camera.far = 90;
    const sc = 24;
    this.sun.shadow.camera.left = -sc;
    this.sun.shadow.camera.right = sc;
    this.sun.shadow.camera.top = sc;
    this.sun.shadow.camera.bottom = -sc;
    this.sun.shadow.bias = -0.0008;
    this.scene.add(this.sun);

    const addPt = (arr, floor, ux, uy, uz, color, intensity, dist) => {
      const p = u2g(ux, uy, uz);
      const l = new THREE.PointLight(color, intensity, dist, 1.3);
      l.position.set(p.x, p.y, p.z);
      l.userData.baseIntensity = intensity;
      l.userData.floor = floor;
      this.scene.add(l);
      arr.push(l);
      return l;
    };

    // Apartment 0603 warm modern interior + cool rainy balcony bounce
    addPt(this.interiorLights, 'F6', -3.5, 18.8, 20.6, 0xffdfb4, 14, 14); // living
    addPt(this.interiorLights, 'F6', -4.7, 18.2, 16.5, 0xffcfa0, 9, 8);   // IT desk warm fill
    addPt(this.interiorLights, 'F6', -1.6, 18.7, 22.8, 0xfff0dc, 10, 10); // kitchen
    addPt(this.interiorLights, 'F6', -3.4, 18.7, 17.5, 0xffe4c2, 8, 9);   // bedroom
    addPt(this.interiorLights, 'F6', 0.5, 18.5, 20.4, 0x99c6ee, 10, 13);  // balcony storm glow

    // Floor 6 hallway & green EXIT guide
    addPt(this.hallLights, 'F6', -7.6, 18.9, 18.5, 0xe8f2e8, 8, 12);
    addPt(this.hallLights, 'F6', -7.6, 18.9, 9.5, 0xe8f2e8, 8, 12);
    const exitF6 = addPt(this.hallLights, 'F6', -6.14, 18.75, 5.93, 0x46b87a, 5, 10);
    exitF6.userData.alwaysOn = true;

    // Floor 5 emergency stairwell lights (off until spare fuse puzzle solved)
    addPt(this.f5EmergencyLights, 'F5', -6.4, 15.6, -2.5, 0xffd28a, 0, 14);
    addPt(this.f5EmergencyLights, 'F5', -7.2, 15.4, -4.2, 0x46b87a, 0, 12);

    // Room 0405 (Floor 4), Floor 3 detour & F1 lobby
    addPt(this.hallLights, 'F4', -1.8, 12.2, 1.5, 0x9fb8c6, 7, 12);
    addPt(this.hallLights, 'F3', -7.8, 9.4, 2.5, 0xb84e3e, 6, 11);
    addPt(this.hallLights, 'F3', -11.8, 9.4, 10.5, 0x46b87a, 8, 12);
    addPt(this.hallLights, 'F1', -7.5, 2.8, 2.0, 0x8ea8b8, 7, 14);

    // Basement B1 industrial lights & East exit ramp glow
    addPt(this.b1Lights, 'B1', -4.0, -0.5, 2.0, 0xc8dce6, 10, 18);
    addPt(this.b1Lights, 'B1', 4.5, -0.5, 1.5, 0xdfe6d4, 11, 18);
    addPt(this.b1Lights, 'B1', -9.5, -0.8, 8.2, 0xebc488, 9, 14);
    addPt(this.b1Lights, 'B1', 15.2, -0.8, -5.8, 0x46b87a, 14, 18);
  }

  setupFlashlight() {
    this.flashlight = new THREE.SpotLight(0xfff1d6, 0, 26, Math.PI * 0.25, 0.58, 1.05);
    this.flashlight.position.set(0.14, -0.10, -0.05);
    this.flashTarget = new THREE.Object3D();
    this.flashTarget.position.set(0.05, -0.14, -6.0);
    this.camera.add(this.flashlight);
    this.camera.add(this.flashTarget);
    this.flashlight.target = this.flashTarget;
  }

  setupRain() {
    const count = 750;
    const positions = new Float32Array(count * 3);
    const center = u2g(3.2, 19.0, 20.0);
    for (let i = 0; i < count; i++) {
      positions[i * 3] = center.x + (Math.random() - 0.5) * 8.0;
      positions[i * 3 + 1] = 16.4 + Math.random() * 6.5;
      positions[i * 3 + 2] = center.z + (Math.random() - 0.5) * 14.0;
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.BufferAttribute(positions, 3));
    const mat = new THREE.PointsMaterial({ color: 0xbad6eb, size: 0.06, transparent: true, opacity: 0.52, depthWrite: false });
    this.rainPoints = new THREE.Points(geo, mat);
    this.scene.add(this.rainPoints);
  }

  setupInteractMarkers() {
    const geo = new THREE.OctahedronGeometry(0.11, 0);
    const mat = new THREE.MeshBasicMaterial({ color: 0xcaaa70, transparent: true, opacity: 0.85, depthTest: false });
    for (const item of INTERACTABLES) {
      const m = new THREE.Mesh(geo, mat);
      m.position.set(item.pos.x, item.pos.y + 0.15, item.pos.z);
      m.userData.baseY = item.pos.y + 0.15;
      m.renderOrder = 10;
      m.visible = false;
      this.scene.add(m);
      this.markerMeshes.set(item.id, m);
    }
  }

  loadPbrMaterial(prefix, repX, repY, roughnessFallback = 0.6) {
    const loadTex = (suffix, srgb) => {
      const t = this.texLoader.load(`${ASSET_BASE}Textures/PBR/${prefix}_${suffix}.png`);
      t.wrapS = t.wrapT = THREE.RepeatWrapping;
      t.repeat.set(repX, repY);
      t.colorSpace = srgb ? THREE.SRGBColorSpace : THREE.NoColorSpace;
      t.flipY = false;
      return t;
    };
    const mat = new THREE.MeshStandardMaterial({
      map: loadTex('Albedo', true),
      normalMap: loadTex('Normal', false),
      roughness: roughnessFallback,
      metalness: prefix === 'BrushedMetal' ? 0.82 : 0.04,
    });
    return mat;
  }

  async loadPhase1(onProgress) {
    const report = (pct, msg) => onProgress && onProgress(pct, msg);
    report(8, 'Đang tải Chung cư Hiên Nam…');

    const building = await this.loadGlb('Art/Hien-Nam-Optimized.glb', (p) => report(8 + p * 34, 'Đang tải Chung cư Hiên Nam…'));
    this.applyBuildingMaterials(building.scene);
    this.scene.add(building.scene);
    this.registerGeometry(building.scene, true);

    report(44, 'Đang tải nội thất PBR Căn hộ 0603…');
    const upgrade = await this.loadGlb('Art/Home0603-VisualUpgrade.glb', (p) => report(44 + p * 26, 'Đang tải nội thất PBR Căn hộ 0603…'));
    this.scene.add(upgrade.scene);
    this.registerGeometry(upgrade.scene, false);

    report(72, 'Đang tải nhân vật Mỹ (AI đồng hành)…');
    const myGltf = await this.loadGlb('Art/Characters/My-v1-SoftMotion.glb', (p) => report(72 + p * 16, 'Đang tải nhân vật Mỹ…'));
    this.myActor = myGltf.scene;
    const myStart = u2g(-4.2, 16.404, 21.0);
    this.myActor.position.set(myStart.x, myStart.y, myStart.z);
    this.myActor.rotation.y = Math.PI * 0.65;
    this.scene.add(this.myActor);
    this.myMixer = new THREE.AnimationMixer(this.myActor);
    for (const clip of myGltf.animations) {
      this.myActions[clip.name] = this.myMixer.clipAction(clip);
    }
    this.playMyClip('Idle');

    report(90, 'Đang tải tay góc nhìn thứ nhất của Thiên…');
    const armsGltf = await this.loadGlb('Art/Thien-FPS-Arms.glb', (p) => report(90 + p * 8, 'Đang tải tay FPS…'));
    this.fpsArms = new THREE.Group();
    const armsModel = armsGltf.scene;
    armsModel.rotation.y = Math.PI; // glTF +Z -> camera -Z forward
    armsModel.position.set(0, 0.02, 0.05);
    this.fpsArms.add(armsModel);
    this.fpsWeaponSlot.position.set(0.18, -0.18, -0.34);
    this.fpsArms.add(this.fpsWeaponSlot);
    this.fpsArms.position.set(0, -0.06, -0.16);
    this.fpsArms.visible = false;
    this.camera.add(this.fpsArms);

    this.fpsMixer = new THREE.AnimationMixer(armsModel);
    for (const clip of armsGltf.animations) {
      this.fpsActions[clip.name] = this.fpsMixer.clipAction(clip);
    }
    if (this.fpsActions.FP_Idle) this.fpsActions.FP_Idle.play();

    report(100, 'Sẵn sàng vào Căn hộ 0603!');
  }

  async loadPhase2(onStatus) {
    let warnings = 0;
    try {
      onStatus?.('Đang tải Hầm đỗ xe B1 & tầng 3–4…');
      const b1 = await this.loadGlb('Art/Chapter1-BasementB1.glb');
      this.scene.add(b1.scene);
      this.registerGeometry(b1.scene, true);
    } catch (err) {
      warnings++;
      console.warn('[VCLWorld] Basement B1 load warning:', err);
    }

    onStatus?.('Đang tải cô Sáu & tụi nhiễm bệnh…');
    const charPaths = [
      'Art/Characters/BaSau-Silhouette.glb',
      'Art/Characters/Zombie-Office.glb',
      'Art/Characters/Zombie-Resident.glb',
      'Art/Characters/Zombie-Worker.glb',
    ];
    const results = await Promise.allSettled(charPaths.map((p) => this.loadGlb(p)));
    const loadedMap = {};
    results.forEach((res, idx) => {
      if (res.status === 'fulfilled') loadedMap[charPaths[idx]] = res.value;
      else {
        warnings++;
        console.warn('[VCLWorld] Character load warning:', charPaths[idx], res.reason);
      }
    });

    const bsGltf = loadedMap['Art/Characters/BaSau-Silhouette.glb'];
    if (bsGltf) {
      this.baSauActor = bsGltf.scene;
      const bsPos = u2g(-7.35, 16.404, 21.25);
      this.baSauActor.position.set(bsPos.x, bsPos.y, bsPos.z);
      this.baSauActor.rotation.y = -Math.PI * 0.5;
      this.baSauActor.visible = false;
      this.scene.add(this.baSauActor);
    }

    for (const sp of INFECTED_SPAWNS) {
      const tpl = loadedMap[sp.glb];
      if (!tpl) continue;
      const clone = SkeletonUtils.clone(tpl.scene);
      clone.position.set(sp.pos.x, sp.pos.y, sp.pos.z);
      this.scene.add(clone);
      const mixer = new THREE.AnimationMixer(clone);
      const actions = {};
      for (const clip of tpl.animations) actions[clip.name] = mixer.clipAction(clip);
      if (actions.Idle) actions.Idle.play();
      this.infectedActors.set(sp.id, { root: clone, mixer, actions, currentClip: 'Idle' });
    }

    // Load held weapon GLBs
    const wList = ['DaoBep', 'ChaoGang', 'CayLauNha', 'XaBeng', 'BinhPCCC'];
    const wRes = await Promise.allSettled(
      wList.map(async (wid) => {
        const gltf = await this.loadGlb(`Art/Weapons/${wid}.glb`);
        const g = gltf.scene;
        g.scale.setScalar(0.85);
        g.rotation.set(0.25, Math.PI, -0.2);
        g.visible = false;
        this.fpsWeaponSlot.add(g);
        this.fpsWeaponMeshes.set(wid, g);
      }),
    );
    warnings += wRes.filter((r) => r.status === 'rejected').length;

    this.streamingDone = warnings === 0;
    onStatus?.(warnings === 0 ? 'Đã tải trọn 0603 → Tầng 3 → Hầm B1' : `Đã tải xong (${warnings} model phụ không khả dụng)`);
  }

  loadGlb(relPath, onRatio) {
    return new Promise((resolve, reject) => {
      this.gltfLoader.load(
        ASSET_BASE + relPath,
        (gltf) => resolve(gltf),
        (ev) => {
          if (onRatio && ev.total > 0) onRatio(Math.min(1, ev.loaded / ev.total));
        },
        (err) => reject(err),
      );
    });
  }

  applyBuildingMaterials(root) {
    const mats = {
      woodFloor: this.loadPbrMaterial('WoodFloor', 1.8, 1.8, 0.42),
      plaster: this.loadPbrMaterial('PlasterWall', 2.0, 2.0, 0.78),
      porcelain: this.loadPbrMaterial('PorcelainTile', 2.2, 2.2, 0.25),
      gachBong: this.loadPbrMaterial('GachBong', 3.5, 3.5, 0.35),
      balcony: this.loadPbrMaterial('BalconyTerrazzo', 3.0, 3.0, 0.32),
      sofa: this.loadPbrMaterial('FabricSofa', 2.5, 2.5, 0.85),
      rug: this.loadPbrMaterial('RugIndochine', 1.0, 1.0, 0.90),
      walnut: this.loadPbrMaterial('WalnutWood', 1.5, 1.5, 0.46),
      quartz: this.loadPbrMaterial('QuartzCounter', 2.0, 2.0, 0.22),
      metal: this.loadPbrMaterial('BrushedMetal', 2.0, 2.0, 0.28),
      glass: new THREE.MeshStandardMaterial({ color: 0x89bcc4, transparent: true, opacity: 0.24, roughness: 0.1, metalness: 0.12 }),
    };

    const hiddenOld = ['Keyboard base', 'Keyboard row', 'Mouse shell', 'Tranh mảng màu', 'Biển lối thoát'];

    root.traverse((obj) => {
      const n = obj.name || '';
      if (hiddenOld.some((p) => n === p || n.startsWith(p + '.'))) {
        obj.visible = false;
        return;
      }
      if (n.includes('0603 • cửa chính')) {
        const openNow = Boolean(this.doorOpenState.Door0603);
        this.doorObjects.set('Door0603', { obj, baseRotY: obj.rotation.y, open: openNow, progress: openNow ? 1 : 0 });
        obj.traverse((c) => { c.userData.passable = openNow; });
      }
      if (!obj.isMesh) return;
      obj.receiveShadow = true;
      if (n.includes('0603 • sàn gạch')) obj.material = mats.woodFloor;
      else if (n.includes('WC • sàn')) obj.material = mats.gachBong;
      else if (n.includes('Balcony cantilever slab')) obj.material = mats.balcony;
      else if (n.includes('Thảm dệt')) obj.material = mats.rug;
      else if (n.includes('Sofa •') || n.includes('Gối tựa')) obj.material = mats.sofa;
      else if (n.includes('Bếp • mặt đá')) obj.material = mats.quartz;
      else if (n.includes('Bàn ăn • mặt') || n.includes('Bàn kỹ thuật • mặt') || n.includes('Bàn trà')) obj.material = mats.walnut;
      else if (n.includes('Sàn hành lang') || n.includes('Sàn quanh giếng thang') || n.includes('Sàn đại sảnh') || (n.includes('Hành lang') && n.includes('sàn'))) {
        obj.material = mats.porcelain;
      } else if (n.includes('Slider_Glass') || n.includes('Window_Glass') || n.includes('FixedGlass_Glass')) {
        obj.material = mats.glass;
      } else if (n.includes('Vòi ') || n.includes('Tay nắm') || n.includes('Thanh sen')) {
        obj.material = mats.metal;
      } else if ((n.includes('Vách ') || n.includes('Tường ') || n.includes('Trần căn hộ') || n.includes('Facade ')) && obj.material?.name && (obj.material.name.includes('Vôi') || obj.material.name.includes('Vữa'))) {
        obj.material = mats.plaster;
      }
    });
  }

  registerGeometry(root, allowWallCollision) {
    root.updateMatrixWorld(true);
    const skipKeywords = ['Puddle', 'Marking', 'Sign', 'Blinker', 'Grime', 'Glass', 'Sky', 'City_', 'RampDaylight', 'Thảm', 'Room0405_Door'];
    root.traverse((obj) => {
      if (!obj.isMesh || !obj.visible) return;
      const n = obj.name || '';
      if (n.includes('B1_GeneratorDoor')) {
        this.genDoorMeshes.push(obj);
        if (this.doorOpenState.GeneratorDoorB1) {
          obj.visible = false;
          obj.userData.passable = true;
        }
      }
      if (!allowWallCollision) return;
      if (skipKeywords.some((k) => n.includes(k))) return;
      if (obj.geometry && !obj.geometry.boundingBox) obj.geometry.computeBoundingBox();
      this.collidableMeshes.push(obj);
      if (!n.includes('sàn') && !n.includes('Sàn') && !n.includes('Trần')) {
        this.wallColliders.push(obj);
      }
    });
  }

  updateFloorLights(floorKey) {
    if (this.activeFloorLights === floorKey) return;
    this.activeFloorLights = floorKey;
    const all = [...this.interiorLights, ...this.hallLights, ...this.f5EmergencyLights, ...this.b1Lights];
    for (const l of all) {
      l.visible = l.userData.alwaysOn || l.userData.floor === floorKey;
    }
  }

  setMood(blackout, f5Power = false) {
    this.blackout = blackout;
    this.f5Power = f5Power;
    if (blackout) {
      this.scene.background.setHex(0x0b1216);
      this.scene.fog.color.setHex(0x0d1519);
      this.scene.fog.density = 0.032;
      this.hemi.intensity = 0.44;
      this.sun.intensity = 0.25;
      this.renderer.toneMappingExposure = 1.18;
      for (const l of this.interiorLights) l.intensity = l.userData.baseIntensity * 0.14;
      for (const l of this.hallLights) if (!l.userData.alwaysOn) l.intensity = l.userData.baseIntensity * 0.30;
    } else {
      this.scene.background.setHex(0x1f2f38);
      this.scene.fog.color.setHex(0x23333d);
      this.scene.fog.density = 0.015;
      this.hemi.intensity = 1.55;
      this.sun.intensity = 1.25;
      this.renderer.toneMappingExposure = 1.28;
      for (const l of this.interiorLights) l.intensity = l.userData.baseIntensity;
      for (const l of this.hallLights) l.intensity = l.userData.baseIntensity;
    }
    for (const l of this.f5EmergencyLights) l.intensity = f5Power ? 12 : 0;
  }

  setFlashlight(on) {
    this.flashlightOn = on;
    this.flashlight.intensity = on ? 18 : 0;
  }

  setDoorOpen(key, open) {
    this.doorOpenState[key] = open;
    if (key === 'GeneratorDoorB1') {
      for (const m of this.genDoorMeshes) {
        m.visible = !open;
        m.userData.passable = open;
      }
    }
    const d = this.doorObjects.get(key);
    if (d) {
      d.open = open;
      d.obj.traverse((c) => { c.userData.passable = open; });
    }
  }

  setEquippedWeaponMesh(wid) {
    for (const [k, m] of this.fpsWeaponMeshes.entries()) {
      m.visible = k === wid;
    }
  }

  triggerSwing() {
    this.swingAnim = 1.0;
  }

  playMyClip(name) {
    const act = this.myActions[name];
    if (!act || this.myCurrentClip === name) return;
    if (this.myCurrentClip && this.myActions[this.myCurrentClip]) {
      this.myActions[this.myCurrentClip].fadeOut(0.18);
    }
    act.reset().fadeIn(0.18).play();
    this.myCurrentClip = name;
  }

  playInfectedClip(id, name) {
    const entry = this.infectedActors.get(id);
    if (!entry || entry.currentClip === name) return;
    const act = entry.actions[name] || entry.actions.Idle;
    if (!act) return;
    if (entry.currentClip && entry.actions[entry.currentClip]) {
      entry.actions[entry.currentClip].fadeOut(0.16);
    }
    act.reset().fadeIn(0.16).play();
    if (name === 'Down') {
      act.setLoop(THREE.LoopOnce, 1);
      act.clampWhenFinished = true;
    } else {
      act.setLoop(THREE.LoopRepeat, Infinity);
    }
    entry.currentClip = name;
  }

  spawnThrowVisual(origin, dir, isGlass) {
    const geo = isGlass ? new THREE.CylinderGeometry(0.035, 0.04, 0.22, 8) : new THREE.CylinderGeometry(0.034, 0.034, 0.12, 8);
    const mat = new THREE.MeshStandardMaterial({ color: isGlass ? 0x6ba08a : 0xc9a84e, roughness: 0.35, metalness: isGlass ? 0.1 : 0.7 });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.position.copy(origin);
    this.scene.add(mesh);
    this.activeProjectiles.push({ mesh, vel: dir.clone().multiplyScalar(8.5).add(new THREE.Vector3(0, 2.5, 0)), life: 3.0, bounced: false, isGlass });
  }

  spawnNoiseRipple(pos, radius) {
    const geo = new THREE.RingGeometry(0.2, 0.34, 24);
    geo.rotateX(-Math.PI / 2);
    const mat = new THREE.MeshBasicMaterial({ color: 0xcaaa70, transparent: true, opacity: 0.75, side: THREE.DoubleSide });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.position.set(pos.x, pos.y + 0.08, pos.z);
    this.scene.add(mesh);
    this.activeRipples.push({ mesh, age: 0, maxAge: 0.9, maxScale: Math.max(1, radius * 0.28) });
  }

  resolveMoveAndFloor(pos, deltaX, deltaZ, floorKey) {
    const next = { x: pos.x + deltaX, y: pos.y, z: pos.z + deltaZ };
    const baseFloorY = FLOOR_HEIGHTS[floorKey] ?? 16.404;

    // Lightweight world boundary clamping per floor so player never leaves the building unexpectedly
    if (floorKey === 'F6') {
      next.x = Math.max(-1.6, Math.min(8.9, next.x));
      next.z = Math.max(-5.8, Math.min(24.0, next.z));
    } else if (floorKey === 'F5' || floorKey === 'F4') {
      next.x = Math.max(-3.5, Math.min(9.5, next.x));
      next.z = Math.max(-6.5, Math.min(5.5, next.z));
    } else if (floorKey === 'F3') {
      next.x = Math.max(-1.5, Math.min(14.5, next.x));
      next.z = Math.max(-6.5, Math.min(16.0, next.z));
    } else if (floorKey === 'F1') {
      next.x = Math.max(-2.0, Math.min(13.0, next.x));
      next.z = Math.max(-6.0, Math.min(12.0, next.z));
    } else if (floorKey === 'B1') {
      next.x = Math.max(-17.5, Math.min(13.2, next.x));
      next.z = Math.max(-8.2, Math.min(12.5, next.z));
    }

    // Horizontal short raycast check against Apartment 0603 wall / B1 pillars
    const len = Math.hypot(deltaX, deltaZ);
    if (len > 0.0005 && this.wallColliders.length > 0) {
      const origin = this.tmpV.set(pos.x, baseFloorY + 1.15, pos.z);
      const dir = new THREE.Vector3(deltaX / len, 0, deltaZ / len);
      this.raycaster.set(origin, dir);
      this.raycaster.near = 0.01;
      this.raycaster.far = len + 0.36;
      const near = this.wallColliders.filter((m) => m.visible && !m.userData.passable);
      const hits = this.raycaster.intersectObjects(near, false);
      if (hits.length > 0 && hits[0].face) {
        const n = hits[0].face.normal;
        if (Math.abs(n.y) < 0.5) {
          // Wall hit: try axis-separated sliding
          next.x = pos.x;
          next.z = pos.z;
          this.raycaster.set(origin, new THREE.Vector3(Math.sign(deltaX || 1), 0, 0));
          this.raycaster.far = Math.abs(deltaX) + 0.36;
          if (Math.abs(deltaX) > 0.0005 && this.raycaster.intersectObjects(near, false).length === 0) next.x = pos.x + deltaX;
          this.raycaster.set(origin, new THREE.Vector3(0, 0, Math.sign(deltaZ || 1)));
          this.raycaster.far = Math.abs(deltaZ) + 0.36;
          if (Math.abs(deltaZ) > 0.0005 && this.raycaster.intersectObjects(near, false).length === 0) next.z = pos.z + deltaZ;
        }
      }
    }

    next.y = baseFloorY;
    return next;
  }

  updateVisuals(dt, mode, player, nearbyIds, onProjectileBounce) {
    this.updateFloorLights(mode === 'menu' || mode === 'loading' ? 'F6' : player.floor);

    // Main Menu breathing camera inside rainy Apartment 0603 looking toward living room / IT desk / balcony
    if (mode === 'menu' || mode === 'loading') {
      this.menuCamTime += dt;
      const base = u2g(-5.4, 18.15, 21.8);
      const look = u2g(-1.2, 17.55, 19.2);
      this.camera.position.set(
        base.x + Math.sin(this.menuCamTime * 0.24) * 0.16,
        base.y + Math.sin(this.menuCamTime * 0.38) * 0.04,
        base.z + Math.cos(this.menuCamTime * 0.19) * 0.12,
      );
      this.camera.lookAt(look.x, look.y, look.z);
      if (this.fpsArms) this.fpsArms.visible = false;
    } else if (this.fpsArms) {
      this.fpsArms.visible = true;
      const bob = player.speed > 0.2 ? Math.sin(this.menuCamTime * (player.sprinting ? 11 : 7)) * (player.sprinting ? 0.022 : 0.012) : 0;
      this.menuCamTime += dt;
      if (this.swingAnim > 0) this.swingAnim = Math.max(0, this.swingAnim - dt * 3.8);
      const swingCurve = Math.sin(this.swingAnim * Math.PI);
      this.fpsArms.position.set(0, -0.06 + bob - swingCurve * 0.05, -0.16 - swingCurve * 0.09);
      this.fpsWeaponSlot.rotation.x = -swingCurve * 1.15;
    }

    // Animate doors
    for (const d of this.doorObjects.values()) {
      const target = d.open ? 1 : 0;
      d.progress += (target - d.progress) * Math.min(1, dt * 4.5);
      d.obj.rotation.y = d.baseRotY + d.progress * Math.PI * 0.48;
    }

    // Update rain streaks outside balcony
    if (this.rainPoints && player.floor === 'F6') {
      this.rainPoints.visible = true;
      const arr = this.rainPoints.geometry.attributes.position.array;
      for (let i = 0; i < arr.length; i += 3) {
        arr[i + 1] -= dt * 13.5;
        if (arr[i + 1] < 16.0) arr[i + 1] = 22.8;
      }
      this.rainPoints.geometry.attributes.position.needsUpdate = true;
    } else if (this.rainPoints) {
      this.rainPoints.visible = false;
    }

    // Hallway flicker during blackout
    if (this.blackout) {
      const flk = Math.sin(performance.now() * 0.019) > 0.72 ? 0.48 : 0.14;
      if (this.hallLights[0]) this.hallLights[0].intensity = this.hallLights[0].userData.baseIntensity * flk;
    }

    // Interactable brass diamonds
    const pulse = performance.now() * 0.003;
    for (const [id, m] of this.markerMeshes.entries()) {
      const vis = mode === 'playing' && nearbyIds.has(id);
      m.visible = vis;
      if (vis) {
        m.rotation.y = pulse;
        m.position.y = m.userData.baseY + Math.sin(pulse * 2) * 0.06;
      }
    }

    // Projectiles
    for (let i = this.activeProjectiles.length - 1; i >= 0; i--) {
      const pr = this.activeProjectiles[i];
      pr.life -= dt;
      pr.vel.y -= 14 * dt;
      pr.mesh.position.addScaledVector(pr.vel, dt);
      pr.mesh.rotation.x += dt * 7;
      const floorY = FLOOR_HEIGHTS[player.floor] ?? 16.404;
      if (!pr.bounced && pr.mesh.position.y <= floorY + 0.06) {
        pr.mesh.position.y = floorY + 0.06;
        pr.bounced = true;
        pr.vel.set(pr.vel.x * 0.25, 1.8, pr.vel.z * 0.25);
        onProjectileBounce?.(pr.mesh.position.clone(), pr.isGlass ? 18 : 14);
        this.spawnNoiseRipple(pr.mesh.position, pr.isGlass ? 18 : 14);
      }
      if (pr.life <= 0) {
        this.scene.remove(pr.mesh);
        this.activeProjectiles.splice(i, 1);
      }
    }

    // Noise ripple rings
    for (let i = this.activeRipples.length - 1; i >= 0; i--) {
      const r = this.activeRipples[i];
      r.age += dt;
      const t = r.age / r.maxAge;
      if (t >= 1) {
        this.scene.remove(r.mesh);
        this.activeRipples.splice(i, 1);
      } else {
        const s = 1 + t * r.maxScale;
        r.mesh.scale.set(s, s, s);
        r.mesh.material.opacity = (1 - t) * 0.65;
      }
    }

    // Mixers
    if (this.myMixer) this.myMixer.update(dt);
    if (this.fpsMixer) this.fpsMixer.update(dt);
    for (const z of this.infectedActors.values()) z.mixer.update(dt);

    this.renderer.render(this.scene, this.camera);
  }
}
