BOXY CHARACTERS - UNITY PACKAGE GUIDE
=====================================

41 runner characters exported from CharacterDesign.blend (Blender 5.2) by boxy_kit/export_unity.py.


1. WHAT'S IN THIS FOLDER
------------------------
BoxyCharacters/
  README.txt                          <- this file
  _Scripts/Editor/BoxyCharacterSetup.cs   one-click importer (menu Tools > Boxy)
  _Scripts/Runtime/BoxyFace.cs            face controller (expressions, blink, look, talk)
  <Name>/                             one folder per character, e.g. Gauge/
     Models/<Name>.fbx                mesh + skin + blendshapes + animation takes "Idle" and "Run"
     Textures/T_<CODE>_<key>.png      small tint textures (fur, fabric, metal, wood ...)
     <Name>_info.json                 colours / emission per material, pupil range, eye count, blendshape list
  (after setup, Unity adds:)
     Materials/M_<CODE>_<key>.mat     one flat material per colour
     <Name>.controller                Animator Controller: Idle <-> Run
     <Name>.prefab                    READY PREFAB (drag into the scene)


2. IMPORT INTO UNITY (once)
---------------------------
1. Copy the whole "BoxyCharacters" folder into your project's Assets folder.
2. Wait for Unity to import (the FBX files take a moment).
3. Menu: Tools > Boxy > Setup All Characters
   -> for every character: sets import options, builds materials, loop clips, controller and prefab.
   Console says "[Boxy] Set up 41 / 41 characters."
4. Use Assets/BoxyCharacters/<Name>/<Name>.prefab.

Re-run Setup any time (after re-exporting from Blender). Your edited materials are kept;
use "Setup All Characters (Rebuild Materials)" to regenerate them from the info files.

Import settings applied (if you ever set them by hand):
  Rig: Generic, Avatar from this model, Optimize Game Objects OFF
  Model: Bake Axis Conversion ON, Import BlendShapes ON, Scale 1 (1 unit = 1 m)
  Animation: clips "Idle" and "Run", Loop Time ON
Unity 2021.3 LTS or newer recommended (Built-in, URP and Unity 6 all work).


3. CHARACTER LAYOUT (same for every prefab)
-------------------------------------------
Root <Name>              pivot = CENTRE of the 1x1x1 cube. Bottom face is at local y = -0.5,
                         so put the root 0.5 above the rail surface. Front of the face = +Z (Unity forward).
  ├─ Root (bone) ...      secondary-motion bones: Cape_*, Ear_*, Hair/Mane*, Tail_*, Fur_*, Streamer bones,
  │                       Glow_* / LED_* / EQ_* (lights pulse by scale), Halo, Smoke_*, Hem_*, Sleeve_* ...
  ├─ Body, Decals, Static, FaceDetail ...   rigid meshes
  ├─ Fur, Ears, Cape, Streamers, Glow ...   skinned meshes (moved by the bones)
  └─ Totem3D             THE FACE HOLDER - rotate it to move the face to another cube face
       ├─ EyeWhite  (or EyeWhite_L / EyeWhite_R)   eye disc / eyeball  (blink = squash Y, or use Blink shape)
       │    └─ Lids (_L/_R)                         eyelids, blendshapes below
       ├─ Pupil     (or Pupil_L / Pupil_R)         slide in local X/Y to look around
       ├─ Face                                     brows + simple mouth (cube characters), blendshapes
       ├─ Mouth                                    lips/bill with volume (detailed characters), blendshapes
       ├─ EyeRim                                   eyelid ring + liner (detailed characters)
       └─ FaceDetail                               nose, muzzle, beak, teeth, screen, visor, mask ...

Blendshapes on the face meshes (same names everywhere, 0-100):
  Happy, Angry, Sad, Surprised, Sleepy, Blink   (+ Talk on Mouth meshes)
The safe pupil slide distance for each character is in <Name>_info.json -> "pupil_range"
(the game's 0.11 only fits big single eyes; BoxyFace uses the per-character value).


4. EYES & FACE FROM CODE  (BoxyFace component, already on every prefab)
-----------------------------------------------------------------------
  var face = player.GetComponent<Boxy.BoxyFace>();
  face.SetExpression("Happy");           // or "Angry", "Sad", "Surprised", "Sleepy"; fades in
  face.SetExpression("Angry", 0.5f);     // half strength
  face.AddExpression("Sad", 0.3f);       // mix with the current one
  face.ClearExpression();                // neutral
  face.Blink();                          // one blink (autoBlink also blinks every 2-5 s)
  face.Look(new Vector2(0.55f, 0f));     // pupils toward the run direction (x right, y up, -1..1)
  face.Talk(0.8f);                       // open mouth (0 closes)
  face.SetShape("Blink", 1f);            // any blendshape directly, 0..1

Inspector knobs: pupilRange, lookSignX (set -1 if pupils move the wrong way), lookSpeed, idleDrift,
autoBlink, blinkInterval, blinkDuration, expressionFade.

Your existing eye logic still works: it can keep rotating "Totem3D" to change face, squash the
EyeWhite/Pupil transforms for blinks and move "Pupil" in local X/Y. If you drive pupils yourself,
set BoxyFace.idleDrift = 0 and don't call Look(), or remove the BoxyFace component.
Expressions without code: in an AnimationClip, keyframe "Lids > Blend Shapes > Happy" etc.


5. ANIMATIONS
-------------
Clips (60 frames @ 30 fps, seamless loops):
  Idle - gentle wind: cloth/ears/hair/tails sway, lights pulse, smoke puffs, halo spins.
  Run  - wind from the front: capes, scarves, ears and streamers fly BACK, faster flutter.
Animator Controller: bool parameter "Run"  ->  animator.SetBool("Run", isRunning);
Clips never move the root (your runner code moves the character). Clip speed: Animator state Speed
(e.g. Run speed 1.3 when the player speeds up), or animator.speed.

Add your own clips (Jump, Land ...): animate the bones in Unity's Animation window and add states
to <Name>.controller, or author them in Blender (see 7) and re-export.
Want physics instead of baked sway? Add a spring/cloth script (e.g. a dynamic-bone style component)
to the Cape_*/Ear_*/Tail_* chains and lower the Idle/Run layer weight.


6. MATERIALS / LOOK
-------------------
Materials are flat (no smoothness, no metal) to match the Monument-Valley style. Colours come from
<Name>_info.json. Glowing parts (eyes, LEDs, halos, edges) have Emission - add Bloom in your
post-processing to see the glow.
Using your own flat/unlit shader (e.g. FlatFaceBlockDepthCue): select the shader asset in the Project
window -> Tools > Boxy > Set Material Shader... -> Tools > Boxy > Setup All Characters (Rebuild Materials).
Recolour at runtime: renderer.material.color / MaterialPropertyBlock on the Body renderer, etc.
Material names are M_<CODE>_<key>: body, outline (dark edge), lip (pale top-edge shine), eye white, pupil ...


7. EDITING IN BLENDER & RE-EXPORTING
------------------------------------
File: C:\Users\Harshil\Documents\Blender\CharacterDesign\CharacterDesign.blend
  N-panel tab "Boxy": switch characters, lineup, play Idle/Run, try expressions.
Everything is procedural (no hand modelling) in C:\Users\Harshil\Documents\Blender\CharacterDesign\boxy_kit\
  chars_01..06.py, chars_hero.py, chars_08.py   one function per character (colours, eyes, outfits ...)
  chars_07_upgrades.py                           extra detail per character (things flying behind ...)
  kit.py / kit_organic.py / kit_cloth.py / kit_detail.py / kit_face.py   the building blocks
  kit.py PRESETS                                 how strongly cloth / ears / hair / tails sway (Idle vs Run)
  run.py                                         rebuild characters (Blender MCP / Text Editor)
  export_unity.py                                writes this folder again
Common edits:
  - colour:        change the hex in the character's ch.palette(...) -> rebuild -> export -> Setup
  - sway strength: kit.py PRESETS ('ear', 'cloth', 'hair', 'tail', 'streamer' ...) or scale= on a part
  - eye size/position: eye(ch, x, z, rx=..., rz=...) ; expressions: kit.py EXPR / kit_face.py MOUTH_EXPR
  - cape length:   long_cape(..., length=) / streamer(..., length=)
Claude Code skill "boxy-character" (project .claude/skills) documents the whole pipeline - drop new
reference images and ask for characters; then ask "export to unity" to refresh this folder.


8. NOTES / LIMITS
-----------------
- Nothing goes below the bottom face (y = -0.5) in any frame of Idle/Run (checked in Blender).
- Triangle counts: cube characters ~2-16k; detailed ones (Neko, NetRunner, Cazder, DripBun, Gauge,
  Quack, Lepus, Kong) ~11-54k. Many separate meshes per character -> for mobile, consider combining
  meshes per material or lowering fur counts in Blender before shipping.
- Long capes/ears/streamers trail 1-3 m behind the cube: keep that in mind for camera framing.
