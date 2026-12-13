using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CurveLevel
{
    /// <summary>
    /// CurveGame, rescue quest mode (questMode, set by the scene builder): a 40-leg run at the main game's difficulty (Auto's
    /// learned D, read only - nothing here ever teaches or judges Auto), then the finale:
    ///   APPROACH  the track reaches the cage's arm: autopilot onto the sky face, the game slows (1 -> 0.32), the music
    ///             drops and muffles, the camera closes in on the cage
    ///   SMASH     a hit-stop (0.04 for 0.14 s), flash, shake, haptic, the bars burst, confetti; the reward is paid NOW
    ///   LAP       the friend jumps out and lands beside the runner; time eases back (0.85), the camera frames the spiral,
    ///             both run the lap to the goal pad in its centre, picking up the lap coins
    ///   GOAL      a smooth stop, confetti, the RESCUED! / TREASURE! sheet (EQUIP, PLAY AGAIN, MAP)
    /// A run costs a ticket when it starts (3 per 36 h round, CurveQuest). Coins, diamonds and the word bonus are banked when
    /// the run ends (death or goal) or the app is paused; best coins go to the leaderboards.
    /// </summary>
    public partial class CurveGame
    {
        [Header("Rescue quest")]
        public bool questMode;
        [Tooltip("Which side quest this scene is (CurveQuest.Quests id): its tickets, rescues and characters.")]
        public string questId = "curve";
        public CurveQuestHud questHud;
        public CurveLife life;
        [Tooltip("Probe / tests: runs cost no ticket, nothing is paid out, nothing is saved.")]
        public bool dryRun;
        [Tooltip("Bullet time just before the cage: the last this-many seconds of approach (game time) dip to bulletScale.")]
        public float bulletSeconds = 0.24f;
        public float bulletScale = 0.18f;
        [Tooltip("The impact freeze (real seconds) and its time scale.")]
        public float hitStopScale = 0.03f, hitStopSeconds = 0.1f;
        [Tooltip("After the smash the pair SPRINTS the lap at this share of the cruise speed.")]
        public float lapSprint = 1.35f;
        [Tooltip("Braking on the goal pad (units / s^2): a hard, short stop.")]
        public float stopDecel = 75f;
        [Tooltip("Real seconds from the stop to the reward sheet.")]
        public float cardDelay = 0.35f;
        public float approachZoomSize = 8.5f;
        public float goalZoomSize = 10.5f;
        [Tooltip("Camera size during the lap (the run's own is ~21): close on the runner + the rescued friend.")]
        public float lapZoomSize = 13f;
        [Tooltip("During the lap the camera leans this far from the pair toward the spiral's centre.")]
        public float lapSpiralPull = 0.15f;

        [Header("Rescue quest pacing (matches the main game's level 2, Crimson)")]
        [Tooltip("The run's speed starts where the main game's climb is at this leg (level 2 ~ 15-16 u/s); the endless curve level uses 60.")]
        public int questStartSpeedLeg = 25;
        [Tooltip("The main game's climb (3.16 DifficultyProfile): legs per e-fold, legs held at the start speed.")]
        public float questTau = 90f;
        public int questHoldLegs = 6;
        [Tooltip("Camera size (half height) - the main game's 22, so several legs ahead are on screen; and at the run's top speed.")]
        public float questCameraSize = 22f, questCameraFastSize = 23.5f;

        [Header("Side quests are slightly harder than the main game")]
        [Tooltip("Added to the main game's D (Auto's learned level or the chosen mode, 3.12 scale: EASY 2.5, MEDIUM 5, HARD 7.5, ULTRA 10).")]
        public float questDifficultyStep = 1.25f;
        [Tooltip("Never easier than this D (0 = no floor: an EASY player plays between EASY and MEDIUM).")]
        public float questMinD = 0f;
        [Tooltip("The 3.16 phases (onboarding / ramp / mastery end, legs) squeezed into the 40-leg quest: the reaction budget tightens a little sooner than the main game's (15 / 60 / 150), never under its absolute floors.")]
        public Vector3Int questPhaseLegs = new Vector3Int(8, 45, 120);

        // 2026-12-12 (user: "make the curved levels faster and harder - even on HARD and ULTRA it is so easy to unlock; a rare
        // unlock should take a few tries, not 1-2, but stay fair"). Stacked on the scene's quest values above, for every mode:
        // ~15% faster (the climb starts further on and climbs quicker), legs ~10% shorter in time (more turns a second), a
        // little less reaction time (the 3.16 absolute floors 0.38 / 0.45 s still hold, so no turn is ever unfair), ~30% more
        // obstacles and barrier stations, the reaction budget tightening sooner. Aim: an average player at their own
        // difficulty clears roughly one run in 3 (it was most runs); each extra stays a separate number to retune.
        [Header("Harder rescue runs (12-12): stacked on the values above")]
        [Tooltip("The speed climb starts this many legs further on.")]
        public int harderSpeedLegs = 8;
        [Tooltip("The climb's legs per e-fold are multiplied by this (smaller = climbs quicker through the run).")]
        public float harderTauScale = 0.78f;
        [Tooltip("Added to questDifficultyStep (D, 3.12 scale).")]
        public float harderDStep = 0.5f;
        [Tooltip("Leg seconds multiplied by this, beyond the mode's row.")]
        public float harderLegSeconds = 0.9f;
        [Tooltip("Seconds added to the reaction budget (negative = less time), never under the absolute floors.")]
        public float harderTHuman = -0.03f;
        [Tooltip("Obstacle legs and barrier stations: chance multiplied by this.")]
        public float harderObstacles = 1.3f;
        [Tooltip("The phases end this much sooner (multiplier on questPhaseLegs): the budget tightens earlier in the 40 legs.")]
        public float harderPhaseScale = 0.65f;

        enum QState { Ready, Running, Finale, Over, Reward, Leaving, Paused }
        QState q;
        CurveQuest.Reward reward;
        CurveCage cage;
        int diamonds, lettersGot, bankedCoins, bankedDiamonds;
        bool[] letters;
        bool wordDone, wordPaid, rescued, atGoal, reported, newBestRun;
        float smashReal = -10f, goalReal = -10f, overReal = -10f, timerTick;
        int lastTickPct = 100;
        float revealExtra, fadeExtra;
        Texture portrait;
        string portraitSkin;
        // the spelled word: a friend put in the cage instead of coins / diamonds (upgraded), or a second friend beside the cage's
        bool prizeUpgraded, hasWordFriend;
        CurveQuest.Reward wordFriend;
        // pause = the regular levels' pause (PauseController through CurveQuestHost.AttachPause): its button, screen and 3-2-1
        QuestPause pauseHost;
        bool equippedLeaving;

        /// <summary>What the regular pause needs to know about a quest run, and what its RESTART / MENU do here.</summary>
        sealed class QuestPause : RunPauseHost
        {
            readonly CurveGame g;
            public QuestPause(CurveGame game) { g = game; }
            public override bool CanPause => g.q == QState.Running && g.runner.Alive && !g.rescued;
            public override bool ShowButton => (g.q == QState.Running || g.q == QState.Paused) && !g.rescued;
            public override bool RunOver => g.q != QState.Running || !g.runner.Alive;
            public override bool CanRestart => g.Tickets > 0;
            public override string RestartNote => "USES 1 TICKET";
            public override void OnPaused(bool paused) => g.PauseChanged(paused);
            public override void OnRestart() => g.PauseRestart();
            public override void OnMenu() => g.PauseMenu();
        }

        public bool QuestFinale => q == QState.Finale;
        public bool QuestOver => q == QState.Over;
        public bool QuestRewardShown => q == QState.Reward && !unlockUp;
        /// <summary>The main game's NEW CHARACTER card is up (a freed friend), before the run's summary card.</summary>
        public bool UnlockCardUp => unlockUp;
        readonly System.Collections.Generic.List<string> unlockQueue = new System.Collections.Generic.List<string>();
        bool unlockUp;
        public bool Rescued => rescued;
        public int Diamonds => diamonds;
        public int LettersGot => lettersGot;
        public CurveCage Cage => cage;

        void QuestAwake()
        {
            QuestDef def = CurveQuest.Find(questId);
            if (def != null) CurveQuest.Active = def;
            track.finiteLegs = CurveQuest.RunLegs;
            track.questPickups = true;
            float d = CurveQuestHost.DifficultyD != null ? CurveQuestHost.DifficultyD() : 5f;
            // slightly harder than the main game (half a row): EASY 2.5 -> 3.75 (between EASY and MEDIUM), MEDIUM 5 -> 6.25,
            // HARD 7.5 -> 8.75, ULTRA stays ULTRA (10 is the cap: every row keeps the 3.16 T_human floors, CurveStress checks it)
            Difficulty.UseD(Mathf.Clamp(d + questDifficultyStep + harderDStep, questMinD, 10f));
            // longer quests (each 1.5x the legs of the one before, CurveQuest.RunLegs) stretch the speed climb and the budget
            // phases by the square root of their length: they still ease in, and each one ends faster than the one before
            // instead of reaching the top speed a third of the way through
            float stretch = Mathf.Sqrt(Mathf.Max(1f, CurveQuest.RunLegs / (float)CurveQuest.FirstRunLegs));
            float ps = Mathf.Clamp(harderPhaseScale, 0.3f, 1f) * stretch;
            Difficulty.phaseLegs = new Vector3Int(Mathf.Max(3, Mathf.RoundToInt(questPhaseLegs.x * ps)),
                                                  Mathf.Max(10, Mathf.RoundToInt(questPhaseLegs.y * ps)),
                                                  Mathf.Max(20, Mathf.RoundToInt(questPhaseLegs.z * ps)));
            // level 2's pace: slower than the endless curve level, so the legs (seconds x speed) are level 2's 16-22 cubes
            // and the camera at level 2's size sees several of them ahead - then the 12-12 harder pace on top
            Difficulty.startSpeedLeg = questStartSpeedLeg + Mathf.Max(0, harderSpeedLegs);
            Difficulty.tau = questTau * Mathf.Clamp(harderTauScale, 0.4f, 1.5f) * stretch;
            Difficulty.holdLegs = questHoldLegs;
            Difficulty.legSecondsX = harderLegSeconds;
            Difficulty.tHumanExtra = harderTHuman;
            Difficulty.budgetX = harderObstacles;
            track.stationChance = Mathf.Clamp01(track.stationChance * harderObstacles);
            track.stationDoubleChance = Mathf.Clamp01(track.stationDoubleChance * Mathf.Lerp(1f, harderObstacles, 0.5f));
            track.stationFirstLeg = Mathf.Min(track.stationFirstLeg, 4);
            if (cameraRig != null) { cameraRig.baseSize = questCameraSize; cameraRig.fastSize = questCameraFastSize; }
            if (hud != null) hud.gameObject.SetActive(false);
            WearEquipped();
            runner.PickupTaken += OnPickup;
            track.FinaleReady += OnFinaleReady;
            if (questHud == null) questHud = new GameObject("QuestHUD").AddComponent<CurveQuestHud>();
            if (questHud.titleFont == null && hud != null) { questHud.titleFont = hud.scoreFont; questHud.bodyFont = hud.labelFont; }
            if (pauseHost == null && CurveQuestHost.AttachPause != null)
            {
                pauseHost = new QuestPause(this) { bigFont = questHud.titleFont, labelFont = questHud.bodyFont };
                CurveQuestHost.AttachPause(pauseHost);
            }
            if (life == null && cameraRig != null)
            {
                life = cameraRig.gameObject.AddComponent<CurveLife>();
                life.track = track;
                life.cam = cameraRig.cam;
            }
        }

        /// <summary>The runner is the character the player has equipped in the shop (the plain Totem keeps the built-in one).</summary>
        void WearEquipped()
        {
            string id = CurveQuestHost.EquippedSkin != null ? CurveQuestHost.EquippedSkin() : null;
            string def = CurveQuestHost.DefaultSkin != null ? CurveQuestHost.DefaultSkin() : null;
            if (string.IsNullOrEmpty(id) || id == def || CurveQuestHost.SpawnRunner == null) return;
            GameObject c = CurveQuestHost.SpawnRunner(id);
            if (c != null) runner.Wear(c);
        }

        void QuestStart()
        {
            if (!dryRun) CurveQuest.Seen = true;
            Time.timeScale = 1f;
            ReadyCard();
            CurveWarmup.Run(this);   // every material the run will use, drawn once under the opening fade (no mid-run first-draw stalls)
            questHud.FadeTo(0f, 2.5f);
            CurveQuestHost.Log("curve_quest_open", ("tickets", CurveQuest.TicketsLeft), ("rescues", CurveQuest.Rescues), ("d", Difficulty.row * 2.5f + 2.5f));
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (portrait is RenderTexture rt) { rt.Release(); Destroy(rt); }
        }

        // leaving the app (home button, a call, the notification shade, quitting): the same PAUSED screen as the pause
        // button, never mid-leg; left during the 3-2-1 count back in, the count is cancelled and the panel shows again
        void OnApplicationPause(bool paused) { if (paused && questMode) AppLeft(); }

        void OnApplicationFocus(bool focus) { if (!focus && questMode && !Application.isEditor) AppLeft(); }

        void OnApplicationQuit() { if (questMode) Bank(); }

        // (the regular pause pauses itself on app pause / focus loss, as in the regular levels)
        void AppLeft() { Bank(); }

        void ReadyCard()
        {
            q = QState.Ready;
            NewQuestRun();
            questHud.ShowReady(reward, Tickets, BestCoins, track.Word.Length);
        }

        /// <summary>The cage's prize for the next run (the ladder's), with its portrait (made again only if it changed).</summary>
        void SetupPrize(CurveQuest.Reward r)
        {
            reward = r;
            string skin = r.kind == CurveQuest.Kind.Character ? r.skinId : null;
            if (skin != portraitSkin || (skin != null && portrait == null))
            {
                if (portrait is RenderTexture old) { old.Release(); Destroy(old); }
                portrait = skin != null && CurveQuestHost.Portrait != null ? CurveQuestHost.Portrait(skin, 512) : null;
                portraitSkin = skin;
            }
            questHud.SetPrize(reward, portrait);
        }

        int Tickets => dryRun ? 3 : CurveQuest.TicketsLeft;
        int BestCoins => CurveQuest.BestCoins;

        void NewQuestRun()
        {
            Time.timeScale = 1f;
            runner.autoPlay = probeBot;
            runner.greedy = probeBot;
            runner.godMode = false;
            runner.forceFace = -1;
            if (cage != null) { Destroy(cage.gameObject); cage = null; }
            SetupPrize(CurveQuest.NextReward);   // a word's upgrade lasts one run
            prizeUpgraded = hasWordFriend = equippedLeaving = false;
            wordFriend = default;
            NewRun();
            diamonds = 0;
            lettersGot = 0;
            letters = new bool[track.Word.Length];
            wordDone = wordPaid = rescued = atGoal = reported = newBestRun = false;
            bankedCoins = bankedDiamonds = 0;
            revealExtra = fadeExtra = 0f;
            lastTickPct = 100;
            cameraRig.overrideBlend = 0f;
            cameraRig.overrideSizeBlend = -1f;
            cameraRig.sizeSnap = false;
            cameraRig.unscaled = false;
            if (sound != null) { sound.SlowMo(0f); sound.Duck(1f); }
        }

        /// <summary>Probe: the bot plays (and takes every risky detour).</summary>
        [System.NonSerialized] public bool probeBot;

        bool StartQuestRun()
        {
            if (!dryRun && !CurveQuest.UseTicket()) { questHud.RefreshTickets(0); return false; }
            if (q != QState.Ready) NewQuestRun();   // the quick restart (death screen / pause): straight into a new run
            Time.timeScale = 1f;
            q = QState.Running;
            state = State.Running;
            questHud.FadeTo(0f, 4f);
            questHud.ShowRun(track.Word.Length);
            if (sound != null) sound.Go();
            CurveQuestHost.HapticLight?.Invoke();
            CurveQuestHost.Log("curve_quest_start", ("tickets_left", Tickets), ("word", track.Word), ("reward", CurveQuest.RewardTitle(reward)));
            return true;
        }

        // ================================================================== per frame

        void QuestUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            int tap = ReadTap(out Vector2 tapPos, out bool pointer);
            bool key = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
            bool back = Input.GetKeyDown(KeyCode.Escape);   // Android back
            string hit = pointer ? questHud.Hit(tapPos) : null;

            switch (q)
            {
                case QState.Ready:
                    if ((hit != null && hit.StartsWith("map")) || back) { Leave(); break; }
                    if ((pointer || key) && questHud.ReadyCanStart) { if (sound != null) sound.Tap(); StartQuestRun(); }
                    else if (pointer && !questHud.ReadyCanStart && sound != null) sound.Tap();
                    TickTimers();
                    break;
                case QState.Running:
                    // a touch on the pause button only pauses (the regular pause owns the button, Android back and the screen)
                    if (tap != 0 && !(pointer && pauseHost != null && pauseHost.BlocksTouch != null && pauseHost.BlocksTouch(tapPos))) runner.OnTap(tap);
                    break;
                case QState.Paused:
                    PushGlobals();
                    return;
                case QState.Over:
                    // like the regular death screen: a tap anywhere restarts at once (a ticket), MENU in the corner
                    if (Time.unscaledTime - overReal < 0.5f) break;
                    if ((hit != null && hit.StartsWith("map")) || back) Leave();
                    else if ((pointer && hit == null) || key) { if (Tickets > 0) { if (sound != null) sound.Tap(); StartQuestRun(); } }
                    TickTimers();
                    break;
                case QState.Reward:
                    if (unlockUp) { TickTimers(); break; }   // the NEW CHARACTER card takes every tap
                    if (hit == "equip" && reward.IsCharacter && !equippedLeaving)
                    {
                        // equipped: straight back to the map with the new friend on
                        if (!dryRun) CurveQuestHost.Equip?.Invoke(reward.skinId);
                        questHud.Equipped();
                        CurveQuestHost.HapticLight?.Invoke();
                        CurveQuestHost.Log("curve_quest_equip", ("skin", reward.skinId));
                        equippedLeaving = true;
                        StartCoroutine(AfterReal(0.7f, Leave));
                    }
                    else if ((hit != null && hit.StartsWith("map")) || back) Leave();
                    TickTimers();
                    break;
            }

            if (state == State.Ready) { runner.Tick(dt, false); track.Tick(runner.S, dt); }
            else if (rescued || q == QState.Finale)
            {
                // the finale sets the speed itself (slow motion, the stop on the goal pad)
                runner.Tick(dt, true);
                track.Tick(runner.S, dt);
                FinaleTick(dt);
            }
            else Simulate(dt);

            if (q == QState.Running)
            {
                float rem = Remaining();
                questHud.SetPercent(rem);
                int p = Mathf.CeilToInt(rem * 100f);
                if (p <= 10 && p < lastTickPct && p > 0) { lastTickPct = p; if (sound != null) sound.Tick(); }
                if (runner.Alive && runner.S >= track.FinaleS0) EnterFinale();
            }
            if (q == QState.Running && !runner.Alive && !runner.Flying && Time.time - runner.DeadTime > 0.45f) ShowOverCard();
            PushGlobals();
        }

        // ================================================================== pause (the regular levels' PauseController)

        // paused: the run freezes (the pause stops time), what it picked up is banked; TAP TO CONTINUE: back to running while the
        // regular slowed 3-2-1 eases time in (input live, as in the regular levels)
        void PauseChanged(bool paused)
        {
            if (paused)
            {
                if (q != QState.Running) return;
                q = QState.Paused;
                if (sound != null) sound.Duck(0.25f);
                Bank();
            }
            else if (q == QState.Paused)
            {
                q = QState.Running;
                if (sound != null) sound.Duck(1f);
            }
        }

        // RESTART (a ticket): straight into a new run, as the death screen's tap
        void PauseRestart()
        {
            if (sound != null) sound.Duck(1f);
            Bank();
            if (!StartQuestRun()) q = QState.Running;   // (no ticket after all: the run carries on)
        }

        // MENU: the pause fades to the map through MenuLoader itself; the run is banked and the map opens on this quest
        void PauseMenu()
        {
            Bank();
            q = QState.Leaving;
            if (sound != null) sound.Duck(0f);
            CurveQuest.ReturnFrom = CurveQuest.Active != null ? CurveQuest.Active.id : null;
        }

        void AgainAfterFade()
        {
            ReadyCard();
            questHud.FadeTo(0f, 4f);
        }

        void TickTimers()
        {
            timerTick -= Time.unscaledDeltaTime;
            if (timerTick > 0f) return;
            timerTick = 1f;
            questHud.RefreshTickets(Tickets);
        }

        /// <summary>1 at the start of the run, 0 at the finale (by legs, smooth inside a leg).</summary>
        float Remaining()
        {
            Leg leg = track.LegAt(runner.S);
            if (leg == null) return 1f;
            if (leg.finale) return 0f;
            float a = leg.straight.s0, b = leg.bend.S1;
            float frac = Mathf.Clamp01((runner.S - a) / Mathf.Max(0.01f, b - a));
            return Mathf.Clamp01(1f - (leg.serial + frac) / Mathf.Max(1, track.finiteLegs));
        }

        // ================================================================== pickups

        void OnPickup(Pickup p)
        {
            if (Simulating) return;
            Vector2 from = cameraRig.cam != null ? (Vector2)cameraRig.cam.WorldToScreenPoint(p.view != null ? p.view.position : runner.transform.position) : new Vector2(Screen.width * 0.5f, Screen.height * 0.4f);
            if (p.kind == PickupKind.Diamond)
            {
                diamonds++;
                questHud.FlyDiamond(from, diamonds);
                if (sound != null) sound.Diamond();
                questHud.Flash("+1 DIAMOND", new Color(0.5f, 0.92f, 1f));
                CurveQuestHost.HapticLight?.Invoke();
                return;
            }
            if (letters == null || p.index < 0 || p.index >= letters.Length || letters[p.index]) return;
            letters[p.index] = true;
            lettersGot++;
            if (sound != null) sound.Letter(lettersGot - 1);
            CurveQuestHost.HapticLight?.Invoke();
            bool completes = lettersGot == letters.Length;
            string flashText = null;
            if (completes)
            {
                wordDone = true;
                // the word frees a FRIEND: a coin / diamond cage becomes that friend's cage, a friend's cage gets a second one;
                // once the quest's friends are all free it pays diamonds (counted now, banked even if the run ends mid-flight)
                CurveQuest.Reward w = CurveQuest.WordReward(reward);
                if (w.kind == CurveQuest.Kind.Character && !reward.IsCharacter)
                {
                    prizeUpgraded = true;
                    SetupPrize(w);
                    if (cage != null && !cage.Broken) { Destroy(cage.gameObject); cage = CurveCage.Create(track, runner, reward, hud != null ? hud.scoreFont : null); }
                    flashText = track.Word + "!  A FRIEND IN THE CAGE!";
                }
                else if (w.kind == CurveQuest.Kind.Character)
                {
                    hasWordFriend = true;
                    wordFriend = w;
                    flashText = track.Word + "!  +1 FRIEND IN THE CAGE!";
                }
                else
                {
                    diamonds += w.amount;
                    flashText = track.Word + "!  +" + w.amount + " DIAMONDS";
                }
                CurveQuestHost.Log("curve_quest_word", ("word", track.Word), ("prize", w.kind == CurveQuest.Kind.Character ? w.skinId : "diamonds"));
            }
            int total = diamonds;
            bool friendBadge = hasWordFriend || prizeUpgraded;
            questHud.FlyLetter(from, p.index, p.letter, () =>
            {
                if (!completes) return;
                questHud.WordDone();
                questHud.Flash(flashText, new Color(1f, 0.85f, 0.3f));
                if (friendBadge) questHud.SetBonus(hasWordFriend ? "+1 FRIEND" : "FRIEND!");
                if (sound != null) sound.Word();
                questHud.SetDiamonds(total);
                CurveQuestHost.HapticSuccess?.Invoke();
            });
        }

        /// <summary>The line about the spelled word on the reward / death cards (null when no word).</summary>
        string WordNote(bool won)
        {
            if (!wordDone) return null;
            if (hasWordFriend)
                return won ? track.Word + " freed " + CurveQuest.RewardTitle(wordFriend) + " too: 2 friends!" : "spelled! (reach the cage to free the bonus friend)";
            if (prizeUpgraded)
                return won ? "the word " + track.Word + " freed this friend!" : "spelled! (reach the cage to free the friend)";
            return won ? track.Word + "  +" + CurveQuest.WordDiamonds + " diamonds" : "+" + CurveQuest.WordDiamonds + " diamonds";
        }

        // ================================================================== the finale

        void OnFinaleReady()
        {
            if (Simulating || !questMode) return;
            if (cage != null) Destroy(cage.gameObject);
            cage = CurveCage.Create(track, runner, reward, hud != null ? hud.scoreFont : null);
        }

        void EnterFinale()
        {
            q = QState.Finale;
            runner.forceFace = track.FinaleFace;
            runner.autoPlay = true;
            runner.godMode = true;
            runner.greedy = false;
            questHud.SetPercent(0f);
            questHud.Flash(reward.kind == CurveQuest.Kind.Character ? "SMASH THE CAGE!" : "GRAB THE TREASURE!", new Color(1f, 0.85f, 0.35f));
            if (sound != null) sound.SlowIn();
            cameraRig.unscaled = true;
            CurveQuestHost.HapticLight?.Invoke();
        }

        // The ending, fast and loud (about 2.5 s from the cage to the reward sheet):
        //   APPROACH  full speed; the camera leans in on the cage; the last bulletSeconds dip into bullet time + zoom in
        //   IMPACT    freeze frame, white flash, big shake, camera punch (tight -> out with overshoot), bars burst, confetti,
        //             RESCUED! slammed onto the screen, haptic, the reward paid
        //   SPRINT    time snaps back, the friend leaps out beside the runner, both sprint the short spiral (x lapSprint)
        //             through the lap coins
        //   STOP      a hard brake on the gold pad, second burst, the reward sheet slides up under the title
        void FinaleTick(float dt)
        {
            if (cage == null) return;
            float now = Time.unscaledTime, udt = Time.unscaledDeltaTime;
            revealExtra = Mathf.MoveTowards(revealExtra, 160f, udt * 200f);
            fadeExtra = Mathf.MoveTowards(fadeExtra, 400f, udt * 500f);
            float cruise = track.LegAt(runner.S)?.speed ?? runner.Speed;

            if (!cage.Broken)
            {
                float span = Mathf.Max(1f, cage.HitS - track.FinaleS0);
                float pre = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((runner.S - track.FinaleS0) / span));
                float dist = cage.HitS - runner.S;
                float b = 1f - Mathf.Clamp01(dist / Mathf.Max(0.5f, bulletSeconds * cruise));
                float e = b * b;
                Time.timeScale = Mathf.Lerp(1f, bulletScale, e);
                if (sound != null) sound.SlowMo(e);
                cameraRig.overrideFocus = cage.transform.position + Vector3.up * 0.6f;
                cameraRig.overrideBlend = Mathf.Clamp01(pre * 0.55f + e * 0.45f);
                cameraRig.overrideSize = Mathf.Lerp(Mathf.Lerp(cameraRig.baseSize, 14f, pre), approachZoomSize, e);
                cameraRig.overrideSizeBlend = 1f;
                SpeedTo(cruise, dt);
                if (runner.S >= cage.HitS) Smash();
                return;
            }

            float a = now - smashReal;
            if (!atGoal)
            {
                // time: the freeze, then straight back to full speed
                Time.timeScale = a < hitStopSeconds ? hitStopScale : Mathf.Lerp(0.35f, 1f, Mathf.Clamp01((a - hitStopSeconds) / 0.15f));
                if (sound != null) sound.SlowMo(Mathf.Clamp01(1f - (a - hitStopSeconds) / 0.3f));

                // camera: a punch (tight in the freeze, then out past the lap size and back), the pair followed, the pad held
                float toEnd = track.TrackEndS - 1.1f - runner.S;
                float goalK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - toEnd / 14f));
                float size;
                if (a < hitStopSeconds) size = approachZoomSize * 0.82f;
                else
                {
                    float k = Mathf.Clamp01((a - hitStopSeconds) / 0.45f);
                    float back = 1f + 2.4f * Mathf.Pow(k - 1f, 3f) + 1.4f * Mathf.Pow(k - 1f, 2f);   // ease-out-back
                    size = Mathf.LerpUnclamped(approachZoomSize * 0.82f, lapZoomSize, back);
                }
                cameraRig.sizeSnap = a < hitStopSeconds + 0.45f;
                cameraRig.overrideSize = Mathf.Lerp(size, goalZoomSize, goalK);
                cameraRig.overrideSizeBlend = 1f;
                float lapK = Mathf.Clamp01((a - 0.15f) / 0.35f);
                cameraRig.overrideFocus = Vector3.Lerp(Vector3.Lerp(cage.transform.position, track.SpiralCentre, lapK), runner.transform.position, goalK);
                cameraRig.overrideBlend = Mathf.Lerp(Mathf.Lerp(1f, lapSpiralPull, lapK), 0.6f, goalK);

                // speed: a sprint, then a hard stop on the pad (v = sqrt(2 a d))
                float stopV = Mathf.Sqrt(Mathf.Max(0f, 2f * stopDecel * toEnd));
                float target = Mathf.Min(cruise * lapSprint, stopV);
                runner.Speed = target < runner.Speed ? target : runner.Speed + (target - runner.Speed) * (1f - Mathf.Exp(-dt * 8f));
                if (a > 0.12f && a - udt <= 0.12f && life != null) life.Confetti(cage.transform.position + Vector3.up * 1.5f, Vector3.up, 60, 1.6f);
                if (toEnd <= 0.05f || (runner.Speed < 0.5f && toEnd < 1.5f)) Goal();
                return;
            }

            runner.Speed = 0f;
            Time.timeScale = 1f;
            cameraRig.sizeSnap = false;
            float g = now - goalReal;
            if (g > 0.18f && g - udt <= 0.18f && life != null) life.Confetti(runner.transform.position + Vector3.up, Vector3.up, 50, 1.4f);
            if (g > cardDelay && q == QState.Finale) ShowRewardCard();
        }

        void SpeedTo(float target, float dt)
        {
            float k = 1f - Mathf.Exp(-dt * 3f / Mathf.Max(0.05f, speedEaseSeconds));
            runner.Speed += (target - runner.Speed) * k;
        }

        void Smash()
        {
            smashReal = Time.unscaledTime;
            cage.Break(runner.Speed);
            rescued = true;
            Time.timeScale = hitStopScale;
            cameraRig.Shake(1f);
            if (sound != null) sound.Smash();
            CurveQuestHost.HapticSuccess?.Invoke();
            if (life != null) life.Confetti(cage.transform.position + Vector3.up * 1.2f, Vector3.up, 110, 1.8f);
            bool ch = reward.kind == CurveQuest.Kind.Character;
            questHud.RevealPrize();
            questHud.Slam(ch ? "RESCUED!" : "TREASURE!", new Color(1f, 0.82f, 0.28f));
            questHud.Flash(ch ? (hasWordFriend ? CurveQuest.RewardTitle(reward) + " + " + CurveQuest.RewardTitle(wordFriend) + " ARE FREE!" : CurveQuest.RewardTitle(reward) + " IS FREE!") : "+" + CurveQuest.RewardTitle(reward), new Color(1f, 0.62f, 0.85f));
            // paid now: nothing is lost if the app closes during the lap (the cage's prize, then the word's second friend)
            if (!dryRun)
            {
                reward = CurveQuest.ClaimRescue(reward);
                if (hasWordFriend) CurveQuest.Pay(wordFriend);
            }
            CurveQuestHost.Log("curve_quest_rescue", ("reward", CurveQuest.RewardTitle(reward)), ("kind", reward.kind.ToString()), ("coins", coins), ("diamonds", diamonds), ("word", wordDone));
            Bank();
        }

        void Goal()
        {
            atGoal = true;
            goalReal = Time.unscaledTime;
            runner.Speed = 0f;
            if (sound != null) { sound.Reward(); sound.SlowMo(0f); }
            CurveQuestHost.HapticSuccess?.Invoke();
            if (life != null) life.Confetti(runner.transform.position, Vector3.up, 80, 1.6f);
            questHud.FlashScreen(0.35f);
            cameraRig.Shake(0.4f);
        }

        void ShowRewardCard()
        {
            q = QState.Reward;
            Bank();
            // 2026-12-12 (user: "once the character is unlocked show it in the UI, end the game, something special like the free
            // level characters"): a NEWLY freed friend first gets the main game's NEW CHARACTER card - the gift box bursts, the
            // friend live on a turntable, its name and how it was won, EQUIP / LATER. EQUIP wears it and the run ends on the map;
            // LATER (after a second friend's card, if the word freed one) opens the run's summary card as before. Owned friends
            // (paid as coins) and probe runs (nothing granted) go straight to the summary.
            unlockQueue.Clear();
            if (!dryRun && CurveQuestHost.ShowUnlock != null)
            {
                if (reward.IsCharacter) unlockQueue.Add(reward.skinId);
                if (hasWordFriend && wordFriend.IsCharacter && wordFriend.skinId != reward.skinId) unlockQueue.Add(wordFriend.skinId);
            }
            if (unlockQueue.Count > 0) { unlockUp = true; NextUnlockCard(); return; }
            ShowSummaryCard();
        }

        void NextUnlockCard()
        {
            string id = unlockQueue[0];
            unlockQueue.RemoveAt(0);
            CurveQuestHost.Log("curve_quest_unlock_card", ("skin", id));
            CurveQuestHost.ShowUnlock(id, equipped =>
            {
                if (this == null) return;   // (the scene went away under the card)
                if (equipped)
                {
                    CurveQuestHost.Log("curve_quest_equip", ("skin", id), ("from", "unlock_card"));
                    unlockQueue.Clear();
                    unlockUp = false;
                    equippedLeaving = true;
                    Leave();   // the run ends on the map, the new friend on
                    return;
                }
                if (unlockQueue.Count > 0) { NextUnlockCard(); return; }
                unlockUp = false;
                ShowSummaryCard();
            });
        }

        void ShowSummaryCard()
        {
            questHud.ShowReward(new CurveQuestHud.RewardInfo
            {
                reward = reward, runCoins = coins, runDiamonds = diamonds, tickets = Tickets, wordDone = wordDone, newBest = newBestRun,
                wordNote = WordNote(true),
            });
        }

        // ================================================================== the end of a run

        void QuestDied(string cause)
        {
            CurveQuestHost.Log("curve_quest_death", ("cause", cause), ("pct", Mathf.FloorToInt((1f - Remaining()) * 100f)), ("pct_left", Mathf.CeilToInt(Remaining() * 100f)), ("coins", coins), ("diamonds", diamonds), ("letters", lettersGot));
        }

        void ShowOverCard()
        {
            q = QState.Over;
            state = State.Over;
            overReal = Time.unscaledTime;
            Bank();
            questHud.ShowOver(new CurveQuestHud.OverInfo
            {
                remaining01 = Remaining(), coins = coins, diamonds = diamonds, best = BestCoins, tickets = Tickets,
                newBest = newBestRun, wordDone = wordDone, word = track.Word, letters = letters, cause = runner.DeathCause,
                wordNote = WordNote(false),
            });
        }

        /// <summary>Puts the run's coins / diamonds (and the word bonus) not banked yet into the wallet; best coins -> leaderboards.</summary>
        void Bank()
        {
            if (dryRun) return;
            int dc = coins - bankedCoins, dd = diamonds - bankedDiamonds;
            if (dc > 0) { CurveQuestHost.AddCoins?.Invoke(dc); bankedCoins = coins; }
            if (dd > 0) { CurveQuestHost.AddDiamonds?.Invoke(dd); bankedDiamonds = diamonds; }
            if (CurveQuest.ReportCoins(coins)) newBestRun = true;
            if (coins > 0) CurveQuestHost.ReportBestCoins?.Invoke(CurveQuest.BestCoins);
            CurveQuestHost.Save?.Invoke();
        }

        void Leave()
        {
            if (q == QState.Leaving) return;
            Bank();
            q = QState.Leaving;
            questHud.FadeTo(1f, 4f);
            if (sound != null) sound.Duck(0f);
            // real time: the pause screen's BACK TO MAP comes with time stopped (timeScale 0), a death with the hit-stop
            StartCoroutine(AfterReal(0.3f, LeaveNow));
        }

        System.Collections.IEnumerator AfterReal(float seconds, System.Action then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            then();
        }

        void LeaveNow()
        {
            Time.timeScale = 1f;
            CurveQuest.ReturnFrom = CurveQuest.Active != null ? CurveQuest.Active.id : null;
            if (CurveQuestHost.BackToMenu != null) CurveQuestHost.BackToMenu();
            else SceneManager.LoadScene("JourneyMenu");
        }

        // ================================================================== tests

        /// <summary>Probe: pause the run as the pause button would, continue as TAP TO CONTINUE would (the 3-2-1 follows).</summary>
        public void ProbePause() { if (pauseHost != null) pauseHost.Pause?.Invoke(); }
        public void ProbeResume() { if (pauseHost != null) pauseHost.Continue?.Invoke(); }
        public bool QuestPaused => pauseHost != null && pauseHost.State != null && pauseHost.State() == 1;
        /// <summary>Tests / debug: what leaving the app does (OnApplicationPause does not fire in the editor): bank, then the
        /// regular pause pauses (also mid-count).</summary>
        public void DebugAppLeave()
        {
            AppLeft();
            if (pauseHost != null && (QuestCounting || pauseHost.CanPause)) pauseHost.Pause?.Invoke();
        }
        /// <summary>Tests / debug: what BACK TO MAP does.</summary>
        public void DebugBackToMap() => Leave();
        public bool QuestCounting => pauseHost != null && pauseHost.State != null && pauseHost.State() == 2;

        /// <summary>Tests: wear shop character `id` now (the one worn before goes). Null when it has no body of its own.</summary>
        public GameObject DebugWear(string id)
        {
            if (id == "totem") { runner.WearTotem(); return null; }   // the built-in Totem (most players: the default skin)
            if (runner.body != null)
                foreach (Transform c in runner.body)
                    if (c.name.StartsWith("Worn_")) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            GameObject g = CurveQuestHost.SpawnRunner != null ? CurveQuestHost.SpawnRunner(id) : null;
            if (g != null) runner.Wear(g);
            return g;
        }

        /// <summary>Probe: a ready card with the bot playing, no tickets, no pay-outs.</summary>
        public void ProbeStart(bool bot)
        {
            dryRun = true;
            probeBot = bot;
            ReadyCard();
            StartQuestRun();
        }
    }
}
