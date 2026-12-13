using CurveLevel.Quest;
using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level (scene Assets/CurveLevel/CurveScene.unity, NOT in the build list): one endless level in level 2's
    /// (Crimson) look on a track with no hard corners - only curves. Runs the ready / run / game-over loop, the speed
    /// (per leg, from <see cref="CurveDifficulty"/> - 3.16's curve and EASY..ULTRA rows), score (legs cleared), coins and
    /// best (its own PlayerPrefs keys - the main game's save is never touched), and feeds the track shaders their globals.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public partial class CurveGame : MonoBehaviour
    {
        public CurveTrack track;
        public CurveRunner runner;
        public CurveCamera cameraRig;
        public CurveHud hud;
        public CurveAudio sound;
        public CurveShards shards;

        [Header("Speed")]
        [Tooltip("A new leg's speed is eased in over about this long, so it never jolts (3.16 speedEaseSeconds).")]
        public float speedEaseSeconds = 0.3f;
        [Tooltip("A 'FASTER' cue each time the speed has grown by this share of the start speed.")]
        public float fasterCueStep = 0.15f;
        public float startS = 3f;

        [Header("Track shading (globals for the CurveLevel shaders)")]
        public float revealAhead = 44f;
        public float revealLength = 12f;
        public float fadeBehind = 6f;
        public float fadeBehindLength = 5f;
        public Color fogColour = new Color(0.137f, 0.110f, 0.247f, 1f);
        [Range(0f, 1f)] public float fogMax = 0.8f;
        public float fogStart = 3f;
        public float fogEnd = 26f;

        [Header("Restart")]
        public float restartDelay = 0.8f;

        enum State { Ready, Running, Over }
        State state;
        int score, coins, best;
        bool newBest;
        float overAt = -10f;
        int runSeed, fasterTier;

        /// <summary>The stress test drives the run itself: no score, best, sound or camera from these runs.</summary>
        public bool Simulating { get; set; }

        public CurveDifficulty Difficulty => track.difficulty;
        // camera zoom by the real speed (from the climb's base, not the run's start - runs now start fast)
        public float SpeedT => Mathf.InverseLerp(Difficulty.vStart, Difficulty.CapSpeed * 0.85f, runner != null ? runner.Speed : 0f);
        public bool Running => state == State.Running;
        public int Score => score;
        public int Coins => coins;

        static readonly int RunnerSId = Shader.PropertyToID("_CurveRunnerS");
        static readonly int RefYId = Shader.PropertyToID("_CurveRefY");
        static readonly int RevealId = Shader.PropertyToID("_CurveReveal");
        static readonly int FogColourId = Shader.PropertyToID("_CurveFogColor");
        static readonly int FogId = Shader.PropertyToID("_CurveFog");

        const string BestKey = "CurveLevel.Best";

        void Awake()
        {
            Application.targetFrameRate = 60;
            Difficulty.mode = CurveDifficulty.LoadMode();
            if (questMode) { QuestAwake(); QuestFastStart(); }
            best =PlayerPrefs.GetInt(BestKey, 0);
            runner.Died += OnDied;
            runner.CoinTaken += OnCoin;
            runner.LegCleared += OnLegCleared;
            runner.Rolled += OnRolled;
        }

        void Start()
        {
            runSeed = System.Environment.TickCount;
            if (questMode) { QuestStart(); return; }
            NewRun();
            hud.ShowReady(best);
            hud.ShowDifficulty(Difficulty.mode);
        }

        void NewRun()
        {
            runSeed = runSeed * 1103515245 + 12345;
            ResetRun(runSeed);
            score = 0;
            coins = 0;
            newBest = false;
            fasterTier = 0;
            PushGlobals();
            cameraRig.Snap();
        }

        /// <summary>A fresh track and runner from `seed` (also used by the stress test).</summary>
        public void ResetRun(int seed)
        {
            if (shards != null) shards.Clear();
            track.ResetTrack(seed);
            runner.Speed = Difficulty.StartSpeed;
            runner.ResetRunner(startS);
            track.Tick(runner.S, 0f);
        }

        /// <summary>Starts a run now (a fresh track after a death) - the same as a tap on the ready / game-over card.</summary>
        public void BeginRun()
        {
            if (state == State.Running && runner.Alive) return;
            if (state != State.Ready) NewRun();
            state = State.Running;
            hud.ShowRunning();
            hud.SetScore(0);
            hud.SetCoins(0);
            if (sound != null) sound.Go();
        }

        /// <summary>Back to a fresh ready card (after the stress test).</summary>
        public void FreshReady()
        {
            state = State.Ready;
            NewRun();
            hud.ShowReady(best);
            hud.ShowDifficulty(Difficulty.mode);
        }

        public void SetMode(CurveMode m)
        {
            if (state == State.Running) return;
            Difficulty.mode = m;
            CurveDifficulty.SaveMode(m);
            hud.ShowDifficulty(m);
            if (state == State.Ready) NewRun();   // the start speed changes with the mode
        }

        void Update()
        {
            if (Simulating) return;
            if (questMode) { QuestUpdate(); return; }
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            int tap = ReadTap(out Vector2 tapPos, out bool pointer);
            bool go = tap != 0 || Input.GetKeyDown(KeyCode.Space);

            if (state != State.Running)
            {
                for (int i = 0; i < 4; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { SetMode((CurveMode)i); go = false; }
                if (pointer && state == State.Ready && hud.DifficultyHit(tapPos)) { SetMode((CurveMode)(((int)Difficulty.mode + 1) % 4)); go = false; }
            }

            switch (state)
            {
                case State.Ready:
                    if (go) BeginRun();
                    break;
                case State.Running:
                    if (tap != 0) runner.OnTap(tap);
                    break;
                case State.Over:
                    if (go && Time.time - overAt >= restartDelay) BeginRun();
                    break;
            }

            if (state != State.Ready) Simulate(dt);
            else { runner.Tick(dt, false); track.Tick(runner.S, dt); }
            PushGlobals();

            if (state == State.Running && runner.Alive)
            {
                int tier = Mathf.FloorToInt((runner.Speed / Difficulty.StartSpeed - 1f) / Mathf.Max(0.01f, fasterCueStep) + 0.001f);
                if (tier > fasterTier) { fasterTier = tier; hud.Flash("FASTER!"); }
            }

            if (state == State.Running && !runner.Alive && !runner.Flying && Time.time - runner.DeadTime > 0.45f)
            {
                state = State.Over;
                overAt = Time.time;
                hud.ShowOver(score, best, newBest, runner.DeathCause, Difficulty.mode);
            }
        }

        /// <summary>One step of a run: the leg's speed (eased), the runner, the track. The stress test calls it directly.</summary>
        public void Simulate(float dt)
        {
            if (runner.Alive)
            {
                Leg leg = track.LegAt(runner.S);
                float target = leg != null ? leg.speed : Difficulty.StartSpeed;
                float k = 1f - Mathf.Exp(-dt * 3f / Mathf.Max(0.05f, speedEaseSeconds));
                runner.Speed += (target - runner.Speed) * k;
            }
            runner.Tick(dt, true);
            track.Tick(runner.S, dt);
        }

        void PushGlobals()
        {
            Shader.SetGlobalFloat(RunnerSId, runner.S);
            Shader.SetGlobalFloat(RefYId, runner.transform.position.y);
            Shader.SetGlobalVector(RevealId, new Vector4(revealAhead + revealExtra, revealLength, fadeBehind + fadeExtra, fadeBehindLength));
            Color lin = fogColour.linear;
            Shader.SetGlobalVector(FogColourId, new Vector4(lin.r, lin.g, lin.b, fogMax));
            Shader.SetGlobalVector(FogId, new Vector4(fogStart, fogEnd, 0f, 0f));
        }

        // -1 left half / key, +1 right half / key, 0 nothing. Touches on phones, the mouse only where there is no touch.
        static int ReadTap(out Vector2 pos, out bool pointer)
        {
            int dir = 0;
            pos = Vector2.zero;
            pointer = false;
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase == TouchPhase.Began) { dir = t.position.x < Screen.width * 0.5f ? -1 : 1; pos = t.position; pointer = true; }
                }
            }
            else if ((!Input.touchSupported || Application.isEditor) && Input.GetMouseButtonDown(0))
            {
                dir = Input.mousePosition.x < Screen.width * 0.5f ? -1 : 1;
                pos = Input.mousePosition;
                pointer = true;
            }

            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) dir = -1;
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) dir = 1;
            return dir;
        }

        // ------------------------------------------------------------------ events

        void OnLegCleared(Leg leg)
        {
            if (Simulating) return;
            if (questMode) { if (!leg.finale) { score++; CurveQuestHost.HapticSelection?.Invoke(); } return; }
            score++;
            hud.SetScore(score);
            if (score > best) { best = score; newBest = true; PlayerPrefs.SetInt(BestKey, best); }
        }

        void OnCoin(Coin c)
        {
            if (Simulating) return;
            coins++;
            if (questMode)
            {
                // like the regular levels: the coin bursts on the track and flies into the counter, counted when it lands
                Camera cam = cameraRig != null ? cameraRig.cam : null;
                Vector3 sp = cam != null ? cam.WorldToScreenPoint(c.view != null ? c.view.position : c.basePos) : new Vector3(0f, 0f, -1f);
                if (sp.z > 0f) questHud.FlyCoin(sp, coins); else questHud.SetCoins(coins);
                if (sound != null) sound.Coin();
                CurveQuestHost.HapticLight?.Invoke();
                return;
            }
            hud.SetCoins(coins);
            if (sound != null) sound.Coin();
        }

        void OnRolled(int raw)
        {
            if (Simulating) return;
            if (sound != null) sound.Roll();
        }

        void OnDied(string cause)
        {
            if (Simulating) return;
            if (sound != null) sound.Death();
            if (questMode) CurveQuestHost.HapticDeath?.Invoke();
            cameraRig.Shake(cause == "obstacle" ? 0.35f : 0.15f);
            if (questMode) QuestDied(cause);
            PlayerPrefs.Save();
        }
    }
}
