# Bloop.io audio (menu + 3.12)

One player, `GameAudio` (Audio/Scripts), created by itself when **MainUi** or **MainScene prop camera 3.12** loads and kept
across scene loads, so the music never restarts between the menu and a run. Older scenes stay silent (every call is a
no-op without the instance). All levels and per-sound settings live in **Resources/Audio/GameAudioBank.asset**: select it
and tweak in the inspector; that is the place to make anything quieter or louder.

## Music: every level has its own track, all the main theme
* One theme: `Tools~/menu_game_theme_source.mp3` (121 s, 90 BPM half-time, D/A major). The hip-hop music was removed
  (2026-11-29); `Tools~/hiphop_source.mp3` and its `TRACKS` entry in remix.mjs stay only for reference, nothing renders it.
* **Level map** (`R` + `levelMap` in `Tools~/remix.mjs`, level order = recipe order): level 1 (+ tutorial) = the original
  theme loop (as on the menu), levels 2-14 = `theme_v1`..`theme_v13`, each a SLIGHT variation. All but level 2 are faster:
  +1 semitone = 95 BPM, +2 = 101 BPM (the user loves the faster ones; never go slower). `theme_v2` (level 3) and
  `theme_v4` (level 5) are the user's favourites from the first version - keep those two recipes as they are. Energy rises
  gently to the finale (14 = `theme_v13`). Past the list it wraps. **The menu** plays the original theme (intro once per session, then its loop).
* **Hip-hop sound effects without the hip-hop music**: levels in `HIPHOP_SFX_LEVELS` (1-3, 7-9, 13-14) set
  `LevelTrack.hipHopSfx` in the bank, and `GameAudio.HipHopPlaying` swaps the side switch / flip / coin to the deep knock,
  boom-snap and 808 hat there. Other levels use the pok and the chk.
* Each variation (`node remix.mjs <dir with theme.f32> ../Music`) = the theme's seamless loop re-keyed 0..+2
  semitones (tempo follows), a beat-synced sidechain pump, a tone (bright / dark / warm / drive / wide), and soft new
  parts locked to the beat grid and chords: hats, shaker, claps, kick, sub, arpeggios (only chord tones inside the key's
  pentatonic, so never a wrong note). New parts sit out the quiet break bars. All renders are circular (seamless) and
  loudness-matched (loud bars -11.5 dB RMS).
* Entering a level: its track comes in on a phrase start over 0.9 s while the old one fades out through a closing
  low-pass (two decks). The level comes from the game (portals taken / checkpoint start), so restarts, checkpoint and
  endless runs all get theirs. Variations stream (only the playing one or two use memory); the menu theme is in memory.
* Tonal sound effects follow the playing track's key shift (`followsKey`), so chimes and the marimba stay in tune.

## The menu theme
* Source: `Tools~/menu_game_theme_source.mp3` (121 s, 90 BPM, mastered loud: about -9 dB RMS).
* The track repeats its A section exactly 32 bars (85.333 s) apart, so it is cut into
  `theme_intro.wav` (0 - 14.005 s, plays once) + `theme_loop.wav` (85.333 s, loops forever). The loop goes from bar 6
  of the last A back into the same beat of the first A, with a one-beat crossfade (0.97 correlation). It never
  plays the intro or the ending hit again, so it never sounds like the song ending and restarting.
  Rebuild: `node decode.mjs <mp3> theme.f32 <dir with mpg123-decoder>`, then `node bake.mjs theme.f32 Assets/Audio/Music`.
* Levels: menu 0.40, game 0.35 (x the saved musicVolume 0.8). That puts the music at about -22 dB RMS, under the effects.
  Paused = 45 % and muffled (low-pass 1.1 kHz); after a death = 55 % and muffled (900 Hz) until the next run; portal,
  death, power-ups, unlock and challenge moments dip it briefly. It fades in at start and out when switched off.

## Effects (all synthesised by `Tools~/sfx_synth.mjs`, tuned to the theme: A + D major pentatonic D E F# A B, sus2 chords)
| moment | sound | how it avoids being annoying |
|---|---|---|
| side switch (every roll) | soft "pok" (G5, 70 ms), 4 variants | quietest sound in the game, round-robin + pitch jitter, slightly lower when rolling one way and higher the other, quieter in fast bursts |
| flip (double tap) | two-note pok + tiny swish | |
| **hip-hop SFX levels** (1-3, 7-9, 13-14): side switch / flip / coin | deep soft knock (A2 + harmonics, quieter than the pok) / boom-snap / quiet 808 closed hat | `LevelTrack.hipHopSfx` -> `GameAudio.HipHopPlaying` swaps the set on those levels: switches land like kicks and a row of coins becomes a hat run in the beat; theme levels keep the pok and the chk |
| coin | short dry metallic "chk", 3 variants, no melody (the old rising tink chain felt childish) | quiet, pitch jitter only, max 1 per 45 ms; the light haptic stays |
| close call | **marimba note per streak** (Stack-style mallet hit, 0.4-0.6 s, ADPCM): A4 B4 D5 E5 F#5 A5 B5 D6 E6 F#6 A6 + faint sparkle | note = streak - 1, so a broken streak starts at A4 again |
| death | soft thump + crunch + glass shards + falling "bwoom" | music ducks and muffles until the next run |
| portal (new level) | rising whoosh into a C major bloom | rare, so allowed to be the biggest in-run sound |
| power-up / boost / shield pickup, power over, shield saved | rising arpeggio / falling two notes / warm "bwong" | |
| 3.12 twist leg | low whoosh, soft thud on settle | |
| countdown 3-2-1 / GO (pause, revive, boost) | wood tick / bright double | |
| revive offer / revive | two-note question / shimmer rise | |
| menu taps, settings, shop carousel | tiny "tup" (back/off = lower) | |
| PLAY / level launch | pluck + swish | |
| locked level, can't afford | two soft low bumps (not a buzzer) | |
| level unlocked (menu), skin revealed, set of challenges done | lock crack + rising Cmaj9 bloom | |
| challenge complete (death screen + menu popup) | "ta-daa" bell chord | reward icons tick softly as they land (rate-limited) |
| shop buy / equip | coin tumble + ka-ching / snap | |

## Special modes (`GameAudio.Modes.cs`, 2026-12-02)
So the player HEARS that a special stretch began. One mode at a time (fast > slow > boost > side); death / restart /
menu end it silently. Obstacle legs keep their own sounds.

| mode | when | start | while it lasts | end |
|---|---|---|---|---|
| boost | zig-zag boost legs (camera zooms out) | "zoom" (`mode_boost_in`) | wind rush bed, music +1 semitone | falling whoosh (`mode_boost_out`) |
| fast | autopilot (power diamond / bought boost) | power_up (as before) | engine bed spooling up, music +1 semitone | power_end + the engine winding down |
| slow | slow-motion legs | tape-stop dive (`mode_slow_in`) | heartbeat + dark drone, music down 2 semitones and muffled, following the real time scale | spin-up (`mode_slow_out`) |
| side | one-side zone (all taps one side) | sonar ping panned to that side | soft open-fifth shimmer, panned | (fades on the exit leg) |

Tuning: the bank's **Special modes** header (`modeSpeedSemis`, `modeSlowSemis`, `modeSlowCutoffHz`, `modeBedLevel`,
`modeSidePan`) and the `Mode*` entries. Tonal sounds follow the music shift (`GameAudio.ModePitch`). Sounds:
`node sfx_synth.mjs ../Sfx mode_` (beds are seamless loops; ADPCM).

## Settings
`SaveSettings.musicOff` / `sfxOff` ("off" flags, so old saves default to ON): MUSIC and SOUND rows in the menu's
SETTINGS and two toggles on the pause screen. Settings > HAPTICS now also applies to in-game haptics (`Haptics.cs`).

## Rebuild / tune
* Tools > Audio > **Rebuild Sound Bank**: import settings (SFX mono, decompressed, preloaded; music Vorbis 60 % in
  memory, preloaded), refreshes clips, **keeps tuned values**. Also keeps project audio enabled at a 512 DSP buffer
  (project audio used to be disabled entirely: `m_DisableAudio: 1`).
* Tools > Audio > Reset Bank Tuning To Defaults: back to the measured defaults in `GameAudioBankBuilder.cs`.
* New sounds: add to `sfx_synth.mjs`, run `node sfx_synth.mjs ../Sfx` in Tools~, add the id to `Sfx` and a Def in
  the builder, then rebuild the bank.
* `AudioCapture` (Scripts/Dev) records the real mix in play mode for level checks; `GameAudio.Plays / Drops` count plays.
