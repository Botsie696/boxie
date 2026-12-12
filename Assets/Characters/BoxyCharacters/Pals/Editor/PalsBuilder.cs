#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pals.Build
{
    /// <summary>
    /// Tools > Characters > Pals > Build All. Nineteen boxy Paper.io-style buddies (2026-12-07) modelled and rigged from code in
    /// BlenderFileCharacterTuner.blend (project root) by .claude/skills/blender-character-tuner/scripts/pals_*.py: one FBX each
    /// (body round the runner cube, Paper eyes on Blink_/Pupil_ bones, juice bones by name, Hair_NN_k chains), one 512 atlas +
    /// 128 mask (metal / emission / smoothness) and a 256 x 128 trail tile (Trails/Trail_&lt;Name&gt;.png).
    /// Prefab Root > Rig > Turn > Jelly > Model: HeroCharacter (the totem's blink rhythm, the body turns to the camera like Moo
    /// Cow / Lovely, hides the cube + rim) + CubeCharacterControl (hair wind; its eye drive is off) + CubeHero (hair gravity) +
    /// PalJuice (everything that makes them feel alive). Material Characters/PalToy, trail material Pals/PaperTrail.
    /// Skins Skin_pal_&lt;id&gt; (ids ship in saves: never rename). Video unlocks live in AdsConfig.AdUnlockSkins; diamond-only
    /// characters have CubeSkin.diamondPrice; the coin price of those two only sorts them in the shop.
    /// </summary>
    public static class PalsBuilder
    {
        public const string Dir = "Assets/Characters/BoxyCharacters/Pals";

        public class Def
        {
            public string name, id, display, tagline, ui, trailHead, trailMid, burst;
            public Color trailTail;
            public SkinRarity rarity;
            public int price, diamonds;
            public float scale = 1f, flapHz = 3f, flicker, beat;
            public float brightness = 1.16f, saturation = 1.12f, glow = 0.16f;
            public float camShare = 0.78f, maxYaw = 130f;
            public string trailTint;   // optional: GradientTint
            public bool lockTurn;      // the body does not turn to the camera in a run (Stormhammer flies head-first)
            public float floppy = 0.6f; // PalStretch: how loose a neck / stalk swings (0 = stiff, 1 = noodle)
        }

        static Color C(float r, float g, float b, float a = 0f) => new Color(r, g, b, a);

        // Prices: three video starters (AdsConfig), cheap coin habit-builders 1.5-5k, a mid band 9-34k, show-pieces 48-120k,
        // two diamond-only legendaries (~3-4 days of challenges + calendar).
        public static readonly Def[] All =
        {
            new Def { name = "Bloop", scale = 1.15f, id = "pal_bloop", display = "Bloop", tagline = "Your squishy best friend. Sprout included.", rarity = SkinRarity.Common, price = 600,
                      ui = "12A2FF", trailHead = "FFFFFF", trailMid = "6FE6FF", trailTail = C(0.07f, 0.64f, 1f), burst = "Burst_glass" },
            new Def { name = "Chirp", scale = 1.14f, id = "pal_chirp", display = "Chirp", tagline = "One big eye. Zero chill.", rarity = SkinRarity.Common, price = 1200,
                      ui = "FFC300", trailHead = "FFFFFF", trailMid = "FFE45C", trailTail = C(1f, 0.55f, 0f), burst = "Burst_gold", flapHz = 5f },
            new Def { name = "Boo", scale = 1.15f, id = "pal_boo", display = "Boo", tagline = "Spooky? No. Squishy? Very.", rarity = SkinRarity.Rare, price = 2200,
                      ui = "B9A6FF", trailHead = "FFFFFF", trailMid = "D9CCFF", trailTail = C(0.55f, 0.36f, 1f), burst = "Burst_glass", flapHz = 1.6f },
            new Def { name = "Wobble", scale = 1.17f, id = "pal_wobble", display = "Wobble", tagline = "Jelly first. Questions later.", rarity = SkinRarity.Common, price = 1500,
                      ui = "FF3B6B", trailHead = "FFFFFF", trailMid = "FF9AB5", trailTail = C(1f, 0.23f, 0.42f), burst = "Burst_glass" },
            new Def { name = "Sprinkles", scale = 1.10f, id = "pal_sprinkles", display = "Sprinkles", tagline = "Sweet, square and a little bit sticky.", rarity = SkinRarity.Common, price = 2500,
                      ui = "FF7AB8", trailHead = "FFFFFF", trailMid = "FFC6E2", trailTail = C(1f, 0.48f, 0.72f), burst = "Burst_pixel" },
            new Def { name = "Jack", scale = 1.19f, id = "pal_jack", display = "Jack", tagline = "Lit from inside. Grinning at the dark.", rarity = SkinRarity.Rare, price = 3500,
                      ui = "FF8A1F", trailHead = "FFF06A", trailMid = "FFB000", trailTail = C(0.55f, 0.2f, 0.75f), burst = "Burst_gold", flicker = 1f },
            new Def { name = "Ribbit", scale = 1.17f, id = "pal_ribbit", display = "Ribbit", tagline = "Royal tongue. Rapid hops.", rarity = SkinRarity.Rare, price = 5000,
                      ui = "4CD43A", trailHead = "FFFFFF", trailMid = "9BFF6A", trailTail = C(0.18f, 0.6f, 0.13f), burst = "Burst_glass" },
            new Def { name = "Kit", scale = 1.10f, id = "pal_kit", display = "Kit", tagline = "Fast fox. Fluffier tail.", rarity = SkinRarity.Rare, price = 9000,
                      ui = "FF6A00", trailHead = "FFFFFF", trailMid = "FFB070", trailTail = C(1f, 0.4f, 0f), burst = "Burst_gold" },
            new Def { name = "Fang", scale = 1.06f, id = "pal_fang", display = "Fang", tagline = "Night shift. Big ears. Bigger grin.", rarity = SkinRarity.Rare, price = 14000,
                      ui = "4B5CFF", trailHead = "D8FF9A", trailMid = "8C7BFF", trailTail = C(0.29f, 0.18f, 0.85f), burst = "Burst_galaxy", flapHz = 3.4f },
            new Def { name = "Splash", scale = 1.12f, id = "pal_splash", display = "Splash", tagline = "A whale of a time, every single run.", rarity = SkinRarity.Epic, price = 18000,
                      ui = "2E8BFF", trailHead = "FFFFFF", trailMid = "9FDFFF", trailTail = C(0.12f, 0.47f, 0.94f), burst = "Burst_ice", flapHz = 2f },
            new Def { name = "Mochi", scale = 1.13f, id = "pal_mochi", display = "Mochi", tagline = "Calico, collar, bell. Purrs at speed.", rarity = SkinRarity.Epic, price = 22000,
                      ui = "FF9A3C", trailHead = "FFFFFF", trailMid = "FFD9B0", trailTail = C(1f, 0.6f, 0.24f), burst = "Burst_pixel" },
            new Def { name = "Bamboo", scale = 1.13f, id = "pal_bamboo", display = "Bamboo", tagline = "Snack in hand. Never stops chewing.", rarity = SkinRarity.Epic, price = 28000,
                      ui = "3DB83A", trailHead = "FFFFFF", trailMid = "B8F59A", trailTail = C(0.12f, 0.12f, 0.16f), burst = "Burst_glass", flapHz = 2f },
            new Def { name = "Buzz", scale = 1.13f, id = "pal_buzz", display = "Buzz", tagline = "Busy as a bee. Because it is one.", rarity = SkinRarity.Epic, price = 34000,
                      ui = "FFC300", trailHead = "FFFFFF", trailMid = "FFE14D", trailTail = C(0.78f, 0.48f, 0f), burst = "Burst_gold", flapHz = 14f },
            new Def { name = "Punchy", scale = 1.06f, id = "pal_punchy", display = "Punchy", tagline = "Float like a bunny, sting like a bunny.", rarity = SkinRarity.Epic, price = 48000,
                      ui = "FF3F96", trailHead = "FFFFFF", trailMid = "5CE8FF", trailTail = C(1f, 0.25f, 0.59f), burst = "Burst_neon" },
            new Def { name = "Beep", scale = 1.06f, id = "pal_beep", display = "Beep", tagline = "Bass boosted. Beeps on the beat.", rarity = SkinRarity.Epic, price = 65000,
                      ui = "1E7BFF", trailHead = "BFFBFF", trailMid = "1EC8FF", trailTail = C(0.12f, 0.3f, 1f), burst = "Burst_neon", beat = 1f },
            new Def { name = "Pebble", scale = 1.10f, id = "pal_pebble", display = "Pebble", tagline = "Scarf on. Crest up. Brought you a pebble.", rarity = SkinRarity.Legendary, price = 90000,
                      ui = "2E5BC8", trailHead = "FFFFFF", trailMid = "BFE6FF", trailTail = C(0.85f, 0.08f, 0.18f), burst = "Burst_ice", flapHz = 2.6f },
            new Def { name = "Drako", scale = 1.09f, id = "pal_drako", display = "Drako", tagline = "Tiny wings. Big dreams. Warm sneezes.", rarity = SkinRarity.Legendary, price = 120000,
                      ui = "12B886", trailHead = "FFE680", trailMid = "FF8A1F", trailTail = C(0.07f, 0.72f, 0.53f), burst = "Burst_gold", flapHz = 3.2f },
            // ---- round 2 (2026-12-07): the hammer, a simple penguin, four more buddies and the Pal Squad (original heroes)
            new Def { name = "Waddle", id = "pal_waddle", scale = 1.06f, display = "Waddle", tagline = "Little flippers. Big honk.", rarity = SkinRarity.Common, price = 900,
                      ui = "5A6AA8", trailHead = "FFFFFF", trailMid = "BFE6FF", trailTail = C(1f, 0.5f, 0.1f), burst = "Burst_ice", flapHz = 2.6f },
            new Def { name = "Stacky", id = "pal_stacky", scale = 1.08f, display = "Stacky", tagline = "Extra cheese. Extra squish.", rarity = SkinRarity.Common, price = 2000,
                      ui = "F2A54A", trailHead = "FFFFFF", trailMid = "FFE08A", trailTail = C(0.9f, 0.2f, 0.15f), burst = "Burst_pixel" },
            new Def { name = "Chomp", id = "pal_chomp", scale = 1.13f, display = "Chomp", tagline = "All smiles. Mostly teeth.", rarity = SkinRarity.Rare, price = 7500,
                      ui = "2E7BE0", trailHead = "FFFFFF", trailMid = "9FD4FF", trailTail = C(0.1f, 0.4f, 0.85f), burst = "Burst_ice", flapHz = 2.4f },
            new Def { name = "Leo", id = "pal_leo", scale = 1.03f, display = "Leo", tagline = "King of the cubes. Mane of the year.", rarity = SkinRarity.Epic, price = 16000,
                      ui = "FFA514", trailHead = "FFFFFF", trailMid = "FFE08A", trailTail = C(0.85f, 0.35f, 0.05f), burst = "Burst_gold" },
            new Def { name = "Shinobi", id = "pal_shinobi", scale = 1.10f, display = "Shinobi", tagline = "You never saw it turn.", rarity = SkinRarity.Epic, price = 26000,
                      ui = "E8213A", trailHead = "FFFFFF", trailMid = "FF8A9A", trailTail = C(0.16f, 0.18f, 0.28f), burst = "Burst_neon" },
            new Def { name = "Hammer", id = "pal_hammer", scale = 1.06f, display = "Stormhammer", tagline = "Only the worthy run with it.", rarity = SkinRarity.Rare, price = 1800,   // moved early (user, 2026-12-11; was 40k)
                      ui = "4F86D6", trailHead = "BFF8FF", trailMid = "7FB2F0", trailTail = C(0.32f, 0.3f, 0.45f), burst = "Burst_neon", beat = 0.6f, lockTurn = true },
            new Def { name = "Zip", id = "pal_zip", scale = 1.08f, display = "Zip", tagline = "Pal Squad. Already there.", rarity = SkinRarity.Epic, price = 42000,
                      ui = "FF5A6A", trailHead = "FFFFFF", trailMid = "7BFFD8", trailTail = C(1f, 0.3f, 0.4f), burst = "Burst_neon" },
            new Def { name = "Boulder", id = "pal_boulder", scale = 1.03f, display = "Boulder", tagline = "Pal Squad. Gentle. Mostly.", rarity = SkinRarity.Epic, price = 55000,
                      ui = "8F88A2", trailHead = "FFE08A", trailMid = "FF6A00", trailTail = C(0.42f, 0.4f, 0.5f), burst = "Burst_gold", flicker = 0.5f },
            new Def { name = "Bulwark", id = "pal_bulwark", scale = 1.05f, display = "Bulwark", tagline = "Pal Squad. Shield up, chin up.", rarity = SkinRarity.Legendary, price = 75000,
                      ui = "12A86A", trailHead = "FFF2A8", trailMid = "FFD84A", trailTail = C(0.05f, 0.55f, 0.35f), burst = "Burst_gold" },
            new Def { name = "Volt", id = "pal_volt", scale = 1.08f, display = "Volt", tagline = "Pal Squad. Powered up, all the way up.", rarity = SkinRarity.Legendary, price = 140000,
                      ui = "14C4B4", trailHead = "FFE8B0", trailMid = "FFA52E", trailTail = C(0.06f, 0.7f, 0.66f), burst = "Burst_neon", beat = 0.8f },
            new Def { name = "Nightpaw", id = "pal_nightpaw", scale = 1.13f, display = "Nightpaw", tagline = "Pal Squad. Nine lives, zero misses.", rarity = SkinRarity.Legendary, price = 190000, diamonds = 500,
                      ui = "2C4596", trailHead = "FFF2A8", trailMid = "FFD24A", trailTail = C(0.1f, 0.16f, 0.37f), burst = "Burst_galaxy" },
            // ---- round 3 (2026-12-07): cars (Wheel_ bones roll at the run speed, tyre-track trails)
            new Def { name = "Vroom", id = "pal_vroom", scale = 1.02f, display = "Vroom", tagline = "Born on the starting line.", rarity = SkinRarity.Rare, price = 9000,
                      ui = "FF2440", trailHead = "FFFFFF", trailMid = "FF8A9A", trailTail = C(0.85f, 0.1f, 0.18f), burst = "Burst_neon", beat = 0.7f },
            new Def { name = "Hotshot", id = "pal_hotshot", scale = 1.08f, display = "Hotshot", tagline = "Flames on. Brakes optional.", rarity = SkinRarity.Epic, price = 30000,
                      ui = "14C4C8", trailHead = "FFF2A8", trailMid = "FF9A2A", trailTail = C(0.05f, 0.6f, 0.62f), burst = "Burst_gold", beat = 0.7f },
            new Def { name = "Rumble", id = "pal_rumble", display = "Rumble", tagline = "Big wheels. Bigger grin.", rarity = SkinRarity.Legendary, price = 160000, diamonds = 300,
                      ui = "8A3CFF", trailHead = "FFFFFF", trailMid = "B4FF2A", trailTail = C(0.45f, 0.2f, 0.9f), burst = "Burst_galaxy", beat = 0.6f },
            // ---- round 4 (2026-12-11): cheap early buddies with moving parts - necks that swing and follow the eyes (PalStretch Neck_),
            // a turtle head that peeks out (Poke_), toast that pops on a coin (Pop_), snail eye stalks
            new Def { name = "Melon", id = "pal_melon", scale = 1.07f, display = "Melon", tagline = "One in a melon.", rarity = SkinRarity.Common, price = 700,
                      ui = "FF3B55", trailHead = "FFFFFF", trailMid = "FF9AA8", trailTail = C(0.12f, 0.6f, 0.23f), burst = "Burst_glass" },
            new Def { name = "Swirl", id = "pal_swirl", scale = 1.12f, display = "Swirl", tagline = "Leaves a sparkle wherever it slides.", rarity = SkinRarity.Common, price = 1100,
                      ui = "39D6C0", trailHead = "FFFFFF", trailMid = "FF9AD0", trailTail = C(0.22f, 0.84f, 0.75f), burst = "Burst_galaxy", floppy = 0.85f },
            new Def { name = "Raffi", id = "pal_raffi", scale = 1.13f, display = "Raffi", tagline = "Head in the clouds. Eyes on the coins.", rarity = SkinRarity.Common, price = 1600,
                      ui = "FFC21F", trailHead = "FFFFFF", trailMid = "FFE08A", trailTail = C(0.7f, 0.35f, 0.07f), burst = "Burst_gold", floppy = 0.55f },
            new Def { name = "Toasty", id = "pal_toasty", scale = 1.20f, display = "Toasty", tagline = "Pops up when the coins come in.", rarity = SkinRarity.Common, price = 1900,
                      ui = "2FD4C4", trailHead = "FFF2C8", trailMid = "FFC870", trailTail = C(0.78f, 0.47f, 0.16f), burst = "Burst_gold" },
            new Def { name = "Shelby", id = "pal_shelby", scale = 1.20f, display = "Shelby", tagline = "Slow? Not on these rails.", rarity = SkinRarity.Rare, price = 2300,
                      ui = "2FB35A", trailHead = "FFF0A0", trailMid = "8AF0A6", trailTail = C(0.05f, 0.42f, 0.2f), burst = "Burst_glass" },
            new Def { name = "Stompy", id = "pal_stompy", scale = 1.18f, display = "Stompy", tagline = "Tiny arms. Huge stomps.", rarity = SkinRarity.Rare, price = 2700,
                      ui = "5ED13A", trailHead = "FFFFFF", trailMid = "C8FF8A", trailTail = C(0.12f, 0.55f, 0.16f), burst = "Burst_pixel", floppy = 0.5f },
            new Def { name = "Flossy", id = "pal_flossy", scale = 1.17f, display = "Flossy", tagline = "Stands on one leg. Runs on two.", rarity = SkinRarity.Rare, price = 3200,
                      ui = "FF5FA2", trailHead = "FFFFFF", trailMid = "FFC2DC", trailTail = C(1f, 0.3f, 0.55f), burst = "Burst_glass", flapHz = 2.4f, floppy = 0.75f },
            new Def { name = "Lolly", id = "pal_lolly", scale = 1.17f, display = "Lolly", tagline = "Fluffy coat. Fancy blanket. Zero drama.", rarity = SkinRarity.Rare, price = 3800,
                      ui = "FF4F7A", trailHead = "FFFFFF", trailMid = "FFE14D", trailTail = C(0.55f, 0.25f, 1f), burst = "Burst_pixel", floppy = 0.65f },
            // ---- round 5 (2026-12-11 pm): three more long necks on one seamless skinned tube (smooth_neck) + Iggy, a big-eyed
            // hair-mop buddy (hair chains). Scales from Sheet (area vs the totem); several are gift-ladder characters (StarterGift315).
            new Def { name = "Iggy", id = "pal_iggy", scale = 1.04f, display = "Iggy", tagline = "Big eye. Bigger hair.", rarity = SkinRarity.Common, price = 1400,
                      ui = "2F7BFF", trailHead = "FFFFFF", trailMid = "FF8AC8", trailTail = C(0.18f, 0.48f, 1f), burst = "Burst_galaxy" },
            new Def { name = "Nessa", id = "pal_nessa", scale = 1.15f, display = "Nessa", tagline = "Lake legend. Loves a good splash.", rarity = SkinRarity.Common, price = 2000,
                      ui = "12B8B0", trailHead = "FFFFFF", trailMid = "BFFFF6", trailTail = C(0.04f, 0.55f, 0.52f), burst = "Burst_ice", floppy = 0.6f },
            new Def { name = "Plume", id = "pal_plume", scale = 1.15f, display = "Plume", tagline = "All neck. All fluff. All speed.", rarity = SkinRarity.Rare, price = 2500,
                      ui = "8A5CFF", trailHead = "FFFFFF", trailMid = "FFC0D2", trailTail = C(0.42f, 0.24f, 0.95f), burst = "Burst_glass", flapHz = 2.6f, floppy = 0.8f },
            new Def { name = "Duchess", id = "pal_duchess", scale = 1.20f, display = "Duchess", tagline = "Graceful. Royal. Slightly smug.", rarity = SkinRarity.Rare, price = 3400,
                      ui = "8FC8FF", trailHead = "FFFFFF", trailMid = "FFE680", trailTail = C(0.55f, 0.72f, 1f), burst = "Burst_gold", flapHz = 2.0f, floppy = 0.7f },
            // diamonds only (the coin price only sorts them in the shop)
            new Def { name = "Twinkle", scale = 1.13f, id = "pal_twinkle", display = "Twinkle", tagline = "Rainbow mane. Sparkle horn. Pure magic.", rarity = SkinRarity.Legendary, price = 180000, diamonds = 450,
                      ui = "FF7CC0", trailHead = "FFFFFF", trailMid = "FFC9E6", trailTail = C(0.65f, 0.42f, 1f), burst = "Burst_galaxy" },
            new Def { name = "Thunder", scale = 1.00f, id = "pal_thunder", display = "Thunder", tagline = "Worthy of the hammer. Storms on every coin.", rarity = SkinRarity.Legendary, price = 210000, diamonds = 600,
                      ui = "2E6BFF", trailHead = "BFF8FF", trailMid = "4C9BFF", trailTail = C(1f, 0.84f, 0.29f), burst = "Burst_neon", flapHz = 2.2f },
        };

        public static string PrefabPath(Def d) => "Assets/Characters/Prefabs/Pal_" + d.name + ".prefab";
        static string Fbx(Def d) => Dir + "/" + d.name.ToLowerInvariant() + ".fbx";
        static string Info(Def d) => Dir + "/" + d.name.ToLowerInvariant() + "_info.json";
        static string Tex(Def d, string kind) => Dir + "/Textures/" + d.name + "_" + kind + ".png";
        static string TrailTex(Def d) => Dir + "/Trails/Trail_" + d.name + ".png";
        static string MatPath(Def d) => Dir + "/Materials/M_Pal_" + d.name + ".mat";
        static string TrailMatPath(Def d) => Dir + "/Materials/M_PalTrail_" + d.name + ".mat";
        static string SkinPath(Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        // ---- the info JSON written by pals_kit.export_pal
        [System.Serializable] class EyeInfo { public string side; public float[] centre, sphere; public float rc, w, h; }
        [System.Serializable] class LookInfo { public float side = 0.5f, up = 0.4f, down = 0.4f; }
        [System.Serializable] class JuiceInfo { public float squish = 0.6f, flap_hz, flicker, chew; }
        [System.Serializable] class InfoJson { public string name; public int tris; public EyeInfo[] eyes; public LookInfo look; public float mouth_closed; public JuiceInfo juice; public string design; }

        static InfoJson ReadInfo(Def d)
        {
            if (!File.Exists(Info(d))) return null;
            string txt = File.ReadAllText(Info(d)).Replace(": null", ": 0");
            return JsonUtility.FromJson<InfoJson>(txt);
        }

        [MenuItem("Tools/Characters/Pals/Build All")]
        public static void BuildMenu() { Debug.Log(BuildAll()); }

        public static string BuildAll(string only = null)
        {
            var want = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            Directory.CreateDirectory(Dir + "/Materials"); Directory.CreateDirectory(Dir + "/Skins");
            Directory.CreateDirectory("Assets/Characters/Prefabs");
            AssetDatabase.Refresh();
            var log = new List<string>();
            var done = new List<Def>();
            foreach (Def d in All)
            {
                if (want != null && !want.Contains(d.name)) continue;
                if (ShopLineup.IsBenched(d.id)) { log.Add(d.display + ": benched, skipped"); continue; }
                InfoJson info = ReadInfo(d);
                if (info == null || AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(d)) == null && !File.Exists(Fbx(d))) { log.Add(d.display + ": no FBX / info"); continue; }
                ImportSettings(d);
                Material mat = WriteMaterial(d);
                Material trail = WriteTrailMaterial(d);
                GameObject prefab = WritePrefab(d, mat, info);
                CubeSkin skin = WriteSkin(d, prefab, mat, trail);
                ShopLineup.Place(skin);
                done.Add(d);
            }
            AssetDatabase.SaveAssets();
            foreach (Def d in done) AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);
            foreach (Def d in done) log.Add(d.display + " " + (d.diamonds > 0 ? d.diamonds + " gems" : d.price + "") + ": " + Check(d));
            return "[Pals] " + string.Join(" | ", log);
        }

        // ------------------------------------------------------------------ import

        static void ImportSettings(Def d)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx(d));
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.optimizeGameObjects = false;   // bones found by name
            imp.importAnimation = false;
            imp.SaveAndReimport();
            Texture(Tex(d, "BaseColor"), true, 512, false);
            Texture(Tex(d, "Mask"), false, 128, false);
            Texture(TrailTex(d), true, 256, true);
        }

        static void Texture(string path, bool srgb, int max, bool trail)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = true;
            ti.anisoLevel = trail ? 2 : 1;
            ti.maxTextureSize = max;
            ti.alphaSource = trail || !srgb ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = trail;
            ti.wrapModeU = trail ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string platform in new[] { "iPhone", "Android" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true; s.maxTextureSize = max; s.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(s);
            }
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------ assets

        static Material WriteMaterial(Def d)
        {
            string path = MatPath(d);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Characters/PalToy");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "BaseColor")));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "Mask")));
            mat.SetFloat("_Brightness", d.brightness);
            mat.SetFloat("_Saturation", d.saturation);
            mat.SetFloat("_Glow", d.glow);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material WriteTrailMaterial(Def d)
        {
            string path = TrailMatPath(d);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Pals/PaperTrail");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            mat.SetTexture("_PatternTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TrailTex(d)));
            mat.SetFloat("_TileLength", 1.7f);
            mat.SetFloat("_MotifGlow", d.flicker > 0f || d.beat > 0f || d.diamonds > 0 ? 0.45f : 0.25f);
            mat.renderQueue = 3160;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static GameObject WritePrefab(Def d, Material mat, InfoJson info)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(d));
            var root = new GameObject("Pal_" + d.name);
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            // the squash pivot sits on the leg (the cube's bottom face), the model back up on top of it
            var jelly = new GameObject("Jelly").transform; jelly.SetParent(turn, false);
            jelly.localPosition = new Vector3(0f, -0.5f, 0f);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            inst.transform.SetParent(jelly, false);
            inst.transform.localScale = Vector3.one * d.scale;
            inst.transform.localPosition = new Vector3(0f, 0.5f * d.scale, 0f);
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            // HeroCharacter's face frame (gaze is measured in it): -Z out of the face (+Z of the character), at the eyes
            Transform anyEye = Find(inst.transform, "Blink_L") ?? Find(inst.transform, "Blink_C") ?? Find(inst.transform, "Blink_R");
            var face = new GameObject("FaceRig").transform; face.SetParent(jelly, false);
            face.position = anyEye != null ? new Vector3(jelly.position.x, anyEye.position.y, anyEye.position.z) : turn.position;
            face.rotation = root.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            var probe = new GameObject("EyeProbe").transform; probe.SetParent(turn, false);
            probe.position = face.position;

            SkinnedMeshRenderer smr = null;
            foreach (SkinnedMeshRenderer r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr = r;
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.skinnedMotionVectors = false;
                r.quality = SkinQuality.Bone1;   // every vertex rides exactly one bone (pals_kit)
                r.updateWhenOffscreen = true;    // hair, wings, tongue and the squash swing past the rest bounds
            }

            var ctl = inst.GetComponent<CubeCharacterControl>() ?? inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = false;          // PalJuice owns the eyes
            ctl.autoBlink = false;
            ctl.proceduralHair = true;
            ctl.autoLookLimits = false;

            var hero = root.AddComponent<HeroCharacter>();
            hero.rig = rig;
            hero.turret = turn;
            hero.turretLockedInRun = d.lockTurn;   // like Moo Cow / Lovely: the face turns toward the player (the hammer flies straight)
            hero.turretCamShare = d.camShare;
            hero.turretMaxYaw = d.maxYaw;
            hero.turretSmooth = 0.16f;
            hero.faceRig = face;
            hero.eyeOpen = probe;
            hero.pupil = null;
            hero.brow = null;
            hero.body = null;
            hero.allowTopFace = false;
            hero.maxPupilOffset = 0.1f;
            hero.landingSquash = 0f;          // PalJuice's jelly does it
            hero.hideRunnerRim = true;

            var cube = root.AddComponent<CubeHero>();
            cube.hero = hero; cube.control = ctl; cube.eyeProbe = probe;

            var juice = root.AddComponent<PalJuice>();
            juice.hero = hero;
            juice.jelly = jelly;
            juice.body = smr;
            var eyes = new List<PalJuice.Eye>();
            if (info.eyes != null)
                foreach (EyeInfo e in info.eyes)
                {
                    var pe = new PalJuice.Eye
                    {
                        blink = Find(inst.transform, "Blink_" + e.side),
                        pupil = Find(inst.transform, "Pupil_" + e.side),
                        brow = Find(inst.transform, "Brow_" + e.side),
                    };
                    float rc = Mathf.Max(0.05f, e.rc);
                    LookInfo look = info.look ?? new LookInfo();
                    pe.yaw = Mathf.Rad2Deg * look.side * e.w / rc * 0.85f;
                    pe.up = Mathf.Rad2Deg * look.up * e.h / rc * 0.85f;
                    pe.down = Mathf.Rad2Deg * look.down * e.h / rc * 0.85f;
                    if (pe.blink != null) eyes.Add(pe);
                }
            // Jack's carved eyes: blink bones, no pupils / info
            if (eyes.Count == 0)
                foreach (string side in new[] { "L", "R", "C" })
                {
                    Transform b = Find(inst.transform, "Blink_" + side);
                    if (b != null) eyes.Add(new PalJuice.Eye { blink = b });
                }
            juice.eyes = eyes.ToArray();
            juice.mouth = Find(inst.transform, "Mouth");
            juice.jaw = Find(inst.transform, "Jaw");
            juice.tongue = Find(inst.transform, "Tongue");
            juice.mouthClosed = info.mouth_closed > 0.01f ? info.mouth_closed : 0.3f;
            juice.squish = info.juice != null ? info.juice.squish : 0.6f;
            juice.flapHz = d.flapHz;
            juice.emitFlicker = d.flicker;
            juice.emitBeat = d.beat;

            // round 4: necks / eye stalks (Neck_), a peeking head (Poke_), pop-up toast (Pop_) - PalStretch finds the bones itself
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Neck_") || t.name.StartsWith("Poke_") || t.name.StartsWith("Pop_"))
                {
                    var st = root.AddComponent<PalStretch>();
                    st.juice = juice; st.jelly = jelly; st.floppy = d.floppy;
                    break;
                }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(d));
            Object.DestroyImmediate(root);
            return prefab;
        }

        static CubeSkin WriteSkin(Def d, GameObject prefab, Material mat, Material trail)
        {
            string path = SkinPath(d);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(path);
            if (skin == null) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, path); }
            skin.id = d.id;
            skin.displayName = d.display;
            skin.tagline = d.tagline;
            skin.rarity = d.rarity;
            skin.price = d.price;
            skin.diamondPrice = d.diamonds;
            skin.mesh = null;
            skin.material = mat;
            skin.keepSceneLook = false;
            skin.uiColor = Hex(d.ui);
            skin.characterPrefab = prefab;
            skin.sceneCharacter = false;
            skin.overrideTrail = true;
            skin.trailHead = Hex(d.trailHead);
            skin.trailMid = Hex(d.trailMid);
            skin.trailTail = d.trailTail;
            skin.trailMaterial = trail;
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/" + d.burst + ".prefab");
            skin.landingSquash = 0f;
            EditorUtility.SetDirty(skin);
            return skin;
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        public static string Check(Def d)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(d));
            if (p == null) return "NO PREFAB";
            var smr = p.GetComponentInChildren<SkinnedMeshRenderer>();
            var j = p.GetComponent<PalJuice>();
            bool ok = smr != null && smr.sharedMesh != null && smr.sharedMaterial != null && smr.sharedMaterial.GetTexture("_BaseMap") != null
                      && p.GetComponentInChildren<CubeCharacterControl>() != null && p.GetComponent<CubeHero>() != null
                      && p.GetComponent<HeroCharacter>() != null && j != null && j.jelly != null && (j.eyes.Length > 0 || d.name == "Hammer");   // the hammer has no eyes
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d));
            bool trail = skin != null && skin.trailMaterial != null && skin.trailMaterial.GetTexture("_PatternTex") != null;
            return (ok ? "prefab ok" : "BROKEN REFERENCES") + (trail ? ", trail ok" : ", NO TRAIL") + ", " + (smr != null && smr.sharedMesh != null ? smr.sharedMesh.triangles.Length / 3 + " tris" : "");
        }

        // ------------------------------------------------------------------ previews

        /// <summary>Edit mode, no scene touched. Per character: front (shop), 3/4, the game camera with the body turned to it (as
        /// HeroCharacter's turret does), next to the totem. Returns on-screen area at the game view vs the totem.</summary>
        public static string Sheet(string file, string only = null, int cell = 220)
        {
            var defs = new List<Def>();
            foreach (Def d in All) if (string.IsNullOrEmpty(only) || ("," + only + ",").Contains("," + d.name + ",")) defs.Add(d);
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.3f, 0.55f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Vector3 front = new Vector3(0f, 0.15f, 1f), three = new Vector3(0.6f, 0.45f, 0.7f), game = new Vector3(-0.58f, 0.57f, -0.58f);
            Vector3[] views = { front, three, game, game };
            var sheet = new Texture2D(cell * views.Length, cell * defs.Count, TextureFormat.RGB24, false);
            var totemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Prefabs/TotemCharacter.prefab");
            var areas = new List<string>();
            var px = new Texture2D(cell, cell, TextureFormat.RGB24, false);
            for (int row = 0; row < defs.Count; row++)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(defs[row]));
                if (src == null) continue;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, scene);
                var ch = g.GetComponent<CubeHero>(); var pj = g.GetComponent<PalJuice>();
                Transform turn = g.transform.Find("Rig/Turn");
                GameObject totem = null;
                for (int v = 0; v < views.Length; v++)
                {
                    Vector3 dir = views[v].normalized;
                    // the turret: the face turned most of the way to the camera at the game view
                    if (turn != null)
                    {
                        float yaw = v >= 2 ? Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg * defs[row].camShare, -defs[row].maxYaw, defs[row].maxYaw) : 0f;
                        turn.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                    if (v == 3 && totemPrefab != null) { totem = (GameObject)PrefabUtility.InstantiatePrefab(totemPrefab, scene); totem.transform.position = new Vector3(1.4f, 0f, -1.4f); }
                    if (pj != null) pj.PoseRest();
                    if (ch != null) ch.HangNow();
                    var baked = Bake(scene, g);
                    Vector3 target = v == 3 ? new Vector3(0.7f, 0.1f, -0.7f) : new Vector3(0f, 0.15f, 0f);
                    cam.orthographicSize = v == 3 ? 1.9f : 1.35f;
                    cam.transform.position = target + dir * 10f;
                    cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                    if (v == 2)
                    {
                        Color bg = cam.backgroundColor; cam.backgroundColor = Color.black; float os = cam.orthographicSize; cam.orthographicSize = 1.25f;
                        cam.Render(); RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); px.Apply(); RenderTexture.active = null;
                        int n = 0; foreach (Color32 c in px.GetPixels32()) if (c.r + c.g + c.b > 6) n++;
                        areas.Add(defs[row].name + " " + Mathf.RoundToInt(n * (280f / cell) * (280f / cell)));
                        cam.backgroundColor = bg; cam.orthographicSize = os;
                    }
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), v * cell, (defs.Count - 1 - row) * cell);
                    RenderTexture.active = null;
                    foreach (GameObject b in baked) { Object.DestroyImmediate(b.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(b); }
                    foreach (SkinnedMeshRenderer s in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceRenderingOff = false;
                }
                if (totem != null) Object.DestroyImmediate(totem);
                Object.DestroyImmediate(g);
            }
            if (totemPrefab != null)
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(totemPrefab, scene);
                Vector3 dir = game.normalized; cam.orthographicSize = 1.25f; cam.backgroundColor = Color.black;
                cam.transform.position = new Vector3(0f, 0.15f, 0f) + dir * 10f; cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                cam.Render(); RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); px.Apply(); RenderTexture.active = null;
                int n = 0; foreach (Color32 c in px.GetPixels32()) if (c.r + c.g + c.b > 6) n++;
                areas.Insert(0, "Totem " + Mathf.RoundToInt(n * (280f / cell) * (280f / cell)));
                Object.DestroyImmediate(t);
            }
            sheet.Apply();
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(px);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return "[Pals] sheet: front, 3/4, game view (turned to camera), next to totem | area: " + string.Join(", ", areas);
        }

        /// <summary>On-screen area at the game camera (measured as Sheet does) for any prefabs (comma-separated asset paths), the
        /// totem first. For sizing characters from other builders (Soul Cubes) against the totem.</summary>
        public static string MeasurePrefabs(string paths, int cell = 220)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true; cam.orthographicSize = 1.25f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Vector3 dir = new Vector3(-0.58f, 0.57f, -0.58f).normalized;
            cam.transform.position = new Vector3(0f, 0.15f, 0f) + dir * 10f; cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            var px = new Texture2D(cell, cell, TextureFormat.RGB24, false);
            var list = new List<string>();
            foreach (string raw in ("Assets/Characters/Prefabs/TotemCharacter.prefab," + paths).Split(','))
            {
                string p = raw.Trim();
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (src == null) { list.Add(p + " missing"); continue; }
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, scene);
                var baked = Bake(scene, g);
                cam.Render(); RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); px.Apply(); RenderTexture.active = null;
                int n = 0; foreach (Color32 c in px.GetPixels32()) if (c.r + c.g + c.b > 6) n++;
                list.Add(Path.GetFileNameWithoutExtension(p) + " " + Mathf.RoundToInt(n * (280f / cell) * (280f / cell)));
                foreach (GameObject b in baked) { Object.DestroyImmediate(b.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(b); }
                Object.DestroyImmediate(g);
            }
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(px);
            EditorSceneManager.ClosePreviewScene(scene);
            return "[Measure] " + string.Join(", ", list);
        }

        static List<GameObject> Bake(Scene scene, GameObject root)
        {
            var list = new List<GameObject>();
            foreach (SkinnedMeshRenderer s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var g = new GameObject("Baked"); SceneManager.MoveGameObjectToScene(g, scene);
                var mesh = new Mesh(); s.BakeMesh(mesh, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                g.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                s.forceRenderingOff = true;
                list.Add(g);
            }
            return list;
        }

        /// <summary>Play mode: wear one on the runner with its painted trail (no save touched). name = "Bloop".</summary>
        public static string Wear(string name)
        {
            string r = CubeChars.Build.CubeCharacterBuilder.Wear("Pal_" + name);
            var runner = Object.FindFirstObjectByType<CubeRailRunner>();
            Def d = System.Array.Find(All, x => x.name == name);
            var skin = d != null ? AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d)) : null;
            if (runner == null || skin == null) return r;
            var face = runner.GetComponent<FaceHuggingTrail>();
            if (face != null) face.UseMaterial(skin.trailMaterial);
            var fx = runner.GetComponent<RunnerTrailFX>();
            if (fx != null)
            {
                fx.headColor = fx.fastHeadColor = skin.trailHead;
                fx.midColor = fx.fastMidColor = skin.trailMid;
                fx.tailColor = fx.fastTailColor = skin.trailTail;
            }
            return r + (face != null ? " + paper trail" : " (no face trail on this runner)");
        }
    }
}
#endif
