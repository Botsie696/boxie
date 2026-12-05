using UnityEngine;

/// <summary>Every sound the game can make. The bank holds one entry per id (see GameAudioBank).</summary>
public enum Sfx
{
    Switch, Flip, Coin, CloseCall, StreakNote, Death, Portal, PowerUp, PowerEnd, Shield, Twist, TwistImpact,
    Tick, Go, ReviveOffer, Revive, UiTap, UiBack, UiPlay, Unlock, Challenge, Reward, Buy, Equip, Deny,
    // hip-hop SFX levels (LevelTrack.hipHopSfx): GameAudio.Switch / Coin use these there (appended: ids above stay put)
    SwitchHipHop, FlipHipHop, CoinHipHop,
    // special modes (GameAudio.Modes.cs): stingers as a mode starts / ends, and the looped beds while it lasts
    ModeBoostIn, ModeBoostOut, ModeBoostLoop, ModeFastLoop, ModeSlowIn, ModeSlowOut, ModeSlowLoop, ModeSideIn, ModeSideLoop,
    // regular levels (LastDeathMarker): passing the leg the last run died on - a stinger and an announcer "Not this time!"
    LastDeath, LastDeathVoice
}

/// <summary>
/// The mix: music clips and levels, and per-sound clips, volume and variation. Lives at Resources/Audio/GameAudioBank
/// (built by Tools > Audio > Rebuild Sound Bank, which keeps any values tuned here). Read by GameAudio.
/// Volumes are linear and were set from measured loudness so the frequent sounds (switch, coin) sit well under the
/// music and the rare moments (portal, unlock, death) above it - see Assets/Audio/README.md.
/// </summary>
[CreateAssetMenu(menuName = "Audio/Game Audio Bank")]
public class GameAudioBank : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public Sfx id;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.3f;
        [Tooltip("Base pitch multiplier.")] public float pitch = 1f;
        [Tooltip("Random pitch, +- this fraction each play (0.03 = +-3%, about half a semitone).")]
        [Range(0f, 0.15f)] public float pitchJitter = 0.02f;
        [Tooltip("Random volume, +- this many dB each play.")]
        [Range(0f, 6f)] public float volumeJitterDb = 1f;
        [Tooltip("A repeat sooner than this (unscaled seconds) is dropped.")]
        public float minInterval = 0.03f;
        [Tooltip("At most this many of this sound at once; another steals the oldest.")]
        public int maxVoices = 3;
        [Tooltip("UI sounds keep playing while the game is paused; gameplay sounds pause with it.")]
        public bool ui;
        [Tooltip("Dips the music by this fraction for duckSeconds (a sidechain feel for the big moments).")]
        [Range(0f, 1f)] public float duckMusic;
        public float duckSeconds = 0.6f;
        [Tooltip("Tonal sound: shifted with the current level's music key (its remix's semitones), so it stays in tune.")]
        public bool followsKey;
    }

    /// <summary>One level's music: a seamless loop (a slight variation of the main theme), where to enter it, its key shift,
    /// and whether the level uses the hip-hop sound effects.</summary>
    [System.Serializable]
    public class LevelTrack
    {
        public string name;
        public AudioClip clip;
        [Tooltip("Seconds into the loop a level enters on (a phrase / section start - the music arrives on a downbeat).")]
        public float entrySeconds;
        [Tooltip("Semitones the remix was re-keyed by; tonal sound effects follow it.")]
        public int semis;
        [Tooltip("This level uses the hip-hop sound effects: deep knock side switch, boom-snap flip, 808-hat coins (the music stays the theme).")]
        public bool hipHopSfx;
    }

    [Header("Music")]
    [Tooltip("Plays once, then the loop takes over sample-exactly (PlayScheduled).")]
    public AudioClip musicIntro;
    public AudioClip musicLoop;
    [Range(0f, 1f)] public float musicMenu = 0.4f;
    [Range(0f, 1f)] public float musicGame = 0.35f;
    [Tooltip("Music level while paused (x the scene level), and the low-pass cutoff it goes through.")]
    [Range(0f, 1f)] public float musicPaused = 0.45f;
    public float pausedCutoffHz = 1100f;
    [Tooltip("Music level after a death until the next run (x the scene level), and its low-pass cutoff.")]
    [Range(0f, 1f)] public float musicDead = 0.55f;
    public float deadCutoffHz = 900f;
    public float musicFadeInSeconds = 1.6f;

    [Header("Per-level music")]
    [Tooltip("The menu's track: the original theme (its intro plays once per session, then the loop).")]
    public LevelTrack menuMusic;
    [Tooltip("Index = level - 1 (level 1 + the tutorial = the original theme loop, the rest slight variations of it). Levels past the end wrap round, skipping level 1. Built from Tools~/music_manifest.json by the bank builder.")]
    public LevelTrack[] levelMusic;
    [Tooltip("Entering a new level: the new track fades in over this, while the old one fades and filters out over 1.5x it.")]
    public float levelCrossfadeSeconds = 0.9f;

    public LevelTrack TrackFor(int level)
    {
        if (levelMusic == null || levelMusic.Length == 0) return null;
        int i = Mathf.Max(0, level - 1);
        if (i >= levelMusic.Length) i = levelMusic.Length > 1 ? 1 + (i - 1) % (levelMusic.Length - 1) : 0;
        return levelMusic[i];
    }

    [Header("Side switch")]
    [Tooltip("Two side switches closer than this play a little quieter (a burst of taps never gets loud).")]
    public float switchBurstGap = 0.13f;
    [Range(0f, 1f)] public float switchBurstVolume = 0.75f;

    [Header("Special modes (GameAudio.Modes.cs)")]
    [Tooltip("Boost legs and fast mode: the music goes up this many semitones (its tempo with it - a gear change), tonal sounds too. 0 = off.")]
    [Range(0f, 2f)] public float modeSpeedSemis = 1f;
    [Tooltip("Slow motion: the music sinks this many semitones at the full slow-down, like a tape slowing (follows the real time scale). 0 = off.")]
    [Range(-4f, 0f)] public float modeSlowSemis = -2f;
    [Tooltip("Slow motion: the music is muffled through this low-pass at the full slow-down.")]
    public float modeSlowCutoffHz = 1500f;
    [Tooltip("All the mode beds (wind, engine, heartbeat, shimmer) x this. 0 = stingers and music shift only.")]
    [Range(0f, 2f)] public float modeBedLevel = 1f;
    [Tooltip("One-side zone: its ping and shimmer lean toward the side the taps go on (0 = centre, 1 = hard).")]
    [Range(0f, 1f)] public float modeSidePan = 0.45f;

    [Header("Sounds")]
    public Entry[] entries;

    public Entry Get(Sfx id)
    {
        if (entries == null) return null;
        for (int i = 0; i < entries.Length; i++) if (entries[i] != null && entries[i].id == id) return entries[i];
        return null;
    }
}
