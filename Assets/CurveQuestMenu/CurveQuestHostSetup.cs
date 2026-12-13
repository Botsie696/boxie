using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rescue quest (curve scene prototype): gives the curve scene what it needs from the main game through CurveQuestHost -
/// wallet, shop characters (grant / equip / names / colours / a display copy / a portrait), the difficulty D (Auto's learned
/// level, READ ONLY: the Auto save is loaded and never written, so curve runs never teach or judge Auto), Game Center +
/// Play Games, analytics, haptics, sound settings, and the way back to the journey map. Registered before any scene loads.
/// </summary>
public static class CurveQuestHostSetup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        CurveQuestHost.HighestLevel = () => SaveSystem.HighestCheckpoint;
        CurveQuestHost.AddCoins = n => SaveSystem.AddCoins(n);
        CurveQuestHost.AddDiamonds = n => SaveSystem.AddDiamonds(n);
        CurveQuestHost.Coins = () => SaveSystem.Coins;
        CurveQuestHost.Diamonds = () => SaveSystem.Diamonds;
        CurveQuestHost.Owns = id => SaveSystem.ReallyOwns(id);
        CurveQuestHost.GrantSkin = id => SaveSystem.GrantSkin(id);
        CurveQuestHost.Equip = id => SaveSystem.Equip(id);
        CurveQuestHost.EquippedSkin = () => SaveSystem.EquippedSkin;
        CurveQuestHost.DefaultSkin = () => SaveSystem.DefaultSkin;
        CurveQuestHost.SkinName = id => Skin(id) != null ? Skin(id).displayName : id;
        CurveQuestHost.SkinTagline = id => Skin(id) != null ? Skin(id).tagline : "";
        CurveQuestHost.SkinColour = id => Skin(id) != null ? Skin(id).RarityColor : Color.white;
        CurveQuestHost.SkinRarity = id => Skin(id) != null ? Skin(id).rarity.ToString().ToUpperInvariant() : "";
        CurveQuestHost.SpawnCharacter = SpawnCharacter;
        CurveQuestHost.SpawnRunner = SpawnRunner;
        CurveQuestHost.Portrait = (id, size) => Skin(id) != null ? CharacterPortrait315.Render(Skin(id), size, new Color(0.09f, 0.05f, 0.16f, 1f)) : null;
        CurveQuestHost.ShowUnlock = (id, done) => StarterGift315.ShowFreeCard(id, done);
        CurveQuestHost.DifficultyD = DifficultyD;
        CurveQuestHost.ReportBestCoins = GameCenter315.ReportCurveCoins;
        CurveQuestHost.Event = (name, ps) => Telemetry.Event(name, ps);
        CurveQuestHost.HapticSuccess = Haptics.Success;
        CurveQuestHost.HapticLight = Haptics.LightImpact;
        CurveQuestHost.HapticSelection = Haptics.Selection;
        CurveQuestHost.HapticDeath = DeathBuzz;
        CurveQuestHost.MusicOn = () => GameAudio.MusicOn;
        CurveQuestHost.SoundOn = () => GameAudio.SoundOn;
        CurveQuestHost.Save = SaveSystem.Flush;
        // as the game's pause / death MENU: fade to black, the map loads in the background, no frozen frame (MenuLoader)
        CurveQuestHost.BackToMenu = () => { if (!MenuLoader.Busy && !MenuLoader.Go()) SceneManager.LoadScene(GameLaunchRequest.MenuScene); };
        CurveQuestHost.AttachPause = AttachPause;
    }

    /// <summary>The regular levels' pause (PauseController + the Hud36 pause button) for a curve quest scene.</summary>
    static void AttachPause(RunPauseHost h)
    {
        var ext = new PauseController.External
        {
            canPause = () => h.CanPause,
            showButton = () => h.ShowButton,
            runOver = () => h.RunOver,
            canRestart = () => h.CanRestart,
            restartNote = () => h.RestartNote,
            paused = h.OnPaused,
            restart = h.OnRestart,
            menu = h.OnMenu,
        };
        PauseController pc = PauseController.CreateExternal(ext, h.bigFont as TMPro.TMP_FontAsset, h.labelFont as TMPro.TMP_FontAsset);
        h.BlocksTouch = p => pc != null && pc.BlocksTouch(p);
        h.Pause = () => { if (pc != null) pc.Pause(); };
        h.Continue = () => { if (pc != null) pc.ContinueRun(); };
        h.State = () => pc != null ? (int)pc.Current : 0;
    }

    /// <summary>The regular death's buzz (GameOverSequence): the phone's vibrate, only with Settings > HAPTICS on.</summary>
    static void DeathBuzz()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (SaveSystem.Data.settings.haptics) Handheld.Vibrate();
#endif
    }

    static CubeSkin Skin(string id)
    {
        SkinCatalog cat = SkinCatalog.Load();
        if (cat == null) return null;
        CubeSkin sk = cat.Find(id);
        return sk != null && sk.id == id ? sk : null;
    }

    /// <summary>
    /// The main game's D for this player: a fixed mode's D, or Auto's last laid level (read from its save, never written).
    /// The curve level maps it onto its EASY..ULTRA rows.
    /// </summary>
    static float DifficultyD()
    {
        DifficultyMode312 mode = DifficultySettings312.Mode;
        if (mode != DifficultyMode312.Auto) return DifficultySettings312.FixedLevel(mode);
        AutoSave312 s = AutoSave312.Load();
        float d = s.lastApplied >= 0f ? s.lastApplied : (s.placed && s.placedAt >= 0f ? s.placedAt : 5f);
        return Mathf.Clamp(d, 0f, 10f);
    }

    /// <summary>
    /// The equipped character for the curve runner, as SkinApplier dresses the game's runner: the prefab as built (sized for
    /// a 1-unit cube, its origin at the cube's centre) WITH its scripts - blink, eye, hair, necks, props all play - and the
    /// skin's aura. They find no CubeRailRunner there and read the run from CurveRunStandIn instead (speed, landings, the next
    /// turn). Everything sits in a plain wrapper the curve runner sizes and places (CurveRunner.Wear), so a character's own
    /// root keeps the pose its scripts move. A plain cube skin = its mesh + material on a unit cube. Scene-character skins
    /// (the scene's own Totem) give null: the curve's built-in Totem stays.
    /// </summary>
    static GameObject SpawnRunner(string id)
    {
        CubeSkin sk = Skin(id);
        if (sk == null || sk.sceneCharacter) return null;
        if (sk.characterPrefab == null && sk.mesh == null && sk.material == null) return null;
        // asleep until CurveRunner.Wear has given it the run stand-in and its place: the character's scripts wake up once,
        // already on the runner (their Awake / Start look for the stand-in)
        var wrapper = new GameObject("Worn_" + id);
        wrapper.SetActive(false);
        GameObject body;
        if (sk.characterPrefab != null)
        {
            body = Object.Instantiate(sk.characterPrefab, wrapper.transform, false);
            body.name = sk.characterPrefab.name;
        }
        else
        {
            body = new GameObject("Cube_" + id, typeof(MeshFilter), typeof(MeshRenderer));
            body.transform.SetParent(wrapper.transform, false);
            body.GetComponent<MeshFilter>().sharedMesh = sk.mesh != null ? sk.mesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (sk.material != null) body.GetComponent<MeshRenderer>().sharedMaterial = sk.material;
        }
        // the skin's following particles (auras), as SkinApplier puts them on the runner; a Totem-hair skin's hair is for the
        // game's own Totem and removes itself here
        if (sk.attachedParticles != null) Object.Instantiate(sk.attachedParticles, wrapper.transform, false);
        // the curve runner draws its own ribbon trail
        foreach (TrailRenderer t in wrapper.GetComponentsInChildren<TrailRenderer>(true)) t.enabled = false;
        return wrapper;
    }

    /// <summary>
    /// A display copy of a shop character for the cage + the lap, alive as in the shop (its scripts on, no runner: blink,
    /// eye on the camera, breathing, hair, necks), standing with its feet at the wrapper's origin, about one cube wide (the
    /// runner's size), facing +z. The fit is on a holder between the wrapper and the character, so the character's own root
    /// keeps the pose its scripts move.
    /// </summary>
    static GameObject SpawnCharacter(string id)
    {
        CubeSkin sk = Skin(id);
        if (sk == null) return null;
        var wrapper = new GameObject("Friend_" + id);
        var fit = new GameObject("Fit").transform;
        fit.SetParent(wrapper.transform, false);
        GameObject body;
        if (sk.characterPrefab != null)
        {
            body = Object.Instantiate(sk.characterPrefab, fit, false);
            body.name = sk.characterPrefab.name;
        }
        else
        {
            body = new GameObject("Cube", typeof(MeshFilter), typeof(MeshRenderer));
            body.transform.SetParent(fit, false);
            body.GetComponent<MeshFilter>().sharedMesh = sk.mesh != null ? sk.mesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (sk.material != null) body.GetComponent<MeshRenderer>().sharedMaterial = sk.material;
        }
        // feet on the origin, centred, one cube across (measured with the wrapper at the origin, holder unscaled)
        Renderer[] rs = body.GetComponentsInChildren<Renderer>(true);
        if (rs.Length > 0)
        {
            Bounds b = new Bounds(rs[0].bounds.center, Vector3.zero);
            foreach (Renderer r in rs) if (!(r is ParticleSystemRenderer) && !(r is TrailRenderer)) b.Encapsulate(r.bounds);
            float across = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
            float k = 1f / across;
            fit.localScale = Vector3.one * k;
            fit.localPosition = new Vector3(-b.center.x * k, -b.min.y * k, -b.center.z * k);
        }
        foreach (TrailRenderer t in wrapper.GetComponentsInChildren<TrailRenderer>(true)) t.enabled = false;
        return wrapper;
    }
}
