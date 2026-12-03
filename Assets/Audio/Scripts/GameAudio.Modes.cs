using UnityEngine;

/// <summary>
/// SPECIAL MODES - so a player HEARS that a special stretch has started, without having to look (Assets/Audio/README.md):
///   Boost  zig-zag boost legs (the camera zooms out): a "zoom" as it starts, wind rushing past while it lasts, the air
///          dropping away at the end.
///   Fast   the autopilot (power diamond / the bought run-start boost - power_up / power_end already mark its start and
///          end): an engine bed that spools up, and winds down as it ends.
///   Slow   slow-motion legs: a tape-stop dive as time sinks, a slow heartbeat over a dark drone, a spin-up as it returns.
///   Side   the one-side zone (every tap on the same side): a sonar ping and a soft shimmer, both leaning toward that side.
/// The music shifts with them, live on the decks: up modeSpeedSemis on boost and fast (a gear change - the tempo too),
/// down modeSlowSemis and muffled in slow motion, following the real slow-down (TimeScaleMixer.Source.SlowMo), so it sinks
/// and comes back exactly with the world. Tonal sounds follow the same shift (the marimba streak stays in tune).
/// Obstacle legs keep their own sounds: nothing here. One mode at a time (fast > slow > boost > side); a death, a restart,
/// the menu or a new scene ends it without a sound. Numbers: the bank's "Special modes" header + the Mode* entries.
/// </summary>
public partial class GameAudio
{
    public enum Mode { None, Boost, Fast, Slow, Side }

    /// <summary>The special mode the audio is playing (for tests and tuning).</summary>
    public static Mode CurrentMode => I != null ? I.mode : Mode.None;
    /// <summary>The pitch the music is shifted by for the mode in force (1 = none); tonal sounds follow it.</summary>
    public static float ModePitch => I != null ? I.modePitch : 1f;

    class Bed
    {
        public AudioSource src;
        public Sfx id;
        public float gain, target, speed = 1f, spool = 1f, spoolTarget = 1f, pan;
        public bool paused;
    }

    Bed bedA, bedB;
    Mode mode = Mode.None, wantMode = Mode.None;
    float wantSince;
    float speedW, slowW, modePitch = 1f, modeCut = 22000f, lastSlowScale = 0.6f;

    void InitModes()
    {
        bedA = NewBed("ModeBedA");
        bedB = NewBed("ModeBedB");
    }

    Bed NewBed(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.priority = 32;
        src.volume = 0f;
        return new Bed { src = src };
    }

    void ResetModes()
    {
        mode = wantMode = Mode.None;
        speedW = slowW = 0f;
        modePitch = 1f;
        modeCut = 22000f;
        StopBed(bedA);
        StopBed(bedB);
    }

    static void StopBed(Bed b)
    {
        if (b == null) return;
        b.src.Stop();
        b.src.clip = null;
        b.gain = b.target = 0f;
        b.paused = false;
    }

    void PauseBeds(bool paused) { PauseBed(bedA, paused); PauseBed(bedB, paused); }

    static void PauseBed(Bed b, bool paused)
    {
        if (b == null) return;
        if (paused && b.src.isPlaying) { b.src.Pause(); b.paused = true; }
        else if (!paused && b.paused) { b.src.UnPause(); b.paused = false; }
    }

    /// <summary>Per frame from Update: which mode the run is in, its stingers and beds, and the music shift (modePitch /
    /// modeCut, applied to the decks by Update / UpdateDeck).</summary>
    void UpdateModes(float dt, bool dead)
    {
        if (bedA == null || gamePaused) return;   // paused: everything holds where it is
        bool live = !inMenu && runner != null && gen != null && !dead && !runner.IsRebuilding;
        Mode want = Mode.None;
        int side = 0;
        float slowTarget = 0f;
        if (live)
        {
            var seg = gen.PlayerSegment;
            // slow motion follows the real slow-down (its ease in before the section and out along the exit leg included)
            if (seg != null && seg.slowMo && seg.slowMoScale > 0.05f && seg.slowMoScale < 0.98f) lastSlowScale = seg.slowMoScale;
            float ts = TimeScaleMixer.Get(TimeScaleMixer.Source.SlowMo);
            slowTarget = Mathf.Clamp01((1f - ts) / Mathf.Max(0.05f, 1f - lastSlowScale));

            if (runner.PowerAuto) want = Mode.Fast;
            else if ((seg != null && seg.slowMo && !seg.slowMoExit && gen.PlayerOnSlowMo) || slowTarget > 0.3f) want = Mode.Slow;
            else if (gen.PlayerOnZigZagBoost) want = Mode.Boost;
            else if (seg != null && seg.oneSide && seg.oneSideTap != 0)
            {
                // not on the zone's exit leg: its turn goes the other way
                var next = gen.SegmentAfter(seg);
                if (next != null && next.oneSide) { want = Mode.Side; side = seg.oneSideTap; }
            }
        }

        // a change has to hold a moment (no flicker on a leg boundary); the run ending stops it at once
        if (want != wantMode) { wantMode = want; wantSince = Time.unscaledTime; }
        if (want != mode && (!live || Time.unscaledTime - wantSince >= 0.08f)) SetMode(want, side, !live);

        // the music: up a gear on boost / fast (quick in, a little slower back), down with the slow-down
        bool speed = live && (mode == Mode.Boost || mode == Mode.Fast);
        speedW = Approach(speedW, speed ? 1f : 0f, dt, speed ? 0.12f : 0.3f);
        slowW = Approach(slowW, live ? slowTarget : 0f, dt, 0.12f);
        modePitch = Mathf.Pow(2f, (bank.modeSpeedSemis * speedW + bank.modeSlowSemis * slowW) / 12f);
        modeCut = slowW > 0.002f
            ? Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(Mathf.Max(200f, bank.modeSlowCutoffHz)), slowW))
            : 22000f;

        UpdateBed(bedA, dt);
        UpdateBed(bedB, dt);
    }

    static float Approach(float v, float target, float dt, float tau) => v + (target - v) * (1f - Mathf.Exp(-dt / Mathf.Max(0.001f, tau)));

    void SetMode(Mode next, int side, bool silent)
    {
        Mode prev = mode;
        mode = next;
        if (!silent)
        {
            // the end of the old one - only when it goes back to the plain run (a mode handing over to another just starts)
            if (next == Mode.None || next == Mode.Side)
            {
                if (prev == Mode.Boost) Play(Sfx.ModeBoostOut);
                else if (prev == Mode.Slow) Play(Sfx.ModeSlowOut);
            }
            if (next == Mode.Boost) Play(Sfx.ModeBoostIn);
            else if (next == Mode.Slow) Play(Sfx.ModeSlowIn);
            else if (next == Mode.Side) Play(Sfx.ModeSideIn, 1f, 1f, side * bank.modeSidePan);
        }

        // the beds: the old one fades (the engine winds down as it goes), the new one comes in on the other source
        float fadeOut = silent ? 0.15f : prev == Mode.Fast ? 0.8f : 0.45f;
        FadeOut(bedA, fadeOut, prev == Mode.Fast && !silent);
        FadeOut(bedB, fadeOut, prev == Mode.Fast && !silent);
        if (silent) return;
        switch (next)
        {
            case Mode.Boost: StartBed(Sfx.ModeBoostLoop, 0.3f, 1f, 0f); break;
            case Mode.Fast:  StartBed(Sfx.ModeFastLoop, 0.4f, 0.6f, 0f); break;   // spools up
            case Mode.Slow:  StartBed(Sfx.ModeSlowLoop, 0.6f, 1f, 0f); break;
            case Mode.Side:  StartBed(Sfx.ModeSideLoop, 0.5f, 1f, side * bank.modeSidePan); break;
        }
    }

    static void FadeOut(Bed b, float seconds, bool windDown)
    {
        if (b.src.clip == null || b.target <= 0f) return;
        b.target = 0f;
        b.speed = 1f / Mathf.Max(0.05f, seconds);
        if (windDown) b.spoolTarget = 0.55f;
    }

    void StartBed(Sfx id, float fadeIn, float spoolFrom, float pan)
    {
        var e = byId[(int)id];
        if (e == null || e.clips == null || e.clips.Length == 0 || e.clips[0] == null) return;
        Bed b = bedA.gain <= bedB.gain ? bedA : bedB;   // both are fading by now: take the quieter
        b.src.Stop();
        b.src.clip = e.clips[0];
        b.src.volume = 0f;
        b.id = id;
        b.gain = 0f;
        b.target = 1f;
        b.speed = 1f / Mathf.Max(0.05f, fadeIn);
        b.spool = spoolFrom;
        b.spoolTarget = 1f;
        b.pan = pan;
        b.paused = false;
        b.src.Play();
    }

    void UpdateBed(Bed b, float dt)
    {
        if (b.src.clip == null || b.paused) return;
        b.gain = Mathf.MoveTowards(b.gain, b.target, dt * b.speed);
        b.spool = Approach(b.spool, b.spoolTarget, dt, 0.3f);
        if (b.target <= 0f && b.gain <= 0.0001f) { StopBed(b); return; }
        var e = byId[(int)b.id];
        float level = e != null ? e.volume : 0f;
        float g = Mathf.Sin(b.gain * Mathf.PI * 0.5f);
        b.src.volume = SoundOn ? Mathf.Clamp01(level * bank.modeBedLevel * SaveSystem.Data.settings.sfxVolume * g) : 0f;
        float key = e != null && e.followsKey ? Mathf.Pow(2f, KeyShift / 12f) * modePitch : 1f;
        b.src.pitch = (e != null ? e.pitch : 1f) * key * b.spool;
        b.src.panStereo = Mathf.Clamp(b.pan, -1f, 1f);
    }
}
