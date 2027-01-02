import * as THREE from 'three';
import {
  ASSET_BASE,
  CHARACTER_SPECS,
  FLOOR_HEIGHTS,
  FLOOR_SPAWNS,
  INFECTED_PROFILES,
  INFECTED_SPAWNS,
  INTERACTABLES,
  ITEMS,
  LORE_ENTRIES,
  ORDER_LABELS,
  RECIPES,
  WEAPONS,
} from './data.js';
import { VCLAudio } from './audio.js';
import { VCLWorld } from './world.js';

const SAVE_KEY = 'VCL.WebSave.v1';

const el = (id) => document.getElementById(id);

class VCLGame {
  constructor() {
    this.audio = new VCLAudio();
    this.world = new VCLWorld(el('glCanvas'));
    this.mode = 'loading'; // loading | menu | playing | peephole | inventory | journal | pause | gameover | ending
    this.settings = { quality: 1, touchMode: 0, fov: 78, sens: 0.28, masterVol: 0.8, sfxVol: 0.85 };
    this.keys = new Set();
    this.pointerLocked = false;
    this.showingBasementMap = false;

    this.subtitleQueue = [];
    this.activeSub = null;
    this.toastMsg = '';
    this.toastUntil = 0;

    this.lastTime = performance.now();
    this.holdTargetId = null;
    this.holdElapsed = 0;
    this.touchInteractHeld = false;
    this.attackHoldStart = 0;
    this.isChargingAttack = false;
    this.stickVec = { x: 0, y: 0 };
    this.touchLookActive = false;
    this.touchLookId = null;
    this.lastTouchPos = { x: 0, y: 0 };
    this.grabCooldown = 0;
    this.lastNoisePos = null;
    this.lastNoiseRadius = 0;
    this.lastNoiseUntil = 0;
    this.alarmCooldown = 0;
    this.stepTimer = 0;
    this.myWarningCooldown = 0;
    this.myShareCooldown = 0;
    this.doorOpen0603 = false;

    this.resetRunState();
    this.bindStaticAssets();
    this.bindUI();
    this.bindInputs();
    this.updateRotateHint();
    this.boot();
  }

  bindStaticAssets() {
    el('bloodVignette').src = `${ASSET_BASE}Resources/UI/vignette_blood.png`;
    el('peepholeMaskImg').src = `${ASSET_BASE}Resources/UI/mask_peephole_fisheye.png`;
    el('mapPreviewImg').src = `${ASSET_BASE}Resources/UI/map_floor6.png`;
  }

  resetRunState() {
    const sp = FLOOR_SPAWNS.F6;
    this.player = {
      pos: { x: sp.pos.x, y: sp.pos.y, z: sp.pos.z },
      yaw: sp.yaw,
      pitch: -0.04,
      floor: 'F6',
      hp: 100,
      stamina: 100,
      battery: 100,
      crouching: false,
      sprinting: false,
      bleeding: false,
      grabbedBy: null,
      inCover: false,
      weapon: 'TayKhong',
      durability: 999,
      items: { LonBia: 1, NuocUong: 1 },
      speed: 0,
      noise: 0,
      damageTaken: 0,
      timesDowned: 0,
      decoysThrown: 0,
      itemsCollected: 0,
    };

    this.story = {
      beat: 'DAY1', // DAY1 | NIGHT2 | ESCAPE | B1 | DONE
      checkedNews: false,
      checkedWater: false,
      checkedFridge: false,
      blackout: false,
      baSauResolved: false,
      gaveFlashlight: false,
      hasKey0603: false,
      hasB1Key: false,
      hasFuseF5: false,
      powerF5: false,
      met0405: false,
      f3BarricadeChecked: false,
      f3StairBUnlocked: false,
      genOpened: false,
      genSilent: false,
      hasSiphonKit: false,
      siphoned1: false,
      siphoned2: false,
      alarmUsed: false,
      refueledH08: false,
      collected: new Set(),
      lore: [],
      notes: [],
      elapsed: 0,
      defeated: 0,
    };

    this.my = {
      pos: { x: sp.pos.x - 0.8, y: sp.pos.y, z: sp.pos.z + 0.5 },
      yaw: sp.yaw,
      order: 0, // 0 FollowClose, 1 HoldStealth, 2 CoverAndAlert
    };

    this.infected = INFECTED_SPAWNS.map((s) => {
      const prof = INFECTED_PROFILES[s.archetype];
      return {
        ...s,
        pos: { x: s.pos.x, y: s.pos.y, z: s.pos.z },
        hp: prof.maxHp,
        maxHp: prof.maxHp,
        profile: prof,
        state: 'Idle', // Idle | Investigate | Chase | Stagger | Down
        patrolIdx: 0,
        alertTimer: 0,
        staggerTimer: 0,
        attackCooldown: 0,
        targetPos: null,
        yaw: 0,
      };
    });

    this.doorOpen0603 = false;
    this.world.setDoorOpen('Door0603', false);
    this.world.setDoorOpen('GeneratorDoorB1', false);
    this.world.setMood(false, false);
    this.world.setFlashlight(false);
    this.world.setEquippedWeaponMesh(null);
    if (this.world.baSauActor) this.world.baSauActor.visible = false;
  }

  async boot() {
    this.applySettings();
    try {
      await this.world.loadPhase1((pct, msg) => {
        el('loadingBarFill').style.width = `${Math.round(pct)}%`;
        el('loadingPct').textContent = `${Math.round(pct)}%`;
        el('loadingStatus').textContent = msg;
      });
    } catch (err) {
      el('loadingStatus').textContent = 'Lỗi tải tài nguyên 3D — hãy tải lại trang.';
      console.error(err);
      return;
    }

    el('loadingScreen').classList.add('hidden');
    this.setMode('menu');
    this.refreshContinueBtn();
    requestAnimationFrame((t) => this.loop(t));

    // Stream Basement B1, Bà Sáu, infected archetypes & weapon GLBs in background
    this.world.loadPhase2((status) => {
      el('bgStreamStatus').textContent = status;
      this.world.setEquippedWeaponMesh(this.player.weapon);
    });
  }

  setMode(next) {
    this.mode = next;
    el('mainMenuScreen').classList.toggle('hidden', next !== 'menu');
    el('hudLayer').classList.toggle('hidden', next !== 'playing');
    el('peepholeScreen').classList.toggle('hidden', next !== 'peephole');
    el('inventoryScreen').classList.toggle('hidden', next !== 'inventory');
    el('journalScreen').classList.toggle('hidden', next !== 'journal');
    el('pauseScreen').classList.toggle('hidden', next !== 'pause');
    el('gameOverScreen').classList.toggle('hidden', next !== 'gameover');
    el('endingScreen').classList.toggle('hidden', next !== 'ending');

    if (next === 'inventory') this.renderInventory();
    if (next === 'journal') this.renderJournal();
    if (next === 'menu') this.refreshContinueBtn();

    const showTouch = next === 'playing' && this.shouldShowTouch();
    el('touchLayer').classList.toggle('hidden', !showTouch);
    el('shortcutHint').classList.toggle('hidden', showTouch);

    if (next !== 'playing' && document.pointerLockElement === el('glCanvas')) {
      document.exitPointerLock?.();
    }
    this.updatePointerBadge();
  }

  shouldShowTouch() {
    if (this.settings.touchMode === 1) return true;
    if (this.settings.touchMode === 2) return false;
    return 'ontouchstart' in window || navigator.maxTouchPoints > 0 || window.innerWidth <= 900;
  }

  updatePointerBadge() {
    const show = this.mode === 'playing' && !this.shouldShowTouch() && !this.pointerLocked;
    el('pointerLockBadge').classList.toggle('hidden', !show);
  }

  updateRotateHint() {
    const upright = window.innerHeight > window.innerWidth && window.innerWidth < 680;
    el('rotateHint').classList.toggle('hidden', !upright);
  }

  refreshContinueBtn() {
    el('btnContinue').classList.toggle('hidden', !localStorage.getItem(SAVE_KEY));
  }

  startNewGame() {
    this.audio.unlock();
    this.audio.play('ui_confirm');
    this.resetRunState();
    this.audio.setZone('F6_HOME', false);
    this.setMode('playing');
    this.enqueueSub('Tuất (điện thoại)', 'Mỹ ơi, ở yên trong nhà nha! Dưới đường Nguyễn Việt Hồng kẹt cứng, có người la hét dữ lắm.', 4.8);
    this.enqueueSub('Mỹ', 'Hai đứa mới khóa ban công rồi. Để em với anh Thiên coi tin tức, hứng nước với kiểm tra tủ lạnh nha.', 4.6);
    this.enqueueSub('Thiên', 'Ừ em, mình coi màn hình PC hoặc ban công trước đi rồi lấy nước và đồ trong tủ lạnh.', 4.5);
  }

  saveCheckpoint() {
    try {
      const payload = {
        v: 1,
        doorOpen0603: this.doorOpen0603,
        player: this.player,
        my: this.my,
        story: { ...this.story, collected: Array.from(this.story.collected) },
        infected: this.infected.map((z) => ({ id: z.id, hp: z.hp, state: z.state, pos: z.pos })),
      };
      localStorage.setItem(SAVE_KEY, JSON.stringify(payload));
      this.toast('Đã lưu checkpoint!');
    } catch {
      this.toast('Không thể lưu checkpoint trên trình duyệt này.');
    }
  }

  loadCheckpoint() {
    try {
      const raw = localStorage.getItem(SAVE_KEY);
      if (!raw) return false;
      const data = JSON.parse(raw);
      Object.assign(this.player, data.player);
      Object.assign(this.my, data.my);
      Object.assign(this.story, data.story);
      this.story.collected = new Set(data.story.collected || []);
      for (const sz of data.infected || []) {
        const z = this.infected.find((i) => i.id === sz.id);
        if (z) {
          z.hp = sz.hp;
          z.state = sz.state;
          z.pos = sz.pos;
        }
      }
      this.doorOpen0603 = Boolean(data.doorOpen0603);
      this.world.setDoorOpen('Door0603', this.doorOpen0603);
      this.world.setDoorOpen('GeneratorDoorB1', Boolean(this.story.genOpened));
      this.world.setMood(this.story.blackout, this.story.powerF5);
      this.world.setEquippedWeaponMesh(this.player.weapon);
      this.audio.unlock();
      this.audio.setZone(this.player.floor === 'F6' ? 'F6_HOME' : this.player.floor, this.story.blackout);
      this.setMode('playing');
      this.toast('Đã tải lại checkpoint gần nhất.');
      return true;
    } catch {
      return false;
    }
  }

  applySettings() {
    this.world.setQuality(this.settings.quality);
    this.world.camera.fov = this.settings.fov;
    this.world.camera.updateProjectionMatrix();
    this.audio.setVolumes(this.settings.masterVol, this.settings.sfxVol);
    if (this.mode === 'playing') {
      const showTouch = this.shouldShowTouch();
      el('touchLayer').classList.toggle('hidden', !showTouch);
      el('shortcutHint').classList.toggle('hidden', showTouch);
    }
    this.updatePointerBadge();
  }

  enqueueSub(speaker, text, dur = 4.2) {
    if (this.subtitleQueue.length > 10) this.subtitleQueue.shift();
    this.subtitleQueue.push({ speaker, text, dur });
  }

  toast(msg, sec = 3.0) {
    this.toastMsg = msg;
    this.toastUntil = performance.now() + sec * 1000;
  }

  addItem(id, qty = 1) {
    const spec = ITEMS[id];
    if (!spec) return 0;
    const cur = this.player.items[id] || 0;
    const next = Math.min(spec.maxStack, cur + qty);
    this.player.items[id] = next;
    if (next > cur) this.player.itemsCollected += next - cur;
    return next - cur;
  }

  addLore(key) {
    if (!LORE_ENTRIES[key] || this.story.lore.includes(key)) return;
    this.story.lore.push(key);
    this.toast(`Đã nhặt tài liệu (${this.story.lore.length}/6)! Mở [J] để đọc.`);
  }

  getObjectiveText() {
    const s = this.story;
    if (s.beat === 'DAY1') {
      const miss = [];
      if (!s.checkedNews) miss.push('PC/Ban công');
      if (!s.checkedWater) miss.push('Vòi nước');
      if (!s.checkedFridge) miss.push('Tủ lạnh');
      return { title: 'NGÀY 1 · CĂN HỘ 0603', detail: miss.length ? `Chuẩn bị trú ẩn: ${miss.join(' · ')}` : 'Chờ sự kiện đêm mất điện…' };
    }
    if (!s.baSauResolved) return { title: 'ĐÊM 2 · MẤT ĐIỆN', detail: 'Cô Sáu gõ cửa! Soi mắt thần cửa chính căn 0603.' };
    if (this.player.floor === 'F6' && !this.doorOpen0603) {
      const need = [];
      if (!s.hasKey0603) need.push('Chìa xe H08');
      if (this.player.weapon === 'TayKhong') need.push('Dao bếp / Chảo gang');
      return { title: 'RỜI CĂN 0603', detail: need.length ? `Lấy trước khi ra: ${need.join(' + ')}` : 'Mở cửa chính 0603 → Hành lang Tầng 6.' };
    }
    if (this.player.floor === 'F6') return { title: 'HÀNH LANG TẦNG 6', detail: 'Lách qua kẻ nhiễm bệnh, đi tới Thang bộ A xuống Tầng 5.' };
    if (this.player.floor === 'F5') return { title: 'CẦU THANG TẦNG 5', detail: s.powerF5 ? 'Đèn khẩn cấp đã sáng! Xuống Tầng 4 (Căn 0405).' : 'Tìm Cầu chì 30A lắp vào tủ điện, rồi xuống Tầng 4.' };
    if (this.player.floor === 'F4') return { title: 'TẦNG 4 · CĂN 0405', detail: 'Tìm vật phẩm trong 0405, cẩn thận kẻ rình, rồi xuống Tầng 3.' };
    if (this.player.floor === 'F3') return { title: 'TẦNG 3 · VÒNG THANG B', detail: s.f3StairBUnlocked ? 'Cửa Thang B đã mở! Xuống Sảnh Tầng 1.' : 'Thang A ngập tụi nhiễm bệnh! Mở tủ PCCC & cửa Thang bộ B.' };
    if (this.player.floor === 'F1') return { title: 'SẢNH TẦNG 1', detail: 'Mở cửa thép xuống Hầm đỗ xe B1.' };
    if (!s.genOpened) return { title: 'HẦM ĐỖ XE B1', detail: s.hasB1Key ? 'Mở êm phòng máy phát B1 bằng chìa cô Sáu.' : 'Cạy cửa phòng máy phát B1 (ồn 16 m) hoặc kích còi H07 trước.' };
    if (!s.hasSiphonKit) return { title: 'HẦM ĐỖ XE B1', detail: 'Vào phòng máy phát lấy Ống hút xăng & Can 5L.' };
    const count = (s.siphoned1 ? 1 : 0) + (s.siphoned2 ? 1 : 0);
    if (count < 2) return { title: 'HẦM ĐỖ XE B1', detail: `Hút xăng 2 xe máy bỏ lại (${count}/2). Dùng còi H07 hoặc lon bia dụ tụi nó!` };
    if (!s.refueledH08) return { title: 'HẦM ĐỖ XE B1', detail: 'Đầy can 5L! Quay về ô H08 đổ xăng nổ máy.' };
    return { title: 'THOÁT HẦM B1!', detail: 'Chạy ngay lên dốc LỐI RA XE phía Đông!' };
  }

  triggerBlackout() {
    if (this.story.blackout) return;
    this.story.blackout = true;
    this.story.beat = 'NIGHT2';
    this.world.setMood(true, false);
    this.world.setFlashlight(true);
    this.audio.play('breaker_pop', 1.0);
    this.audio.play('basau_knock', 0.9);
    this.audio.setZone('F6_HOME', true);
    if (this.world.baSauActor) this.world.baSauActor.visible = true;
    el('blackoutFlash').style.opacity = '0.9';
    setTimeout(() => (el('blackoutFlash').style.opacity = '0'), 420);
    this.enqueueSub('Thiên', 'Cúp điện toàn khu rồi em ơi! Để anh bật đèn pin...', 3.8);
    this.enqueueSub('Cô Sáu (gõ cửa)', 'Thiên ơi, Mỹ ơi... mở hé mắt thần cho cô mượn đỡ cây đèn pin với!', 4.6);
    this.saveCheckpoint();
  }

  selectBaSauChoice(idx) {
    if (this.story.baSauResolved) return;
    this.story.baSauResolved = true;
    this.story.beat = 'ESCAPE';
    this.audio.play('ui_confirm');
    if (idx === 0) {
      this.story.gaveFlashlight = true;
      this.story.hasB1Key = true;
      this.player.battery = 55;
      this.addItem('ChiaKhoaKhoB1', 1);
      this.addItem('HopSoCuu', 1);
      this.toast('Pin còn 55% · Nhận Chìa kho máy phát B1 & Hộp sơ cứu!');
      this.enqueueSub('Cô Sáu', 'Cô cảm ơn hai đứa! Cầm chìa kho máy phát hầm B1 này đi, khi xuống dưới mở êm khỏi ồn!', 5.0);
    } else {
      this.story.gaveFlashlight = false;
      this.player.battery = 100;
      this.toast('Giữ đủ 100% pin — xuống B1 sẽ phải cạy khóa ồn 16 m.');
      this.enqueueSub('Mỹ', 'Em cũng thương cô lắm... nhưng hai đứa mình còn phải xuống tận hầm B1 anh ơi.', 4.6);
    }
    if (this.world.baSauActor) this.world.baSauActor.visible = false;
    this.setMode('playing');
    this.saveCheckpoint();
  }

  emitNoise(pos, radius, isDistraction = false) {
    this.lastNoisePos = { x: pos.x, y: pos.y, z: pos.z };
    this.lastNoiseRadius = radius;
    this.lastNoiseUntil = performance.now() + 2600;
    for (const z of this.infected) {
      if (z.floor !== this.player.floor || z.state === 'Down') continue;
      const d = Math.hypot(z.pos.x - pos.x, z.pos.z - pos.z);
      if (d <= radius) {
        if (z.state !== 'Chase' || isDistraction) {
          z.state = 'Investigate';
          z.targetPos = { x: pos.x, y: pos.y, z: pos.z };
          z.alertTimer = 6.0;
        }
      }
    }
  }

  findActiveInteractable() {
    let best = null;
    let bestD = Infinity;
    for (const it of INTERACTABLES) {
      if (it.floor !== this.player.floor) continue;
      if (['KeyPickup0603', 'KnifePickup', 'CastIronPan', 'Apt0603Supplies', 'Mop0405', 'Medkit0405', 'F3MaintenanceKit', 'Floor3FireCabinet', 'Floor5SpareFuse', 'SiphonKit', 'B1ToolBench'].includes(it.id) && this.story.collected.has(it.id)) continue;
      if (it.id === 'SiphonBike1' && this.story.siphoned1) continue;
      if (it.id === 'SiphonBike2' && this.story.siphoned2) continue;
      if (it.id === 'Peephole0603' && (!this.story.blackout || this.story.baSauResolved)) continue;
      if (it.id === 'Door0603Exit' && this.doorOpen0603) continue;
      const d = Math.hypot(it.pos.x - this.player.pos.x, it.pos.z - this.player.pos.z);
      if (d <= it.radius && d < bestD) {
        best = it;
        bestD = d;
      }
    }
    return best;
  }

  checkBlockedReason(it) {
    if (it.id === 'Door0603Exit') {
      if (!this.story.baSauResolved) return 'Soi mắt thần gặp cô Sáu trước!';
      if (!this.story.hasKey0603 || this.player.weapon === 'TayKhong') return 'Cần Chìa xe H08 + 1 món vũ khí!';
    }
    if (it.id === 'SiphonKit' && !this.story.genOpened) return 'Mở cửa phòng máy phát B1 trước.';
    if ((it.id === 'SiphonBike1' || it.id === 'SiphonBike2') && !this.story.hasSiphonKit) return 'Cần Ống hút xăng & Can 5L từ phòng máy phát.';
    if (it.id === 'BasementExitRamp' && !this.story.refueledH08) return 'Chưa đổ đủ xăng cho xe ô H08!';
    return '';
  }

  executeInteract(it) {
    const blocked = this.checkBlockedReason(it);
    if (blocked) {
      this.audio.play('ui_cancel');
      this.toast(blocked);
      return;
    }
    const s = this.story;
    this.audio.play('ui_confirm', 0.8);

    switch (it.id) {
      case 'NewsPC':
      case 'BalconyLook':
        s.checkedNews = true;
        this.enqueueSub('Đài Cần Thơ', 'Phong tỏa tạm thời Ninh Kiều do sự cố y tế. Cư dân ở trong nhà, tránh tụ tập.');
        this.enqueueSub('Thiên', 'Ngoài đường Nguyễn Việt Hồng kẹt cứng hết rồi em ơi. Mình tranh thủ trữ nước trước khi cúp điện.');
        break;
      case 'WaterTap':
        s.checkedWater = true;
        this.audio.play('water_tap');
        this.addItem('NuocUong', 1);
        this.enqueueSub('Mỹ', 'Bình 20L sắp cạn rồi, hứng đầy nồi với xô đi anh.');
        break;
      case 'Fridge':
        s.checkedFridge = true;
        this.audio.play('fridge');
        this.addItem('LonBia', 1);
        this.enqueueSub('Mỹ', 'Mì gói còn 3 vắt, nước suối với lon bia cũ... trụ tối đa 2 đêm thôi anh ơi.');
        break;
      case 'PhotoFrame':
        this.enqueueSub('Mỹ', 'Tấm hình hai đứa mình chụp ở bến Ninh Kiều hồi Tết... mong qua vụ này anh với em còn quay lại.');
        break;
      case 'KeyPickup0603':
        s.collected.add(it.id);
        s.hasKey0603 = true;
        this.addItem('ChiaKhoaXe0603', 1);
        this.audio.play('pickup');
        this.toast('Đã cầm Chìa khóa xe máy ô H08!');
        break;
      case 'KnifePickup':
        s.collected.add(it.id);
        this.equipWeapon('DaoBep');
        this.audio.play('pickup');
        this.enqueueSub('Thiên', 'Dao bếp gọn, ít ồn (4 m) — để anh cầm mở đường cho em.');
        break;
      case 'CastIronPan':
        s.collected.add(it.id);
        this.equipWeapon('ChaoGang');
        this.audio.play('pickup');
        this.enqueueSub('Thiên', 'Chảo gang nặng tay — choáng mạnh nhưng hơi vang (9 m), em đứng sau lưng anh nha!');
        break;
      case 'Apt0603Supplies':
        s.collected.add(it.id);
        this.addItem('VaiSach', 2);
        this.addItem('ConYTe', 2);
        this.addItem('ChaiRong', 1);
        this.audio.play('pickup');
        this.toast('Đã gom Vải sạch ×2, Cồn y tế ×2, Chai rỗng ×1! Mở [Tab] để chế tạo.');
        break;
      case 'Lore_0603Notice':
        this.addLore('lore_0603_notice');
        this.enqueueSub('Mỹ', 'Từ 18:00 đã khóa thang máy rồi anh ơi... chắc tụi nó tràn vô sảnh sớm hơn tin TV báo.');
        break;
      case 'Peephole0603':
        this.audio.play('peephole_latch');
        this.setMode('peephole');
        break;
      case 'Door0603Exit':
        this.doorOpen0603 = true;
        this.world.setDoorOpen('Door0603', true);
        this.audio.play('door_creak');
        this.audio.setZone('F6_HALL', true);
        this.enqueueSub('Mỹ', 'Nhớ khom lưng nha anh. Đừng để tụi nhiễm bệnh ngoài hành lang nghe tiếng chân!');
        this.saveCheckpoint();
        break;
      case 'Door0601Note':
        this.enqueueSub('Thiên', 'Nhà 0601 chạy xuống từ chiều rồi em ơi, họ dặn bám Thang bộ.');
        break;
      case 'Lore_0601Msg':
        this.addLore('lore_0601_msg');
        break;
      case 'HallwaySuitcase':
        this.enqueueSub('Thiên', 'Vali ai bỏ lại ngay sảnh thang máy... họ chạy gấp lắm em ơi.');
        break;
      case 'GoToFloor5':
        this.changeFloor('F5', FLOOR_SPAWNS.F5);
        this.enqueueSub('Thiên', 'Xuống Tầng 5 rồi, tối quá — em tìm xem có cầu chì 30A dự phòng gần đây không.');
        break;
      case 'BackToFloor6':
        this.changeFloor('F6', FLOOR_SPAWNS.F6_HALL);
        break;
      case 'Floor5SpareFuse':
        s.collected.add(it.id);
        s.hasFuseF5 = true;
        this.addLore('lore_f5_log');
        this.audio.play('pickup');
        this.enqueueSub('Mỹ', 'Anh ơi! Em thấy cầu chì 30A trong hốc bảo trì nè — cắm vô tủ điện tầng 5 cho sáng đèn!');
        break;
      case 'Floor5Breaker':
        if (s.hasFuseF5 && !s.powerF5) {
          s.powerF5 = true;
          this.world.setMood(s.blackout, true);
          this.addItem('BangGac', 1);
          this.addItem('PinDuPhong', 1);
          this.audio.play('switch');
          this.toast('Đã khôi phục đèn khẩn cấp Tầng 5! Nhận thêm Băng gạc & Pin AA.');
          this.enqueueSub('Thiên', 'Đèn sự cố cầu thang sáng lại rồi em ơi, với có thêm băng gạc và pin dự phòng nè!');
        } else if (s.powerF5) {
          this.toast('Đèn khẩn cấp tầng 5 đã sáng ổn định rồi.');
        } else if (!s.collected.has('Floor5BreakerLoot')) {
          s.collected.add('Floor5BreakerLoot');
          this.equipWeapon('XaBeng');
          this.addItem('PinDuPhong', 1);
          this.toast('Nhặt được Xà beng & Pin AA! Tìm Cầu chì 30A ở hốc bảo trì gần đây.');
        } else {
          this.toast('Tủ điện đứt cầu chì 30A — tìm cầu chì dự phòng ở hốc bảo trì tầng 5.');
        }
        break;
      case 'GoToFloor4':
        this.changeFloor('F4', FLOOR_SPAWNS.F4);
        this.enqueueSub('Mỹ', 'Cửa căn 0405 hé mở... coi chừng bên trong có kẻ nhiễm bệnh nha anh.');
        break;
      case 'Mop0405':
        s.collected.add(it.id);
        this.equipWeapon('CayLauNha');
        this.audio.play('pickup');
        this.toast('Đã trang bị Cây lau nhà inox (tầm xa 2.35 m).');
        break;
      case 'Medkit0405':
        s.collected.add(it.id);
        s.met0405 = true;
        this.addItem('HopSoCuu', 1);
        this.addItem('NuocUong', 1);
        this.audio.play('pickup');
        this.toast('Đã nhặt Hộp sơ cứu & Chai nước uống!');
        break;
      case 'Lore_0405Diary':
        s.met0405 = true;
        this.addLore('lore_0405_diary');
        this.enqueueSub('Mỹ', 'Đọc dòng cuối mà lạnh người anh à... hai đứa mình tuyệt đối đừng để bị cắn sâu.');
        break;
      case 'GoToFloor3':
        this.changeFloor('F3', FLOOR_SPAWNS.F3);
        this.audio.play('zombie_groan');
        this.enqueueSub('Thiên', 'Thang A tầng 3 bị kéo bàn ghế chặn rồi — dưới đó tụi nhiễm bệnh đông lắm! Mình rẽ vòng sang Thang B!');
        break;
      case 'Floor3Barricade':
        s.f3BarricadeChecked = true;
        this.enqueueSub('Mỹ', 'Đi đường vòng qua hành lang Tầng 3 sang Thang bộ B nha anh!');
        break;
      case 'Lore_F3Order':
        this.addLore('lore_f3_order');
        break;
      case 'Floor3FireCabinet':
        s.collected.add(it.id);
        this.equipWeapon('BinhPCCC');
        this.audio.play('pickup');
        this.toast('Đã lấy Bình chữa cháy PCCC (đẩy choáng cực mạnh!).');
        break;
      case 'F3MaintenanceKit':
        s.collected.add(it.id);
        this.addItem('BangKeo', 2);
        this.addItem('SatVun', 2);
        this.audio.play('pickup');
        this.toast('Đã lấy Băng keo điện ×2 & Sắt vụn ×2!');
        break;
      case 'StairBDoor03':
        s.f3StairBUnlocked = true;
        this.audio.play('door_creak');
        this.toast('Đã mở chốt cửa Thang bộ B! Đi qua cửa xuống Tầng 1.');
        this.saveCheckpoint();
        break;
      case 'GoToFloor1':
        if (!s.f3StairBUnlocked) {
          this.toast('Cần mở chốt cửa Thang bộ B trước.');
          return;
        }
        this.changeFloor('F1', FLOOR_SPAWNS.F1);
        this.enqueueSub('Mỹ', 'Đại sảnh tầng 1 đông nghẹt phía sau kính... xuống cửa thép Hầm B1 ngay anh ơi!');
        break;
      case 'Floor1LobbyOverrun':
        this.audio.play('zombie_alert');
        this.enqueueSub('Thiên', 'Đừng lại gần kính đại sảnh! Mở cửa thép xuống Hầm đỗ xe B1!');
        break;
      case 'B1_StairEntry':
        this.changeFloor('B1', FLOOR_SPAWNS.B1);
        this.audio.play('door_creak');
        this.enqueueSub('Thiên', 'Xuống tới Hầm B1 rồi em ơi! Tìm xe mình ở ô H08 kiểm tra xăng!');
        break;
      case 'GeneratorDoorB1':
        s.genOpened = true;
        this.world.setDoorOpen('GeneratorDoorB1', true);
        if (s.hasB1Key) {
          s.genSilent = true;
          this.audio.play('door_creak');
          this.toast('Mở êm phòng máy phát B1 bằng chìa cô Sáu!');
        } else {
          this.audio.play('padlock_pry');
          this.emitNoise(it.pos, 16);
          this.toast('RẦM! Cạy ổ khóa ồn 16 m — lấy lẹ ống hút & can 5L!');
        }
        this.saveCheckpoint();
        break;
      case 'SiphonKit':
        s.collected.add(it.id);
        s.hasSiphonKit = true;
        this.addItem('OngHutXang', 1);
        this.audio.play('pickup');
        this.toast('Đã nhặt Ống hút xăng & Can nhựa 5L! Rút xăng 2 xe máy bỏ lại.');
        break;
      case 'Lore_B1Card':
        this.addLore('lore_b1_card');
        break;
      case 'B1ToolBench':
        s.collected.add(it.id);
        this.addItem('BangKeo', 1);
        this.addItem('SatVun', 1);
        this.addItem('ChaiRong', 1);
        this.audio.play('pickup');
        this.toast('Đã nhặt Băng keo, Sắt vụn & Chai rỗng B1.');
        break;
      case 'MotorbikeAlarm':
        if (this.alarmCooldown > 0) {
          this.toast('Còi xe H07 đang sạc lại…');
          return;
        }
        s.alarmUsed = true;
        this.alarmCooldown = 20;
        this.audio.play('alarm_siren', 1.0);
        this.emitNoise(it.pos, 22, true);
        this.world.spawnNoiseRipple(it.pos, 22);
        this.toast('Còi chống trộm H07 hú vang (22 m)! Dụ tụi nhiễm bệnh ra xa!');
        break;
      case 'SiphonBike1':
        s.siphoned1 = true;
        this.audio.play('siphon_glug');
        this.emitNoise(it.pos, 7.5);
        this.toast(s.siphoned2 ? 'Đầy can 5L (2/2)! Về ô H08 đổ xăng!' : 'Đã hút 1/2 xe máy! Còn cần thêm 1 xe nữa.');
        break;
      case 'SiphonBike2':
        s.siphoned2 = true;
        this.audio.play('siphon_glug');
        this.emitNoise(it.pos, 7.5);
        this.toast(s.siphoned1 ? 'Đầy can 5L (2/2)! Về ô H08 đổ xăng!' : 'Đã hút 1/2 xe máy! Còn cần thêm 1 xe nữa.');
        break;
      case 'HeroBikeH08':
        if (s.siphoned1 && s.siphoned2) {
          s.refueledH08 = true;
          this.audio.play('h08_start');
          this.emitNoise(it.pos, 15);
          this.toast('ĐÃ NỔ MÁY H08! Chạy ngay lên dốc thoát phía Đông!');
          this.enqueueSub('Mỹ', 'Xe nổ máy rồi anh ơi! Vọt thẳng ra dốc LỐI RA XE phía Đông lẹ!', 4.2);
          this.saveCheckpoint();
        } else {
          this.audio.play('h08_sputter');
          this.toast(!s.hasSiphonKit ? 'Xe H08 cạn xăng! Vào phòng máy phát B1 lấy ống hút & can 5L.' : 'Mới có nửa can (1/2) — cần rút thêm 1 xe máy nữa!');
        }
        break;
      case 'BasementExitRamp':
        this.completeSlice();
        return;
    }

    // Trigger Night 2 Blackout smoothly after all 3 Day 1 prep checks
    if (s.beat === 'DAY1' && s.checkedNews && s.checkedWater && s.checkedFridge) {
      setTimeout(() => this.triggerBlackout(), 1400);
    }
  }

  changeFloor(floor, sp) {
    this.player.floor = floor;
    this.player.pos = { x: sp.pos.x, y: sp.pos.y, z: sp.pos.z };
    this.player.yaw = sp.yaw;
    this.my.pos = { x: sp.pos.x - 0.85, y: sp.pos.y, z: sp.pos.z + 0.6 };
    this.audio.setZone(floor === 'F6' ? 'F6_HALL' : floor, this.story.blackout);
    this.saveCheckpoint();
  }

  equipWeapon(wid) {
    const spec = WEAPONS[wid];
    if (!spec) return;
    this.player.weapon = wid;
    this.player.durability = spec.maxDur;
    this.world.setEquippedWeaponMesh(wid);
  }

  performMelee(heavy = false) {
    if (this.mode !== 'playing') return;
    if (this.player.grabbedBy) {
      this.performShove();
      return;
    }
    const spec = WEAPONS[this.player.weapon];
    this.world.triggerSwing();
    this.audio.play('melee_swing', 0.9, heavy ? 0.82 : 1.0);
    this.emitNoise(this.player.pos, spec.noise * (heavy ? 1.2 : 1.0));
    this.player.stamina = Math.max(0, this.player.stamina - (heavy ? 22 : 10));

    // Find closest infected in front cone
    const fwdX = -Math.sin(this.player.yaw);
    const fwdZ = -Math.cos(this.player.yaw);
    let target = null;
    let bestD = spec.range + (heavy ? 0.3 : 0);
    for (const z of this.infected) {
      if (z.floor !== this.player.floor || z.state === 'Down') continue;
      const dx = z.pos.x - this.player.pos.x;
      const dz = z.pos.z - this.player.pos.z;
      const d = Math.hypot(dx, dz);
      if (d <= bestD && (dx * fwdX + dz * fwdZ) / Math.max(0.01, d) > 0.35) {
        bestD = d;
        target = z;
      }
    }
    if (!target) return;

    const stealth = this.player.crouching && target.state !== 'Chase';
    const mult = stealth ? 2.2 : heavy ? 1.65 : 1.0;
    const dmg = spec.damage * mult;
    target.hp -= dmg;
    this.audio.play(spec.id === 'ChaoGang' || spec.id === 'XaBeng' ? 'melee_clang' : 'melee_hit');
    this.toast(stealth ? `Đòn lén sau lưng! (-${Math.round(dmg)} HP)` : heavy ? `Đòn đánh mạnh! (-${Math.round(dmg)} HP)` : `Trúng đòn (-${Math.round(dmg)} HP)`, 1.6);

    if (target.hp <= 0) {
      target.state = 'Down';
      this.story.defeated += 1;
      this.world.playInfectedClip(target.id, 'Down');
      this.audio.play('zombie_death');
    } else {
      target.state = 'Stagger';
      target.staggerTimer = heavy ? 1.6 : 0.75 * spec.stagger;
      this.world.playInfectedClip(target.id, 'Stagger');
      this.audio.play('zombie_stagger');
    }

    if (this.player.weapon !== 'TayKhong') {
      this.player.durability -= 1;
      if (this.player.durability <= 0) {
        this.audio.play('melee_break');
        this.toast(`${spec.name} đã gãy — chuyển về tay không!`);
        this.equipWeapon('TayKhong');
      }
    }
  }

  performShove() {
    if (this.mode !== 'playing') return;
    if (this.player.grabbedBy) {
      const g = this.player.grabbedBy;
      g.state = 'Stagger';
      g.staggerTimer = 1.6;
      this.player.grabbedBy = null;
      this.toast('Đã đẩy thoát khỏi kẻ nhiễm bệnh!');
      this.audio.play('melee_swing', 1.0, 0.9);
      return;
    }
    this.player.stamina = Math.max(0, this.player.stamina - 14);
    this.world.triggerSwing();
    this.audio.play('melee_swing', 0.85, 0.88);
    for (const z of this.infected) {
      if (z.floor !== this.player.floor || z.state === 'Down') continue;
      const d = Math.hypot(z.pos.x - this.player.pos.x, z.pos.z - this.player.pos.z);
      if (d < 2.2) {
        z.state = 'Stagger';
        z.staggerTimer = 1.5;
        this.world.playInfectedClip(z.id, 'Stagger');
        this.toast('Đã đẩy lùi kẻ nhiễm bệnh!', 1.5);
      }
    }
  }

  throwDecoy() {
    if (this.mode !== 'playing') return;
    const isGlass = (this.player.items.ChaiThuyTinh || 0) > 0;
    const key = isGlass ? 'ChaiThuyTinh' : 'LonBia';
    if ((this.player.items[key] || 0) <= 0) {
      this.toast('Hết lon bia / chai thủy tinh mồi nhử! Chế thêm trong [Tab].');
      return;
    }
    this.player.items[key] -= 1;
    this.player.decoysThrown += 1;
    this.audio.play('can_throw');
    const dir = new THREE.Vector3(0, 0, -1).applyQuaternion(this.world.camera.quaternion);
    const origin = this.world.camera.position.clone().addScaledVector(dir, 0.5);
    this.world.spawnThrowVisual(origin, dir, isGlass);
    this.toast(`Đã ném ${ITEMS[key].name} (${ITEMS[key].noise} m).`);
  }

  useHeal(preferBandage = false) {
    if (preferBandage && (this.player.items.BangGac || 0) > 0) {
      this.player.items.BangGac -= 1;
      this.player.bleeding = false;
      this.player.hp = Math.min(100, this.player.hp + 28);
      this.audio.play('heal');
      this.toast('Đã băng gạc cầm máu (+28 HP).');
      return true;
    }
    if ((this.player.items.HopSoCuu || 0) > 0) {
      this.player.items.HopSoCuu -= 1;
      this.player.bleeding = false;
      this.player.hp = Math.min(100, this.player.hp + 45);
      this.audio.play('heal');
      this.toast('Đã dùng Hộp sơ cứu (+45 HP · cầm máu).');
      return true;
    }
    if (!preferBandage && (this.player.items.BangGac || 0) > 0) return this.useHeal(true);
    this.toast('Không có Hộp sơ cứu hay Băng gạc!');
    return false;
  }

  useWater() {
    if ((this.player.items.NuocUong || 0) <= 0) {
      this.toast('Hết chai nước uống!');
      return;
    }
    this.player.items.NuocUong -= 1;
    this.player.stamina = Math.min(100, this.player.stamina + 50);
    this.audio.play('drink');
    this.toast('Đã uống nước suối (+50 thể lực).');
  }

  useBattery() {
    if ((this.player.items.PinDuPhong || 0) > 0) {
      this.player.items.PinDuPhong -= 1;
      this.player.battery = Math.min(100, this.player.battery + 55);
      this.audio.play('battery_swap');
      this.toast('Đã thay Pin AA dự phòng (+55%).');
    } else if ((this.player.items.PinGhep || 0) > 0) {
      this.player.items.PinGhep -= 1;
      this.player.battery = Math.min(100, this.player.battery + 40);
      this.audio.play('battery_swap');
      this.toast('Đã lắp Pin ghép khẩn cấp (+40%).');
    } else {
      this.toast('Hết pin dự phòng! Có thể chế Pin ghép trong [Tab].');
    }
  }

  repairWeapon() {
    if (this.player.weapon === 'TayKhong') {
      this.toast('Đang dùng tay không — không cần sửa.');
      return;
    }
    if ((this.player.items.SuaVuKhi || 0) <= 0) {
      this.toast('Chưa có Bộ sửa vũ khí (chế trong [Tab]).');
      return;
    }
    this.player.items.SuaVuKhi -= 1;
    const max = WEAPONS[this.player.weapon].maxDur;
    this.player.durability = Math.min(max, Math.round(this.player.durability + max * 0.6));
    this.audio.play('ui_confirm');
    this.toast('Đã sửa vũ khí (+60% độ bền).');
  }

  toggleFlashlight() {
    if (this.player.battery <= 0 && !this.world.flashlightOn) {
      this.toast('Hết pin đèn pin! Bấm [B] để thay pin.');
      return;
    }
    this.audio.play('flashlight_click');
    this.world.setFlashlight(!this.world.flashlightOn);
  }

  cycleMyOrder() {
    this.my.order = (this.my.order + 1) % 3;
    this.audio.play('ping_chime', 0.65);
    this.toast(`Mỹ: Em chuyển sang "${ORDER_LABELS[this.my.order]}" nha anh!`);
  }

  completeSlice() {
    this.story.beat = 'DONE';
    const alive = this.infected.filter((z) => z.state !== 'Down').length;
    let score = 100 - this.player.timesDowned * 22 - Math.min(40, this.player.damageTaken * 0.25);
    if (this.story.gaveFlashlight) score += 6;
    if (this.story.genSilent) score += 8;
    if (this.story.alarmUsed) score += 5;
    if (this.story.powerF5) score += 6;
    score += Math.min(12, this.story.lore.length * 2) + Math.min(10, alive * 2);
    const rank = score >= 105 ? 'S' : score >= 82 ? 'A' : score >= 58 ? 'B' : 'C';
    const mins = String(Math.floor(this.story.elapsed / 60)).padStart(2, '0');
    const secs = String(Math.floor(this.story.elapsed % 60)).padStart(2, '0');
    el('endingStats').textContent =
      `Xếp hạng sinh tồn:  ${rank}\n` +
      `Thời gian hoàn thành:  ${mins}:${secs}\n` +
      `Tụi nhiễm bệnh đã hạ:  ${this.story.defeated}   ·   Lách qua:  ${alive}\n` +
      `Sát thương hứng chịu:  ${Math.round(this.player.damageTaken)} HP\n` +
      `Tài liệu thu thập:  ${this.story.lore.length}/6\n` +
      `Cầu chì khẩn cấp Tầng 5:  ${this.story.powerF5 ? 'Đã khôi phục' : 'Chưa'}\n` +
      `Đưa đèn pin cho cô Sáu:  ${this.story.gaveFlashlight ? 'Có (Mở kho B1 êm)' : 'Không (Cạy ồn 16 m)'}\n` +
      `Dùng còi chống trộm H07:  ${this.story.alarmUsed ? 'Có' : 'Không'}\n\n` +
      'Cảm ơn anh/em đã chơi thử Phần 1 — Chung cư Hiên Nam → Hầm đỗ xe B1!';
    this.audio.play('ui_confirm');
    this.setMode('ending');
  }

  renderInventory() {
    const w = WEAPONS[this.player.weapon];
    const durPct = w.id === 'TayKhong' ? 'Vô hạn' : `${Math.round((this.player.durability / w.maxDur) * 100)}%`;
    el('invStatsText').textContent =
      `Nhân vật: Thiên  |  HP: ${Math.round(this.player.hp)}/100  |  Thể lực: ${Math.round(this.player.stamina)}\n` +
      `Vũ khí: ${w.name} (ST ${w.damage} · Tầm ${w.range.toFixed(1)} m · Bền ${durPct})` +
      (this.player.bleeding ? '\n⚠ ĐANG CHẢY MÁU — bấm Băng gạc [N] hoặc Hộp sơ cứu [H]!' : '');

    const list = el('invItemList');
    const entries = Object.entries(this.player.items).filter(([, c]) => c > 0);
    list.innerHTML = entries.length
      ? entries.map(([k, c]) => `<div>• <strong>${ITEMS[k]?.name || k}</strong> ×${c} <span style="opacity:.6">(${ITEMS[k]?.category || ''})</span></div>`).join('')
      : '<div>(Chưa có vật phẩm nào — kiểm tra tủ lạnh, bàn ăn và các tầng)</div>';

    const cList = el('craftList');
    cList.innerHTML = '';
    for (const r of RECIPES) {
      const can = r.ingredients.every((ing) => (this.player.items[ing.id] || 0) >= ing.count);
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = `craft-btn${can ? ' ready' : ''}`;
      btn.disabled = !can;
      const reqStr = r.ingredients.map((i) => `${ITEMS[i.id].name} (${this.player.items[i.id] || 0}/${i.count})`).join(' + ');
      btn.innerHTML = `<strong>${r.name}</strong> — ${r.desc}<br /><span style="font-size:11px;opacity:.85">Cần: ${reqStr}</span>`;
      btn.addEventListener('click', () => {
        if (!r.ingredients.every((ing) => (this.player.items[ing.id] || 0) >= ing.count)) return;
        for (const ing of r.ingredients) this.player.items[ing.id] -= ing.count;
        this.addItem(r.output, 1);
        this.audio.play('ui_confirm');
        this.toast(`Đã chế tạo: ${r.name}!`);
        this.renderInventory();
      });
      cList.appendChild(btn);
    }
  }

  renderJournal() {
    const s = this.story;
    const obj = this.getObjectiveText();
    const lines = [
      `MỤC TIÊU HIỆN TẠI:\n  ${obj.title} — ${obj.detail}\n`,
      'TIẾN TRÌNH CHUNG CƯ HIÊN NAM:',
      `  [${s.checkedFridge ? '✓' : ' '}] Căn 0603 · Trú ẩn ngày 1`,
      `  [${s.baSauResolved ? '✓' : ' '}] Đêm 2 · Mất điện & mắt thần gặp cô Sáu`,
      `  [${this.doorOpen0603 ? '✓' : ' '}] Rời căn 0603 ra hành lang Tầng 6`,
      `  [${s.powerF5 ? '✓' : ' '}] Tầng 5 · Cầu chì 30A & đèn khẩn cấp`,
      `  [${s.met0405 ? '✓' : ' '}] Tầng 4 · Căn 0405`,
      `  [${s.f3StairBUnlocked ? '✓' : ' '}] Tầng 3 · Vòng tránh Thang A → Thang B`,
      `  [${s.refueledH08 ? '✓' : ' '}] Hầm B1 · Hút xăng 2 xe máy → Ô H08\n`,
      `TÀI LIỆU ĐÃ THU THẬP (${s.lore.length}/6):`,
      ...(s.lore.length ? s.lore.map((k) => `  • ${LORE_ENTRIES[k]}`) : ['  (Chưa nhặt tài liệu nào)']),
    ];
    el('journalNotes').textContent = lines.join('\n');
    el('mapPreviewImg').src = `${ASSET_BASE}Resources/UI/${this.showingBasementMap ? 'map_basement_b1.png' : 'map_floor6.png'}`;
    el('mapCaption').textContent = this.showingBasementMap
      ? 'Sơ đồ Hầm B1 · Ô H08, Phòng máy phát, Xe còi H07, 2 xe rút xăng, Dốc Đông'
      : 'Sơ đồ Tầng 6 · Căn 0603 → Hành lang → Thang bộ A (xuống T5, 0405, rẽ Thang B tại T3)';
  }

  bindUI() {
    el('btnStartNew').addEventListener('click', () => this.startNewGame());
    el('btnContinue').addEventListener('click', () => this.loadCheckpoint());
    el('btnMenuSettings').addEventListener('click', () => el('settingsModal').classList.remove('hidden'));
    el('btnMenuControls').addEventListener('click', () => el('controlsModal').classList.remove('hidden'));
    el('btnCloseSettings').addEventListener('click', () => el('settingsModal').classList.add('hidden'));
    el('btnCloseControls').addEventListener('click', () => el('controlsModal').classList.add('hidden'));
    el('btnDismissRotate').addEventListener('click', () => el('rotateHint').classList.add('hidden'));

    el('btnChoice0').addEventListener('click', () => this.selectBaSauChoice(0));
    el('btnChoice1').addEventListener('click', () => this.selectBaSauChoice(1));

    el('btnCloseInv').addEventListener('click', () => this.setMode('playing'));
    el('btnUseHeal').addEventListener('click', () => { this.useHeal(false); this.renderInventory(); });
    el('btnUseBandage').addEventListener('click', () => { this.useHeal(true); this.renderInventory(); });
    el('btnUseWater').addEventListener('click', () => { this.useWater(); this.renderInventory(); });
    el('btnUseBat').addEventListener('click', () => { this.useBattery(); this.renderInventory(); });
    el('btnRepairWpn').addEventListener('click', () => { this.repairWeapon(); this.renderInventory(); });
    el('btnGiveMỹ').addEventListener('click', () => {
      if ((this.player.items.HopSoCuu || 0) > 0) {
        this.player.items.HopSoCuu -= 1;
        this.toast('Đã đưa Hộp sơ cứu cho Mỹ!');
      } else this.toast('Bạn chưa có Hộp sơ cứu để đưa Mỹ.');
      this.renderInventory();
    });

    el('btnMapF6').addEventListener('click', () => { this.showingBasementMap = false; this.renderJournal(); });
    el('btnMapB1').addEventListener('click', () => { this.showingBasementMap = true; this.renderJournal(); });
    el('btnCloseJournal').addEventListener('click', () => this.setMode('playing'));

    el('btnResume').addEventListener('click', () => this.setMode('playing'));
    el('btnSaveNow').addEventListener('click', () => this.saveCheckpoint());
    el('btnLoadCheckpoint').addEventListener('click', () => this.loadCheckpoint());
    el('btnPauseSettings').addEventListener('click', () => el('settingsModal').classList.remove('hidden'));
    el('btnPauseMenu').addEventListener('click', () => this.setMode('menu'));
    el('btnRetry').addEventListener('click', () => { if (!this.loadCheckpoint()) this.startNewGame(); });
    el('btnGoMenu').addEventListener('click', () => this.setMode('menu'));
    el('btnEndMenu').addEventListener('click', () => this.setMode('menu'));

    // Settings inputs
    el('optQuality').addEventListener('change', (e) => { this.settings.quality = Number(e.target.value); this.applySettings(); });
    el('optTouchMode').addEventListener('change', (e) => { this.settings.touchMode = Number(e.target.value); this.applySettings(); });
    el('optFov').addEventListener('input', (e) => {
      this.settings.fov = Number(e.target.value);
      el('lblFov').textContent = `${this.settings.fov}°`;
      this.applySettings();
    });
    el('optSens').addEventListener('input', (e) => {
      this.settings.sens = Number(e.target.value);
      el('lblSens').textContent = this.settings.sens.toFixed(2);
    });
    el('optMasterVol').addEventListener('input', (e) => {
      this.settings.masterVol = Number(e.target.value);
      el('lblMasterVol').textContent = `${Math.round(this.settings.masterVol * 100)}%`;
      this.applySettings();
    });
    el('optSfxVol').addEventListener('input', (e) => {
      this.settings.sfxVol = Number(e.target.value);
      el('lblSfxVol').textContent = `${Math.round(this.settings.sfxVol * 100)}%`;
      this.applySettings();
    });

    // Touch pills
    el('tPillInv').addEventListener('click', () => this.setMode('inventory'));
    el('tPillMap').addEventListener('click', () => { this.showingBasementMap = this.player.floor === 'B1'; this.setMode('journal'); });
    el('tPillOrder').addEventListener('click', () => this.cycleMyOrder());
    el('tPillPause').addEventListener('click', () => this.setMode('pause'));

    // Touch actions (pointer events work on mobile multi-touch and mouse/stylus)
    const tAtk = el('tBtnAttack');
    const atkEnd = (e) => {
      e.preventDefault();
      if (!this.isChargingAttack) return;
      const held = (performance.now() - this.attackHoldStart) >= 450;
      this.isChargingAttack = false;
      this.performMelee(held);
    };
    tAtk.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      this.audio.unlock();
      this.attackHoldStart = performance.now();
      this.isChargingAttack = true;
    });
    tAtk.addEventListener('pointerup', atkEnd);
    tAtk.addEventListener('pointercancel', atkEnd);
    tAtk.addEventListener('pointerleave', () => { this.isChargingAttack = false; });

    const tInt = el('tBtnInteract');
    tInt.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      this.audio.unlock();
      this.touchInteractHeld = true;
      const it = this.findActiveInteractable();
      if (it && !it.holdSeconds) this.executeInteract(it);
    });
    const endInt = (e) => { e.preventDefault(); this.touchInteractHeld = false; };
    tInt.addEventListener('pointerup', endInt);
    tInt.addEventListener('pointercancel', endInt);
    tInt.addEventListener('pointerleave', () => { this.touchInteractHeld = false; });

    el('tBtnShove').addEventListener('pointerdown', (e) => { e.preventDefault(); this.audio.unlock(); this.performShove(); });
    el('tBtnCrouch').addEventListener('pointerdown', (e) => { e.preventDefault(); this.audio.unlock(); this.player.crouching = !this.player.crouching; });
    el('tBtnLight').addEventListener('pointerdown', (e) => { e.preventDefault(); this.audio.unlock(); this.toggleFlashlight(); });
    el('tBtnTurn').addEventListener('pointerdown', (e) => { e.preventDefault(); this.audio.unlock(); this.player.yaw += Math.PI; });
    el('tBtnDecoy').addEventListener('pointerdown', (e) => { e.preventDefault(); this.audio.unlock(); this.throwDecoy(); });
    el('tBtnHeal').addEventListener('pointerdown', (e) => { e.preventDefault(); this.audio.unlock(); this.useHeal(this.player.bleeding); });
  }

  bindInputs() {
    window.addEventListener('resize', () => this.updateRotateHint());
    document.addEventListener('pointerlockchange', () => {
      this.pointerLocked = document.pointerLockElement === el('glCanvas');
      this.updatePointerBadge();
    });

    el('glCanvas').addEventListener('click', () => {
      this.audio.unlock();
      if (this.mode === 'playing' && !this.shouldShowTouch() && !this.pointerLocked) {
        el('glCanvas').requestPointerLock?.();
      }
    });

    window.addEventListener('mousemove', (e) => {
      if (this.mode !== 'playing' || !this.pointerLocked) return;
      const s = this.settings.sens * 0.0075;
      this.player.yaw -= e.movementX * s;
      this.player.pitch = Math.max(-1.35, Math.min(1.25, this.player.pitch - e.movementY * s));
    });

    window.addEventListener('mousedown', (e) => {
      if (this.mode !== 'playing' || !this.pointerLocked || e.button !== 0) return;
      this.attackHoldStart = performance.now();
      this.isChargingAttack = true;
    });
    window.addEventListener('mouseup', (e) => {
      if (!this.isChargingAttack || e.button !== 0) return;
      const held = (performance.now() - this.attackHoldStart) >= 450;
      this.isChargingAttack = false;
      this.performMelee(held);
    });

    window.addEventListener('keydown', (e) => {
      const code = e.code;
      const k = (e.key || '').toLowerCase();
      if (['Tab', 'Space'].includes(code) || k === 'tab' || k === ' ') e.preventDefault();
      this.keys.add(code);
      this.audio.unlock();

      if (code === 'Escape' || k === 'escape') {
        if (!el('settingsModal').classList.contains('hidden')) el('settingsModal').classList.add('hidden');
        else if (!el('controlsModal').classList.contains('hidden')) el('controlsModal').classList.add('hidden');
        else if (this.mode === 'inventory' || this.mode === 'journal') this.setMode('playing');
        else if (this.mode === 'playing') this.setMode('pause');
        else if (this.mode === 'pause') this.setMode('playing');
        return;
      }

      if (this.mode === 'peephole') {
        if (code === 'Digit1' || k === '1') this.selectBaSauChoice(0);
        if (code === 'Digit2' || k === '2') this.selectBaSauChoice(1);
        return;
      }

      if ((code === 'Tab' || k === 'tab') && (this.mode === 'playing' || this.mode === 'inventory')) {
        this.setMode(this.mode === 'inventory' ? 'playing' : 'inventory');
        return;
      }
      if ((code === 'KeyJ' || code === 'KeyM' || k === 'j' || k === 'm') && (this.mode === 'playing' || this.mode === 'journal')) {
        this.showingBasementMap = (code === 'KeyM' || k === 'm') && this.player.floor === 'B1';
        this.setMode(this.mode === 'journal' ? 'playing' : 'journal');
        return;
      }

      if (this.mode !== 'playing') return;
      if (code === 'KeyC' || code === 'ControlLeft' || k === 'c') this.player.crouching = !this.player.crouching;
      if (code === 'KeyL' || code === 'KeyT' || k === 'l' || k === 't') this.toggleFlashlight();
      if (code === 'KeyQ' || k === 'q') this.performShove();
      if (code === 'KeyX' || k === 'x') this.player.yaw += Math.PI;
      if (code === 'KeyG' || k === 'g') this.throwDecoy();
      if (code === 'KeyH' || k === 'h') this.useHeal(false);
      if (code === 'KeyN' || k === 'n') this.useHeal(true);
      if (code === 'KeyU' || k === 'u') this.useWater();
      if (code === 'KeyB' || k === 'b') this.useBattery();
      if (code === 'KeyZ' || k === 'z') this.cycleMyOrder();
      if ((code === 'KeyF' || k === 'f') && !e.repeat) {
        this.attackHoldStart = performance.now();
        this.isChargingAttack = true;
      }
      if ((code === 'KeyE' || k === 'e') && !e.repeat) {
        const it = this.findActiveInteractable();
        if (it && !it.holdSeconds) this.executeInteract(it);
      }
    });

    window.addEventListener('keyup', (e) => {
      this.keys.delete(e.code);
      if (e.code === 'KeyF' && this.isChargingAttack) {
        const held = (performance.now() - this.attackHoldStart) >= 450;
        this.isChargingAttack = false;
        this.performMelee(held);
      }
    });

    // Multi-touch virtual joystick
    const stickBase = el('touchStickBase');
    const stickKnob = el('touchStickKnob');
    let stickTouchId = null;
    const updateStick = (touch) => {
      const r = stickBase.getBoundingClientRect();
      const cx = r.left + r.width / 2;
      const cy = r.top + r.height / 2;
      const maxR = r.width * 0.42;
      let dx = touch.clientX - cx;
      let dy = touch.clientY - cy;
      const dist = Math.hypot(dx, dy);
      if (dist > maxR) {
        dx = (dx / dist) * maxR;
        dy = (dy / dist) * maxR;
      }
      stickKnob.style.transform = `translate(${dx}px, ${dy}px)`;
      this.stickVec.x = dx / maxR;
      this.stickVec.y = dy / maxR;
    };
    stickBase.addEventListener('touchstart', (e) => {
      e.preventDefault();
      this.audio.unlock();
      const t = e.changedTouches[0];
      stickTouchId = t.identifier;
      updateStick(t);
    });
    stickBase.addEventListener('touchmove', (e) => {
      e.preventDefault();
      for (const t of e.changedTouches) {
        if (t.identifier === stickTouchId) updateStick(t);
      }
    });
    const resetStick = () => {
      stickTouchId = null;
      this.stickVec.x = 0;
      this.stickVec.y = 0;
      stickKnob.style.transform = 'translate(0px, 0px)';
    };
    stickBase.addEventListener('touchend', resetStick);
    stickBase.addEventListener('touchcancel', resetStick);

    // Multi-touch look pad
    const lookZone = el('touchLookZone');
    lookZone.addEventListener('touchstart', (e) => {
      e.preventDefault();
      this.audio.unlock();
      const t = e.changedTouches[0];
      this.touchLookActive = true;
      this.touchLookId = t.identifier;
      this.lastTouchPos = { x: t.clientX, y: t.clientY };
    });
    lookZone.addEventListener('touchmove', (e) => {
      e.preventDefault();
      if (!this.touchLookActive) return;
      for (const t of e.changedTouches) {
        if (t.identifier === this.touchLookId) {
          const dx = t.clientX - this.lastTouchPos.x;
          const dy = t.clientY - this.lastTouchPos.y;
          this.lastTouchPos = { x: t.clientX, y: t.clientY };
          const s = this.settings.sens * 0.018;
          this.player.yaw -= dx * s;
          this.player.pitch = Math.max(-1.3, Math.min(1.2, this.player.pitch - dy * s));
        }
      }
    });
    const endLook = () => { this.touchLookActive = false; this.touchLookId = null; };
    lookZone.addEventListener('touchend', endLook);
    lookZone.addEventListener('touchcancel', endLook);
  }

  updatePlaying(dt) {
    this.story.elapsed += dt;
    if (this.alarmCooldown > 0) this.alarmCooldown -= dt;
    if (this.myWarningCooldown > 0) this.myWarningCooldown -= dt;
    if (this.myShareCooldown > 0) this.myShareCooldown -= dt;

    // Movement vector
    let ix = this.stickVec.x;
    let iy = this.stickVec.y;
    if (this.keys.has('KeyW') || this.keys.has('ArrowUp')) iy -= 1;
    if (this.keys.has('KeyS') || this.keys.has('ArrowDown')) iy += 1;
    if (this.keys.has('KeyA') || this.keys.has('ArrowLeft')) ix -= 1;
    if (this.keys.has('KeyD') || this.keys.has('ArrowRight')) ix += 1;
    const mag = Math.hypot(ix, iy);
    if (mag > 1) { ix /= mag; iy /= mag; }

    const stickSprint = Math.hypot(this.stickVec.x, this.stickVec.y) > 0.85;
    const wantSprint = (this.keys.has('ShiftLeft') || this.keys.has('ShiftRight') || stickSprint) && !this.player.crouching && mag > 0.1 && this.player.stamina > 4;
    this.player.sprinting = wantSprint && !this.player.grabbedBy;

    const spec = CHARACTER_SPECS.thien;
    const moveSpeed = this.player.grabbedBy ? 0 : this.player.crouching ? spec.crouchSpeed : this.player.sprinting ? spec.sprintSpeed : spec.walkSpeed;
    const sin = Math.sin(this.player.yaw);
    const cos = Math.cos(this.player.yaw);
    // forward = (-sin, -cos), right = (cos, -sin); W / stick-up gives iy = -1
    const vx = (ix * cos + iy * sin) * moveSpeed;
    const vz = (-ix * sin + iy * cos) * moveSpeed;
    this.player.speed = Math.hypot(vx, vz);

    const moved = this.world.resolveMoveAndFloor(this.player.pos, vx * dt, vz * dt, this.player.floor);
    this.player.pos = moved;

    // Stamina, battery, bleed drain
    if (this.player.sprinting) this.player.stamina = Math.max(0, this.player.stamina - 16 * dt);
    else this.player.stamina = Math.min(100, this.player.stamina + 11 * dt);

    if (this.world.flashlightOn) {
      this.player.battery = Math.max(0, this.player.battery - 0.52 * dt);
      if (this.player.battery <= 0) {
        this.world.setFlashlight(false);
        this.toast('Đèn pin hết sạch pin! Bấm [B] để thay pin.');
      }
    }

    if (this.player.bleeding) {
      this.player.hp -= 1.8 * dt;
      this.player.damageTaken += 1.8 * dt;
    }

    if (this.player.hp <= 0) {
      this.player.timesDowned += 1;
      this.setMode('gameover');
      return;
    }

    // Footsteps & player noise
    this.player.noise = this.player.speed < 0.2 ? 0 : this.player.crouching ? 1.8 : this.player.sprinting ? 11.0 : 4.5;
    if (this.player.noise > 3.5) {
      this.emitNoise(this.player.pos, this.player.noise);
      this.stepTimer -= dt;
      if (this.stepTimer <= 0) {
        this.stepTimer = this.player.sprinting ? 0.34 : 0.52;
        this.audio.play(this.player.floor === 'B1' ? 'step_puddle' : this.player.floor === 'F6' ? 'step_wood' : 'step_concrete', 0.22);
      }
    }

    // Cover zones (crouched in dim alcoves)
    this.player.inCover = this.player.crouching && (this.player.floor === 'F4' || this.player.floor === 'F3' || this.player.floor === 'B1');

    // Sync camera
    const eyeH = this.player.crouching ? spec.crouchEyeOffset : spec.eyeOffset;
    this.world.camera.position.set(this.player.pos.x, this.player.pos.y + eyeH, this.player.pos.z);
    const euler = new THREE.Euler(this.player.pitch, this.player.yaw, 0, 'YXZ');
    this.world.camera.quaternion.setFromEuler(euler);

    // Hold-E / Touch Interact progress
    const activeIt = this.findActiveInteractable();
    const holding = this.keys.has('KeyE') || this.touchInteractHeld;
    if (activeIt && activeIt.holdSeconds && holding) {
      if (this.holdTargetId !== activeIt.id) {
        this.holdTargetId = activeIt.id;
        this.holdElapsed = 0;
      }
      this.holdElapsed += dt;
      if (this.holdElapsed >= activeIt.holdSeconds) {
        this.holdElapsed = 0;
        this.holdTargetId = null;
        this.executeInteract(activeIt);
      }
    } else {
      this.holdTargetId = null;
      this.holdElapsed = 0;
    }

    this.updateCompanionMy(dt);
    this.updateInfected(dt);
    this.updateHud(activeIt);
  }

  updateCompanionMy(dt) {
    if (!this.world.myActor) return;
    this.world.myActor.visible = true;
    const targetDist = this.my.order === 0 ? 1.85 : this.my.order === 1 ? 3.2 : 2.5;
    const dx = this.player.pos.x - this.my.pos.x;
    const dz = this.player.pos.z - this.my.pos.z;
    const d = Math.hypot(dx, dz);

    if (d > targetDist && this.my.order !== 1) {
      const spd = d > 4.5 ? 4.2 : 2.4;
      this.my.pos.x += (dx / d) * spd * dt;
      this.my.pos.z += (dz / d) * spd * dt;
      this.my.yaw = Math.atan2(dx, dz);
      this.world.playMyClip(d > 4.5 ? 'Run' : 'Walk');
    } else {
      this.world.playMyClip(this.player.crouching || this.my.order === 1 ? 'Crouch' : 'Idle');
    }
    this.my.pos.y = this.player.pos.y;
    this.world.myActor.position.set(this.my.pos.x, this.my.pos.y, this.my.pos.z);
    this.world.myActor.rotation.y = this.my.yaw;

    // Auto grab rescue & critical healing share
    if (this.player.grabbedBy) {
      const g = this.player.grabbedBy;
      g.state = 'Stagger';
      g.staggerTimer = 2.0;
      this.player.grabbedBy = null;
      this.enqueueSub('Mỹ', 'Tránh xa anh Thiên ra! Em đẩy nó rồi anh ơi!', 3.2);
    }
    if ((this.player.bleeding || this.player.hp < 35) && this.myShareCooldown <= 0) {
      this.myShareCooldown = 45;
      this.addItem('BangGac', 1);
      this.enqueueSub('Mỹ', 'Anh cầm cuộn băng gạc dự phòng của em nè — bấm [N] băng lại liền đi anh!', 4.0);
    }
  }

  updateInfected(dt) {
    for (const z of this.infected) {
      const actor = this.world.infectedActors.get(z.id);
      const onFloor = z.floor === this.player.floor;
      if (actor) actor.root.visible = onFloor;
      if (!onFloor || z.state === 'Down') continue;

      if (z.attackCooldown > 0) z.attackCooldown -= dt;

      if (z.state === 'Stagger') {
        z.staggerTimer -= dt;
        if (z.staggerTimer <= 0) z.state = 'Chase';
      } else {
        const dx = this.player.pos.x - z.pos.x;
        const dz = this.player.pos.z - z.pos.z;
        const dist = Math.hypot(dx, dz);
        const visRange = z.profile.vision * (this.world.flashlightOn ? 1.0 : 0.45) * (this.player.inCover ? 0.40 : 1.0);

        if (dist <= visRange) {
          if (z.state !== 'Chase') {
            z.state = 'Chase';
            this.audio.play('zombie_alert', 0.65);
          }
          z.targetPos = { x: this.player.pos.x, y: this.player.pos.y, z: this.player.pos.z };
        } else if (dist <= 13.5 && this.myWarningCooldown <= 0 && z.state !== 'Chase') {
          this.myWarningCooldown = 14;
          this.enqueueSub('Mỹ (thính giác)', `Suỵt anh ơi! Em nghe tiếng tụi nhiễm bệnh phía trước cách khoảng ${Math.round(dist)} m!`, 3.6);
        }

        if (z.state === 'Chase') {
          if (dist > 1.35) {
            const sp = z.profile.chaseSpeed;
            z.pos.x += (dx / dist) * sp * dt;
            z.pos.z += (dz / dist) * sp * dt;
            z.yaw = Math.atan2(dx, dz);
            this.world.playInfectedClip(z.id, 'Chase');
          } else if (z.attackCooldown <= 0) {
            z.attackCooldown = 1.45;
            this.world.playInfectedClip(z.id, 'Attack');
            this.audio.play('zombie_attack', 0.8);
            this.player.hp = Math.max(0, this.player.hp - z.profile.biteDmg);
            this.player.damageTaken += z.profile.biteDmg;
            el('damageFlash').style.opacity = '0.8';
            setTimeout(() => (el('damageFlash').style.opacity = '0'), 220);
            if (!this.player.bleeding && Math.random() < z.profile.bleed) {
              this.player.bleeding = true;
              this.toast('Bị rách da chảy máu! Bấm [N] dùng Băng gạc!');
            }
            if (!this.player.grabbedBy && Math.random() < z.profile.grab) {
              this.player.grabbedBy = z;
            }
          }
          if (dist > visRange * 1.8) z.state = 'Idle';
        } else if (z.state === 'Investigate' && z.targetPos) {
          const tx = z.targetPos.x - z.pos.x;
          const tz = z.targetPos.z - z.pos.z;
          const td = Math.hypot(tx, tz);
          z.alertTimer -= dt;
          if (td > 0.8) {
            z.pos.x += (tx / td) * z.profile.speed * 1.25 * dt;
            z.pos.z += (tz / td) * z.profile.speed * 1.25 * dt;
            z.yaw = Math.atan2(tx, tz);
            this.world.playInfectedClip(z.id, 'Shamble');
          } else {
            this.world.playInfectedClip(z.id, 'Idle');
          }
          if (z.alertTimer <= 0) z.state = 'Idle';
        } else if (z.patrol && z.patrol.length > 0) {
          const pt = z.patrol[z.patrolIdx];
          const tx = pt.x - z.pos.x;
          const tz = pt.z - z.pos.z;
          const td = Math.hypot(tx, tz);
          if (td < 0.4) {
            z.patrolIdx = (z.patrolIdx + 1) % z.patrol.length;
          } else {
            z.pos.x += (tx / td) * z.profile.speed * 0.65 * dt;
            z.pos.z += (tz / td) * z.profile.speed * 0.65 * dt;
            z.yaw = Math.atan2(tx, tz);
            this.world.playInfectedClip(z.id, 'Shamble');
          }
        }
      }

      if (actor) {
        actor.root.position.set(z.pos.x, FLOOR_HEIGHTS[z.floor] ?? z.pos.y, z.pos.z);
        actor.root.rotation.y = z.yaw;
      }
    }
  }

  updateHud(activeIt) {
    const obj = this.getObjectiveText();
    el('objTitle').textContent = obj.title;
    el('objDetail').textContent = obj.detail;

    el('partnerState').textContent = `${ORDER_LABELS[this.my.order]} [Z]`;
    el('stealthLabel').textContent = this.player.inCover ? 'ẨN NẤP (COVER)' : this.player.crouching ? 'ĐANG KHOM' : this.player.sprinting ? 'ĐANG CHẠY' : 'ĐANG ĐỨNG';
    el('noiseLabel').textContent = `Ồn: ${this.player.noise.toFixed(1)} m`;

    el('hpText').textContent = `HP ${Math.round(this.player.hp)}`;
    el('hpFill').style.width = `${Math.max(0, this.player.hp)}%`;
    el('staminaText').textContent = `Thể lực ${Math.round(this.player.stamina)}`;
    el('staminaFill').style.width = `${Math.max(0, this.player.stamina)}%`;
    el('batteryText').textContent = `Pin ${Math.round(this.player.battery)}%${this.world.flashlightOn ? ' · Bật' : ''}`;
    el('batteryFill').style.width = `${Math.max(0, this.player.battery)}%`;

    const w = WEAPONS[this.player.weapon];
    el('weaponName').textContent = w.name;
    const dur01 = w.id === 'TayKhong' ? 1 : this.player.durability / w.maxDur;
    el('weaponDur').textContent = w.id === 'TayKhong' ? 'Vô hạn' : `${Math.round(dur01 * 100)}%`;
    el('weaponDurFill').style.width = `${Math.max(0, Math.min(100, dur01 * 100))}%`;

    const decoy = (this.player.items.LonBia || 0) + (this.player.items.ChaiThuyTinh || 0);
    const med = (this.player.items.HopSoCuu || 0) + (this.player.items.BangGac || 0);
    el('slot2').textContent = `[2] Nhử ×${decoy}`;
    el('slot3').textContent = `[3] Y tế ×${med}`;
    el('slot4').textContent = `[4] Nước ×${this.player.items.NuocUong || 0}`;

    // Blood vignette
    const hp01 = this.player.hp / 100;
    let alpha = hp01 < 0.5 ? (0.5 - hp01) * 1.2 : 0;
    if (this.player.bleeding) alpha = Math.max(alpha, 0.35 + 0.14 * Math.abs(Math.sin(performance.now() * 0.004)));
    el('bloodVignette').style.opacity = String(Math.min(0.85, alpha));

    // Status alert
    const sa = el('statusAlertBox');
    if (this.player.grabbedBy) {
      sa.textContent = 'BỊ TÓM! Bấm [Q] / ĐẨY thoát ngay!';
      sa.classList.remove('hidden');
    } else if (this.player.bleeding) {
      sa.textContent = 'ĐANG CHẢY MÁU! Bấm [N] / Y TẾ cầm máu';
      sa.classList.remove('hidden');
    } else if (this.isChargingAttack) {
      const pct = Math.min(100, Math.round(((performance.now() - this.attackHoldStart) / 450) * 100));
      sa.textContent = `ĐANG TỤ ĐÒN MẠNH: ${pct}%`;
      sa.classList.remove('hidden');
    } else {
      sa.classList.add('hidden');
    }

    // Unified prompt
    const pb = el('promptBox');
    if (activeIt) {
      pb.classList.remove('hidden');
      const blocked = this.checkBlockedReason(activeIt);
      el('promptKey').textContent = activeIt.holdSeconds ? 'Giữ E' : 'E';
      el('promptVerb').textContent = activeIt.prompt;
      const bEl = el('promptBlocked');
      bEl.textContent = blocked;
      bEl.classList.toggle('hidden', !blocked);
      const pct = activeIt.holdSeconds && this.holdTargetId === activeIt.id ? Math.min(100, (this.holdElapsed / activeIt.holdSeconds) * 100) : 0;
      el('promptHoldFill').style.width = `${pct}%`;
    } else {
      pb.classList.add('hidden');
    }

    // Toast
    const tb = el('toastBox');
    if (performance.now() < this.toastUntil && this.toastMsg) {
      tb.textContent = this.toastMsg;
      tb.classList.remove('hidden');
    } else {
      tb.classList.add('hidden');
    }

    // Subtitles queue
    const now = performance.now();
    if (this.activeSub && now >= this.activeSub.until) this.activeSub = null;
    if (!this.activeSub && this.subtitleQueue.length > 0) {
      const next = this.subtitleQueue.shift();
      this.activeSub = { ...next, until: now + next.dur * 1000 };
    }
    const sb = el('subtitleBox');
    if (this.activeSub) {
      el('subtitleSpeaker').textContent = this.activeSub.speaker;
      el('subtitleBody').textContent = this.activeSub.text;
      sb.classList.remove('hidden');
    } else {
      sb.classList.add('hidden');
    }
  }

  loop(now) {
    const dt = Math.min(0.05, Math.max(0.001, (now - this.lastTime) / 1000));
    this.lastTime = now;

    if (this.mode === 'playing') {
      this.updatePlaying(dt);
    }

    const nearby = new Set();
    if (this.mode === 'playing') {
      for (const it of INTERACTABLES) {
        if (it.floor !== this.player.floor) continue;
        const d = Math.hypot(it.pos.x - this.player.pos.x, it.pos.z - this.player.pos.z);
        if (d < 7.5) nearby.add(it.id);
      }
    }

    this.world.updateVisuals(dt, this.mode, this.player, nearby, (pos, rad) => {
      this.audio.play('can_bounce', 0.9);
      this.emitNoise(pos, rad, true);
    });

    requestAnimationFrame((t) => this.loop(t));
  }
}

window.addEventListener('DOMContentLoaded', () => {
  window.__vclGame = new VCLGame();
});
