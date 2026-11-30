// Per-level music: the main theme on every level, each level a SLIGHT variation of it (the hip-hop music was removed
//   2026-11-29; its source mp3 + TRACKS entry stay only for reference). Level 1 / tutorial = the original theme loop.
//   The menu plays the original theme (intro once per session, then its loop) - GameAudio, not this map.
// Each remix = the track's seamless loop, re-keyed (resampled: +-semitones, tempo follows), a beat-synced sidechain
// pump, a tone character, and new parts locked to the track's own beat grid and chords: hats / shaker / claps / kick /
// 808 / sub / arpeggios that only use chord tones inside the key's pentatonic (never a wrong note). New parts drop out
// in the track's quiet break bars, so the arrangement stays the original's. Everything is rendered circularly, so
// every file is a seamless loop. All renders are loudness-matched (loud bars at -11.5 dB RMS, soft limiter at -1 dBFS).
//
//   node remix.mjs <decoded dir: theme.f32, hiphop.f32> <outDir Assets/Audio/Music>   -> WAVs + music_manifest.json
// (decode the mp3s first with decode.mjs; theme_source = menu_game_theme_source.mp3, hiphop_source.mp3)
import fs from 'fs';
const SR = 44100, TAU = Math.PI * 2;
const inDir = process.argv[2], outDir = process.argv[3];
const only = process.argv[4];   // optional: render one variant name only

// ------------------------------------------------------------------ the two tracks (measured: see README)
const PC = { C: 0, 'C#': 1, D: 2, 'D#': 3, E: 4, F: 5, 'F#': 6, G: 7, 'G#': 8, A: 9, 'A#': 10, B: 11 };
function chordPcs(name) { const m = name.match(/^([A-G]#?)(m?)$/); const r = PC[m[1]]; return [r, (r + (m[2] ? 3 : 4)) % 12, (r + 7) % 12]; }
const TRACKS = {
  theme: {   // 90 BPM half-time, D/A major; loop = 32 bars from source 14.005 s (beat 21 = bar 5, beat 2)
    file: 'theme.f32', S: 617620, P: 3763200, C: 29400, bpm: 90, beat0: 21, down: 0, barBase: 5, beats: 128,
    penta: [2, 4, 6, 9, 11],   // D E F# A B
    chords: 'E D D A D A D Bm Em Bm Em E E D D F#m E D D A D A D F#m D B D Bm D D Em F#m E'.split(' '),
    bass: 9, entryBeats: 43,  // A2 section start (bar 16) = 28.67 s into the loop
  },
  hiphop: {  // 100 BPM boom-bap, E minor; loop = 16 bars from source 30.065 s (beat 50 = a downbeat)
    file: 'hiphop.f32', S: 1325860, P: 1693440, C: 26460, bpm: 100, beat0: 50, down: 2, barBase: 12, beats: 64,
    penta: [4, 7, 9, 11, 2],   // E G A B D
    chords: 'Em Am Bm D Am Am Am Am Em Am Bm D Am Am Am Am'.split(' '),
    bass: 9, entryBeats: 12,   // the 8-bar phrase start = 7.2 s into the loop
  },
};

// ------------------------------------------------------------------ recipes
// semis: key shift (tempo follows). pump: sidechain depth. tone: bright | dark | warm | drive | wide (combinable).
// parts: {kind, vol (dB vs the loop), ...}. Level map lives in levelMap() below.
const R = {   // every level = the main theme, only slightly varied (user 2026-11-29: no hip-hop music, theme everywhere).
  // The user LOVES the faster ones (+1 st = 95 BPM, +2 st = 101 BPM): never slower than the original, and theme_v2 /
  // theme_v4 are the exact old recipes they heard - do not change those two. Soft tone + one or two quiet parts each;
  // energy grows gently towards the finale (level 14). Order here = level order from level 2.
  theme_v1:  { track: 'theme', semis: 0, pump: 0.10, tone: ['bright'], parts: [{ k: 'shaker16', v: -19 }] },
  theme_v2:  { track: 'theme', semis: 1, pump: 0.25, tone: ['drive'], parts: [{ k: 'arp', rate: 4, pat: 'up', oct: 5, timbre: 'pluck', v: -13 }, { k: 'hat8', v: -18 }] },   // KEEP (user favourite)
  theme_v3:  { track: 'theme', semis: 1, pump: 0.12, tone: ['warm'], parts: [{ k: 'arp', rate: 2, pat: 'up', oct: 6, timbre: 'bell', v: -18 }, { k: 'clap', beats: [2], v: -18 }] },
  theme_v4:  { track: 'theme', semis: 2, pump: 0.32, tone: ['drive'], parts: [{ k: 'kick4', v: -11 }, { k: 'openhat', v: -18 }, { k: 'arp', rate: 4, pat: 'updown', oct: 5, timbre: 'saw', v: -15 }] },   // KEEP (user favourite)
  theme_v5:  { track: 'theme', semis: 1, pump: 0.18, tone: ['bright'], parts: [{ k: 'shaker16', v: -19 }, { k: 'clap', beats: [2], v: -17 }] },
  theme_v6:  { track: 'theme', semis: 2, pump: 0.18, tone: ['dark', 'wide'], parts: [{ k: 'sub', v: -16 }, { k: 'arp', rate: 4, pat: 'updown', oct: 6, timbre: 'bell', v: -18 }] },
  theme_v7:  { track: 'theme', semis: 2, pump: 0.20, tone: ['bright'], parts: [{ k: 'hat8', v: -20 }, { k: 'arp', rate: 2, pat: 'up', oct: 5, timbre: 'pluck', v: -16 }] },
  theme_v8:  { track: 'theme', semis: 1, pump: 0.15, tone: ['warm', 'wide'], parts: [{ k: 'shaker16', v: -20 }, { k: 'sub', v: -16 }, { k: 'clap', beats: [2], v: -18 }] },
  theme_v9:  { track: 'theme', semis: 2, pump: 0.22, tone: ['wide'], parts: [{ k: 'openhat', v: -20 }, { k: 'arp', rate: 4, pat: 'random', oct: 6, timbre: 'bell', v: -18 }] },
  theme_v10: { track: 'theme', semis: 1, pump: 0.22, tone: ['bright', 'wide'], parts: [{ k: 'hat16', v: -21 }, { k: 'clap', beats: [2], v: -16 }, { k: 'arp', rate: 2, pat: 'updown', oct: 5, timbre: 'pluck', v: -17 }] },
  theme_v11: { track: 'theme', semis: 2, pump: 0.26, tone: ['warm'], parts: [{ k: 'kick4', v: -13 }, { k: 'shaker16', v: -20 }, { k: 'arp', rate: 4, pat: 'down', oct: 6, timbre: 'bell', v: -18 }] },
  theme_v12: { track: 'theme', semis: 2, pump: 0.28, tone: ['bright', 'drive'], parts: [{ k: 'kick4', v: -12 }, { k: 'hat8', v: -19 }, { k: 'arp', rate: 4, pat: 'up', oct: 5, timbre: 'pluck', v: -15 }] },
  theme_v13: { track: 'theme', semis: 2, pump: 0.32, tone: ['bright', 'wide', 'drive'], parts: [{ k: 'kick4', v: -11 }, { k: 'openhat', v: -18 }, { k: 'arp', rate: 4, pat: 'updown', oct: 5, timbre: 'saw', v: -14 }, { k: 'clap', beats: [2], v: -16 }, { k: 'sub', v: -15 }] },   // the grand finale
};
// level n (1-based) -> variant name. Level 1 (+ the tutorial) = the original theme loop, as on the menu; then one
// slight variation per level. Past the list it wraps (GameAudioBank.TrackFor skips level 1 when wrapping).
const THEME_LEVELS = ['theme_original', ...Object.keys(R)];
function levelMap(maxLevels) { const out = []; for (let n = 1; n <= maxLevels; n++) out.push(THEME_LEVELS[n === 1 ? 0 : 1 + (n - 2) % (THEME_LEVELS.length - 1)]); return out; }
// the hip-hop SOUND EFFECTS (deep knock switch, boom-snap flip, 808-hat coins) stay on these levels - the user liked them;
// the hip-hop music is gone. GameAudio.HipHopPlaying reads LevelTrack.hipHopSfx (set by the bank builder from this list).
const HIPHOP_SFX_LEVELS = [1, 2, 3, 7, 8, 9, 13, 14];

// ------------------------------------------------------------------ dsp helpers
let seed = 99; const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const noise = () => rnd() * 2 - 1;
const hz = midi => 440 * Math.pow(2, (midi - 69) / 12);
const dbToG = d => Math.pow(10, d / 20);
function loadF32(p) { const b = fs.readFileSync(p); return new Float32Array(b.buffer, b.byteOffset, b.length / 4); }
function biquad(type, f0, q, gainDb = 0) {
  const A = Math.pow(10, gainDb / 40), w = TAU * f0 / SR, c = Math.cos(w), s = Math.sin(w), al = s / (2 * q); let b0, b1, b2, a0, a1, a2;
  if (type === 'lp') { b0 = (1 - c) / 2; b1 = 1 - c; b2 = b0; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; }
  else if (type === 'hp') { b0 = (1 + c) / 2; b1 = -(1 + c); b2 = b0; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; }
  else if (type === 'bp') { b0 = al; b1 = 0; b2 = -al; a0 = 1 + al; a1 = -2 * c; a2 = 1 - al; }
  else if (type === 'hs') { const sq = 2 * Math.sqrt(A) * al; b0 = A * ((A + 1) + (A - 1) * c + sq); b1 = -2 * A * ((A - 1) + (A + 1) * c); b2 = A * ((A + 1) + (A - 1) * c - sq); a0 = (A + 1) - (A - 1) * c + sq; a1 = 2 * ((A - 1) - (A + 1) * c); a2 = (A + 1) - (A - 1) * c - sq; }
  else if (type === 'ls') { const sq = 2 * Math.sqrt(A) * al; b0 = A * ((A + 1) - (A - 1) * c + sq); b1 = 2 * A * ((A - 1) - (A + 1) * c); b2 = A * ((A + 1) - (A - 1) * c - sq); a0 = (A + 1) + (A - 1) * c + sq; a1 = -2 * ((A - 1) + (A + 1) * c); a2 = (A + 1) + (A - 1) * c - sq; }
  const k = [b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0];
  return x => { let x1 = 0, x2 = 0, y1 = 0, y2 = 0; for (let i = 0; i < x.length; i++) { const v = x[i]; const y = k[0] * v + k[1] * x1 + k[2] * x2 - k[3] * y1 - k[4] * y2; x2 = x1; x1 = v; y2 = y1; y1 = y; x[i] = y; } return x; };
}
// a filter run twice over a circular buffer (second pass from a warmed state) keeps the loop seamless
function circ(fn, x) { const n = x.length, pre = Math.min(n, SR); const t = new Float32Array(n + pre); t.set(x.subarray(n - pre), 0); t.set(x, pre); fn(t); x.set(t.subarray(pre)); return x; }

// circular windowed-sinc resample (period-preserving): out length Q, reads at j*P/Q, anti-aliased when speeding up
function resampleCirc(x, Q) {
  const P = x.length, r = P / Q, fc = Math.min(1, 1 / r), H = 16, out = new Float32Array(Q);
  for (let j = 0; j < Q; j++) {
    const pos = j * r, i0 = Math.floor(pos), fr = pos - i0; let s = 0, ws = 0;
    for (let t = -H + 1; t <= H; t++) {
      const d = t - fr, w = 0.42 + 0.5 * Math.cos(Math.PI * d / H) + 0.08 * Math.cos(2 * Math.PI * d / H);
      const sinc = d === 0 ? 1 : Math.sin(Math.PI * fc * d) / (Math.PI * fc * d); const k = fc * sinc * w;
      s += x[((i0 + t) % P + P) % P] * k; ws += k;
    }
    out[j] = s / ws;
  }
  return out;
}

// ------------------------------------------------------------------ instruments (mono, return Float32Array)
const buf = s => new Float32Array(Math.ceil(s * SR));
const instruments = {
  kick() { const b = buf(0.32); let p = 0; for (let i = 0; i < b.length; i++) { const t = i / SR, f = 48 + 110 * Math.exp(-t / 0.035); p += TAU * f / SR; b[i] = Math.tanh(1.4 * Math.sin(p) * Math.exp(-t / 0.11)) + (t < 0.004 ? noise() * 0.3 * (1 - t / 0.004) : 0); } return b; },
  e808(midi) { const b = buf(0.7); let p = 0; const f0 = hz(midi); for (let i = 0; i < b.length; i++) { const t = i / SR, f = f0 * (1 + 1.2 * Math.exp(-t / 0.02)); p += TAU * f / SR; b[i] = Math.tanh(1.8 * Math.sin(p)) * Math.exp(-t / 0.28) * Math.min(1, t / 0.002); } const e = b.length; for (let i = 0; i < 400; i++) b[e - 1 - i] *= i / 400; return b; },
  clap() { const b = buf(0.2); for (let i = 0; i < b.length; i++) { const t = i / SR; let e = 0; for (const o of [0, 0.011, 0.022]) if (t >= o) e = Math.max(e, Math.exp(-(t - o) / (o === 0.022 ? 0.06 : 0.008))); b[i] = noise() * e; } return biquad('bp', 1300, 1.1)(b); },
  hat(open) { const b = buf(open ? 0.22 : 0.05); for (let i = 0; i < b.length; i++) { const t = i / SR; b[i] = noise() * Math.exp(-t / (open ? 0.07 : 0.012)) * Math.min(1, t / 0.0008); } return biquad('hp', 7500, 0.8)(b); },
  shaker() { const b = buf(0.07); for (let i = 0; i < b.length; i++) { const t = i / SR; b[i] = noise() * Math.sin(Math.PI * Math.min(1, t / 0.07)) ** 2; } return biquad('bp', 5500, 1.4)(b); },
  sub(midi) { const b = buf(0.22); let p = 0; const f = hz(midi); for (let i = 0; i < b.length; i++) { const t = i / SR; p += TAU * f / SR; b[i] = (Math.sin(p) + 0.35 * Math.sin(2 * p)) * Math.min(1, t / 0.004) * Math.exp(-t / 0.09); } for (let i = 0; i < 300; i++) b[b.length - 1 - i] *= i / 300; return b; },
  note(midi, timbre, len) {
    const b = buf(len + 0.25), f = hz(midi); const ph = new Float64Array(8);
    for (let i = 0; i < b.length; i++) {
      const t = i / SR; let s = 0;
      if (timbre === 'bell') { const I = 1.4 * Math.exp(-t / 0.05); ph[0] += TAU * f / SR; ph[1] += TAU * f * 3.5 / SR; s = Math.sin(ph[0] + I * Math.sin(ph[1])) * Math.exp(-t / 0.22); }
      else { // pluck / saw: harmonics whose brightness decays (filter-envelope feel)
        const nH = timbre === 'saw' ? 7 : 5; const bright = timbre === 'saw' ? 0.09 : 0.05;
        for (let h = 1; h <= nH; h++) { ph[h] += TAU * f * h * (1 + (h > 1 ? 0.0006 * h : 0)) / SR; s += Math.sin(ph[h]) / h * Math.exp(-t / (bright / Math.sqrt(h) + 0.02)); }
        s *= Math.exp(-t / (timbre === 'saw' ? 0.16 : 0.12));
      }
      b[i] = s * Math.min(1, t / 0.002);
    }
    for (let i = 0; i < 600; i++) b[b.length - 1 - i] *= i / 600;
    return b;
  },
};

// ------------------------------------------------------------------ render one variant
function render(name, rec) {
  const T = TRACKS[rec.track];
  const x = loadF32(`${inDir}/${T.file}`);
  const { S, P, C } = T;
  // 1. the seamless loop (same crossfade as bake.mjs: the last beat blends into the bars just before S)
  const L = [new Float32Array(P), new Float32Array(P)];
  for (let i = 0; i < P; i++) for (let c = 0; c < 2; c++) {
    const a = x[2 * (S + i) + c]; if (i < P - C) { L[c][i] = a; continue; }
    const w = (i - (P - C)) / C, g = 0.5 * (1 + Math.cos(Math.PI * w)); L[c][i] = a * g + x[2 * (S + i - P) + c] * (1 - g);
  }
  // loud bars (for gating new parts): per chord-bar RMS of the source loop
  const beatSrc = P / T.beats; const nBars = T.chords.length; const barE = new Float64Array(nBars), barN = new Float64Array(nBars);
  for (let k = 0; k < T.beats; k++) { const bi = barIndex(T, k); for (let i = Math.round(k * beatSrc); i < Math.round((k + 1) * beatSrc); i += 4) { barE[bi] += L[0][i] ** 2 + L[1][i] ** 2; barN[bi]++; } }
  const barDb = Array.from(barE, (e, i) => 10 * Math.log10(e / Math.max(1, barN[i]) + 1e-12)); const loudTh = Math.max(...barDb) - 5;
  const loud = barDb.map(d => d >= loudTh);

  // 2. re-key (resample circularly)
  const r = Math.pow(2, rec.semis / 12), Q = Math.round(P / r);
  const B = rec.semis === 0 ? L.map(a => Float32Array.from(a)) : L.map(a => resampleCirc(a, Q));
  const N = B[0].length, beat = N / T.beats;   // output samples per beat (fractional)

  // 3. tone on the loop
  for (const t of rec.tone) for (let c = 0; c < 2; c++) {
    if (t === 'bright') circ(biquad('hs', 5000, 0.7, 3), B[c]);
    if (t === 'dark') { circ(biquad('lp', 4800, 0.7), B[c]); circ(biquad('ls', 150, 0.7, 2), B[c]); }
    if (t === 'warm') { circ(biquad('lp', 9000, 0.7), B[c]); circ(biquad('ls', 200, 0.7, 1.5), B[c]); }
    if (t === 'drive') for (let i = 0; i < N; i++) B[c][i] = Math.tanh(1.5 * B[c][i]) / 1.5 * 1.25;
  }
  if (rec.tone.includes('wide')) for (let i = 0; i < N; i++) { const m = (B[0][i] + B[1][i]) / 2, s = (B[0][i] - B[1][i]) / 2 * 1.35; B[0][i] = m + s; B[1][i] = m - s; }

  // 4. sidechain pump on the loop (every beat; quick dip, recovers over ~40 % of the beat)
  if (rec.pump > 0) for (let i = 0; i < N; i++) {
    const ph = (i % beat) / SR; const g = 1 - rec.pump * Math.min(1, ph / 0.006) * Math.exp(-ph / (0.16 * beat / SR));
    B[0][i] *= g; B[1][i] *= g;
  }

  // reference loudness of the loop's loud bars (parts are set relative to it)
  const refRms = rmsLoud(B, T, beat, loud);

  // 5. new parts, locked to the grid, gated to loud bars (circular)
  const layer = new Float32Array(N), layerPump = new Float32Array(N);
  const keyShift = rec.semis;
  seed = 1000 + name.length * 31 + rec.semis;
  for (const part of rec.parts) {
    const tmp = new Float32Array(N);
    const place = (snd, beatPos, gain = 1) => { const o = Math.round(beatPos * beat); for (let i = 0; i < snd.length; i++) tmp[(o + i) % N] += snd[i] * gain; };
    for (let k = 0; k < T.beats; k++) {
      const bi = barIndex(T, k), bib = beatInBar(T, k), on = loud[bi];
      const chord = chordPcs(T.chords[bi]); const tones = chord.filter(p => T.penta.includes(p)); if (tones.length === 0) tones.push(T.penta[0]);
      const sw = part.swing ? (part.swing - 0.5) * 2 : 0;   // swing on the off-16ths
      const sixteenth = j => j / 4 + (j % 2 === 1 ? sw * 0.25 : 0);
      switch (part.k) {
        case 'shaker16': for (let j = 0; j < 4; j++) place(instruments.shaker(), k + sixteenth(j), (on ? 1 : 0.35) * (j % 2 ? 0.65 : 1)); break;
        case 'hat8': if (on) { place(instruments.hat(false), k, 0.7); place(instruments.hat(false), k + 0.5, 1); } break;
        case 'hat16': if (on) for (let j = 0; j < 4; j++) place(instruments.hat(false), k + sixteenth(j), j === 0 ? 1 : (j === 2 ? 0.8 : 0.55)); break;
        case 'openhat': if (on) place(instruments.hat(true), k + 0.5, 1); break;
        case 'traphats': if (on) { const roll = bib === 3 && (bi % 2 === 1); const n = roll ? 8 : 2; for (let j = 0; j < n; j++) place(instruments.hat(false), k + j / n, roll ? 0.5 + 0.5 * j / n : (j ? 0.6 : 1)); } break;
        case 'clap': if (on && part.beats.includes(bib)) place(instruments.clap(), k, 1); break;
        case 'kick4': if (on) place(instruments.kick(), k, 1); break;
        case '808': if (on && (bib === 0 || (bib === 2 && rnd() < 0.5))) place(instruments.e808(24 + T.bass + keyShift), k + (bib === 2 ? 0.5 : 0), 1); break;
        case 'sub': if (on) for (let j = 0; j < 2; j++) place(instruments.sub(36 + T.bass + keyShift), k + j * 0.5, j ? 0.7 : 1); break;
        case 'arp': if (on) {
          const steps = part.rate, notes = [];
          const base = 12 * (part.oct + 1);
          const pool = []; for (const o of [0, 12]) for (const p of tones.slice().sort((a, b) => a - b)) pool.push(base + p + o + keyShift);
          for (let j = 0; j < steps; j++) {
            const idx = (k * steps + j);
            let m;
            if (part.pat === 'up') m = pool[idx % pool.length];
            else if (part.pat === 'down') m = pool[pool.length - 1 - (idx % pool.length)];
            else if (part.pat === 'updown') { const per = pool.length * 2 - 2, q = idx % per; m = pool[q < pool.length ? q : per - q]; }
            else m = pool[Math.floor(rnd() * pool.length)];
            notes.push(m);
            place(instruments.note(m, part.timbre, 1 / steps * beat / SR), k + j / steps, (j === 0 ? 1 : 0.8));
          }
        } break;
      }
    }
    // level the part against the loop, then add (drums are not pumped; tonal parts are)
    const pr = rmsLoud([tmp, tmp], T, beat, loud) || 1e-6; const g = refRms * dbToG(part.v) / pr;
    const tonal = part.k === 'arp' || part.k === 'sub';
    for (let i = 0; i < N; i++) (tonal ? layerPump : layer)[i] += tmp[i] * g;
  }
  if (rec.pump > 0) for (let i = 0; i < N; i++) { const ph = (i % beat) / SR; layerPump[i] *= 1 - rec.pump * Math.min(1, ph / 0.006) * Math.exp(-ph / (0.16 * beat / SR)); }

  // 6. mix, loudness-match, soft limit
  const out = [new Float32Array(N), new Float32Array(N)];
  for (let i = 0; i < N; i++) { const l = layer[i] + layerPump[i]; out[0][i] = B[0][i] + l; out[1][i] = B[1][i] + l; }
  const g = dbToG(-11.5) / rmsLoud(out, T, beat, loud);
  let peak = 0;
  for (let c = 0; c < 2; c++) for (let i = 0; i < N; i++) { let v = out[c][i] * g; const a = Math.abs(v), th = 0.8; if (a > th) v = Math.sign(v) * (th + (0.98 - th) * Math.tanh((a - th) / (0.98 - th))); out[c][i] = v; peak = Math.max(peak, Math.abs(v)); }
  writeWav(`${outDir}/${name}.wav`, out);
  // seam check (wrap step vs typical)
  let typ = 0; for (let i = 1; i < N; i += 97) typ += Math.abs(out[0][i] - out[0][i - 1]); typ /= N / 97;
  const entry = T.entryBeats * beat / SR;
  console.log(`${name.padEnd(10)} ${rec.track} ${rec.semis >= 0 ? '+' : ''}${rec.semis} st  ${(N / SR).toFixed(2)} s  bpm ${(T.bpm * r).toFixed(1)}  peak ${(20 * Math.log10(peak)).toFixed(1)} dB  wrap ${Math.abs(out[0][N - 1] - out[0][0]).toFixed(4)} (typ ${typ.toFixed(4)})  entry ${entry.toFixed(3)} s`);
  return { name, track: rec.track, semis: rec.semis, seconds: N / SR, samples: N, bpm: T.bpm * r, entrySeconds: entry };
}
function barIndex(T, k) { const abs = T.beat0 + k; let b = Math.floor((abs - T.down) / 4) - T.barBase; return Math.max(0, Math.min(T.chords.length - 1, b)); }
function beatInBar(T, k) { return (((T.beat0 + k - T.down) % 4) + 4) % 4; }
function rmsLoud(B, T, beat, loud) { let e = 0, n = 0; for (let k = 0; k < T.beats; k++) { if (!loud[barIndex(T, k)]) continue; for (let i = Math.round(k * beat); i < Math.round((k + 1) * beat); i += 3) { e += B[0][i] ** 2 + B[1][i] ** 2; n += 2; } } return Math.sqrt(e / Math.max(1, n)); }
function writeWav(path, ch) {
  const n = ch[0].length, b = Buffer.alloc(44 + n * 4);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 4, 4); b.write('WAVE', 8); b.write('fmt ', 12); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(2, 22);
  b.writeUInt32LE(SR, 24); b.writeUInt32LE(SR * 4, 28); b.writeUInt16LE(4, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 4, 40);
  let o = 44; for (let i = 0; i < n; i++) for (let c = 0; c < 2; c++) { b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(ch[c][i] * 32767 + (rnd() - rnd())))), o); o += 2; }
  fs.writeFileSync(path, b);
}

// ------------------------------------------------------------------ main
const manifest = { levels: levelMap(18), hipHopSfxLevels: HIPHOP_SFX_LEVELS, variants: {} };
const old = fs.existsSync(`${outDir}/../Tools~/music_manifest.json`) ? JSON.parse(fs.readFileSync(`${outDir}/../Tools~/music_manifest.json`, 'utf8')) : null;
if (old && only) manifest.variants = old.variants;
for (const [name, rec] of Object.entries(R)) { if (only && name !== only) continue; manifest.variants[name] = render(name, rec); }
manifest.variants.theme_original = { name: 'theme_original', track: 'theme', semis: 0, entrySeconds: 0 };
fs.writeFileSync(`${outDir}/../Tools~/music_manifest.json`, JSON.stringify(manifest, null, 1));
console.log('levels:', manifest.levels.map((v, i) => (i + 1) + '=' + v).join(' '));
