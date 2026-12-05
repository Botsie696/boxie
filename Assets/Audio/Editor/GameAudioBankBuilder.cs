using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Audio > Rebuild Sound Bank: import settings for Assets/Audio (SFX = mono, decompressed, preloaded for
/// zero-latency taps; music = Vorbis in memory, preloaded so the intro -> loop schedule is sample-exact), then
/// Resources/Audio/GameAudioBank with one entry per Sfx. An entry that already exists keeps its tuned values; only its
/// clips are refreshed. Also turns the project's audio on (it was disabled) at "Good latency" (512 DSP buffer).
/// The WAVs themselves come from Assets/Audio/Tools~ (node sfx_synth.mjs / bake.mjs).
/// </summary>
public static class GameAudioBankBuilder
{
    const string SfxDir = "Assets/Audio/Sfx";
    const string MusicDir = "Assets/Audio/Music";
    const string BankPath = "Assets/Resources/Audio/GameAudioBank.asset";

    struct Def
    {
        public Sfx id; public string[] files; public float vol, jitter, volDb, minInterval; public int voices; public bool ui; public float pitch, duck, duckSec;
        public Def(Sfx id, string[] files, float vol, float jitter, float volDb, float minInterval, int voices, bool ui = false, float pitch = 1f, float duck = 0f, float duckSec = 0.6f)
        { this.id = id; this.files = files; this.vol = vol; this.jitter = jitter; this.volDb = volDb; this.minInterval = minInterval; this.voices = voices; this.ui = ui; this.pitch = pitch; this.duck = duck; this.duckSec = duckSec; }
    }

    static string[] F(params string[] f) => f;
    static string[] Range(string prefix, int n) { var a = new string[n]; for (int i = 0; i < n; i++) a[i] = prefix + i; return a; }

    // Volumes from measured loudness (Tools~/loudness.json, loudest 50 ms, speaker-weighted) against the music at
    // about -22 dB RMS in game: switch ~-27, coin ~-30, marimba ~-20, death ~-16, portal ~-19, unlock ~-16.
    static readonly Def[] Defs =
    {
        new Def(Sfx.Switch,      F("switch_1", "switch_2", "switch_3", "switch_4"), 0.15f, 0.025f, 1.0f, 0.03f, 3),
        new Def(Sfx.Flip,        F("flip"),          0.18f, 0.02f, 1.0f, 0.05f, 2),
        new Def(Sfx.Coin,        F("coin_1", "coin_2", "coin_3"), 0.15f, 0.04f, 1.0f, 0.045f, 3),
        new Def(Sfx.CloseCall,   F("close_call"),    0.12f, 0.01f, 0.5f, 0.05f, 2),
        new Def(Sfx.StreakNote,  Range("marimba_", 11), 0.27f, 0f,   0.5f, 0.05f, 3),
        new Def(Sfx.Death,       F("death"),         0.70f, 0.03f, 0.5f, 0.3f, 1, duck: 0.5f, duckSec: 1.0f),
        new Def(Sfx.Portal,      F("portal"),        0.42f, 0f,    0f,   0.5f, 1, duck: 0.45f, duckSec: 1.6f),
        new Def(Sfx.PowerUp,     F("power_up"),      0.36f, 0.01f, 0.5f, 0.2f, 1, duck: 0.25f, duckSec: 0.8f),
        new Def(Sfx.PowerEnd,    F("power_end"),     0.18f, 0.01f, 0.5f, 0.2f, 1),
        new Def(Sfx.Shield,      F("shield"),        0.32f, 0.02f, 0.5f, 0.2f, 1, duck: 0.25f, duckSec: 0.7f),
        new Def(Sfx.Twist,       F("twist"),         0.20f, 0.05f, 1.0f, 0.2f, 2),
        new Def(Sfx.TwistImpact, F("twist_impact"),  0.28f, 0.05f, 1.0f, 0.1f, 2),
        new Def(Sfx.Tick,        F("tick"),          0.24f, 0f,    0f,   0.2f, 1, ui: true),
        new Def(Sfx.Go,          F("go"),            0.23f, 0f,    0f,   0.2f, 1, ui: true),
        new Def(Sfx.ReviveOffer, F("revive_offer"),  0.21f, 0f,    0f,   0.5f, 1, ui: true),
        new Def(Sfx.Revive,      F("revive"),        0.38f, 0f,    0f,   0.5f, 1, ui: true, duck: 0.3f, duckSec: 1.0f),
        new Def(Sfx.UiTap,       F("ui_tap"),        0.24f, 0.03f, 0.5f, 0.04f, 2, ui: true),
        new Def(Sfx.UiBack,      F("ui_tap"),        0.20f, 0.03f, 0.5f, 0.04f, 2, ui: true, pitch: 0.84f),
        new Def(Sfx.UiPlay,      F("ui_play"),       0.27f, 0f,    0f,   0.3f, 1, ui: true),
        new Def(Sfx.Unlock,      F("unlock"),        0.60f, 0f,    0f,   0.5f, 1, ui: true, duck: 0.4f, duckSec: 2.0f),
        new Def(Sfx.Challenge,   F("challenge"),     0.35f, 0f,    0f,   0.3f, 1, ui: true, duck: 0.3f, duckSec: 1.4f),
        new Def(Sfx.Reward,      F("reward"),        0.06f, 0.02f, 0.5f, 0.07f, 2, ui: true),
        new Def(Sfx.Buy,         F("buy"),           0.38f, 0f,    0f,   0.2f, 1, ui: true),
        new Def(Sfx.Equip,       F("equip"),         0.29f, 0.02f, 0f,   0.1f, 1, ui: true),
        new Def(Sfx.Deny,        F("deny"),          0.23f, 0f,    0f,   0.2f, 1, ui: true),
        // hip-hop levels: a deep soft knock for the switch (quieter than the pok), boom-snap flip, 808 closed hats for coins
        new Def(Sfx.SwitchHipHop, F("hh_switch_1", "hh_switch_2", "hh_switch_3", "hh_switch_4"), 0.11f, 0.02f, 1.0f, 0.03f, 3),
        new Def(Sfx.FlipHipHop,  F("hh_flip"),       0.19f, 0.02f, 1.0f, 0.05f, 2),
        new Def(Sfx.CoinHipHop,  F("hh_coin_1", "hh_coin_2", "hh_coin_3"), 0.12f, 0.03f, 1.5f, 0.045f, 3),
        // special modes (GameAudio.Modes.cs): stingers ~-20 (in) / ~-25 (out) like power_up; beds well under the music
        // (~-31 wind / engine, ~-28 heartbeat peaks, ~-34 shimmer). Beds are played on their own looping sources.
        new Def(Sfx.ModeBoostIn,   F("mode_boost_in"),   0.42f, 0.02f, 0.5f, 0.5f, 1, duck: 0.15f, duckSec: 0.6f),
        new Def(Sfx.ModeBoostOut,  F("mode_boost_out"),  0.18f, 0.02f, 0.5f, 0.5f, 1),
        new Def(Sfx.ModeBoostLoop, F("mode_boost_loop"), 0.12f, 0f,    0f,   0f,   1),
        new Def(Sfx.ModeFastLoop,  F("mode_fast_loop"),  0.20f, 0f,    0f,   0f,   1),
        new Def(Sfx.ModeSlowIn,    F("mode_slow_in"),    0.54f, 0f,    0.5f, 0.5f, 1, duck: 0.2f, duckSec: 0.9f),
        new Def(Sfx.ModeSlowOut,   F("mode_slow_out"),   0.26f, 0f,    0.5f, 0.5f, 1),
        new Def(Sfx.ModeSlowLoop,  F("mode_slow_loop"),  0.30f, 0f,    0f,   0f,   1),
        new Def(Sfx.ModeSideIn,    F("mode_side_in"),    0.17f, 0f,    0.5f, 0.5f, 1),
        new Def(Sfx.ModeSideLoop,  F("mode_side_loop"),  0.056f, 0f,   0f,   0f,   1),
        // last-death marker (LastDeathMarker): stinger ~-17 like a portal; the voice (very dense, ~-8 raw) a little over the music
        new Def(Sfx.LastDeath,      F("last_death"),       0.42f, 0f,    0f,   1f,   1, duck: 0.35f, duckSec: 1.2f),
        new Def(Sfx.LastDeathVoice, F("last_death_voice"), 0.30f, 0f,    0f,   1f,   1, duck: 0.5f, duckSec: 1.8f),
    };

    // tonal sounds: shifted with each level's music key (GameAudio.KeyShift) - set on every rebuild, it is not tuning
    static readonly HashSet<Sfx> FollowsKey = new HashSet<Sfx>
    {
        Sfx.Switch, Sfx.Flip, Sfx.SwitchHipHop, Sfx.FlipHipHop, Sfx.CloseCall, Sfx.StreakNote, Sfx.Death, Sfx.Portal, Sfx.PowerUp, Sfx.PowerEnd, Sfx.Shield,
        Sfx.Tick, Sfx.Go, Sfx.ReviveOffer, Sfx.Revive, Sfx.UiTap, Sfx.UiBack, Sfx.UiPlay, Sfx.Unlock, Sfx.Challenge,
        Sfx.Reward, Sfx.Buy, Sfx.Equip,
        Sfx.ModeBoostIn, Sfx.ModeBoostOut, Sfx.ModeFastLoop, Sfx.ModeSlowIn, Sfx.ModeSlowOut, Sfx.ModeSlowLoop, Sfx.ModeSideIn, Sfx.ModeSideLoop, Sfx.LastDeath,
    };

    [System.Serializable] class ManifestVariant { public string name; public string track; public int semis; public float entrySeconds; }
    // JsonUtility cannot read a dictionary: the manifest's variants are looked up by a tiny regex per name instead
    const string ManifestPath = "Assets/Audio/Tools~/music_manifest.json";

    static void BuildLevelMusic(GameAudioBank bank)
    {
        if (!System.IO.File.Exists(ManifestPath)) { Debug.LogWarning("[Audio] no " + ManifestPath + " - run node remix.mjs"); return; }
        string json = System.IO.File.ReadAllText(ManifestPath);
        var levelsM = System.Text.RegularExpressions.Regex.Match(json, @"""levels""\s*:\s*\[([^\]]*)\]");
        var names = new List<string>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(levelsM.Groups[1].Value, "\"([^\"]+)\"")) names.Add(m.Groups[1].Value);
        // levels that keep the hip-hop sound effects (knock switch, boom-snap flip, 808-hat coins) - the music is the theme everywhere
        var hhSfx = new HashSet<int>();
        var hhM = System.Text.RegularExpressions.Regex.Match(json, @"""hipHopSfxLevels""\s*:\s*\[([^\]]*)\]");
        if (hhM.Success) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(hhM.Groups[1].Value, @"\d+")) hhSfx.Add(int.Parse(m.Value));
        var list = new List<GameAudioBank.LevelTrack>();
        foreach (string n in names)
        {
            var t = new GameAudioBank.LevelTrack { name = n, hipHopSfx = hhSfx.Contains(list.Count + 1) };
            if (n == "theme_original")
            {
                t.clip = bank.musicLoop;
                t.entrySeconds = 28.667f;   // A2 section start: a level re-entered mid-session arrives on the drop, not the intro
            }
            else
            {
                t.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicDir + "/" + n + ".wav");
                var vm = System.Text.RegularExpressions.Regex.Match(json, "\"" + n + @"""\s*:\s*(\{[^}]*\})");
                if (vm.Success) { var v = JsonUtility.FromJson<ManifestVariant>(vm.Groups[1].Value); t.semis = v.semis; t.entrySeconds = v.entrySeconds; }
                if (t.clip == null) Debug.LogWarning("[Audio] missing level track " + n);
            }
            list.Add(t);
        }
        // only as many tracks as the game has levels: the spare renders stay on disk but out of the build (a level added
        // later without a track wraps round until the bank is rebuilt - see the add-checkpoint skill)
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>("Assets/NeonCheckpoints/CheckpointSet_3_12.asset");
        if (set != null && set.Count > 0 && list.Count > set.Count) list.RemoveRange(set.Count, list.Count - set.Count);
        bank.levelMusic = list.ToArray();
        bank.menuMusic = new GameAudioBank.LevelTrack { name = "theme_original", clip = bank.musicLoop, entrySeconds = 28.667f, semis = 0 };
    }

    [MenuItem("Tools/Audio/Rebuild Sound Bank")]
    public static void Rebuild()
    {
        EnableProjectAudio();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxDir })) ConfigureSfx(AssetDatabase.GUIDToAssetPath(guid));
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { MusicDir })) ConfigureMusic(AssetDatabase.GUIDToAssetPath(guid));

        if (!AssetDatabase.IsValidFolder("Assets/Resources/Audio")) AssetDatabase.CreateFolder("Assets/Resources", "Audio");
        var bank = AssetDatabase.LoadAssetAtPath<GameAudioBank>(BankPath);
        bool created = bank == null;
        if (created) { bank = ScriptableObject.CreateInstance<GameAudioBank>(); AssetDatabase.CreateAsset(bank, BankPath); }

        bank.musicIntro = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicDir + "/theme_intro.wav");
        bank.musicLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicDir + "/theme_loop.wav");

        var list = new List<GameAudioBank.Entry>();
        int missing = 0;
        foreach (var d in Defs)
        {
            var e = bank.Get(d.id);
            if (e == null)
            {
                e = new GameAudioBank.Entry
                {
                    id = d.id, volume = d.vol, pitch = d.pitch, pitchJitter = d.jitter, volumeJitterDb = d.volDb,
                    minInterval = d.minInterval, maxVoices = d.voices, ui = d.ui, duckMusic = d.duck, duckSeconds = d.duckSec
                };
            }
            var clips = new List<AudioClip>();
            foreach (string f in d.files)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "/" + f + ".wav");
                if (c != null) clips.Add(c); else { missing++; Debug.LogWarning("[Audio] missing " + f + ".wav"); }
            }
            e.clips = clips.ToArray();
            e.followsKey = FollowsKey.Contains(d.id);
            list.Add(e);
        }
        bank.entries = list.ToArray();
        BuildLevelMusic(bank);
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Audio] sound bank {(created ? "created" : "updated")}: {list.Count} sounds, music {(bank.musicLoop != null ? "ok" : "MISSING")}, {bank.levelMusic?.Length ?? 0} level tracks, {missing} clips missing.");
    }

    [MenuItem("Tools/Audio/Reset Bank Tuning To Defaults")]
    public static void ResetTuning()
    {
        var bank = AssetDatabase.LoadAssetAtPath<GameAudioBank>(BankPath);
        if (bank != null) { bank.entries = new GameAudioBank.Entry[0]; EditorUtility.SetDirty(bank); }
        Rebuild();
    }

    static void ConfigureSfx(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as AudioImporter;
        if (imp == null) return;
        imp.forceToMono = true;
        imp.loadInBackground = false;
        var s = imp.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        // the 11 marimba streak notes: ADPCM (~3.5x smaller than PCM, near-free to decode, fine for short mallet hits)
        // ... and the special modes' looped beds (noise / drones: ADPCM is inaudible there)
        s.compressionFormat = path.Contains("/marimba_") || (path.Contains("/mode_") && path.EndsWith("_loop.wav")) ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.PCM;
        s.preloadAudioData = true;
        s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        imp.defaultSampleSettings = s;
        imp.SaveAndReimport();
    }

    static void ConfigureMusic(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as AudioImporter;
        if (imp == null) return;
        imp.forceToMono = false;
        imp.loadInBackground = false;
        var s = imp.defaultSampleSettings;
        // the theme (menu + level 1, intro -> loop scheduled sample-exactly) stays in memory; the per-level remixes
        // stream (only the playing one or two cost memory)
        bool theme = path.EndsWith("theme_intro.wav") || path.EndsWith("theme_loop.wav");
        s.loadType = theme ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = theme ? 0.5f : 0.35f;   // ~100-130 kbps: the usual mobile music rate
        s.preloadAudioData = theme;
        // remixes at 32 kHz (phone speakers end well below 16 kHz); the theme keeps 44.1 kHz (its intro -> loop schedule)
        s.sampleRateSetting = theme ? AudioSampleRateSetting.PreserveSampleRate : AudioSampleRateSetting.OverrideSampleRate;
        if (!theme) s.sampleRateOverride = 32000;
        imp.defaultSampleSettings = s;
        imp.SaveAndReimport();
    }

    static void EnableProjectAudio()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        bool changed = false;
        var dis = so.FindProperty("m_DisableAudio");
        if (dis != null && dis.boolValue) { dis.boolValue = false; changed = true; Debug.Log("[Audio] project audio was disabled - enabled it."); }
        foreach (string p in new[] { "m_DSPBufferSize", "m_RequestedDSPBufferSize" })
        {
            var prop = so.FindProperty(p);
            if (prop != null && prop.intValue != 512) { prop.intValue = 512; changed = true; }
        }
        if (changed) { so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); }
    }
}
