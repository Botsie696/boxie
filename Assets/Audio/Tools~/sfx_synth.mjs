// Bloop.io 3.12 sound effects - every SFX is synthesised here (no samples), tuned to the notes BOTH level themes share
// (theme = D/A major, hip-hop = E minor, both over an A bass): A + the D major pentatonic D E F# A B. Chords are sus2
// (A B E) - open and modern, never nursery-major. GameAudio also shifts these with each level's music key.
//
//   node sfx_synth.mjs <outDir> [namePrefix]   writes 16-bit mono 44.1 kHz WAVs (peak -1 dBFS) + loudness.json
//
// Design rules (see Assets/Audio/README.md): short, soft attacks (no clicks), energy in 400 Hz - 4 kHz (phone
// speakers), the frequent sounds (switch, coin) are the shortest and quietest, rare moments (portal, unlock) are
// the biggest. Runtime variation (pitch / volume jitter, round-robin, combo steps) lives in GameAudio.cs.
import fs from 'fs';
const SR = 44100;
const TAU = Math.PI * 2;
const out = process.argv[2] || '.';
const only = process.argv[3] || '';   // optional name prefix: render just those sounds (e.g. marimba_)

// ------------------------------------------------------------------ notes (Fs = F#)
const NOTE = { C4: 261.63, D4: 293.66, E4: 329.63, F4: 349.23, G4: 392.0, A4: 440.0, B4: 493.88,
  C5: 523.25, D5: 587.33, E5: 659.25, F5: 698.46, G5: 783.99, A5: 880.0, B5: 987.77,
  C6: 1046.5, D6: 1174.66, E6: 1318.51, G6: 1567.98, A6: 1760.0, C7: 2093.0, E7: 2637.0,
  A3: 220.0, Fs4: 369.99, Fs5: 739.99, Fs6: 1479.98, B6: 1975.53 };

// ------------------------------------------------------------------ helpers
// every voice ends with a raised-cosine fade over its last `frac` (no truncation clicks when a decay is cut short)
function tailFade(b, frac = 0.3) { const n = Math.max(1, Math.round(b.length * frac)); for (let i = 0; i < n; i++) b[b.length - 1 - i] *= 0.5 - 0.5 * Math.cos(Math.PI * i / n); return b; }
let seed = 12345;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const noise = () => rnd() * 2 - 1;
const buf = s => new Float32Array(Math.ceil(s * SR));
const env = (t, a, tau) => t < 0 ? 0 : (t < a ? t / a : Math.exp(-(t - a) / tau));   // linear attack, exp decay
function add(dst, src, at = 0, gain = 1) { const o = Math.round(at * SR); for (let i = 0; i < src.length && o + i < dst.length; i++) dst[o + i] += src[i] * gain; return dst; }

// sine/partials "bell": partials [[ratio, amp, decayScale]], pitch can drop a touch at the start (pluck-ish)
function bell(f, len, o) { return tailFade(bell0(f, len, o)); }
function bell0(f, len, { a = 0.002, tau = 0.25, partials = [[1, 1, 1], [2, 0.25, 0.5], [3, 0.08, 0.35]], drop = 0, dropT = 0.01, vib = 0, vibHz = 5 } = {}) {
  const b = buf(len); const ph = partials.map(() => 0);
  for (let i = 0; i < b.length; i++) {
    const t = i / SR; const fm = f * (1 + drop * Math.exp(-t / dropT)) * (1 + vib * Math.sin(TAU * vibHz * t));
    let s = 0; partials.forEach(([r, amp, ds], k) => { ph[k] += TAU * fm * r / SR; s += Math.sin(ph[k]) * amp * env(t, a, tau * ds); });
    b[i] = s;
  }
  return b;
}
// FM bell (glassy, for diamonds / sparkle)
function fmBell(f, len, o) { return tailFade(fmBell0(f, len, o)); }
function fmBell0(f, len, { ratio = 3.5, index = 2.2, tau = 0.35, itau = 0.08, a = 0.0015 } = {}) {
  const b = buf(len); let pc = 0, pm = 0;
  for (let i = 0; i < b.length; i++) { const t = i / SR; pm += TAU * f * ratio / SR; const I = index * Math.exp(-t / itau); pc += TAU * f / SR; b[i] = Math.sin(pc + I * Math.sin(pm)) * env(t, a, tau); }
  return b;
}
// band-passed noise with a moving centre (state-variable filter): whooshes, crunches
function noiseSweep(len, f0, f1, q, ampFn) { return tailFade(noiseSweep0(len, f0, f1, q, ampFn), 0.15); }
function noiseSweep0(len, f0, f1, q, ampFn) {
  const b = buf(len); let lp = 0, bp = 0;
  for (let i = 0; i < b.length; i++) {
    const t = i / SR, k = t / len; const fc = f0 * Math.pow(f1 / f0, k);
    const F = 2 * Math.sin(Math.PI * Math.min(fc, SR / 6) / SR); const hp = noise() - lp - bp / q; bp += F * hp; lp += F * bp;
    b[i] = bp * ampFn(t, k);
  }
  return b;
}
function lowpass(b, fc) { const a = 1 - Math.exp(-TAU * fc / SR); let y = 0; for (let i = 0; i < b.length; i++) { y += a * (b[i] - y); b[i] = y; } return b; }
function highpass(b, fc) { const a = Math.exp(-TAU * fc / SR); let y = 0, x1 = 0; for (let i = 0; i < b.length; i++) { const x = b[i]; y = a * (y + x - x1); x1 = x; b[i] = y; } return b; }
function softClip(b, drive = 1.2) { for (let i = 0; i < b.length; i++) b[i] = Math.tanh(b[i] * drive) / Math.tanh(drive); return b; }
// small Schroeder reverb (4 combs + 2 allpasses), wet mixed in, used sparingly for "air" on the chimes
function reverb(b, mix = 0.18, room = 0.78, tail = 0.6) {
  const o = new Float32Array(b.length + Math.round(tail * SR)); o.set(b);
  const combs = [1116, 1188, 1277, 1356].map(d => ({ d, buf: new Float32Array(d), i: 0, f: 0 }));
  const aps = [556, 441].map(d => ({ d, buf: new Float32Array(d), i: 0 }));
  const wet = new Float32Array(o.length);
  for (let n = 0; n < o.length; n++) {
    const x = (n < b.length ? b[n] : 0) * 0.25; let s = 0;
    for (const c of combs) { const y = c.buf[c.i]; c.f = y * 0.7 + c.f * 0.3; c.buf[c.i] = x + c.f * room; c.i = (c.i + 1) % c.d; s += y; }
    for (const a of aps) { const y = a.buf[a.i]; const v = s + y * 0.5; a.buf[a.i] = v; a.i = (a.i + 1) % a.d; s = y - v * 0.5; }
    wet[n] = s;
  }
  for (let n = 0; n < o.length; n++) o[n] += wet[n] * mix;
  return o;
}
function fadeEdges(b, inMs = 1, outMs = 12) { const ni = Math.round(inMs / 1000 * SR), no = Math.round(outMs / 1000 * SR); for (let i = 0; i < ni && i < b.length; i++) b[i] *= i / ni; for (let i = 0; i < no && i < b.length; i++) b[b.length - 1 - i] *= i / no; return b; }
function trim(b, thresholdDb = -70) { const th = Math.pow(10, thresholdDb / 20); let e = b.length - 1; while (e > 0 && Math.abs(b[e]) < th) e--; return b.slice(0, Math.min(b.length, e + Math.round(0.01 * SR))); }

// ------------------------------------------------------------------ the sounds
const S = {};

// SIDE SWITCH - the most frequent sound in the game (2-5 a second). A soft rounded "pok": a sine that drops a few
// semitones in the first ms (reads as a light knock, not a beep), a whisper of 2nd harmonic and a 2 ms filtered
// tick for definition on a phone speaker. 70 ms. Four timbre variants (round-robin) + runtime pitch jitter so a
// long run never sounds like a machine gun.
const pok = (f, bright = 0.18, tau = 0.026, drop = 0.35) => {
  const b = bell(f, 0.09, { a: 0.0012, tau, partials: [[1, 1, 1], [2, bright, 0.55], [3.01, bright * 0.25, 0.3]], drop, dropT: 0.006 });
  const tick = highpass(noiseSweep(0.006, 4000, 2500, 0.8, t => Math.exp(-t / 0.0012)), 2000);
  add(b, tick, 0, 0.18);
  return fadeEdges(b, 0.6, 15);
};
S.switch_1 = pok(NOTE.Fs5 * 0.995, 0.16, 0.025, 0.34);
S.switch_2 = pok(NOTE.Fs5 * 1.004, 0.2, 0.027, 0.38);
S.switch_3 = pok(NOTE.Fs5, 0.14, 0.024, 0.30);
S.switch_4 = pok(NOTE.Fs5 * 0.998, 0.22, 0.028, 0.40);
// FLIP (double tap, 180 degrees): the same pok a fourth lower with a tiny airy swish behind it - bigger move, bigger sound
S.flip = (() => {
  const b = buf(0.16); add(b, pok(NOTE.D5, 0.2, 0.03, 0.4)); add(b, pok(NOTE.Fs5, 0.12, 0.022, 0.3), 0.045, 0.55);
  add(b, noiseSweep(0.12, 1500, 5000, 1.5, (t, k) => Math.sin(Math.PI * k) * 0.08));
  return fadeEdges(b, 0.6, 15);
})();

// COIN - a short, dry, slightly metallic "chk" with no melody (the old rising tink chain felt childish): two
// inharmonic partials of a small metal disc on a 3 ms filtered tick and a touch of low-mid body. Three variants;
// GameAudio only adds a little pitch jitter. REWARD (menu reward icons landing) keeps a soft tonal tink on E6.
const chk = f => {
  const b = buf(0.075);
  add(b, bell(f, 0.07, { a: 0.0006, tau: 0.028, partials: [[1, 1, 1], [1.59, 0.6, 0.7], [2.41, 0.25, 0.45]] }), 0, 0.5);
  add(b, highpass(noiseSweep(0.008, 6000, 3500, 0.9, t => Math.exp(-t / 0.0015)), 2500), 0, 0.35);
  add(b, bell(f / 3.1, 0.05, { a: 0.0008, tau: 0.012, partials: [[1, 1, 1]] }), 0, 0.22);
  return fadeEdges(lowpass(b, 9000), 0.4, 12);
};
S.coin_1 = chk(2900); S.coin_2 = chk(3060); S.coin_3 = chk(2780);

// ---- HIP-HOP SET: used instead of switch / flip / coin while a hip-hop level's music plays (GameAudio picks).
// SWITCH = a soft, deep knock that sits inside a boom-bap beat (muted kick / low tom): a sine gliding from an octave up
// down to A2 (110 Hz - the hip-hop's A bass), 2nd + 3rd harmonics so a phone speaker still shows it, a felt-beater tick,
// a little saturation. ~110 ms, quieter than the theme's pok.
const knock = (f, tau, click, drive = 1.3) => {
  const b = buf(0.16); let p = 0;
  for (let i = 0; i < b.length; i++) {
    const t = i / SR, fr = f * (1 + Math.exp(-t / 0.012)); p += TAU * fr / SR;
    b[i] = (Math.sin(p) + 0.75 * Math.sin(2 * p) + 0.4 * Math.sin(3 * p) + 0.12 * Math.sin(4 * p)) * env(t, 0.0015, tau);   // harmonics = what a phone plays
  }
  add(b, lowpass(noiseSweep(0.006, 2500, 900, 0.8, t => Math.exp(-t / 0.0015)), 3000), 0, click);
  return fadeEdges(tailFade(softClip(b, drive), 0.3), 0.5, 15);
};
S.hh_switch_1 = knock(110, 0.042, 0.12);
S.hh_switch_2 = knock(110 * 1.012, 0.038, 0.15);
S.hh_switch_3 = knock(110 * 0.99, 0.046, 0.1);
S.hh_switch_4 = knock(110 * 1.005, 0.04, 0.13, 1.5);
// FLIP = a deeper knock (A1 + harmonics) and a finger snap a 16th later: "boom-snap", a bar of the beat in one move
const snap = () => { const b = buf(0.08); for (let i = 0; i < b.length; i++) { const t = i / SR; b[i] = noise() * Math.exp(-t / 0.012) * Math.min(1, t / 0.0004); } return biquad2(b); };
function biquad2(b) { return lowpass(highpass(b, 1400), 4200); }
S.hh_flip = (() => { const b = buf(0.22); add(b, knock(82.4, 0.06, 0.1, 1.5)); add(b, snap(), 0.055, 0.35); return fadeEdges(b, 0.5, 15); })();
// COIN = a quiet 808-style closed hi-hat (six detuned square waves at the TR-808 hat ratios, high-passed): a row of coins
// becomes a hat run in the beat instead of a sound on top of it. Three variants (tight / mid / a touch looser).
const hat808 = (tau, tone) => {
  const b = buf(0.08); const fr = [205.3, 304.4, 369.6, 522.7, 540.0, 800.0].map(x => x * tone); const ph = fr.map(() => rnd());
  for (let i = 0; i < b.length; i++) {
    const t = i / SR; let s = 0;
    for (let k = 0; k < 6; k++) { ph[k] += fr[k] / SR; s += (ph[k] % 1) < 0.5 ? 1 : -1; }
    b[i] = (s / 6 * 0.7 + noise() * 0.3) * Math.exp(-t / tau) * Math.min(1, t / 0.0005);
  }
  return fadeEdges(tailFade(lowpass(lowpass(highpass(highpass(b, 6000), 6000), 11000), 11000), 0.3), 0.3, 8);   // 6-11 kHz, where an 808 hat lives
};
S.hh_coin_1 = hat808(0.016, 1.0);
S.hh_coin_2 = hat808(0.022, 1.04);
S.hh_coin_3 = hat808(0.03, 0.97);
S.reward = fadeEdges(bell(NOTE.E6, 0.22, { a: 0.0015, tau: 0.06, partials: [[1, 1, 1], [2.0, 0.22, 0.6], [3.0, 0.05, 0.4], [4.2, 0.03, 0.25]] }), 0.6, 20);

// CLOSE-CALL STREAK - a soft marimba note per close call (the "stack the perfect block" sound), walking UP the shared
// pentatonic with the streak (A4 B4 D5 E5 F#5 A5 B5 D6 E6 F#6 A6: rising = momentum; these notes fit every level's
// music). A broken streak starts again at marimba_0. Each note is its own short render (no pitch-shifting, so every
// note keeps the same woody timbre and decay feel).
// Marimba model: a tuned bar (partials 1 : 3.93 : 9.2, the overtones die fast, the fundamental rings), a resonator tube
// that thickens the fundamental, a soft yarn mallet (rounded 2 ms attack + a tiny woody knock). Short by nature
// (~0.6 s low, ~0.4 s high), so the 11 notes cost little: they import as ADPCM (see GameAudioBankBuilder).
function marimba(f) {
  const tau1 = 0.2 * Math.sqrt(440 / f);            // low bars ring longer
  const b = buf(tau1 * 3 + 0.05);
  const P = [[1, 1, tau1], [3.93, 0.26, 0.055], [9.2, 0.06, 0.018], [2, 0.05, tau1 * 0.4]];   // last = resonator body
  const ph = new Float64Array(P.length);
  for (let i = 0; i < b.length; i++) {
    const t = i / SR; let s = 0;
    const atk = t < 0.002 ? 0.5 - 0.5 * Math.cos(Math.PI * t / 0.002) : 1;
    for (let k = 0; k < P.length; k++) {
      const [r, amp, tau] = P[k]; const fn = f * r; if (fn > 12000) continue;
      ph[k] += TAU * fn / SR; s += Math.sin(ph[k]) * amp * Math.exp(-t / tau);
    }
    b[i] = s * atk;
  }
  // mallet knock: a few ms of low-passed noise (own seed, so the shared sequence below stays untouched)
  let ms = 777 + Math.round(f); const mr = () => { ms = (ms * 1664525 + 1013904223) >>> 0; return ms / 2147483648 - 1; };
  const kn = buf(0.008); for (let i = 0; i < kn.length; i++) kn[i] = mr() * Math.exp(-i / SR / 0.0015);
  add(b, lowpass(kn, 2200), 0, 0.10);
  return fadeEdges(tailFade(trim(reverb(tailFade(b, 0.35), 0.1, 0.7, 0.15), -55), 0.25), 0.3, 25);
}
['A4', 'B4', 'D5', 'E5', 'Fs5', 'A5', 'B5', 'D6', 'E6', 'Fs6', 'A6'].forEach((nm, i) => { S['marimba_' + i] = marimba(NOTE[nm]); });
for (let i = 0; i < 11 * Math.ceil(0.012 * SR); i++) rnd();   // the old piano drew these: keeps every later SFX identical on a full re-render

// CLOSE CALL (diamond) - glassy two-note sparkle G6 -> C7 with a little air, layered quietly over the marimba note.
S.close_call = (() => {
  const b = buf(0.45);
  add(b, fmBell(NOTE.E6 / 2, 0.4, { ratio: 2, index: 1.2, tau: 0.12, itau: 0.03 }), 0, 0.35);
  add(b, fmBell(NOTE.E6, 0.4, { ratio: 3.5, index: 1.6, tau: 0.1, itau: 0.03 }), 0, 0.5);
  add(b, fmBell(NOTE.A6, 0.4, { ratio: 3.5, index: 1.6, tau: 0.16, itau: 0.04 }), 0.055, 0.55);
  return fadeEdges(trim(reverb(b, 0.22, 0.72, 0.35)), 0.5, 30);
})();

// DEATH - the cube pops: a soft low thump, a short crunchy shatter, a few tiny glass shards, and a gentle falling
// "bwoom" (G4 -> C4). Reads as "oops", never as a buzzer; ~0.8 s.
S.death = (() => {
  const b = buf(0.95);
  // thump (with harmonics so a phone speaker still shows it)
  const th = buf(0.3); let p = 0; for (let i = 0; i < th.length; i++) { const t = i / SR; const f = 55 + 120 * Math.exp(-t / 0.03); p += TAU * f / SR; th[i] = (Math.sin(p) + 0.35 * Math.sin(2 * p) + 0.15 * Math.sin(3 * p)) * env(t, 0.002, 0.07); }
  add(b, tailFade(th), 0, 0.9);
  // crunch
  add(b, noiseSweep(0.22, 2200, 500, 1.2, t => env(t, 0.001, 0.045)), 0, 0.55);
  // shards
  for (let k = 0; k < 6; k++) { const f = 2200 + rnd() * 2600; add(b, bell(f, 0.06, { a: 0.0008, tau: 0.012 + rnd() * 0.01, partials: [[1, 1, 1], [2.4, 0.3, 0.5]] }), 0.012 + rnd() * 0.12, 0.09 + rnd() * 0.06); }
  // falling tone: soft triangle-ish (odd harmonics, quickly rolled off)
  const fall = buf(0.75); p = 0; for (let i = 0; i < fall.length; i++) { const t = i / SR; const f = NOTE.E4 * Math.pow(NOTE.A3 / NOTE.E4, Math.min(1, t / 0.32)); p += TAU * f / SR; fall[i] = (Math.sin(p) + Math.sin(3 * p) / 9 + Math.sin(5 * p) / 25) * env(t, 0.02, 0.22); }
  add(b, tailFade(lowpass(fall, 1800)), 0.05, 0.42);
  return fadeEdges(trim(reverb(softClip(b, 1.1), 0.12, 0.7, 0.4)), 0.5, 40);
})();

// PORTAL / NEW LEVEL - an airy rising whoosh into a bright C major bloom (C5 E5 G5 C6 E6, quick strum). Rare, so
// it is the "proud" sound of a run, still soft-edged. ~2 s.
S.portal = (() => {
  const b = buf(2.0);
  add(b, noiseSweep(0.75, 300, 5000, 1.8, (t, k) => Math.pow(Math.sin(Math.PI * Math.min(1, k * 1.15)), 2) * 0.35), 0);
  [NOTE.A4, NOTE.E5, NOTE.A5, NOTE.B5, NOTE.E6].forEach((f, i) => add(b, bell(f, 1.5, { a: 0.004, tau: 0.5, partials: [[1, 1, 1], [2, 0.3, 0.5], [3, 0.08, 0.3]] }), 0.5 + i * 0.035, 0.22));
  add(b, fmBell(NOTE.A6, 1.0, { ratio: 3.5, index: 1.2, tau: 0.3, itau: 0.05 }), 0.62, 0.12);
  return fadeEdges(trim(reverb(b, 0.25, 0.8, 0.8)), 1, 60);
})();

// POWER-UP pickup - quick rising arpeggio C5 E5 G5 C6 E6 (40 ms steps) with a soft sweep under it. ~0.8 s.
S.power_up = (() => {
  const b = buf(0.9);
  [NOTE.A4, NOTE.E5, NOTE.A5, NOTE.B5, NOTE.E6].forEach((f, i) => add(b, bell(f, 0.5, { a: 0.002, tau: 0.13, drop: 0.08, dropT: 0.01 }), i * 0.04, 0.3));
  add(b, noiseSweep(0.3, 600, 4000, 1.5, (t, k) => Math.sin(Math.PI * k) * 0.12));
  return fadeEdges(trim(reverb(b, 0.2, 0.72, 0.4)), 0.5, 30);
})();
// POWER-UP over (control handed back) - soft falling G5 -> C5, ~0.45 s
S.power_end = (() => { const b = buf(0.6); add(b, bell(NOTE.E5, 0.4, { tau: 0.1 }), 0, 0.45); add(b, bell(NOTE.A4, 0.5, { tau: 0.16 }), 0.09, 0.5); return fadeEdges(trim(reverb(b, 0.15, 0.7, 0.3)), 0.5, 30); })();
// SHIELD SAVED - a warm "bwong" (E4 with slow vibrato + octave) and a glassy ping: saved, not punished. ~0.7 s
S.shield = (() => {
  const b = buf(0.8);
  add(b, bell(NOTE.E4, 0.7, { a: 0.003, tau: 0.22, partials: [[1, 1, 1], [2, 0.5, 0.7], [3, 0.2, 0.5], [4, 0.1, 0.4]], vib: 0.012, vibHz: 6, drop: 0.12, dropT: 0.02 }), 0, 0.5);
  add(b, fmBell(NOTE.E6, 0.5, { ratio: 3.5, index: 1.3, tau: 0.14, itau: 0.03 }), 0.01, 0.25);
  return fadeEdges(trim(reverb(lowpass(b, 6000), 0.18, 0.75, 0.4)), 0.5, 30);
})();

// 3.12 TWIST (a leg starts to rotate) - a low, soft rising whoosh. Impact when it settles - a soft muted thud.
S.twist = fadeEdges(lowpass(noiseSweep(0.55, 180, 1100, 2.2, (t, k) => Math.pow(Math.sin(Math.PI * k), 1.5) * 0.5), 2200), 2, 30);
S.twist_impact = (() => {
  const b = buf(0.3); let p = 0; for (let i = 0; i < b.length; i++) { const t = i / SR; const f = 70 + 90 * Math.exp(-t / 0.02); p += TAU * f / SR; b[i] = (Math.sin(p) + 0.4 * Math.sin(2 * p) + 0.2 * Math.sin(3 * p)) * env(t, 0.002, 0.05); }
  add(b, noiseSweep(0.12, 900, 300, 1, t => env(t, 0.001, 0.025)), 0, 0.35);
  return fadeEdges(softClip(b, 1.1), 0.5, 20);
})();

// COUNTDOWN 3-2-1 - a soft wood-block tick (E5 so the three ticks + GO make a tiny phrase) and GO (C6 + G6 bell)
S.tick = fadeEdges(bell(NOTE.E5, 0.12, { a: 0.001, tau: 0.03, partials: [[1, 1, 1], [2.76, 0.25, 0.4], [5.4, 0.08, 0.2]], drop: 0.2, dropT: 0.004 }), 0.5, 15);
S.go = (() => { const b = buf(0.6); add(b, bell(NOTE.A5, 0.5, { tau: 0.16 }), 0, 0.5); add(b, bell(NOTE.E6, 0.5, { tau: 0.14 }), 0.012, 0.3); return fadeEdges(trim(reverb(b, 0.18, 0.7, 0.3)), 0.5, 30); })();

// REVIVE - offer appears: soft question-like E5 -> A5. Accepted: shimmering rise into C E G.
S.revive_offer = (() => { const b = buf(0.6); add(b, bell(NOTE.E5, 0.4, { tau: 0.12 }), 0, 0.4); add(b, bell(NOTE.A5, 0.45, { tau: 0.18 }), 0.1, 0.42); return fadeEdges(trim(reverb(b, 0.2, 0.72, 0.4)), 0.5, 30); })();
S.revive = (() => {
  const b = buf(1.3);
  add(b, noiseSweep(0.5, 500, 6000, 1.6, (t, k) => Math.sin(Math.PI * k) * 0.18));
  [NOTE.A4, NOTE.E5, NOTE.A5, NOTE.B5].forEach((f, i) => add(b, bell(f, 0.9, { a: 0.004, tau: 0.3 }), 0.25 + i * 0.05, 0.25));
  return fadeEdges(trim(reverb(b, 0.24, 0.78, 0.6)), 1, 50);
})();

// UI - tap: a tiny soft "tup" (30 ms; everything in the menus). PLAY: a pluck + short rising swish (the run begins).
S.ui_tap = fadeEdges(bell(NOTE.D6, 0.05, { a: 0.0008, tau: 0.012, partials: [[1, 1, 1], [2, 0.15, 0.5]], drop: 0.25, dropT: 0.003 }), 0.4, 10);
S.ui_play = (() => {
  const b = buf(0.8);
  add(b, noiseSweep(0.35, 400, 4500, 1.6, (t, k) => Math.sin(Math.PI * k) * 0.22));
  add(b, bell(NOTE.E5, 0.5, { tau: 0.12, drop: 0.1, dropT: 0.008 }), 0.0, 0.35);
  add(b, bell(NOTE.A5, 0.6, { tau: 0.18, drop: 0.1, dropT: 0.008 }), 0.07, 0.4);
  return fadeEdges(trim(reverb(b, 0.18, 0.72, 0.4)), 0.5, 30);
})();

// NEW LEVEL UNLOCKED (menu) - the lock cracks (tiny glass), then a rising C major 9 arpeggio blooms (C E G B D). ~2.2 s
S.unlock = (() => {
  const b = buf(2.3);
  add(b, noiseSweep(0.12, 3000, 1200, 1.3, t => env(t, 0.001, 0.03)), 0, 0.3);
  for (let k = 0; k < 5; k++) add(b, bell(2600 + rnd() * 2400, 0.06, { a: 0.0008, tau: 0.015, partials: [[1, 1, 1]] }), rnd() * 0.08, 0.07);
  [NOTE.A4, NOTE.E5, NOTE.A5, NOTE.B5, NOTE.E6, NOTE.Fs6].forEach((f, i) => add(b, bell(f, 1.6, { a: 0.003, tau: 0.45, partials: [[1, 1, 1], [2, 0.25, 0.5], [3, 0.07, 0.3]] }), 0.18 + i * 0.075, 0.2));
  add(b, fmBell(NOTE.A6, 1.2, { ratio: 3.5, index: 1.0, tau: 0.35, itau: 0.06 }), 0.65, 0.1);
  return fadeEdges(trim(reverb(b, 0.28, 0.82, 0.9)), 0.5, 60);
})();

// CHALLENGE COMPLETE - a bright little "ta-daa": G5 C6 then C6+E6+G6 together. ~1.3 s
S.challenge = (() => {
  const b = buf(1.4);
  add(b, bell(NOTE.E5, 0.3, { tau: 0.08, drop: 0.05 }), 0, 0.3);
  add(b, bell(NOTE.A5, 0.3, { tau: 0.08, drop: 0.05 }), 0.1, 0.3);
  [NOTE.A5, NOTE.B5, NOTE.E6].forEach((f, i) => add(b, bell(f, 1.1, { a: 0.003, tau: 0.35 }), 0.22 + i * 0.012, 0.22));
  add(b, fmBell(NOTE.A6, 0.8, { ratio: 3.5, index: 1.2, tau: 0.22, itau: 0.04 }), 0.24, 0.1);
  return fadeEdges(trim(reverb(b, 0.24, 0.78, 0.7)), 0.5, 50);
})();

// SHOP - buy: a few coins tumble (descending tinks) into a soft "ka-ching" chord. equip: snap + pluck. deny: two
// soft low bumps (a "nope" you can live with, not a buzzer).
S.buy = (() => {
  const b = buf(1.0);
  [NOTE.B6, NOTE.A6, NOTE.Fs6, NOTE.E6, NOTE.D6, NOTE.B5].forEach((f, i) => add(b, bell(f, 0.2, { a: 0.001, tau: 0.04, partials: [[1, 1, 1], [2, 0.2, 0.5]] }), i * 0.035, 0.16));
  [NOTE.A5, NOTE.B5, NOTE.E6].forEach(f => add(b, bell(f, 0.7, { tau: 0.22 }), 0.24, 0.2));
  return fadeEdges(trim(reverb(b, 0.2, 0.75, 0.5)), 0.5, 40);
})();
S.equip = (() => { const b = buf(0.35); add(b, pok(NOTE.A4, 0.3, 0.03, 0.4), 0, 0.7); add(b, bell(NOTE.E5, 0.3, { tau: 0.08 }), 0.05, 0.35); return fadeEdges(trim(b), 0.5, 20); })();
S.deny = (() => {
  const b = buf(0.32);
  const bump = () => { const x = buf(0.12); let p = 0; for (let i = 0; i < x.length; i++) { const t = i / SR; p += TAU * NOTE.E4 * (1 - 0.06 * t / 0.12) / SR; x[i] = (Math.sin(p) + 0.3 * Math.sin(2 * p) + 0.12 * Math.sin(3 * p)) * env(t, 0.004, 0.035); } return x; };
  add(b, bump(), 0, 0.6); add(b, bump(), 0.13, 0.5);
  return fadeEdges(lowpass(b, 2500), 0.5, 20);
})();

// ------------------------------------------------------------------ SPECIAL MODES (GameAudio.Modes.cs)
// So a player hears that a special stretch has begun without having to look: a stinger as it starts, a quiet bed while it
// lasts (a seamless loop GameAudio crossfades in and out), and the music itself shifts live on the decks (up a semitone
// on boost legs / fast mode, down and muffled in slow motion). Obstacle legs keep their own sounds.
//   boost  (zig-zag boost legs, camera zooms out)   ZOOM in, wind rush bed, falling whoosh out
//   fast   (autopilot: power diamond / bought boost) engine + turbine bed (spooled up and down live; power_up/end exist)
//   slow   (slow-motion legs)                        tape-stop dive in, slow heartbeat + dark drone bed, spin-up out
//   side   (one-side zone: every tap on one side)    double sonar ping in, open-fifth shimmer bed (both panned to that side)
// Loops: rendered past their length and the extra crossfaded into the start. 'power' for noise (uncorrelated), 'linear'
// for beds built from whole cycles of the loop length (the tail IS the head, so gains must sum to 1).
function loopify(b, L, curve = 'power') {
  const n = Math.round(L * SR), x = b.length - n; const o = b.slice(0, n);
  for (let i = 0; i < x; i++) {
    const k = i / x; const gi = curve === 'linear' ? k : Math.sin(k * Math.PI / 2), go = curve === 'linear' ? 1 - k : Math.cos(k * Math.PI / 2);
    o[i] = b[i] * gi + b[n + i] * go;
  }
  return o;
}
// a soft low punch with the harmonics a phone speaker can play (f falls from f0 + df to f0)
function punch(len, f0, df, dropT, tau, h2 = 0.5, h3 = 0.25) {
  const b = buf(len); let p = 0;
  for (let i = 0; i < b.length; i++) { const t = i / SR; p += TAU * (f0 + df * Math.exp(-t / dropT)) / SR; b[i] = (Math.sin(p) + h2 * Math.sin(2 * p) + h3 * Math.sin(3 * p) + 0.12 * Math.sin(4 * p)) * env(t, 0.003, tau); }
  return tailFade(b);
}
// a tone gliding from f0 to f1 (glide(t) 0..1), a few soft harmonics, own envelope
function glideTone(len, f0, f1, glide, a, tau, harm = [1, 0.45, 0.25, 0.12]) {
  const b = buf(len); let p = 0;
  for (let i = 0; i < b.length; i++) { const t = i / SR; p += TAU * f0 * Math.pow(f1 / f0, glide(t)) / SR; let s = 0; harm.forEach((h, k) => { s += h * Math.sin((k + 1) * p); }); b[i] = s * env(t, a, tau); }
  return tailFade(b);
}

// BOOST IN - "zoom": the rush of air past (noise band sweeping up, swelling, streaming away), the engine note jumping a
// gear (A3 -> E5, fast then easing) and a soft kick-off punch. ~0.9 s.
S.mode_boost_in = (() => {
  const b = buf(1.0);
  add(b, noiseSweep(0.9, 250, 7000, 2.2, (t, k) => Math.pow(Math.sin(Math.PI * Math.min(1, k * 1.6)), 2) * Math.exp(-Math.max(0, t - 0.32) / 0.25) * 0.7));
  add(b, lowpass(glideTone(0.6, NOTE.A3, NOTE.E5, t => 1 - Math.exp(-t / 0.12), 0.03, 0.16), 3500), 0.02, 0.32);
  add(b, punch(0.2, 70, 110, 0.02, 0.05), 0, 0.5);
  return fadeEdges(trim(reverb(b, 0.12, 0.7, 0.3)), 1, 40);
})();
// BOOST OUT - the air dropping away: a falling whoosh and the gear note sliding back down (E5 -> A3). ~0.5 s.
S.mode_boost_out = (() => {
  const b = buf(0.6);
  add(b, noiseSweep(0.5, 5000, 350, 1.8, (t, k) => Math.pow(Math.sin(Math.PI * Math.min(1, k * 2.5 + 0.05)), 1.5) * Math.exp(-t / 0.22) * 0.6));
  add(b, lowpass(glideTone(0.4, NOTE.E5, NOTE.A3, t => 1 - Math.exp(-t / 0.1), 0.005, 0.1, [1, 0.35, 0.15]), 3000), 0, 0.22);
  return fadeEdges(trim(reverb(b, 0.1, 0.7, 0.25)), 0.5, 30);
})();
// BOOST BED - wind rushing past: two noise bands whose centres and level drift in gusts (cycles that fit the loop). 3 s.
S.mode_boost_loop = (() => {
  const L = 3.0, b = buf(L + 0.4); let lp1 = 0, bp1 = 0, lp2 = 0, bp2 = 0;
  for (let i = 0; i < b.length; i++) {
    const t = i / SR, u = TAU * t / L;
    const f1 = 900 * Math.pow(2, 0.6 * Math.sin(u + 0.3) + 0.25 * Math.sin(3 * u + 1.1)), f2 = 3200 * Math.pow(2, 0.4 * Math.sin(2 * u + 2.0));
    const F1 = 2 * Math.sin(Math.PI * f1 / SR), F2 = 2 * Math.sin(Math.PI * f2 / SR);
    let h = noise() - lp1 - bp1 / 1.6; bp1 += F1 * h; lp1 += F1 * bp1;
    h = noise() - lp2 - bp2 / 2.5; bp2 += F2 * h; lp2 += F2 * bp2;
    b[i] = (bp1 * 0.8 + bp2 * 0.35) * (0.75 + 0.25 * Math.sin(2 * u + 0.7) * Math.sin(u));
  }
  return loopify(b, L, 'power');
})();
// FAST BED (autopilot) - an engine: a buzzy A1 body (harmonics up to ~900 Hz carry it on a phone), its fifth, a soft 6 Hz
// flutter, a turbine whine on A5 breathing once per loop, low rumble. Whole cycles in 2 s (55, 82.5, 880 Hz, 6 Hz).
S.mode_fast_loop = (() => {
  const L = 2.0, b = buf(L + 0.3); let p = 0, q = 0, w = 0, lp = 0;
  for (let i = 0; i < b.length; i++) {
    const t = i / SR, u = TAU * t / L, fl = 1 + 0.004 * Math.sin(TAU * 6 * t);
    p += TAU * 55 * fl / SR; q += TAU * 82.5 * fl / SR; w += TAU * 880 * (1 + 0.003 * Math.sin(u)) / SR;
    let s = 0; for (let h = 1; h <= 16; h++) s += Math.sin(h * p) / h * (h >= 3 ? 1 : 0.5);
    let s2 = 0; for (let h = 1; h <= 10; h++) s2 += Math.sin(h * q) / h;
    lp += 0.02 * (noise() - lp);
    b[i] = s * 0.35 + s2 * 0.15 + Math.sin(w) * 0.06 * (0.6 + 0.4 * Math.sin(u)) + lp * 1.5;
  }
  return loopify(lowpass(lowpass(b, 2400), 2400), L, 'linear');
})();
// SLOW IN - time sinking: a tape-stop dive (A4 falling two octaves, slowing as it goes), the air going thick (falling
// whoosh) and a deep soft boom, in a long dark tail. ~1.5 s.
S.mode_slow_in = (() => {
  const b = buf(1.6);
  add(b, lowpass(glideTone(1.2, NOTE.A4, NOTE.A4 / 4, t => Math.min(1, Math.pow(t / 0.9, 0.7)), 0.01, 0.45, [1, 0.5, 0.3, 0.15]), 2500), 0, 0.4);
  add(b, noiseSweep(1.0, 4500, 250, 1.6, (t, k) => Math.sin(Math.PI * Math.min(1, k * 1.4)) * Math.exp(-t / 0.5) * 0.45));
  add(b, punch(0.8, 45, 60, 0.06, 0.22, 0.6, 0.35), 0.02, 0.55);
  return fadeEdges(trim(reverb(b, 0.25, 0.82, 0.8)), 1, 60);
})();
// SLOW OUT - time snapping back: a tape spin-up (A2 -> A4, accelerating), a rising whoosh, a small A5 "back" chime. ~0.7 s.
S.mode_slow_out = (() => {
  const b = buf(0.8);
  add(b, lowpass(glideTone(0.45, NOTE.A3 / 2, NOTE.A3 * 2, t => Math.min(1, Math.pow(t / 0.3, 1.6)), 0.02, 0.14, [1, 0.5, 0.25]), 3000), 0, 0.35);
  add(b, noiseSweep(0.45, 300, 5500, 1.8, (t, k) => Math.pow(Math.sin(Math.PI * k), 2) * 0.4));
  add(b, bell(NOTE.A5, 0.4, { a: 0.003, tau: 0.12 }), 0.3, 0.12);
  return fadeEdges(trim(reverb(b, 0.15, 0.72, 0.35)), 0.5, 30);
})();
// SLOW BED - a slow heartbeat (50 bpm, lub-dub every 1.2 s, deep knocks with phone-speaker harmonics) over a dark breathing
// drone (A2 + E3 as 110 / 165 Hz: whole cycles in the 2.4 s loop). The beats sit clear of the crossfade at the loop point.
S.mode_slow_loop = (() => {
  const L = 2.4, b = buf(L + 0.3);
  const beat = (gain, f) => lowpass(punch(0.35, f, f * 0.6, 0.015, 0.07, 0.7, 0.4), 1200).map(v => v * gain);
  for (const at of [0.4, 1.6]) { add(b, beat(1, 62), at); add(b, beat(0.6, 58), at + 0.27); }
  for (let i = 0; i < b.length; i++) {
    const t = i / SR, u = TAU * t / L, p = TAU * 110 * t, q = TAU * 165 * t;
    b[i] += (Math.sin(p) + 0.3 * Math.sin(2 * p) + 0.6 * Math.sin(q) + 0.2 * Math.sin(2 * q)) * 0.08 * (0.7 + 0.3 * Math.sin(u));
  }
  return loopify(lowpass(b, 1800), L, 'linear');
})();
// SIDE IN - "this side": a soft double sonar ping (E5 then A5) with a little swish; GameAudio pans it to the tap side. ~0.6 s.
S.mode_side_in = (() => {
  const b = buf(0.7);
  add(b, fmBell(NOTE.E5, 0.5, { ratio: 2, index: 0.8, tau: 0.14, itau: 0.03 }), 0, 0.4);
  add(b, fmBell(NOTE.A5, 0.55, { ratio: 2, index: 0.9, tau: 0.18, itau: 0.03 }), 0.11, 0.45);
  add(b, noiseSweep(0.18, 1200, 4500, 1.5, (t, k) => Math.sin(Math.PI * k) * 0.1));
  return fadeEdges(trim(reverb(b, 0.2, 0.75, 0.4)), 0.5, 30);
})();
// SIDE BED - an open-fifth shimmer (A4 E5 A5, each with a partner 0.25 Hz up for a slow chorus; every partial whole
// cycles in 4 s), each swelling on its own slow cycle. A fifth over the A bass sits under every chord of the theme. Panned.
S.mode_side_loop = (() => {
  const L = 4.0, b = buf(L + 0.5), P = [[NOTE.A4, 1], [NOTE.E5, 0.7], [NOTE.A5, 0.35]];
  for (let i = 0; i < b.length; i++) {
    const t = i / SR, u = TAU * t / L; let s = 0;
    P.forEach(([f, a], k) => { s += a * (Math.sin(TAU * f * t) + Math.sin(TAU * (f + 0.25) * t + k)) * (0.65 + 0.35 * Math.sin(u * (k + 1) + k * 1.7)); });
    b[i] = s;
  }
  return loopify(lowpass(b, 5000), L, 'linear');
})();

// LAST DEATH PASSED (regular levels, LastDeathMarker) - the runner gets past the leg it died on last time: a rising whoosh
// into a low punch and a bright A sus2 burst (A5 B5 E6 + an A6 sparkle) - "revenge", bigger than a close call, smaller than
// a portal. ~1.1 s.
S.last_death = (() => {
  const b = buf(1.3);
  add(b, noiseSweep(0.32, 500, 6000, 1.6, (t, k) => Math.pow(k, 1.6) * 0.5));
  add(b, punch(0.5, 70, 90, 0.03, 0.12, 0.6, 0.35), 0.3, 0.55);
  [NOTE.A5, NOTE.B5, NOTE.E6].forEach((f, i) => add(b, bell(f, 0.9, { a: 0.002, tau: 0.28, drop: 0.04 }), 0.3 + i * 0.018, 0.24));
  add(b, fmBell(NOTE.A6, 0.7, { ratio: 3.5, index: 1.3, tau: 0.2, itau: 0.04 }), 0.34, 0.12);
  return fadeEdges(trim(reverb(b, 0.22, 0.78, 0.6)), 0.5, 40);
})();
// LAST DEATH VOICE - "Not this time!": Windows' offline David voice (voice_not_this_time_source.wav, rendered by SAPI)
// turned into an arcade announcer: 3 semitones down (resampled - deeper and a touch slower), a second copy 2 % higher 14 ms
// later to thicken it, phone-speaker band (150 Hz - 6 kHz), warm saturation and a short room.
S.last_death_voice = (() => {
  const src = `${out}/../Tools~/voice_not_this_time_source.wav`;
  if (!fs.existsSync(src)) return null;
  const B = fs.readFileSync(src); let o = 12, data = null, rate = SR;
  while (o + 8 <= B.length) { const id = B.toString('ascii', o, o + 4), n = B.readUInt32LE(o + 4); if (id === 'fmt ') rate = B.readUInt32LE(o + 12); if (id === 'data') { data = B.subarray(o + 8, o + 8 + n); break; } o += 8 + n + (n & 1); }
  const x = new Float32Array(data.length >> 1); for (let i = 0; i < x.length; i++) x[i] = data.readInt16LE(i * 2) / 32768;
  const shift = (r) => { const step = (rate / SR) * r, n = Math.floor(x.length / step), y = new Float32Array(n); for (let i = 0; i < n; i++) { const p = i * step, k = Math.floor(p), f = p - k; y[i] = (x[k] || 0) * (1 - f) + (x[k + 1] || 0) * f; } return y; };
  const lo = Math.pow(2, -3 / 12), main = shift(lo), dbl = shift(lo * 1.02);
  const b = buf(main.length / SR + 0.6);
  add(b, main, 0.02, 1); add(b, dbl, 0.034, 0.45);
  return fadeEdges(trim(reverb(softClip(lowpass(highpass(b, 150), 6000), 1.6), 0.14, 0.7, 0.35)), 2, 40);
})();

// ------------------------------------------------------------------ write
function writeWav(path, b) {
  let pk = 0; for (const v of b) pk = Math.max(pk, Math.abs(v)); const g = Math.pow(10, -1 / 20) / (pk || 1);
  const n = b.length, B = Buffer.alloc(44 + n * 2);
  B.write('RIFF', 0); B.writeUInt32LE(36 + n * 2, 4); B.write('WAVE', 8); B.write('fmt ', 12); B.writeUInt32LE(16, 16); B.writeUInt16LE(1, 20); B.writeUInt16LE(1, 22);
  B.writeUInt32LE(SR, 24); B.writeUInt32LE(SR * 2, 28); B.writeUInt16LE(2, 32); B.writeUInt16LE(16, 34); B.write('data', 36); B.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) B.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(b[i] * g * 32767))), 44 + i * 2);
  fs.writeFileSync(path, B);
  // loudness proxy: loudest 50 ms RMS after normalising (dBFS), with a crude speaker weighting (HP 300 Hz)
  const w = highpass(Float32Array.from(b, v => v * g), 300); const win = Math.round(0.05 * SR); let best = 0;
  for (let s = 0; s + win <= w.length || s === 0; s += Math.round(win / 4)) { let a = 0, c = 0; for (let i = s; i < Math.min(w.length, s + win); i++) { a += w[i] * w[i]; c++; } best = Math.max(best, a / Math.max(1, c)); if (s + win > w.length) break; }
  return { seconds: +(n / SR).toFixed(3), loud50: +(10 * Math.log10(best + 1e-12)).toFixed(1) };
}
const lpath = `${out}/../Tools~/loudness.json`;
const report = only && fs.existsSync(lpath) ? JSON.parse(fs.readFileSync(lpath, 'utf8')) : {};
for (const [k, b] of Object.entries(S)) if (k.startsWith(only)) report[k] = writeWav(`${out}/${k}.wav`, b);
fs.writeFileSync(lpath, JSON.stringify(report, null, 1));
console.log(report);
