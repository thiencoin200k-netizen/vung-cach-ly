import { ASSET_BASE } from './data.js';

const SFX_MAP = {
  ui_click: 'Audio/UI/ui_click.wav',
  ui_confirm: 'Audio/UI/ui_confirm.wav',
  ui_cancel: 'Audio/UI/ui_cancel.wav',
  ui_objective: 'Audio/UI/ui_objective.wav',
  ping_chime: 'Audio/UI/ping_chime.wav',
  sting: 'Audio/UI/sting.wav',
  heartbeat: 'Audio/UI/heartbeat.wav',
  melee_swing: 'Audio/Combat/melee_swing.wav',
  melee_hit: 'Audio/Combat/melee_hit_flesh.wav',
  melee_clang: 'Audio/Combat/melee_clang_metal.wav',
  melee_break: 'Audio/Combat/melee_break.wav',
  can_throw: 'Audio/Combat/can_throw.wav',
  can_bounce: 'Audio/Combat/can_bounce_01.wav',
  flashlight_click: 'Audio/Combat/flashlight_click.wav',
  heal: 'Audio/Combat/heal.wav',
  drink: 'Audio/Combat/drink.wav',
  battery_swap: 'Audio/Combat/battery_swap.wav',
  pickup: 'Audio/Combat/pickup.wav',
  door_creak: 'Audio/Story/door_iron_creak.wav',
  basau_knock: 'Audio/Story/basau_knock.wav',
  breaker_pop: 'Audio/Story/breaker_pop.wav',
  peephole_latch: 'Audio/Story/peephole_latch.wav',
  padlock_pry: 'Audio/Story/padlock_pry.wav',
  siphon_glug: 'Audio/Story/siphon_glug.wav',
  alarm_siren: 'Audio/Story/alarm_siren.wav',
  h08_start: 'Audio/Story/h08_start.wav',
  h08_sputter: 'Audio/Story/h08_sputter.wav',
  zombie_groan: 'Audio/Zombies/zombie_groan_01.wav',
  zombie_alert: 'Audio/Zombies/zombie_alert.wav',
  zombie_attack: 'Audio/Zombies/zombie_attack.wav',
  zombie_stagger: 'Audio/Zombies/zombie_stagger.wav',
  zombie_death: 'Audio/Zombies/zombie_death.wav',
  step_wood: 'Audio/Footsteps/footstep_wood_01.wav',
  step_tile: 'Audio/Footsteps/footstep_tile_01.wav',
  step_concrete: 'Audio/Footsteps/footstep_concrete_01.wav',
  step_puddle: 'Audio/Footsteps/footstep_puddle_01.wav',
  water_tap: 'Audio/Home/Tap.wav',
  fridge: 'Audio/Home/Fridge.wav',
  switch: 'Audio/Home/Switch.wav',
};

const LOOP_MAP = {
  menu_rain: 'Audio/Ambience/menu_rain_drone.wav',
  rain_glass: 'Audio/Ambience/rain_glass.wav',
  blackout_drone: 'Audio/Ambience/blackout_drone.wav',
  b1_drip: 'Audio/Ambience/b1_drip.wav',
  hum_fluor: 'Audio/Ambience/hum_fluorescent.wav',
};

export class VCLAudio {
  constructor() {
    this.ctx = null;
    this.masterGain = null;
    this.sfxGain = null;
    this.ambGain = null;
    this.buffers = new Map();
    this.loops = new Map();
    this.unlocked = false;
    this.masterVol = 0.8;
    this.sfxVol = 0.85;
    this.activeZone = 'main_menu';
    this.blackout = false;
    this.loadingStarted = false;
  }

  unlock() {
    if (!this.ctx) {
      const AC = window.AudioContext || window.webkitAudioContext;
      if (!AC) return;
      this.ctx = new AC();
      this.masterGain = this.ctx.createGain();
      this.sfxGain = this.ctx.createGain();
      this.ambGain = this.ctx.createGain();
      this.masterGain.gain.value = this.masterVol;
      this.sfxGain.gain.value = this.sfxVol;
      this.ambGain.gain.value = this.sfxVol * 0.6;
      this.sfxGain.connect(this.masterGain);
      this.ambGain.connect(this.masterGain);
      this.masterGain.connect(this.ctx.destination);
    }
    if (this.ctx.state === 'suspended') {
      this.ctx.resume().catch(() => {});
    }
    this.unlocked = true;
    if (!this.loadingStarted) {
      this.loadingStarted = true;
      this.preloadCore();
    }
    this.setZone(this.activeZone, this.blackout);
  }

  setVolumes(master, sfx) {
    this.masterVol = master;
    this.sfxVol = sfx;
    if (this.masterGain) this.masterGain.gain.value = master;
    if (this.sfxGain) this.sfxGain.gain.value = sfx;
    if (this.ambGain) this.ambGain.gain.value = sfx * 0.6;
  }

  async loadBuffer(key, relPath) {
    if (!this.ctx || this.buffers.has(key)) return this.buffers.get(key);
    try {
      const res = await fetch(ASSET_BASE + relPath);
      if (!res.ok) return null;
      const ab = await res.arrayBuffer();
      const buf = await this.ctx.decodeAudioData(ab);
      this.buffers.set(key, buf);
      return buf;
    } catch {
      return null;
    }
  }

  async preloadCore() {
    const loopJobs = Object.entries(LOOP_MAP).map(([k, p]) => this.loadBuffer(k, p));
    const sfxJobs = ['ui_click', 'ui_confirm', 'pickup', 'flashlight_click', 'melee_swing', 'melee_hit', 'zombie_alert', 'door_creak', 'basau_knock', 'breaker_pop']
      .map((k) => this.loadBuffer(k, SFX_MAP[k]));
    await Promise.allSettled([...loopJobs, ...sfxJobs]);
    this.setZone(this.activeZone, this.blackout);
    // Load remaining SFX gently in background
    for (const [k, p] of Object.entries(SFX_MAP)) {
      if (!this.buffers.has(k)) this.loadBuffer(k, p);
    }
  }

  play(key, volume = 1.0, rate = 1.0) {
    if (!this.unlocked || !this.ctx || this.ctx.state !== 'running') return;
    const buf = this.buffers.get(key);
    if (!buf) {
      if (SFX_MAP[key]) this.loadBuffer(key, SFX_MAP[key]);
      this.playToneFallback(key, volume);
      return;
    }
    const src = this.ctx.createBufferSource();
    const g = this.ctx.createGain();
    src.buffer = buf;
    src.playbackRate.value = rate;
    g.gain.value = Math.min(1.5, Math.max(0.01, volume));
    src.connect(g);
    g.connect(this.sfxGain);
    src.start();
  }

  playToneFallback(key, volume) {
    if (!this.ctx) return;
    const osc = this.ctx.createOscillator();
    const g = this.ctx.createGain();
    osc.type = key.includes('ui') ? 'sine' : 'triangle';
    osc.frequency.value = key.includes('confirm') ? 520 : key.includes('alert') ? 160 : 280;
    g.gain.setValueAtTime(0.06 * volume, this.ctx.currentTime);
    g.gain.exponentialRampToValueAtTime(0.0001, this.ctx.currentTime + 0.14);
    osc.connect(g);
    g.connect(this.sfxGain);
    osc.start();
    osc.stop(this.ctx.currentTime + 0.15);
  }

  setZone(zone, blackout = false) {
    this.activeZone = zone;
    this.blackout = blackout;
    if (!this.unlocked || !this.ctx) return;

    const targets = {
      menu_rain: zone === 'main_menu' ? 0.55 : 0,
      rain_glass: zone === 'F6_HOME' ? 0.48 : 0.08,
      blackout_drone: blackout && zone !== 'main_menu' ? 0.36 : 0,
      hum_fluor: !blackout && (zone === 'F6_HALL' || zone === 'F6_HOME') ? 0.12 : 0,
      b1_drip: zone === 'B1' || zone === 'F3' ? 0.42 : 0,
    };

    const now = this.ctx.currentTime;
    for (const [key, vol] of Object.entries(targets)) {
      let entry = this.loops.get(key);
      if (!entry && vol > 0.01) {
        const buf = this.buffers.get(key);
        if (!buf) continue;
        const src = this.ctx.createBufferSource();
        src.buffer = buf;
        src.loop = true;
        const g = this.ctx.createGain();
        g.gain.value = 0.001;
        src.connect(g);
        g.connect(this.ambGain);
        src.start();
        entry = { src, gain: g };
        this.loops.set(key, entry);
      }
      if (entry) {
        entry.gain.gain.cancelScheduledValues(now);
        entry.gain.gain.setTargetAtTime(Math.max(0.0001, vol), now, 0.35);
      }
    }
  }
}
