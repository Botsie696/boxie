---
name: blender-character-tuner
description: Make, fix, reskin, rig, animate or optimise a shop character in Blender through BlenderFileCharacterTuner.blend (project root, never in Assets) and export it to Unity as a boxy_kit-style cube character (Eye / Lid bones, CurlyShiny material, HeroCharacter prefab, shop skin, aura). Use when the user says "use the blender file", "make a character from this model / Tripo mesh", "create variations / liveries / skins of a character", "fix the eyes", "add eye animation", "optimise a character for mobile", "export to fbx for the shop", or mentions the F1 racers (Blaze, Nitro, Viper, Sunset).
---

# Blender Character Tuner

The user's go-to Blender file for characters and their animation is **`BlenderFileCharacterTuner.blend` in the project root**
(`C:\Users\Harshil\My project (1)\`). It must never be moved into `Assets/` (Unity would import it). Scripts live next to this
skill (`scripts/`), intermediates stay in Blender or the scratchpad. The ONLY things that go into `Assets/` are the exported
FBX, its PNG textures and the `_info.json`.

Both MCPs are connected: do the modelling / texturing / rigging in **Blender** (blender-mcp `execute_blender_code`), use Unity
MCP only to build + verify. Another agent often drives the Unity editor: check `Unity_ManageEditor GetState` first and never
`AssetDatabase.Refresh` while it is playing (see memory "Shared Unity editor").

## What is in the file

| Collection | Contents |
|---|---|
| `Sources` (hidden) | raw imports kept as sources: `Source_F1Red_45k` (Tripo F1 cube, the base of the F1 racers), `Source_F1Navy_60k` (second Tripo F1 cube, decimated from 4.8M). Their textures are packed. They carry REAL sponsor logos (Shell, Red Bull, Honda...): never export them as they are. |
| `F1Racer` | `F1Racer` armature (Root, Head, Eye, Lid_Upper/_Closed, Lid_Lower/_Closed) + `F1Racer_Body` (12.8k tris: decimated car + eyeball dome + two eyelid shells, one material) |
| `F1Racer_Liveries` | static preview copies of the body, one per livery (shares the mesh, per-object material) |
| `_Preview` | ortho camera + sun used for preview renders |

Actions: `F1Racer_Blink`, `F1Racer_LookAround`, `F1Racer_RaceIdle` (4 s loop, 2 blinks + saccades). Exported with the FBX; Unity
imports with animation off because `CubeCharacterControl` drives the eye procedurally (HeroCharacter blink timer + gaze).

## Running the F1 pipeline

```python
SCRIPT = r"C:\Users\Harshil\My project (1)\.claude\skills\blender-character-tuner\scripts\f1_racers.py"
g = {"__name__": "f1"}; exec(open(SCRIPT, encoding="utf-8").read(), g)
result = g["run"]("tex,show,export")     # or "all", or any of prep,maps,eye,rig,tex,anim,show,export
```

- `prep` / `maps` / `eye` / `rig` rebuild the mesh from the source (only needed when geometry changes; `maps` must follow `prep`).
- `tex` repaints every livery from the `LIVERIES` table (colours, iris, emblem flame/bolt/chevron/star, gradient). New livery = one
  line there + one `Def` line in `Assets/Characters/BoxyCharacters/F1Racers/Editor/F1RacerBuilder.cs` + an aura line.
- `export` writes `Assets/Characters/BoxyCharacters/F1Racers/f1racer.fbx` + `f1racer_info.json`; `tex` writes `Textures/`.
- Save the .blend afterwards (`bpy.ops.wm.save_mainfile()`).
- Then in Unity (not playing): `F1Racers.Build.F1RacerBuilder.BuildAll()` (Tools > Characters > F1 Racers > Build All), then
  `CharacterAuras.Build.CharacterAuraBuilder.Build("f1_blaze,f1_nitro,f1_viper,f1_sunset")` and BuildAll again so skins pick the auras up.
- Check: `F1RacerBuilder.Sheet(png)` (front / 3/4 / game view / sideways / upside down / next to the totem) and
  `F1RacerBuilder.Measure()` (on-screen area vs the totem, target ~11-13k like the other heroes; change `Scale`).

## Conventions every character export follows (boxy_kit contract)

- Blender: character faces **-Y**, Z up, metres. Export: `axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL',
  use_space_transform=True, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X'` -> faces +Z in Unity.
- Bones `Root` (non-deform) > `Head`; `Eye` (head at the eyeball centre, tail out of the face, roll up) rotates for gaze;
  `Lid_Upper` / `Lid_Lower` deform with rest = OPEN, sibling `*_Closed` non-deform marker holds the closed rotation.
  `CubeCharacterControl` slerps rest -> closed for blinks. Alternatives it also supports: `Blink` blendshape, `Eye_Squash`
  (screen eye), `Shutter_*` (lens shutters), `Hair_NN_1..3` chains for hair.
- Mobile budget: 8-15k tris per character, one material, one skinned mesh, BaseColor 1024 + shared Normal / MetallicSmoothness
  512, ASTC 6x6 on iOS / Android (the builders set the importers). Bone1 skinning when every vertex has one bone.
- Brightness: Unity material = `Characters/CurlyShiny` (the totem's camera-relative HeroTone shading + brightness / saturation /
  glow / rim). Paint textures clean and saturated; the shader does the lift. Compare with the totem in the Sheet.
- Size: judge by on-screen AREA from the game camera (-0.58, 0.57, -0.58), not bounds. Totem ~11.1k px, heroes 11-19k.
- Eyes: a real eyeball dome in a socket + lid shells beats a painted eye; keep the dome cap wide enough (> look angle + aperture)
  that its edge never shows, and swing open lids fully inside the body.
- Logos / real brands / real people: paint them out (procedural livery over the body panels, keep carbon / bolts) - store IP risk.

## Atlas trick used by the F1 racers

Body UVs are squeezed into u 0..0.8 and the texture is resampled the same way; the column u 0.8..1 holds the eye (v 0.8..1,
planar front projection) and the lid paint (v 0.58..0.78). One material, eye texture per livery for free.

## Lively kit: original characters built from code (scripts/lively_kit.py + lively_chars.py)

Use this kit to make new characters from scratch (not from a source mesh). Each `build_<name>()` in `lively_chars.py` uses the
kit's primitives: `rounded_box`, `sphere`, `torus`, `cone`, `tube` (a swept polyline), `leaf`, `polyline`, `helix`, and `Char`:
- `c.add(...)` adds a coloured part. A part rides a bone, or a hair chain with per-vertex `ts`.
- `c.chain(pts)` makes a `Hair_NN_1..3` chain. Unity's CubeHero adds wind and gravity to these chains.
- `c.eye(...)` makes the ONE eye: an eyeball, two lid shells and an optional socket on an **EyeSwivel** bone.
  - Put the periscope, helmet or head on `bone="EyeSwivel"` to make it turn with the eye.
- `c.meta["swivel"]` sets the turn limits.
The kit writes one 512 BaseColor swatch atlas and one 128 Mask per character.
```python
D=r"<project>\.claude\skills\blender-character-tuner\scripts"; g={"__name__":"lively"}
for f in ("lively_kit.py","lively_chars.py"): exec(open(os.path.join(D,f),encoding="utf-8").read(), g)
bpy.app.driver_namespace["lv"]=g
g["build"]("Frizz,Knut", export_too=False)   # build + Blink/Idle preview actions (None = all)
g["build"](None, export_too=True)            # exports Assets/Characters/BoxyCharacters/Lively/<name>.fbx + _info.json + Textures
```
- Roster, 6-11k tris each: Shroom 32k, Peeka 46k, Glim 64k, Inky 88k, Knut 105k, Mopsy 120k, Frizz 145k, Orbit 170k.
- Prices live in `Lively/Editor/LivelyBuilder.cs` (`All` table).
- Set the scene view transform to **Standard**. Filmic/AgX wash the bright palette out in previews.
- Unity side: `LivelyBuilder.BuildAll("Name,...")` makes the material, prefab and skin and adds them to the shop.
  - `LivelyBuilder.Sheet(png)` renders front, 3/4 and the game view with the eye turned to the camera, and measures on-screen area against the totem.
  - Auras are `lv_*` entries in CharacterAuraBuilder: run `Build("lv_frizz,...")`, then BuildAll again.
- Runtime:
  - `LivelyEye` turns the EyeSwivel toward the camera (orthographic: -cam.forward), with smoothing, wander and an occasional glance down the track, and blinks on a big swing.
  - `LivelySpin` spins the `Prop` bone.
  - HeroCharacter's `turretLockedInRun` keeps the body still.

## Pals and painted trails (Paper.io-style)
- Pals: exec `lively_kit.py`, `pals_kit.py`, `pals_chars.py`, `pals_trails.py` (namespace kept in `bpy.app.driver_namespace["pals"]`).
  `build("Raffi,Toasty", export_too)`, `export_pal(name)`, `preview(names, png, views, cell, ortho=3.0, aim_z=0.42)` (wider framing for long necks).
  Unity: `Pals.Build.PalsBuilder.BuildAll("Name,...")`, then `Sheet(png, names)` for size (area ~22k = totem; Def.scale = sqrt(22000/area at scale 1)).
- Moving-part bones (runtime `PalStretch`, added by PalsBuilder when present): `Neck_1..N` springy neck whose top follows the eyes
  (giraffe, dino, flamingo, llama; `Neck_L1/L2` snail eye stalks), `Poke_*` slides out the front (turtle head: out on a coin, ducks on
  a close call), `Pop_*` slides up (toast pops on a coin). Def.floppy = how loose the neck swings.
- Necks must be SEAMLESS (user, 2026-12-11): build them with `N = neck_chain(c, pts)` + `smooth_neck(c, pts, N, (w0, w1), (d0, d1),
  col, ex=4 squircle / 2 round)` = one tube on a Catmull-Rom spine from inside the body to inside the head, skinned with 2-bone
  tent weights. Spots / manes / puffs / pearls go on with `neck_stick(c, pts, N, size_at, s, side, shape, col)` or
  `on_neck(c, part, pts, N)` + `neck_point(pts, size_at, s, side, extra)` so they bend with it. Never stack per-bone neck boxes
  (they split at the joints when the neck swings). Check with a hard pose: rotate the Neck_ pose bones ~15-18 deg and preview.
- Trail tiles: 256 x 128, x = along the trail (wraps), y = across; alpha 0.62 = paint, 1.0 = motif (glows / twinkles in Pals/PaperTrail).
  Pals: `@trail t_<name>` in pals_trails.py + BASES colour, `paint_trails("Name", sheet=png)`.
  Every other shop character: `char_trails.py` (exec after pals_trails.py), `@ct("<skin id>", base, mid, head, glow)`,
  `paint_char_trails("soul_fuzzo,...", sheet=png)` -> `Assets/Characters/Trails/Tiles` + `Editor/TrailTable.json`; then Unity
  `CharacterTrails.Build.CharacterTrailBuilder.BuildAll("id,...")` (Tools > Characters > Trails) and `Missing()`.
- The Totem and its hair variants keep the scene's own ribbon trail (user, 2026-12-11). Never give them a painted tile.
