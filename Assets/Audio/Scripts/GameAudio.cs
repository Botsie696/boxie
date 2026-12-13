using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The game's one audio player: music + every sound effect, for the menu (MainUi) and the game (3.12).
///
///   Lifetime  Created by itself when MainUi or the game scene loads, then DontDestroyOnLoad: the music never
///             restarts between menu and game. Other (older) scenes stay silent; every call is a no-op without it.
///   Music     EVERY LEVEL HAS ITS OWN TRACK (GameAudioBank.levelMusic, made by Tools~/remix.mjs): all the main
///             theme - level 1 + the tutorial = its loop as it is, every later level a slight variation (key / tempo,
///             pump, tone, a soft new part). Some levels (LevelTrack.hipHopSfx) use the hip-hop switch / coin sounds. The menu plays the original theme: its intro once per session, then its loop. Entering a new level: the new track comes in on a phrase start (fade-in), the old
///             one fades out through a closing low-pass, on two decks. The level is read from the game (portals taken /
///             the checkpoint the run started at), so restarts, checkpoint starts and endless runs all get theirs.
///             Paused = quieter + muffled; dead = ducked + muffled until the next run; big moments dip it briefly.
///   SFX       a pool of 2D sources. Each play gets a little pitch / volume jitter and a round-robin variant (no two
///             identical in a row); repeats closer than an entry's minInterval are dropped; each sound has a voice
///             cap. Gameplay sounds pause with the game, UI sounds do not. Tonal sounds (followsKey) are shifted by
///             the current track's key, so chimes and the marimba streak stay in tune with every level's remix.
///   Streak    close calls play a marimba note that climbs with the streak and starts again at the bottom when it breaks.
///   Settings  SaveSettings.musicOff / sfxOff (menu settings + pause screen), x musicVolume / sfxVolume.
/// Nothing allocates per play.
/// </summary>
[DefaultExecutionOrder(-50)]
public partial class GameAudio : MonoBehaviour   // + GameAudio.Modes.cs: boost / fast / slow / one-side mode sounds
{
    public static GameAudio I { get; private set; }

    /// <summary>Plays / drops (rate limit) per Sfx since the instance started - for tests and tuning.</summary>
    public static int[] Plays = new int[0], Drops = new int[0];
    public bool MusicPlaying => cur != null && cur.playing;
    public float MusicLevel => musicLevel;
    public float MusicCutoff => cutoff;
    public AudioSource IntroSource => cur != null ? cur.intro : null;
    public AudioSource LoopSource => cur != null ? cur.loop : null;
    /// <summary>The level whose track is playing (0 = none yet).</summary>
    public int MusicForLevel => cur != null ? cur.level : 0;
    public string MusicTrackName => cur != null && cur.track != null ? cur.track.name : "";
    /// <summary>The playing level is one of the hip-hop SFX levels (LevelTrack.hipHopSfx): the switch / flip / coin use the
    /// hip-hop set (knock, boom-snap, hats). The music itself is the main theme on every level.</summary>
    public static bool HipHopPlaying => I != null && I.cur != null && I.cur.track != null && I.cur.track.hipHopSfx;
    /// <summary>Semitones the playing track is re-keyed by (tonal sounds follow it).</summary>
    public static int KeyShift => I != null && I.cur != null && I.cur.track != null ? I.cur.track.semis : 0;

    const int PoolSize = 16;

    GameAudioBank bank;
    GameAudioBank.Entry[] byId;
    float[] lastPlayed;
    int[] lastVariant;

    // ------------------------------------------------------------------ music decks

    class Deck
    {
        public AudioSource intro, loop;
        public AudioLowPassFilter introLp, loopLp;
        public GameAudioBank.LevelTrack track;
        public int level;
        public bool playing;
        public float gain, gainTarget, gainSpeed = 1f;
        public float sweep = 22000f, sweepTarget = 22000f;
        public void Stop() { intro.Stop(); loop.Stop(); playing = false; level = 0; track = null; gain = 0f; }
    }
    Deck deckA, deckB, cur;
    bool introUsed;          // the theme's intro plays once per app session
    float musicLevel, cutoff = 22000f;
    float duckAmount, duckUntil, duckLength = 1f;
    int pendingLevel; float pendingSince;

    struct Voice { public AudioSource src; public Sfx id; public float started; public bool ui; public bool paused; }
    Voice[] pool;

    bool gamePaused;
    bool inMenu;
    CubeRailRunner runner;
    DynamicPathGenerator gen;
    CheckpointRunController ctl;

    float lastSwitch = -10f;

    // ------------------------------------------------------------------ settings

    public static bool MusicOn
    {
        get => !SaveSystem.Data.settings.musicOff;
        set { SaveSystem.Data.settings.musicOff = !value; SaveSystem.MarkDirty(); }
    }

    public static bool SoundOn
    {
        get => !SaveSystem.Data.settings.sfxOff;
        set
        {
            SaveSystem.Data.settings.sfxOff = !value;
            SaveSystem.MarkDirty();
            if (!value && I != null) I.StopAllSfx();
        }
    }

    // ------------------------------------------------------------------ lifetime

    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { I = null; if (hooked) SceneManager.sceneLoaded -= OnSceneLoaded; hooked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!hooked) { SceneManager.sceneLoaded += OnSceneLoaded; hooked = true; }
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static bool IsAudioScene(string name) => IsMenuScene(name) || GameLaunchRequest.IsGameScene(name);
    /// <summary>MainUi, and the prototype journey map menu (JourneyMenu) which plays the same menu music.</summary>
    static bool IsMenuScene(string name) => name == GameLaunchRequest.MenuScene || name == "JourneyMenu";

    static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (I == null)
        {
            if (!IsAudioScene(s.name)) return;
            var bank = Resources.Load<GameAudioBank>("Audio/GameAudioBank");
            if (bank == null) { Debug.LogWarning("[GameAudio] no Resources/Audio/GameAudioBank - run Tools > Audio > Rebuild Sound Bank."); return; }
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            I = go.AddComponent<GameAudio>();
            I.Init(bank);
        }
        I.OnScene(s);
    }

    void Init(GameAudioBank b)
    {
        bank = b;
        int n = System.Enum.GetValues(typeof(Sfx)).Length;
        byId = new GameAudioBank.Entry[n];
        lastPlayed = new float[n];
        lastVariant = new int[n];
        Plays = new int[n]; Drops = new int[n];
        for (int i = 0; i < n; i++) { byId[i] = bank.Get((Sfx)i); lastPlayed[i] = -10f; lastVariant[i] = -1; }

        deckA = NewDeck("MusicA");
        deckB = NewDeck("MusicB");
        InitModes();

        pool = new Voice[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            var go = new GameObject("Sfx" + i);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.priority = 64;
            pool[i].src = src;
        }
    }

    Deck NewDeck(string name)
    {
        var d = new Deck();
        d.intro = NewMusicSource(name + "Intro", out d.introLp);
        d.loop = NewMusicSource(name + "Loop", out d.loopLp);
        d.loop.loop = true;
        return d;
    }

    AudioSource NewMusicSource(string name, out AudioLowPassFilter lp)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.priority = 0;          // never stolen
        src.volume = 0f;
        lp = go.AddComponent<AudioLowPassFilter>();
        lp.cutoffFrequency = 22000f;
        lp.lowpassResonanceQ = 1f;
        lp.enabled = false;
        return src;
    }

    /// <summary>A scene with its own audio (the curve level): the game's music fades out while it is open.</summary>
    bool silentScene;

    void OnScene(Scene s)
    {
        inMenu = IsMenuScene(s.name);
        silentScene = !IsAudioScene(s.name);
        gamePaused = false;
        runner = inMenu ? null : FindFirstObjectByType<CubeRailRunner>();
        gen = inMenu ? null : FindFirstObjectByType<DynamicPathGenerator>();
        ctl = inMenu ? null : FindFirstObjectByType<CheckpointRunController>();
        StopAllSfx();
        ResetModes();
        duckAmount = 0f;
        pendingLevel = 0;
    }

    void OnDestroy() { if (I == this) I = null; }

    // ------------------------------------------------------------------ public API (all safe without an instance)

    /// <summary>Plays a sound. `volume` / `pitch` multiply the bank's; `pan` -1..1; `variant` picks a clip (else round-robin).</summary>
    public static void Play(Sfx id, float volume = 1f, float pitch = 1f, float pan = 0f, int variant = -1)
    {
        if (I != null) I.PlayInternal(id, volume, pitch, pan, variant);
    }

    /// <summary>A side switch actually happened (the roll begins). dir: -1 / +1 = which way it rolls.</summary>
    public static void Switch(float dir, bool flip)
    {
        if (I == null) return;
        float now = Time.unscaledTime;
        float vol = now - I.lastSwitch < I.bank.switchBurstGap ? I.bank.switchBurstVolume : 1f;
        I.lastSwitch = now;
        bool hh = HipHopPlaying;
        if (flip) { Play(hh ? Sfx.FlipHipHop : Sfx.Flip, vol, 1f, 0f); return; }
        // a hint of direction: rolls one way sit a touch lower and left, the other a touch higher and right
        float s = Mathf.Sign(dir);
        Play(hh ? Sfx.SwitchHipHop : Sfx.Switch, vol, s < 0f ? 0.97f : 1.03f, 0.12f * s);
    }

    /// <summary>A coin was picked up: a short dry "chk" - or, on a hip-hop SFX level, a quiet 808 closed hat (a row of coins =
    /// a hat run in the beat). Three variants + jitter, rate-limited in the bank. No melody.</summary>
    public static void Coin() => Play(HipHopPlaying ? Sfx.CoinHipHop : Sfx.Coin);

    /// <summary>A close call: the streak's marimba note (climbs with the streak; a new streak starts at the bottom) + a faint sparkle.</summary>
    public static void CloseCall(int streak)
    {
        if (I == null) return;
        int note = Mathf.Max(0, streak - 1);
        var e = I.byId[(int)Sfx.StreakNote];
        int top = e != null && e.clips != null ? e.clips.Length - 1 : 0;
        Play(Sfx.StreakNote, note > top ? 1.08f : 1f, 1f, 0f, Mathf.Min(note, top));
        Play(Sfx.CloseCall, Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(note / 6f)));
    }

    /// <summary>The game's pause screen is up (true) or gone (false): gameplay sounds hold, the music softens.</summary>
    public static void SetPaused(bool paused)
    {
        if (I == null || I.gamePaused == paused) return;
        I.gamePaused = paused;
        for (int i = 0; i < PoolSize; i++)
        {
            ref Voice v = ref I.pool[i];
            if (v.ui) continue;
            if (paused && v.src.isPlaying) { v.src.Pause(); v.paused = true; }
            else if (!paused && v.paused) { v.src.UnPause(); v.paused = false; }
        }
        I.PauseBeds(paused);
    }

    /// <summary>Dips the music by `amount` (0..1) for `seconds`.</summary>
    public static void DuckMusic(float amount, float seconds)
    {
        if (I == null || amount <= 0f) return;
        if (amount >= I.CurrentDuck()) { I.duckAmount = amount; I.duckLength = Mathf.Max(0.05f, seconds); I.duckUntil = Time.unscaledTime + seconds; }
    }

    // ------------------------------------------------------------------ sfx

    void PlayInternal(Sfx id, float volume, float pitch, float pan, int variant)
    {
        if (!SoundOn) return;
        var e = byId[(int)id];
        if (e == null || e.clips == null || e.clips.Length == 0) return;
        if (gamePaused && !e.ui) return;
        float now = Time.unscaledTime;
        if (now - lastPlayed[(int)id] < e.minInterval) { Drops[(int)id]++; return; }

        int pick;
        if (variant >= 0) pick = Mathf.Min(variant, e.clips.Length - 1);
        else if (e.clips.Length == 1) pick = 0;
        else { pick = Random.Range(0, e.clips.Length - 1); if (pick >= lastVariant[(int)id]) pick++; if (pick >= e.clips.Length) pick = 0; }
        AudioClip clip = e.clips[pick];
        if (clip == null) return;
        lastVariant[(int)id] = pick;
        lastPlayed[(int)id] = now;

        int slot = FindSlot(id, e.maxVoices);
        ref Voice v = ref pool[slot];
        v.src.Stop();
        v.src.clip = clip;
        float jitterDb = e.volumeJitterDb > 0f ? Random.Range(-e.volumeJitterDb, e.volumeJitterDb) : 0f;
        v.src.volume = Mathf.Clamp01(e.volume * volume * Mathf.Pow(10f, jitterDb / 20f) * SaveSystem.Data.settings.sfxVolume);
        float key = e.followsKey ? Mathf.Pow(2f, KeyShift / 12f) * modePitch : 1f;   // + the special mode's music shift
        v.src.pitch = e.pitch * pitch * key * (1f + (e.pitchJitter > 0f ? Random.Range(-e.pitchJitter, e.pitchJitter) : 0f));
        v.src.panStereo = Mathf.Clamp(pan, -1f, 1f);
        v.src.Play();
        Plays[(int)id]++;
        v.id = id; v.started = now; v.ui = e.ui; v.paused = false;

        if (e.duckMusic > 0f) DuckMusic(e.duckMusic, e.duckSeconds);
    }

    int FindSlot(Sfx id, int maxVoices)
    {
        int same = 0, oldestSame = -1, free = -1, oldest = 0;
        for (int i = 0; i < PoolSize; i++)
        {
            ref Voice v = ref pool[i];
            bool busy = v.src.isPlaying || v.paused;
            if (!busy) { if (free < 0) free = i; continue; }
            if (v.id == id) { same++; if (oldestSame < 0 || v.started < pool[oldestSame].started) oldestSame = i; }
            if (v.started < pool[oldest].started) oldest = i;
        }
        if (maxVoices > 0 && same >= maxVoices && oldestSame >= 0) return oldestSame;
        return free >= 0 ? free : oldest;
    }

    void StopAllSfx()
    {
        if (pool == null) return;
        for (int i = 0; i < PoolSize; i++) { pool[i].src.Stop(); pool[i].paused = false; }
    }

    // ------------------------------------------------------------------ music

    /// <summary>The level the music should be for: 0 = the menu, else the level the runner is in (1 also = the tutorial).</summary>
    int DesiredLevel()
    {
        if (inMenu) return 0;
        int lv = gen != null ? gen.PortalsTaken + 1 : 1;
        if (ctl != null && ctl.IsCheckpointRun) lv = Mathf.Max(lv, ctl.StartCheckpoint);
        return Mathf.Max(1, lv);
    }

    /// <summary>theme_intro.wav's first hit, seconds into the file (measured 12-05: silent until 0.2096 s, then a B minor chord).</summary>
    const double IntroFirstBeatSeconds = 0.2096;
    bool landedStart;   // the last StartLevel was scheduled on the splash's closing note
    double usedLandDsp;

    /// <summary>Starts `level`'s track on the free deck and hands over to it (or starts it alone when nothing plays).</summary>
    void StartLevel(int level)
    {
        var track = level == 0 ? bank.menuMusic : bank.TrackFor(level);
        AudioClip clip = track != null && track.clip != null ? track.clip : bank.musicLoop;
        if (clip == null) return;
        bool first = cur == null || !cur.playing;
        Deck next = cur == deckA ? deckB : deckA;
        next.Stop();
        next.track = track;
        next.level = level;
        next.sweep = next.sweepTarget = 22000f;

        // Opened by the BOSS GAMES splash (a cold start): the song's first beat is scheduled on the splash's closing note
        // (SplashGate.LandDsp), so the splash lands on the music instead of the music starting somewhere under it.
        double land = first && SplashGate.LandDsp != usedLandDsp ? SplashGate.LandDsp : 0;
        if (land > 0) usedLandDsp = land;   // each closing note is used once
        bool landing = land > AudioSettings.dspTime + 0.02;
        landedStart = landing;
        // the theme's intro: once per session, for the menu starting from silence - and for a new player's first run,
        // which the splash opens straight into (level 1's track is the same theme loop the intro leads into)
        bool useIntro = first && (level == 0 || landing) && !introUsed && bank.musicIntro != null && clip == bank.musicLoop;
        next.loop.clip = clip;
        double t0 = AudioSettings.dspTime + 0.08;
        if (landing) t0 = System.Math.Max(AudioSettings.dspTime + 0.02, land - (useIntro ? IntroFirstBeatSeconds : 0.0));
        if (useIntro)
        {
            introUsed = true;
            next.intro.clip = bank.musicIntro;
            next.intro.PlayScheduled(t0);
            next.loop.timeSamples = 0;
            next.loop.PlayScheduled(t0 + (double)bank.musicIntro.samples / bank.musicIntro.frequency);
        }
        else
        {
            float entry = track != null ? track.entrySeconds : 0f;
            next.loop.timeSamples = Mathf.Clamp(Mathf.RoundToInt(entry * clip.frequency), 0, clip.samples - 1);
            next.loop.PlayScheduled(t0);
        }
        next.playing = true;
        introUsed |= level == 0 && first;

        float xf = Mathf.Max(0.05f, bank.levelCrossfadeSeconds);
        if (first)
        {
            next.gain = 1f; next.gainTarget = 1f;   // the master level fades the very first start in
        }
        else
        {
            next.gain = 0f; next.gainTarget = 1f; next.gainSpeed = 1f / xf;
            cur.gainTarget = 0f; cur.gainSpeed = 1f / (xf * 1.5f);
            cur.sweepTarget = 350f;                  // the old level closes down through a low-pass as it leaves
        }
        cur = next;
    }

    float CurrentDuck()
    {
        float left = duckUntil - Time.unscaledTime;
        if (left <= 0f) return 0f;
        // quick dip, held, then eased back over the last 60 % of the window
        float k = Mathf.Clamp01(left / (duckLength * 0.6f));
        return duckAmount * k * k * (3f - 2f * k);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool dead = runner != null && runner.IsGameOver;
        UpdateModes(dt, dead);

        float target = MusicOn ? (inMenu ? bank.musicMenu : bank.musicGame) * SaveSystem.Data.settings.musicVolume : 0f;
        float cut = 22000f;
        if (gamePaused) { target *= bank.musicPaused; cut = bank.pausedCutoffHz; }
        else if (dead) { target *= bank.musicDead; cut = bank.deadCutoffHz; }
        if (modeCut < cut) cut = modeCut;   // slow motion muffles it too
        target *= 1f - CurrentDuck();
        // A cold start: nothing starts under the BOSS GAMES splash - the music comes in as it opens, on its closing note.
        if (SplashGate.Holding && (cur == null || !cur.playing)) target = 0f;
        if (silentScene) target = 0f;

        // which level's track: switch once the wanted level has held for a moment (no flicker during a restart)
        if (target > 0.0001f)
        {
            int want = DesiredLevel();
            if (cur == null || !cur.playing)
            {
                StartLevel(want);
                musicLevel = landedStart ? target : 0f;   // landing on the splash's note: in at full level, on the beat
                pendingLevel = want; pendingSince = Time.unscaledTime;
            }
            else if (want != cur.level && !(runner != null && runner.IsRebuilding))
            {
                if (want != pendingLevel) { pendingLevel = want; pendingSince = Time.unscaledTime; }
                else if (Time.unscaledTime - pendingSince > 0.2f) StartLevel(want);
            }
            else pendingLevel = cur.level;
        }

        // master level: down fast (a death, a pause), up gently; the first fade-in is slower still
        float tau = target < musicLevel ? 0.12f : (musicLevel < 0.02f ? bank.musicFadeInSeconds * 0.4f : 0.45f);
        musicLevel += (target - musicLevel) * (1f - Mathf.Exp(-dt / Mathf.Max(0.01f, tau)));
        if (target <= 0.0001f && musicLevel < 0.002f && cur != null && cur.playing) { musicLevel = 0f; deckA.Stop(); deckB.Stop(); cur = null; }

        // the muffle glides in log-frequency
        float lc = Mathf.Log(cutoff), lt = Mathf.Log(cut);
        cutoff = Mathf.Exp(lc + (lt - lc) * (1f - Mathf.Exp(-dt / 0.18f)));

        UpdateDeck(deckA, dt);
        UpdateDeck(deckB, dt);
    }

    void UpdateDeck(Deck d, float dt)
    {
        if (!d.playing) return;
        d.gain = Mathf.MoveTowards(d.gain, d.gainTarget, dt * d.gainSpeed);
        float ls = Mathf.Log(d.sweep), lt = Mathf.Log(d.sweepTarget);
        d.sweep = Mathf.Exp(ls + (lt - ls) * (1f - Mathf.Exp(-dt / 0.35f)));
        if (d != cur && d.gain <= 0.0001f) { d.Stop(); return; }
        // Seam guard: the loop is scheduled for the intro's end on the dsp clock. If that clock jumps (an app-open ad or an
        // audio interruption while the intro waits - seen in the editor with the debug ad up for 2 min), both start at
        // once and play over each other. The loop never belongs alongside the intro's middle: put it back on its end.
        // (isPlaying is already true for a source that is only scheduled: one that is really running has moved on from 0.)
        if (d.intro.isPlaying && d.loop.isPlaying && d.intro.clip != null && d.loop.clip != null &&
            d.loop.timeSamples > d.loop.clip.frequency / 4 && d.intro.time < d.intro.clip.length - 0.3f)
        {
            d.loop.Stop();
            d.loop.timeSamples = 0;
            d.loop.PlayScheduled(AudioSettings.dspTime + (d.intro.clip.length - d.intro.time) / Mathf.Max(0.01f, d.intro.pitch));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[GameAudio] intro/loop overlap (dsp clock jump) - loop moved back to the intro's end");
#endif
        }
        // equal-power-ish fade: sin curve on the gain
        float v = musicLevel * Mathf.Sin(d.gain * Mathf.PI * 0.5f);
        d.intro.volume = v;
        d.loop.volume = v;
        d.intro.pitch = d.loop.pitch = modePitch;   // special modes: up a gear / sinking in slow motion (1 in the menu)
        float c = Mathf.Min(cutoff, d.sweep);
        bool filt = c < 18000f;
        d.introLp.enabled = d.loopLp.enabled = filt;
        if (filt) { d.introLp.cutoffFrequency = c; d.loopLp.cutoffFrequency = c; }
    }
}
