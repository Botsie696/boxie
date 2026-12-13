#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds levels 11-17 of MainScene prop camera 3.12 (re-runnable) - Haunted, Snow Neon, Neon Shore, Arcade 84,
/// Offworld, Green Valley, Grimoire - and wires them into 3.12 ONLY (its own CheckpointSet_3_12 = the 3.10 set + these
/// seven, so 3.10 / 3.11 keep CheckpointSet_3_10 untouched):
///   Tools > Neon Levels > Build Assets   (looks, materials, post, profiles, CheckpointSet_3_12, the ad pylon prop)
///   Tools > Neon Levels > Wire 3.12      (opens / uses MainScene prop camera 3.12, wires, saves it)
/// </summary>
public static class NeonLevelsBuilder
{
    public const string Root = "Assets/NeonCheckpoints";
    public const string Scene312 = "Assets/MainScene prop camera 3.12.unity";
    public const string Set312 = Root + "/CheckpointSet_3_12.asset";
    const string LookDir = "Assets/PropCameraLooks/LookTransition/Looks/";
    internal const string SpiceRoot = "Assets/SpiceRouteCheckpoint";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    class Def
    {
        public string id, display;
        public string top, left, right, bottom, skyTop, skyMid, skyBot, chTop, chBot, chGlow, sun, amSky, amEq, amGround, bg, door, plank;
        public float sunI, bloomT, bloomI, sat, contrast;
        public MenuCameraPreset shot;
    }

    static readonly Def[] Defs =
    {
        new Def { id = "Haunted", display = "Haunted", top = "C8B48C", left = "5A6A58", right = "8A9A78", bottom = "2A3428", skyTop = "0A1410", skyMid = "3A5A3A", skyBot = "142018",
                  chTop = "3A5A40", chBot = "0A140E", chGlow = "A0E0A0", sun = "C8F0C0", sunI = 0.9f, amSky = "7A9A88", amEq = "6A8A70", amGround = "2A3A30", bg = "0C1810", door = "90FF9A", plank = "8A7A5A",
                  bloomT = 0.85f, bloomI = 0.6f, sat = 5f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 20f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        new Def { id = "SnowNeon", display = "Snow Neon", top = "F0F4FF", left = "2A3448", right = "485878", bottom = "141C2A", skyTop = "08121A", skyMid = "1A3040", skyBot = "2A2030",
                  chTop = "2A4050", chBot = "0A1018", chGlow = "FF8AB8", sun = "E0E8FF", sunI = 1f, amSky = "8AA0C8", amEq = "B890B0", amGround = "2A3040", bg = "0A1218", door = "FF5AA0", plank = "B8C8E0",
                  bloomT = 0.8f, bloomI = 0.7f, sat = 10f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.TopDownPushIn, positionOffset = new Vector3(0f, 21f, -5f), angles = new Vector2(70f, -30f), fov = 40f, motionSpeed = 0.03f, motionAmplitude = 18f } },
        new Def { id = "NeonShore", display = "Neon Shore", top = "2A3A40", left = "1A262C", right = "2E4248", bottom = "0C1214", skyTop = "1A3A3A", skyMid = "3A7A72", skyBot = "0E2A2C",
                  chTop = "4A8A82", chBot = "0A2226", chGlow = "60FFE0", sun = "C0FFF0", sunI = 0.9f, amSky = "6AA8A0", amEq = "8AB8B0", amGround = "1A3030", bg = "0E2828", door = "40FFE0", plank = "3A5A60",
                  bloomT = 0.8f, bloomI = 0.75f, sat = 8f, contrast = 14f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.TelephotoPan, positionOffset = new Vector3(0f, 20f, -48f), angles = new Vector2(22f, 60f), fov = 15f, motionSpeed = 0.03f, motionAmplitude = 10f } },
        new Def { id = "Arcade84", display = "Arcade 84", top = "D096BE", left = "46387A", right = "3C5A82", bottom = "1E1430", skyTop = "14081E", skyMid = "3A1A5A", skyBot = "1A0A2A",
                  chTop = "3A1A5A", chBot = "0E0618", chGlow = "FF4AC8", sun = "FFE0F8", sunI = 1f, amSky = "A080D0", amEq = "D090C0", amGround = "2A1A3A", bg = "140A20", door = "FF50D0", plank = "C878B0",
                  bloomT = 0.8f, bloomI = 0.7f, sat = 12f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.LowSideTrack, positionOffset = new Vector3(0f, 3.5f, -12.5f), angles = new Vector2(12f, -40f), fov = 46f, motionSpeed = 0.03f, motionAmplitude = 5f } },
        new Def { id = "Offworld", display = "Offworld", top = "F07838", left = "1E7A78", right = "32A090", bottom = "281432", skyTop = "0A0414", skyMid = "4A1450", skyBot = "C0401E",
                  chTop = "5A1A4A", chBot = "0A0410", chGlow = "FF8A3A", sun = "FFD0A0", sunI = 1.05f, amSky = "A070C0", amEq = "F09060", amGround = "2A1430", bg = "0C0414", door = "60FFB0", plank = "E07040",
                  bloomT = 0.8f, bloomI = 0.7f, sat = 15f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 110f), fov = 42f, motionSpeed = 0.025f, motionAmplitude = 35f } },
        new Def { id = "GreenValley", display = "Green Valley", top = "9ACE4E", left = "2A3E3A", right = "54685C", bottom = "1E2A26", skyTop = "6A8A9A", skyMid = "B8C8C0", skyBot = "4A7A3A",
                  chTop = "9AC0A8", chBot = "2A5030", chGlow = "F0F8D0", sun = "FFF4D8", sunI = 1.1f, amSky = "B0C8D8", amEq = "C0D0A0", amGround = "3A5030", bg = "4A6A5A", door = "F0FFA0", plank = "8A7050",
                  bloomT = 1f, bloomI = 0.25f, sat = 10f, contrast = 8f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.TopDownPushIn, positionOffset = new Vector3(0f, 21f, -5f), angles = new Vector2(70f, 150f), fov = 40f, motionSpeed = 0.03f, motionAmplitude = 18f } },
        new Def { id = "Grimoire", display = "Grimoire", top = "C89858", left = "2A4A44", right = "4A6A5E", bottom = "141E1C", skyTop = "0A1A18", skyMid = "2A6A5E", skyBot = "0E2420",
                  chTop = "3A7A6A", chBot = "0A1614", chGlow = "FFB050", sun = "FFD8A0", sunI = 0.95f, amSky = "6AA898", amEq = "D0A070", amGround = "1A2A28", bg = "0E2420", door = "FFA040", plank = "A07040",
                  bloomT = 0.85f, bloomI = 0.55f, sat = 8f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.LowSideTrack, positionOffset = new Vector3(0f, 3.5f, -12.5f), angles = new Vector2(12f, 75f), fov = 46f, motionSpeed = 0.03f, motionAmplitude = 5f } },
        // 8 = level 16, the grand finale "Neo Edo" (FinaleCheckpoint: three acts, animated posters - Tools > Neon Levels > Build Finale)
        new Def { id = "NeoEdo", display = "Neo Edo", top = "1A1420", left = "C81E30", right = "1E2A50", bottom = "140C10", skyTop = "F2B33A", skyMid = "F08A1C", skyBot = "6A2420",
                  chTop = "F2B038", chBot = "6A2420", chGlow = "FF5A6A", sun = "FFF0D8", sunI = 1.05f, amSky = "F0D0A0", amEq = "E09070", amGround = "40202A", bg = "F2B33A", door = "FFC83C", plank = "E8C890",
                  bloomT = 0.85f, bloomI = 0.55f, sat = 10f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 9 = level 17 "Tsukiyo" (TsukiyoCheckpoint: the ink-wash moon valley, hometown legs, pointing villagers - Tools > Neon Levels > Build Tsukiyo)
        new Def { id = "Tsukiyo", display = "Tsukiyo", top = "E8DFCC", left = "C23A2E", right = "2C313C", bottom = "15161A", skyTop = "3C4048", skyMid = "8C9098", skyBot = "C4C8CE",
                  chTop = "8C9198", chBot = "272B33", chGlow = "DCE2EA", sun = "D8E0F0", sunI = 0.95f, amSky = "8890A0", amEq = "9A98A0", amGround = "3A3432", bg = "8E939A", door = "FF8A40", plank = "D8C8A8",
                  bloomT = 0.9f, bloomI = 0.55f, sat = -4f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.TelephotoPan, positionOffset = new Vector3(0f, 20f, -48f), angles = new Vector2(22f, -150f), fov = 15f, motionSpeed = 0.03f, motionAmplitude = 10f } },
        // 10 = "The Mooooo" (MooCheckpoint: a cartoon cow world - floating meadow islands with 3D critters that look at each
        // other, birds, cartoon particles; whole-leg cartoon designs - Tools > Neon Levels > Build The Mooooo). left / right
        // have near-equal luminance on purpose: MooLeg.hlsl shades each visible face itself and only reads the light ratio
        // for cast shadows; the menu band (MainUi diorama) shows these sky / pink sides.
        new Def { id = "Moo", display = "The Mooooo", top = "FFF4DC", left = "7EC8F0", right = "F0A0C8", bottom = "3A2C30", skyTop = "8ED2F0", skyMid = "D2ECF5", skyBot = "FFF4DA",
                  chTop = "D2ECF5", chBot = "EAF2E0", chGlow = "FFF6D0", sun = "FFF6E6", sunI = 1.05f, amSky = "E0ECF2", amEq = "E8E0CC", amGround = "8A7A6A", bg = "D2ECF5", door = "FFD23F", plank = "FFE6A0",
                  bloomT = 1f, bloomI = 0.25f, sat = 8f, contrast = 8f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 160f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 11 = "Apocalypse" (ApocalypseCheckpoint: an overgrown, abandoned city in gouache - railway legs on rusted bridges
        // and viaducts, creepers hanging from them, ruined towers, a tram for the moving obstacles - Tools > Neon Levels >
        // Build Apocalypse). left / right have near-equal luminance on purpose (ApLeg.hlsl shades the faces itself).
        new Def { id = "Apocalypse", display = "Apocalypse", top = "C4B69E", left = "C0703A", right = "6E9440", bottom = "2A2A38", skyTop = "2E74C6", skyMid = "45A6DC", skyBot = "FFEEDC",
                  chTop = "FFF0E0", chBot = "CFE6D2", chGlow = "FFF2D0", sun = "FFF4DC", sunI = 1.05f, amSky = "CFE4F0", amEq = "E8E0C8", amGround = "6A8060", bg = "45A6DC", door = "FFB43C", plank = "C89A62",
                  bloomT = 1f, bloomI = 0.2f, sat = 14f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 75f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 11 = "Lantern Peaks" (LanternPeaksCheckpoint: a dusk village of lantern-lit houses on stone pillars over a sea of
        // cloud - wooden walkway legs with paintings and lanterns, a panoramic backdrop, birds - Tools > Neon Levels > Build
        // Lantern Peaks). left / right have near-equal luminance on purpose (LpLeg.hlsl shades the faces itself).
        new Def { id = "LanternPeaks", display = "Lantern Peaks", top = "C8A47A", left = "C08A5A", right = "8C98B0", bottom = "2A3048", skyTop = "16203E", skyMid = "34507A", skyBot = "6E9AB0",
                  chTop = "4A6A8E", chBot = "2A3A5A", chGlow = "FFB860", sun = "FFE6C8", sunI = 1f, amSky = "9AB0D0", amEq = "C0B0A8", amGround = "4A4A5A", bg = "34507A", door = "FFB050", plank = "C8A47A",
                  bloomT = 0.9f, bloomI = 0.45f, sat = 6f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.TelephotoPan, positionOffset = new Vector3(0f, 20f, -48f), angles = new Vector2(22f, 120f), fov = 15f, motionSpeed = 0.03f, motionAmplitude = 10f } },
        // 12 = "Cyber City" (CyberCheckpoint: a rain-soaked neon megacity at night - violet legs with checkpoint 2's shading
        // and long neon writing on their sides, towers with screens playing ads, skyways, flying cars, neon-art rocks, TV-tree
        // corner props - Tools > Neon Levels > Build Cyber City). The block roles' shading is copied from Crimson by the builder.
        new Def { id = "CyberCity", display = "Cyber City", top = "B8A4FF", left = "2C2C8C", right = "D23CC8", bottom = "160E36", skyTop = "05061A", skyMid = "1A0E3A", skyBot = "3A1050",
                  chTop = "2A1650", chBot = "07061A", chGlow = "FF2EA0", sun = "D8C8FF", sunI = 1f, amSky = "7A70C8", amEq = "B070C0", amGround = "1A1430", bg = "0B0A24", door = "22E2FF", plank = "8A70E0",
                  bloomT = 0.9f, bloomI = 0.6f, sat = 12f, contrast = 14f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -110f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 13 = "Atlantis" (AtlantisCheckpoint: a drowned city deep under the sea - coral reefs, kelp forests, sub-car traffic,
        // clownfish and fish schools, far-away stories; it ARRIVES as water filling the screen - Tools > Neon Levels > Build
        // Atlantis). The legs re-hue checkpoint 2's shading to sand + coral (AtlantisBuilder.ReefLegs).
        new Def { id = "Atlantis", display = "Atlantis", top = "F4DEB4", left = "FF8A5C", right = "C8506A", bottom = "1A2A44", skyTop = "1E8CA8", skyMid = "0C3E5E", skyBot = "04142A",
                  chTop = "0E3A56", chBot = "03101C", chGlow = "60E0E8", sun = "C8F4FF", sunI = 0.95f, amSky = "6AA8C0", amEq = "3A7890", amGround = "102030", bg = "06182A", door = "60F0E0", plank = "E8D2A8",
                  bloomT = 0.85f, bloomI = 0.5f, sat = 6f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -120f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 14 = "Verdant Spires" (VerdantSpiresCheckpoint: a comic-book city of tall ochre towers with orange domes, cables and
        // glowing orbs in a light green mist - printed walkway legs with posters, drifting cloud puffs - Tools > Neon Levels >
        // Build Verdant Spires). left / right have near-equal luminance on purpose (VsLeg.hlsl prints the faces itself).
        new Def { id = "VerdantSpires", display = "Verdant Spires", top = "D6A422", left = "C8962A", right = "8E9A52", bottom = "2E3822", skyTop = "E6E4B0", skyMid = "A8C278", skyBot = "406A42",
                  chTop = "B4CA88", chBot = "405E38", chGlow = "FCF472", sun = "FFF6D8", sunI = 1.05f, amSky = "D8E0B8", amEq = "C8C890", amGround = "4A5A34", bg = "A8C278", door = "FCE45A", plank = "D6A422",
                  bloomT = 0.92f, bloomI = 0.4f, sat = 4f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.LowSideTrack, positionOffset = new Vector3(0f, 3.5f, -12.5f), angles = new Vector2(12f, 30f), fov = 46f, motionSpeed = 0.03f, motionAmplitude = 5f } },
        // 15 = "New Friend" (NewFriendCheckpoint: a cosy, relaxing cartoon street at dusk - huge soft blob giants whose eyes
        // follow the runner, peekers over the roofs, critters, paper lanterns; grassy turf legs - Tools > Neon Levels > Build
        // New Friend). The legs re-hue checkpoint 2's shading to grass + terracotta (NewFriendBuilder.TurfLegs).
        new Def { id = "NewFriend", display = "New Friend", top = "7CC456", left = "E0905C", right = "A05C6A", bottom = "3A2A30", skyTop = "1E4A40", skyMid = "3E6E5E", skyBot = "C07A3A",
                  chTop = "3E6E5E", chBot = "1A2A26", chGlow = "FFB050", sun = "FFE6C0", sunI = 1f, amSky = "9AC0B0", amEq = "E0B080", amGround = "4A3A30", bg = "3E6E5E", door = "FFB050", plank = "E8C890",
                  bloomT = 0.85f, bloomI = 0.55f, sat = 8f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 20f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 16 = "Ocean Drive" (OceanDriveCheckpoint: a Miami beach-front at sunset - art deco hotels in mint and aqua with pink
        // neon, red-cement sidewalks, palm islands below the track, the bay, a far skyline, flamingos, a helicopter; golden
        // hour turns to neon dusk through the level - Tools > Neon Levels > Build Ocean Drive). The legs re-hue checkpoint 2's
        // shading to a cream promenade + mint / deep teal stucco (OceanDriveBuilder.PromenadeLegs).
        new Def { id = "OceanDrive", display = "Ocean Drive", top = "F2DFC4", left = "7FD8C4", right = "2A6E86", bottom = "22283C", skyTop = "2C2070", skyMid = "C03C90", skyBot = "FF7A58",
                  chTop = "4A2A80", chBot = "140C34", chGlow = "FF5AA8", sun = "FFC8A0", sunI = 1.05f, amSky = "8A7AD0", amEq = "FF9AA0", amGround = "2A2050", bg = "2C1A5A", door = "FF3CAC", plank = "F2DFC4",
                  bloomT = 0.82f, bloomI = 0.75f, sat = 16f, contrast = 14f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -40f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 17 = "Chicago" (ChicagoCheckpoint: the city as a comic-book panel - a baked 360 degree aerial panorama of the Loop,
        // the river and the lake under a teal sky with inked clouds and airliners, boats crawling on the moving river, the
        // elevated L railway as the legs - Tools > Neon Levels > Chicago > Build + wire 3.15). 3.15 ONLY, level 14 in place of
        // Neo Edo (CheckpointSet_3_15); not in Lineup (3.12 keeps Neo Edo). ChicagoBuilder.LRailLegs re-hues the legs.
        new Def { id = "Chicago", display = "Chicago", top = "E6DCC8", left = "6E9C7C", right = "2C5250", bottom = "1E2634", skyTop = "2C7680", skyMid = "56A4A0", skyBot = "9CCEBE",
                  chTop = "56A4A0", chBot = "1E3A40", chGlow = "FFD27A", sun = "FFF2DC", sunI = 1.05f, amSky = "B8DCD4", amEq = "E8D8C0", amGround = "4A5A5A", bg = "56A4A0", door = "FFC83C", plank = "E6DCC8",
                  bloomT = 0.95f, bloomI = 0.3f, sat = 6f, contrast = 10f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 18 = Las Vegas Grand Prix (3.15 only, VegasBuilder): a live F1 night race on the Strip - asphalt decks, barrier walls
        new Def { id = "Vegas", display = "Las Vegas", top = "3E404C", left = "E6EAF2", right = "2A3A6E", bottom = "161A2A", skyTop = "141A4E", skyMid = "2A3882", skyBot = "C462A8",
                  chTop = "2A3882", chBot = "141A3A", chGlow = "FFD43C", sun = "FFD8C8", sunI = 0.95f, amSky = "8C94D8", amEq = "D898C4", amGround = "3A3058", bg = "2A3882", door = "FFD43C", plank = "3E404C",
                  bloomT = 0.9f, bloomI = 0.5f, sat = 10f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 19 = Smoke Show (3.15 only, SmokeShowBuilder, level 20 after Ocean Drive): a drift show in the M colours - the user's car
        // posters alive in the backdrop (burnouts, M-colour tyre smoke, BMWs cruising), legs = a drift track (asphalt, skid marks, M kerbs)
        new Def { id = "SmokeShow", display = "Smoke Show", top = "4A4E5C", left = "E8EEF6", right = "1C3A78", bottom = "0E1A3C", skyTop = "0E1A3C", skyMid = "1C4FA0", skyBot = "81C4FF",
                  chTop = "1C4FA0", chBot = "0E1A3C", chGlow = "81C4FF", sun = "F6F8FC", sunI = 1.0f, amSky = "A8C8F0", amEq = "D8E4F4", amGround = "2A3458", bg = "1C4FA0", door = "81C4FF", plank = "4A4E5C",
                  bloomT = 0.9f, bloomI = 0.45f, sat = 12f, contrast = 12f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 20 = Toy Kingdom (3.15 / 3.16, ToyKingdomBuilder; plays level 3, right after Crimson - StartLevelAB.InsertName): a world of
        // toy bricks in bright daylight - legs a colour each with studded rims (TkLeg), brick islands, castles, bridges, brick clouds
        new Def { id = "ToyKingdom", display = "Toy Kingdom", top = "F6F2E8", left = "ECE6DA", right = "B4BED0", bottom = "56627A", skyTop = "2A86E6", skyMid = "6CC0F6", skyBot = "D2F0FF",
                  chTop = "6CC0F6", chBot = "2E6CB8", chGlow = "FFE680", sun = "FFF6E2", sunI = 1.1f, amSky = "C4E6FF", amEq = "F4ECD8", amGround = "6A8A5A", bg = "6CC0F6", door = "FFCB1F", plank = "F6F2E8",
                  bloomT = 1.0f, bloomI = 0.22f, sat = 14f, contrast = 8f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
        // 21 = Block Rain (3.15 / 3.16, BlockRainBuilder; plays right after The Mooooo - StartLevelAB): a twilight world built of
        // falling blocks - legs of fitted jewel pieces (BrLeg), block islands with pieces raining onto them, a giant falling-block
        // game played far away on the horizon, lots of floating pieces
        new Def { id = "BlockRain", display = "Block Rain", top = "F4F0FA", left = "E8E2F2", right = "B0AED0", bottom = "4A4470", skyTop = "1A164E", skyMid = "5C3EAA", skyBot = "FFAA96",
                  chTop = "5C3EAA", chBot = "1A164E", chGlow = "FFB48C", sun = "FFF0E4", sunI = 1.05f, amSky = "B8B0F0", amEq = "F2E0EC", amGround = "4A3E7A", bg = "5C3EAA", door = "34DCD2", plank = "F4F0FA",
                  bloomT = 1.0f, bloomI = 0.3f, sat = 14f, contrast = 8f,
                  shot = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f } },
    };

    [MenuItem("Tools/Neon Levels/Build Assets")]
    public static void MenuBuild() => BuildAssets();

    [MenuItem("Tools/Neon Levels/Wire 3.12")]
    public static void MenuWire() => Wire312();

    [MenuItem("Tools/Neon Levels/Wire MainUi (menu bands for 11-15)")]
    public static void MenuWireMainUi() => WireMainUi();

    public const string MenuScene = "Assets/MainUi.unity";

    /// <summary>Points the main menu (MainMenuController + MenuDioramaRig in MainUi) at CheckpointSet_3_12, so it shows a
    /// band for every level 1-15 and unlocks / launches 11-15. Only those two references change. The bands need baked
    /// slices: in 3.12 Play mode run MenuSliceBaker.Bake(11) (keeps 1-10 as they were).</summary>
    public static void WireMainUi()
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(Set312);
        if (set == null) { Debug.LogError("[NeonLevels] run Build Assets first."); return; }
        string back = EditorSceneManager.GetActiveScene().path;
        var scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
        set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(Set312);   // opening a scene can unload the copy loaded before
        int n = 0;
        foreach (var ctl in Object.FindObjectsByType<MainMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { ctl.checkpoints = set; EditorUtility.SetDirty(ctl); n++; }
        foreach (var rig in Object.FindObjectsByType<MenuDioramaRig>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { rig.checkpoints = set; EditorUtility.SetDirty(rig); n++; }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NeonLevels] MainUi wired to " + set.name + " (" + set.checkpoints.Count + " levels, " + n + " components).");
        if (!string.IsNullOrEmpty(back) && back != MenuScene) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
    }

    static void Folder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static Material MaterialAt(string path, Shader shader, Material from)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = from != null ? new Material(from) : new Material(shader);
            m.shader = shader;
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != shader) m.shader = shader;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Which designs keep their assets (look, materials, post, profile). Index = the design (Defs / the shader's level
    /// id - 1). Snow Neon (1) and Arcade 84 (3) were cut and deleted. Which of these are levels, and in what order, is Lineup.</summary>
    public static readonly int[] Kept = { 0, 2, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21 };   // 17 Chicago, 18 Las Vegas, 19 Smoke Show, 20 Toy Kingdom, 21 Block Rain: 3.15 levels (ChicagoBuilder, VegasBuilder, SmokeShowBuilder, ToyKingdomBuilder, BlockRainBuilder), benched here
    static readonly int[] Cut = { 1, 3 };

    /// <summary>The 3.12 levels after the Spice Route, in order: level 11 = Lineup[0], 12 = Lineup[1], ... The last one is the
    /// grand finale. A design in Kept but not here is BENCHED - its look, materials, post and profile stay in the project as a
    /// backup, it is just not in CheckpointSet_3_12. To bring one back: put its index here, run Tools > Neon Levels > Apply 3.12
    /// Line-up, then re-bake the menu slices from that level (3.12 Play mode: MenuSliceBaker.Bake(level)).
    /// Benched 2026-11-28: Offworld (4); Neon Shore (2) - Tsukiyo took its place; Haunted (0) - cut by the user, 14 levels;
    /// Green Valley (5) - The Mooooo (9) took its place; Grimoire (6) - Apocalypse (10) took its place.
    /// Benched 2026-11-29: Tsukiyo (8) - Lantern Peaks (11) took its place as level 11.</summary>
    public static readonly int[] Lineup = { 11, 9, 10, 7, 12, 13, 14, 15, 16 };   // Lantern Peaks, The Mooooo, Apocalypse, Neo Edo, Cyber City, Atlantis, Verdant Spires, New Friend, Ocean Drive (Verdant Spires plays as level 4 - Swapped312)

    /// <summary>The level slot a design was made for (11+), or -1 when it is benched. It plays at PositionOf (Swapped312 may move it).</summary>
    public static int LevelOf(int design) { int k = System.Array.IndexOf(Lineup, design); return k < 0 ? -1 : 11 + k; }
    public static int LastLevel => 10 + Lineup.Length;

    /// <summary>The guide line over the runner's leg (DynamicPathGenerator.guideTrailColor) per design: a glowing HDR colour
    /// picked to CONTRAST with that level's deck, so it is always clear where the runner is and where its leg goes (the
    /// user: the pale cream lines got lost on light / warm decks). Applied with the line-up, so it wins over each level
    /// builder's own guide value.</summary>
    public static Color ClearGuide(int design)
    {
        switch (design)
        {
            case 7:  return new Color(2.6f, 1.9f, 0.35f, 0.95f);   // Neo Edo: near-black deck -> gold
            case 8:  return new Color(0.3f, 1.2f, 2.6f, 0.95f);    // Tsukiyo: cream deck -> electric blue
            case 9:  return new Color(2.4f, 0.35f, 1.5f, 0.95f);   // The Mooooo: cow hide -> hot magenta
            case 10: return new Color(0.3f, 1.9f, 2.4f, 0.95f);    // Apocalypse: red deck -> bright cyan
            case 11: return new Color(0.25f, 1.7f, 2.4f, 0.95f);   // Lantern Peaks: honey wood -> electric cyan
            case 12: return new Color(0.45f, 1f, 0.08f, 1f);       // Cyber City: neon green on the deck's dark runner lane (the
                                                                   // trail's vertex colour clamps HDR - 2.6 lime showed pale yellow on lilac)
            case 13: return new Color(0.2f, 1.9f, 2.6f, 0.95f);    // Atlantis: pale sand + coral-pink rims -> electric cyan (pink blended into the coral)
            case 14: return new Color(0.3f, 1.5f, 2.6f, 0.95f);    // Verdant Spires: gold deck -> electric blue
            case 15: return new Color(2.4f, 0.35f, 1.6f, 0.95f);   // New Friend: green deck -> hot magenta
            case 16: return new Color(0.15f, 1.9f, 2.3f, 0.95f);   // Ocean Drive: cream promenade + pink neon rims -> electric cyan
            case 17: return new Color(0.3f, 1.35f, 2.7f, 0.95f);   // Chicago: pale deck, dark girders -> Chicago-flag sky blue (apart from the red obstacles)
            case 18: return new Color(2.6f, 1.9f, 0.3f, 0.95f);    // Las Vegas: dark asphalt deck, blue / white kerbs -> gold
            case 19: return new Color(2.6f, 2.0f, 0.25f, 0.95f);   // Smoke Show: asphalt deck, M blue / white kerbs, navy-blue world -> gold
            case 20: return new Color(2.4f, 2.4f, 2.5f, 0.95f);    // Toy Kingdom: a deck in every toy colour -> white light (no colour of its own to clash)
            case 21: return new Color(2.4f, 2.4f, 2.5f, 0.95f);    // Block Rain: a deck of jewel pieces in every colour -> white light
            default: return new Color(0.3f, 1.8f, 2.4f, 0.95f);    // anything newer: bright cyan until it gets its own
        }
    }

    /// <summary>Writes ClearGuide for every kept design into the scene's NeonLevelsController.guideColors.</summary>
    /// <summary>THE LIT LANE on the face the runner is on (ActiveFaceHighlight: from just behind the runner to the leg's far
    /// end - "the line the player is on"). It is alpha blended with an LDR vertex colour, so it is ClearGuide's hue at full
    /// LDR strength, fairly opaque - never the white every level used to get, which washed out on light decks.</summary>
    public static Color ClearFace(int design)
    {
        Color g = ClearGuide(design);
        float m = Mathf.Max(g.r, Mathf.Max(g.g, g.b));
        return new Color(g.r / m, g.g / m, g.b / m, 0.85f);
    }

    /// <summary>The lane's flash on a side switch: the same hue, white-hot.</summary>
    public static Color ClearFaceSwitch(int design)
    {
        Color f = Color.Lerp(ClearFace(design), Color.white, 0.55f);
        f.a = 0.95f;
        return f;
    }

    static void ApplyClearGuides()
    {
        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) return;
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Defs.Length) guides.Add(Color.white);
        foreach (int i in Kept) guides[i] = ClearGuide(i);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);
    }

    /// <summary>The design's profile asset. Its file name keeps the number it was first built with; the level is profile.index.</summary>
    public static CheckpointProfile ProfileOf(int design)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:CheckpointProfile", new[] { Root + "/Profiles" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.EndsWith("_" + Defs[design].id + ".asset")) return AssetDatabase.LoadAssetAtPath<CheckpointProfile>(p);
        }
        return null;
    }

    public static string LookPath(int i) => LookDir + "Look_Neon_" + Defs[i].id + ".asset";
    internal static string MatPrefix(int i) => Root + "/Materials/M_Nl_" + Defs[i].id + "_";
    static string VolPath(int i) => Root + "/Settings/Neon_" + Defs[i].id + "_Volume.asset";
    internal static string ProfilePath(int level, int i) => Root + "/Profiles/CP" + level + "_" + Defs[i].id + ".asset";

    /// <summary>The first build named everything by level number (11-17); move those to design names (GUIDs kept) and
    /// delete the cut designs' assets.</summary>
    static void Migrate()
    {
        void Move(string from, string to) { if (from != to && AssetDatabase.LoadMainAssetAtPath(from) != null && AssetDatabase.LoadMainAssetAtPath(to) == null) AssetDatabase.MoveAsset(from, to); }
        for (int i = 0; i < Defs.Length; i++)
        {
            int old = 11 + i;
            Move(LookDir + "Look_Neon" + old + "_" + Defs[i].id + ".asset", LookPath(i));
            Move(Root + "/Settings/Neon" + old + "_Volume.asset", VolPath(i));
            Move(Root + "/Profiles/CP" + old + "_" + Defs[i].id + ".asset", ProfilePath(11 + System.Array.IndexOf(Kept, i), i));
            foreach (string part in new[] { "Leg", "LegFade", "Player", "Obstacle", "Sky" })
                Move(Root + "/Materials/M_Nl" + old + "_" + part + ".mat", MatPrefix(i) + part + ".mat");
        }
        foreach (int i in Cut)
        {
            AssetDatabase.DeleteAsset(LookPath(i));
            AssetDatabase.DeleteAsset(VolPath(i));
            foreach (string guid in AssetDatabase.FindAssets("t:CheckpointProfile", new[] { Root + "/Profiles" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith("_" + Defs[i].id + ".asset")) AssetDatabase.DeleteAsset(p);
            }
            foreach (string part in new[] { "Leg", "LegFade", "Player", "Obstacle", "Sky" }) AssetDatabase.DeleteAsset(MatPrefix(i) + part + ".mat");
        }
        // Profile files are no longer renamed when the line-up changes (benched designs keep theirs): profile.index is the level.
    }

    public static void BuildAssets()
    {
        Folder("Assets", "NeonCheckpoints");
        Folder(Root, "Materials");
        Folder(Root, "Settings");
        Folder(Root, "Profiles");
        Folder(Root, "Props");
        Folder(Root, "Textures");
        Migrate();

        string S = SpiceRoot + "/Materials/";
        Shader ff = Shader.Find("PropLooks/FlatFaceBlock");
        var looks = new AtmosphereLook[Defs.Length];
        foreach (int i in Kept) looks[i] = BuildLook(i, ff, S);

        string M = Root + "/Materials/";
        var bd = MaterialAt(M + "M_Neon_Backdrop.mat", Shader.Find("NeonCheckpoints/Backdrop"), null);
        bd.renderQueue = 2503;
        AssignPaintings(bd);
        MaterialAt(M + "M_Neon_Runner.mat", Shader.Find("NeonCheckpoints/Runner"), AssetDatabase.LoadAssetAtPath<Material>(S + "M_Spice_RunnerBody.mat"));
        MaterialAt(M + "M_Neon_Flake.mat", Shader.Find("NeonCheckpoints/Flake"), null);
        var pylonMat = MaterialAt(M + "M_Neon_Pylon.mat", Shader.Find("NeonCheckpoints/Pylon"), null);
        BuildPylon(pylonMat);
        BuildProfilesAndSet(looks);
        AssetDatabase.SaveAssets();
        Debug.Log("[NeonLevels] assets built: " + Kept.Length + " looks, levels 11-" + LastLevel + ", " + Set312);
    }

    internal static AtmosphereLook BuildLook(int i, Shader ff, string S)
    {
        Def d = Defs[i];
        string M = MatPrefix(i);
        Material block = MaterialAt(M + "Leg.mat", ff, AssetDatabase.LoadAssetAtPath<Material>(S + "M_Spice_Leg.mat"));
        Material fade = MaterialAt(M + "LegFade.mat", ff, AssetDatabase.LoadAssetAtPath<Material>(S + "M_Spice_LegFade.mat"));
        Material player = MaterialAt(M + "Player.mat", ff, AssetDatabase.LoadAssetAtPath<Material>(S + "M_Spice_Player.mat"));
        Material obstacle = MaterialAt(M + "Obstacle.mat", ff, AssetDatabase.LoadAssetAtPath<Material>(S + "M_Spice_Obstacle.mat"));
        Material srcSky = AssetDatabase.LoadAssetAtPath<Material>(S + "M_Spice_Sky.mat");
        Material sky = MaterialAt(M + "Sky.mat", srcSky.shader, srcSky);
        foreach (Material m in new[] { block, fade, player })
        {
            m.SetColor("_TopColor", H(d.top));
            m.SetColor("_LeftColor", H(d.left));
            m.SetColor("_RightColor", H(d.right));
            m.SetColor("_BottomColor", H(d.bottom));
            m.SetColor("_ShadowColor", H(d.left));
            m.SetFloat("_ShadowStrength", 0.3f);
            m.SetColor("_FogTopColor", H(d.chTop));
            m.SetColor("_FogBottomColor", H(d.chBot));
            m.SetFloat("_FogStart", 16f);
            m.SetFloat("_FogEnd", 70f);
            m.SetFloat("_FogMax", 0.25f);
            m.SetFloat("_ChasmFogMix", 0.25f);
            m.SetColor("_GlowTint", H(d.door));
            m.SetFloat("_GlowGain", 0f);
        }
        obstacle.CopyPropertiesFromMaterial(block);
        obstacle.SetColor("_TopColor", H("E8283C")); obstacle.SetColor("_LeftColor", H("98142E"));
        obstacle.SetColor("_RightColor", H("C81E36")); obstacle.SetColor("_BottomColor", H("6A0E20"));
        sky.SetColor("_TopColor", H(d.skyTop));
        sky.SetColor("_MidColor", H(d.skyMid));
        sky.SetColor("_BottomColor", H(d.skyBot));
        sky.SetColor("_GlowColor", H(d.chGlow));
        sky.SetColor("_VignetteColor", H(d.bottom));

        VolumeProfile vol = BuildPost(i);
        string path = LookPath(i);
        var look = AssetDatabase.LoadAssetAtPath<AtmosphereLook>(path);
        if (look == null) { look = ScriptableObject.CreateInstance<AtmosphereLook>(); AssetDatabase.CreateAsset(look, path); }
        look.sourceScene = "Neon Level " + d.display;
        look.Capture(new AtmosphereLook.Sources { block = block, blockFade = fade, player = player, obstacle = obstacle, sky = sky });
        look.hasChasm = true;
        look.chasmTop = H(d.chTop);
        look.chasmBottom = H(d.chBot);
        look.chasmGlow = H(d.chGlow);
        look.chasmGlowStrength = 0.3f;
        look.chasmGlowCentre = new Vector2(0.5f, 0.4f);
        look.chasmGlowRadius = 0.7f;
        look.sunColor = H(d.sun);
        look.sunIntensity = d.sunI;
        look.sunShadowStrength = 0.5f;
        look.sunEuler = new Vector3(40f, 30f, 0f);
        look.ambientMode = (int)AmbientMode.Trilight;
        look.ambientSky = H(d.amSky);
        look.ambientEquator = H(d.amEq);
        look.ambientGround = H(d.amGround);
        look.cameraBackground = H(d.bg);
        look.volumeProfile = vol;
        look.aheadKeys = new[] { Color.white, H("FFF6EE"), H("F8F0E8"), H("F0E8E0") };
        look.travelledColor = H(d.plank);
        look.doorGlowColor = H(d.door);
        look.doorStoneColor = H(d.left);
        look.sceneAccent = H(d.door);
        look.wispColorA = H(d.door);
        look.wispColorB = H(d.chGlow);
        look.trailSwitchColor = H(d.door);
        look.faceColor = ClearFace(i);
        look.faceSwitchColor = ClearFaceSwitch(i);
        look.arrowColor = Color.white;
        look.plankColor = H(d.plank);
        look.obstacleGlowColor = H("FF3040");
        look.obstacleGlowIntensity = 0f;
        look.obstacleGlowRange = 4f;
        look.skyTopColor = H(d.skyTop);
        EditorUtility.SetDirty(look);
        return look;
    }

    static VolumeProfile BuildPost(int i)
    {
        Def d = Defs[i];
        string path = VolPath(i);
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
        T Get<T>() where T : VolumeComponent
        {
            if (!p.TryGet(out T c))
            {
                c = p.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            return c;
        }
        var bloom = Get<Bloom>();
        bloom.threshold.Override(d.bloomT);
        bloom.intensity.Override(d.bloomI);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(Color.white);
        var ca = Get<ColorAdjustments>();
        ca.postExposure.Override(0f);
        ca.contrast.Override(d.contrast);
        ca.saturation.Override(d.sat);
        ca.colorFilter.Override(Color.white);
        var vig = Get<Vignette>();
        vig.color.Override(H(d.bg));
        vig.intensity.Override(0.22f);
        vig.smoothness.Override(0.5f);
        EditorUtility.SetDirty(p);
        return p;
    }

    // ------------------------------------------------------------------ painting slots

    /// <summary>Optional painted base images for the shore, the valley and the grimoire: drop Shore.png / Valley.png /
    /// Grimoire.png (portrait, ideally 9:16, your own or licensed art) into NeonCheckpoints/Textures and run Build Assets.
    /// The backdrop animates on top of the image (waves, clouds, mist, eyes that follow the runner); without an image
    /// it paints the scene procedurally.</summary>
    static void AssignPaintings(Material bd)
    {
        string[] names = { "Shore", "Valley", "Grimoire" };
        string[] props = { "_TexShore", "_TexValley", "_TexGrim" };
        var on = Vector4.zero;
        var aspect = Vector4.one * 0.5625f;
        for (int k = 0; k < names.Length; k++)
        {
            string path = null;
            foreach (string ext in new[] { ".png", ".jpg", ".jpeg" })
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + names[k] + ext) != null) path = Root + "/Textures/" + names[k] + ext;
            Texture2D tex = null;
            if (path != null)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            bd.SetTexture(props[k], tex);
            on[k] = tex != null ? 1f : 0f;
            if (tex != null) aspect[k] = tex.width / (float)tex.height;
        }
        bd.SetVector("_TexOn", on);
        bd.SetVector("_TexAspect", aspect);
        EditorUtility.SetDirty(bd);
    }

    // ------------------------------------------------------------------ the ad pylon (corner prop)

    static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> tri, Vector3 o, Vector3 right, Vector3 up, Vector3 normal, Color col)
    {
        int b = v.Count;
        v.Add(o); v.Add(o + right); v.Add(o + up); v.Add(o + right + up);
        for (int k = 0; k < 4; k++) { n.Add(normal); c.Add(col); }
        uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
        tri.AddRange(new[] { b, b + 2, b + 1, b + 2, b + 3, b + 1 });
    }

    static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> tri, Vector3 min, Vector3 max, Color col)
    {
        Vector3 s = max - min;
        Quad(v, n, uv, c, tri, new Vector3(min.x, max.y, min.z), new Vector3(0, 0, s.z), new Vector3(s.x, 0, 0), Vector3.up, col);
        Quad(v, n, uv, c, tri, new Vector3(min.x, min.y, min.z), new Vector3(s.x, 0, 0), new Vector3(0, s.y, 0), Vector3.back, col);
        Quad(v, n, uv, c, tri, new Vector3(max.x, min.y, max.z), new Vector3(-s.x, 0, 0), new Vector3(0, s.y, 0), Vector3.forward, col);
        Quad(v, n, uv, c, tri, new Vector3(min.x, min.y, max.z), new Vector3(0, 0, -s.z), new Vector3(0, s.y, 0), Vector3.left, col);
        Quad(v, n, uv, c, tri, new Vector3(max.x, min.y, min.z), new Vector3(0, 0, s.z), new Vector3(0, s.y, 0), Vector3.right, col);
    }

    static void BuildPylon(Material mat)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var tri = new List<int>();
        Color frame = new Color(0, 0, 0, 1), neon = new Color(0, 0, 1, 1);
        Box(v, n, uv, c, tri, new Vector3(-0.8f, 0f, -0.8f), new Vector3(0.8f, 0.45f, 0.8f), frame);
        Box(v, n, uv, c, tri, new Vector3(-0.65f, 0.45f, -0.65f), new Vector3(0.65f, 6f, 0.65f), frame);
        Box(v, n, uv, c, tri, new Vector3(-0.8f, 6f, -0.8f), new Vector3(0.8f, 6.25f, 0.8f), neon);
        Box(v, n, uv, c, tri, new Vector3(-0.05f, 6.25f, -0.05f), new Vector3(0.05f, 7f, 0.05f), frame);
        // four screens, a hair proud of the column
        float e = 0.66f, w = 1.1f, y0 = 0.75f, hgt = 5f;
        Quad(v, n, uv, c, tri, new Vector3(-w / 2, y0, -e), new Vector3(w, 0, 0), new Vector3(0, hgt, 0), Vector3.back, new Color(1, 0f, 0, 1));
        Quad(v, n, uv, c, tri, new Vector3(e, y0, -w / 2), new Vector3(0, 0, w), new Vector3(0, hgt, 0), Vector3.right, new Color(1, 0.25f, 0, 1));
        Quad(v, n, uv, c, tri, new Vector3(w / 2, y0, e), new Vector3(-w, 0, 0), new Vector3(0, hgt, 0), Vector3.forward, new Color(1, 0.5f, 0, 1));
        Quad(v, n, uv, c, tri, new Vector3(-e, y0, w / 2), new Vector3(0, 0, -w), new Vector3(0, hgt, 0), Vector3.left, new Color(1, 0.75f, 0, 1));

        string meshPath = Root + "/Props/NeonPylonMesh.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
        mesh.Clear();
        mesh.name = "NeonPylonMesh";
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var go = new GameObject("NeonPylon");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<CornerPropFader>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Root + "/Props/NeonPylon.prefab");
        Object.DestroyImmediate(go);

        string setPath = Root + "/Props/CornerProps_NeonPylons.asset";
        var set = AssetDatabase.LoadAssetAtPath<CornerPropSet>(setPath);
        if (set == null) { set = ScriptableObject.CreateInstance<CornerPropSet>(); AssetDatabase.CreateAsset(set, setPath); }
        set.props = new[] { prefab };
        set.legsPerProp = 3;
        EditorUtility.SetDirty(set);
    }

    // ------------------------------------------------------------------ profiles + the 3.12 set

    static void BuildProfilesAndSet(AtmosphereLook[] looks)
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        int L = set310.legsBetweenPortals;
        var src = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(SpiceRoot + "/Profiles/CP10_SpiceRoute_3_10.asset");
        for (int k = 0; k < Kept.Length; k++)
        {
            int i = Kept[k];
            if (i >= 7) continue;   // Neo Edo, Tsukiyo, The Mooooo, Apocalypse, Lantern Peaks: their own builders own their profiles
            int index = LevelOf(i);
            var p = ProfileOf(i);
            if (p == null)
            {
                string path = ProfilePath(index > 0 ? index : 11 + k, i);
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(src), path);
                p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(path);
            }
            if (index > 0) { p.index = index; p.legIndex = (index - 1) * L; }
            p.displayName = Defs[i].display;
            p.look = looks[i];
            p.label = "";
            p.keepObstacle = false;
            p.takePlankColor = true;
            p.lockedTeaseColor = H(Defs[i].door);
            p.menuCamera = Defs[i].shot;
            // the menu band's floating motes, in the look's door-glow colour (as the menu builder makes them)
            string motes = "Assets/Checkpoints/Particles/Motes_CP" + p.index + "_" + Defs[i].id + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
            {
                var mgo = new GameObject("Motes_CP" + p.index + "_" + Defs[i].id);
                MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(looks[i]), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
                PrefabUtility.SaveAsPrefabAsset(mgo, motes);
                Object.DestroyImmediate(mgo);
            }
            p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
            EditorUtility.SetDirty(p);
        }
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(Set312);
        if (set == null) { set = Object.Instantiate(set310); AssetDatabase.CreateAsset(set, Set312); }
        set.name = "CheckpointSet_3_12";
        set.legsBetweenPortals = L;
        set.defaultTiming = set310.defaultTiming;
        set.scheduleProfile = set310.scheduleProfile;
        EditorUtility.SetDirty(set);
        ApplyLineupAssets();
    }

    // ------------------------------------------------------------------ the line-up (Lineup -> set, difficulty, scene tables)

    const string Difficulty312 = "Assets/Difficulty/Scene3_12_CheckpointDifficulty.asset";

    /// <summary>Positions that trade places in 3.12+ (x <-> y). 2026-12-04: Jellyfish Grotto 4 <-> Verdant Spires 17 (the
    /// user wanted Verdant early). Each moved level keeps its design slot (CheckpointProfile.designSlot = where it was made:
    /// its own HUD theme, face form, depth cues, leg stage colours, corner props, via CheckpointSet.DesignSlot); difficulty,
    /// music and the obstacle mix stay with the position (the user's call). Lineup and the scene tables stay as they are.
    /// (Earlier the same day a Sketchbook 8 <-> Jellyfish Grotto 4 swap was tried and undone.)</summary>
    static readonly Vector2Int[] Swapped312 = { new Vector2Int(4, 17) };

    /// <summary>3.12 copies of the level 1-10 profiles that move (Swapped312): the 3.10 profile stays as it is for 3.10 /
    /// 3.11; the copy (same displayName) takes the new index / legIndex / designSlot. To move another, copy its profile here.</summary>
    static readonly string[] Moved312 = { "Assets/PixelCheckpoint/Profiles/CP04_Pixel_3_12.asset" };

    /// <summary>The position (level number) slot `slot` plays at after Swapped312.</summary>
    public static int SwappedPosition(int slot)
    {
        foreach (var s in Swapped312) { if (slot == s.x) return s.y; if (slot == s.y) return s.x; }
        return slot;
    }

    /// <summary>The level number a design actually plays as (LevelOf after Swapped312), or -1 when it is benched.</summary>
    public static int PositionOf(int design) { int s = LevelOf(design); return s < 0 ? -1 : SwappedPosition(s); }

    /// <summary>The profile that plays at a moved position: 3.12's own for levels 11+, the Moved312 copy for 1-10.</summary>
    static CheckpointProfile Own312(CheckpointProfile p, int slot)
    {
        if (p == null) return null;
        if (slot > 10) return p;
        foreach (string path in Moved312)
        {
            var mp = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(path);
            if (mp != null && mp.displayName == p.displayName) return mp;
        }
        Debug.LogError("[NeonLevels] level " + slot + " (" + p.displayName + ") moves but has no 3.12 copy in Moved312.");
        return null;
    }

    static void Place(CheckpointProfile p, int position, int slot, int L)
    {
        p.index = position;
        p.legIndex = (position - 1) * L;
        p.designSlot = slot == position ? 0 : slot;
        EditorUtility.SetDirty(p);
    }

    [MenuItem("Tools/Neon Levels/Apply 3.12 Line-up (set, difficulty, cues, corners)")]
    public static void ApplyLineup()
    {
        if (!ApplyLineupAssets()) return;
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != Scene312) scene = EditorSceneManager.OpenScene(Scene312, OpenSceneMode.Single);
        ApplyLineupScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[NeonLevels] line-up applied: " + LastLevel + " levels. Re-bake the menu slices from the first changed level (3.12 Play mode: MenuSliceBaker.Bake(n)).");
    }

    /// <summary>CheckpointSet_3_12 = levels 1-10 + the Lineup profiles (index / legIndex renumbered); the grand finale plays
    /// like level 10, every other level 11+ with its own numbers.</summary>
    static bool ApplyLineupAssets()
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(Set312);
        if (set == null || set310 == null) { Debug.LogError("[NeonLevels] run Build Assets first."); return false; }
        int L = set310.legsBetweenPortals;
        var list = new List<CheckpointProfile>(set310.checkpoints);
        var lines = new System.Text.StringBuilder();
        for (int k = 0; k < Lineup.Length; k++)
        {
            var p = ProfileOf(Lineup[k]);
            if (p == null) { Debug.LogError("[NeonLevels] no profile for " + Defs[Lineup[k]].display + " - build it first."); return false; }
            Place(p, 11 + k, 11 + k, L);
            list.Add(p);
            lines.Append(p.index).Append(' ').Append(p.displayName).Append("  ");
            if (p.look != null)
            {
                // the lit lane on the runner's face: the level's contrast colour, never white (see ClearFace)
                p.look.faceColor = ClearFace(Lineup[k]);
                p.look.faceSwitchColor = ClearFaceSwitch(Lineup[k]);
                EditorUtility.SetDirty(p.look);
            }
        }
        // Swapped312: the two levels trade positions; each keeps its design slot (per-position look tables)
        foreach (var s in Swapped312)
        {
            if (s.x < 1 || s.y < 1 || s.x > list.Count || s.y > list.Count || s.x == s.y) { Debug.LogError("[NeonLevels] bad swap " + s); return false; }
            var pa = Own312(list[s.x - 1], s.x);
            var pb = Own312(list[s.y - 1], s.y);
            if (pa == null || pb == null) return false;
            Place(pa, s.y, s.x, L);
            Place(pb, s.x, s.y, L);
            list[s.x - 1] = pb;
            list[s.y - 1] = pa;
            lines.Append(" swapped ").Append(pb.displayName).Append(" -> ").Append(s.x).Append(", ").Append(pa.displayName).Append(" -> ").Append(s.y);
        }
        set.checkpoints = list;
        EditorUtility.SetDirty(set);

        var prof = AssetDatabase.LoadAssetAtPath<Scene310DifficultyProfile>(Difficulty312);
        if (prof != null)
        {
            var d = new List<Vector2Int>(prof.sameDifficultyAs ?? new Vector2Int[0]);
            d.RemoveAll(v => v.x > 10);
            // the grand finale (Neo Edo) plays like level 10 - it may no longer be the last level (levels are appended after it)
            d.Add(new Vector2Int(PositionOf(7) > 0 ? PositionOf(7) : LastLevel, 10));
            prof.sameDifficultyAs = d.ToArray();
            EditorUtility.SetDirty(prof);
        }
        Debug.Log("[NeonLevels] CheckpointSet_3_12: 1-10, " + lines);
        return true;
    }

    /// <summary>The open 3.12 scene's per-level tables: depth cue and corner props per level, the finale's portal.</summary>
    static void ApplyLineupScene()
    {
        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null && cues.looks.Length > 0)
        {
            var list = new List<DepthCueController.CueLook>(cues.looks);
            while (list.Count < 10) list.Add(list[list.Count - 1]);
            if (list.Count > 10) list.RemoveRange(10, list.Count - 10);
            for (int k = 0; k < Lineup.Length; k++)
            {
                int i = Lineup[k];
                var cue = SpiceRouteCheckpointBuilder.SpiceCue();
                cue.name = "Neon " + (11 + k) + " " + Defs[i].display;
                cue.contactColor = H(Defs[i].bottom);
                cue.railColor = H(Defs[i].bottom);
                list.Add(cue);
            }
            cues.looks = list.ToArray();
            EditorUtility.SetDirty(cues);
        }

        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>(FindObjectsInactive.Include);
        if (gen != null && gen.cornerPropSets != null && gen.cornerPropSets.Length > 0)
        {
            var pylons = AssetDatabase.LoadAssetAtPath<CornerPropSet>(Root + "/Props/CornerProps_NeonPylons.asset");
            var sets = new CornerPropSet[LastLevel];
            for (int i = 0; i < 10; i++) sets[i] = gen.cornerPropSets[Mathf.Min(i, gen.cornerPropSets.Length - 1)];
            // haunted, shore, offworld: ad pylons instead of trees; the rest: none (calm, nothing in the way)
            // Cyber City (12): its tree of televisions (CyberBuilder)
            var tvTrees = AssetDatabase.LoadAssetAtPath<CornerPropSet>("Assets/CyberCheckpoint/Props/CornerProps_CyTvTrees.asset");
            // Ocean Drive (16): palm clusters (OceanDriveBuilder.BuildCornerPalms)
            var palmSets = AssetDatabase.LoadAssetAtPath<CornerPropSet>(OceanDriveBuilder.CornerSetPath);
            for (int k = 0; k < Lineup.Length; k++) sets[10 + k] = Lineup[k] <= 4 ? pylons : Lineup[k] == 12 ? tvTrees : Lineup[k] == OceanDriveBuilder.Design ? palmSets : null;
            gen.cornerPropSets = sets;
            EditorUtility.SetDirty(gen);
        }

        ApplyClearGuides();

        var fin = Object.FindFirstObjectByType<FinaleController>(FindObjectsInactive.Include);
        if (fin != null && PositionOf(7) > 0) { fin.finalePortal = PositionOf(7) - 1; EditorUtility.SetDirty(fin); }
    }

    // ------------------------------------------------------------------ scene 3.12

    public static void Wire312()
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(Set312);
        if (set == null) { Debug.LogError("[NeonLevels] run Build Assets first."); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != Scene312) scene = EditorSceneManager.OpenScene(Scene312, OpenSceneMode.Single);

        var dir = Object.FindFirstObjectByType<LookTransitionDirector>();
        dir.checkpoints = set;
        EditorUtility.SetDirty(dir);
        var crc = Object.FindFirstObjectByType<CheckpointRunController>(FindObjectsInactive.Include);
        if (crc != null) { crc.checkpoints = set; EditorUtility.SetDirty(crc); }

        ApplyLineupScene();

        var old = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        GameObject host = old != null ? old.gameObject : new GameObject("NeonLevels");
        if (old != null) Object.DestroyImmediate(old);
        var ctl = host.AddComponent<NeonLevelsController>();
        ctl.looks = new AtmosphereLook[Defs.Length];
        foreach (int i in Kept) ctl.looks[i] = AssetDatabase.LoadAssetAtPath<AtmosphereLook>(LookPath(i));
        string M = Root + "/Materials/";
        ctl.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Neon_Backdrop.mat");
        ctl.runnerBody = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Neon_Runner.mat");
        ctl.flakeMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Neon_Flake.mat");
        EditorUtility.SetDirty(ctl);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[NeonLevels] 3.12 wired: levels 11-" + LastLevel + " after the Spice Route (CheckpointSet_3_12).");
    }
}
#endif
