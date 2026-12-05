using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// The one save file (Application.persistentDataPath/save.json). Loaded once, on first use. Every change marks it dirty
/// and SaveSystemHost writes it at the end of that frame (so several changes in one frame are one write), and on
/// OnApplicationPause(true) / OnApplicationQuit. Writes are atomic: the JSON goes to save.json.tmp, then replaces
/// save.json (the old one is kept as save.json.bak and read if the main file is ever missing or broken).
/// </summary>
public static class SaveSystem
{
    public const int CurrentVersion = 1;
    public const string DefaultSkin = "classic";
    const string FileName = "save.json";

    static SaveData data;
    static bool dirty;
    static string fileName = FileName;

    public static string FilePath => Path.Combine(Application.persistentDataPath, fileName);
    public static SaveData Data { get { EnsureLoaded(); return data; } }
    public static bool IsDirty => dirty;

    /// <summary>Raised after any change (wallet, unlock, skins, settings).</summary>
    public static event Action Changed;
    /// <summary>Raised right before the game is paused/quit, so runs can bank their coins first.</summary>
    public static event Action BeforeAppSuspend;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { data = null; dirty = false; fileName = FileName; Changed = null; BeforeAppSuspend = null; }

    public static void EnsureLoaded()
    {
        if (data != null) return;
        data = Load();
        if (Application.isPlaying) SaveSystemHost.Ensure();
    }

    static SaveData Load()
    {
        SaveData d = TryRead(FilePath) ?? TryRead(FilePath + ".bak");
        if (d == null) return new SaveData();
        Migrate(d);
        return d;
    }

    static SaveData TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            string json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json)) return null;
            return JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] could not read " + path + ": " + e.Message);
            return null;
        }
    }

    static void Migrate(SaveData d)
    {
        // v1 is the first version. Future versions convert old fields here, then bump d.version.
        if (d.snapshots == null) d.snapshots = new System.Collections.Generic.List<CheckpointSnapshot>();
        if (d.ownedSkins == null || d.ownedSkins.Count == 0) d.ownedSkins = new System.Collections.Generic.List<string> { DefaultSkin };
        if (!d.ownedSkins.Contains(DefaultSkin)) d.ownedSkins.Add(DefaultSkin);
        if (string.IsNullOrEmpty(d.equippedSkin) || (!d.ownedSkins.Contains(d.equippedSkin) && !AllSkinsOpenDebug)) d.equippedSkin = DefaultSkin;
        if (d.settings == null) d.settings = new SaveSettings();
        if (d.challenges == null) d.challenges = new ChallengeSave();
        d.highestCheckpointUnlocked = Mathf.Max(1, d.highestCheckpointUnlocked);
        d.version = CurrentVersion;
    }

    /// <summary>Something changed: it is written at the end of this frame (or now, outside play mode).</summary>
    public static void MarkDirty()
    {
        dirty = true;
        Changed?.Invoke();
        if (!Application.isPlaying) Flush();
    }

    /// <summary>Writes the file if anything changed since the last write.</summary>
    public static void Flush()
    {
        if (!dirty || data == null) return;
        dirty = false;
        Write(data);
    }

    /// <summary>The app is being paused or quit (SaveSystemHost; tests may call it): runs bank, then the file is written.</summary>
    public static void NotifySuspend()
    {
        try { BeforeAppSuspend?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
        Flush();
    }

    /// <summary>
    /// The end-of-frame write (SaveSystemHost): the JSON is made here, on the main thread (a consistent snapshot), and the
    /// disk work - write, fsync, atomic replace - runs on a worker thread, so a frame with a change (a level's door:
    /// unlock + checkpoint snapshot) does not stall on storage. Pause / quit / explicit Flush() still write synchronously.
    /// </summary>
    public static void FlushInBackground()
    {
        if (!dirty || data == null) return;
        dirty = false;
        byte[] bytes;
        string path;
        long seq;
        try
        {
            bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
            path = FilePath;
            seq = ++writeSeq;
        }
        catch (Exception e) { dirty = true; Debug.LogError("[SaveSystem] write failed: " + e.Message); return; }
        lock (queueLock)
        {
            queuedBytes = bytes; queuedPath = path; queuedSeq = seq;   // newest wins: an older queued one is never written
            if (workerRunning) return;
            workerRunning = true;
        }
        System.Threading.ThreadPool.QueueUserWorkItem(_ => WorkerLoop());
    }

    static readonly object queueLock = new object(), ioLock = new object();
    static byte[] queuedBytes;
    static string queuedPath;
    static long queuedSeq, writeSeq, writtenSeq;
    static bool workerRunning;

    static void WorkerLoop()
    {
        while (true)
        {
            byte[] b; string p; long s;
            lock (queueLock)
            {
                if (queuedBytes == null) { workerRunning = false; return; }
                b = queuedBytes; p = queuedPath; s = queuedSeq;
                queuedBytes = null;
            }
            WriteBytes(p, b, s);
        }
    }

    static void Write(SaveData d)
    {
        byte[] bytes;
        long seq;
        try
        {
            bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(d, true));
            seq = ++writeSeq;
        }
        catch (Exception e) { dirty = true; Debug.LogError("[SaveSystem] write failed: " + e.Message); return; }
        lock (queueLock) queuedBytes = null;   // this one is newer than anything still queued
        WriteBytes(FilePath, bytes, seq);       // waits for a background write in flight, then writes
    }

    static void WriteBytes(string path, byte[] bytes, long seq)
    {
        lock (ioLock)
        {
            if (seq <= writtenSeq) return;   // a newer snapshot is already on disk
            writtenSeq = seq;
            WriteFile(path, bytes);
        }
    }

    static void WriteFile(string path, byte[] bytes)
    {
        string tmp = path + ".tmp", bak = path + ".bak";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, bak); }
                catch (Exception)
                {
                    // Some file systems have no atomic replace: keep a backup copy, then swap.
                    File.Copy(path, bak, true);
                    File.Delete(path);
                    File.Move(tmp, path);
                }
            }
            else File.Move(tmp, path);
        }
        catch (Exception e)
        {
            dirty = true;   // try again next time
            Debug.LogError("[SaveSystem] write failed: " + e.Message);
        }
    }

    // ------------------------------------------------------------------ wallet

    public static int Coins => Data.coins;

    public static void AddCoins(int amount)
    {
        if (amount <= 0) return;
        Data.coins += amount;
        data.lifetimeCoins += amount;
        MarkDirty();
    }

    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Data.coins < amount) return false;
        data.coins -= amount;
        MarkDirty();
        return true;
    }

    public static int Diamonds => Data.diamonds;

    public static void AddDiamonds(int amount)
    {
        if (amount <= 0) return;
        Data.diamonds += amount;
        data.lifetimeDiamonds += amount;
        MarkDirty();
    }

    public static bool TrySpendDiamonds(int amount)
    {
        if (amount < 0 || Data.diamonds < amount) return false;
        data.diamonds -= amount;
        MarkDirty();
        return true;
    }

    // ------------------------------------------------------------------ checkpoints

    /// <summary>Coins paid for each newly unlocked level (RecordCheckpoint).</summary>
    public const int LevelUnlockReward = 5000;

    /// <summary>DEBUG "UNLOCK ALL" (difficulty pop-up, journey menu's ALL LEVELS): every level reads unlocked while on, and
    /// every character reads owned (AllSkinsOpenDebug). The real progress and purchases are never touched
    /// (RealHighestCheckpoint keeps counting) and are what show again when it is switched off.</summary>
    public static bool UnlockAllDebug
    {
        get => PlayerPrefs.GetInt(UnlockAllKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(UnlockAllKey, value ? 1 : 0);
            PlayerPrefs.Save();
            UnequipUnboughtSkin();
        }
    }
    const string UnlockAllKey = "Debug.UnlockAllLevels";
    const int AllLevels = 999;   // callers clamp to their checkpoint count

    public static int HighestCheckpoint => UnlockAllDebug ? AllLevels : Data.highestCheckpointUnlocked;
    public static int RealHighestCheckpoint => Data.highestCheckpointUnlocked;
    public static bool IsUnlocked(int checkpoint) => checkpoint <= HighestCheckpoint;

    public static CheckpointSnapshot GetSnapshot(int checkpoint)
    {
        var list = Data.snapshots;
        for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].checkpoint == checkpoint) return list[i];
        return null;
    }

    /// <summary>
    /// The runner came out of the portal that reaches this checkpoint: unlock it (flagging it for the menu's celebration
    /// when it is new) and keep the snapshot. A normal run's snapshot is the reference: it replaces a missing one or one
    /// recorded by a checkpoint-start run; a checkpoint-start run only fills a missing one.
    /// </summary>
    public static void RecordCheckpoint(int checkpoint, CheckpointSnapshot snap, int maxCheckpoint)
    {
        if (checkpoint < 2 || checkpoint > maxCheckpoint) return;
        SaveData d = Data;
        if (checkpoint > d.highestCheckpointUnlocked)
        {
            // LEVEL REWARD: coins for every newly unlocked level, banked here with the unlock itself so it can never be
            // lost (LevelUnlockedUI and the menu's unlock celebration show it). A debug UNLOCK ALL jump pays one level.
            int gained = UnlockAllDebug ? 1 : checkpoint - d.highestCheckpointUnlocked;
            d.coins += LevelUnlockReward * gained;
            d.highestCheckpointUnlocked = checkpoint;
            d.newlyUnlockedCheckpoint = Mathf.Max(d.newlyUnlockedCheckpoint, checkpoint);
        }
        if (snap != null)
        {
            CheckpointSnapshot old = GetSnapshot(checkpoint);
            if (old == null) d.snapshots.Add(snap);
            else if (old.fromCheckpointStart && !snap.fromCheckpointStart) d.snapshots[d.snapshots.IndexOf(old)] = snap;
        }
        MarkDirty();
    }

    /// <summary>The checkpoint the menu should celebrate (0 = none), cleared by the menu once played.</summary>
    public static int NewlyUnlocked => Data.newlyUnlockedCheckpoint;
    public static void ClearNewlyUnlocked()
    {
        if (Data.newlyUnlockedCheckpoint == 0) return;
        data.newlyUnlockedCheckpoint = 0;
        MarkDirty();
    }

    // ------------------------------------------------------------------ skins

    public static string EquippedSkin => Data.equippedSkin;
    public static bool Owns(string skinId) => AllSkinsOpenDebug || Data.ownedSkins.Contains(skinId);
    /// <summary>Bought (or the default) for real, ignoring the debug unlock.</summary>
    public static bool ReallyOwns(string skinId) => Data.ownedSkins.Contains(skinId);

    /// <summary>DEBUG "UNLOCK ALL CHARACTERS" (settings): every skin reads owned and can be equipped. Purchases are never
    /// written; switching it off puts the default back on when the equipped skin was never bought.</summary>
    public static bool UnlockAllSkinsDebug
    {
        get => PlayerPrefs.GetInt(UnlockSkinsKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(UnlockSkinsKey, value ? 1 : 0);
            PlayerPrefs.Save();
            UnequipUnboughtSkin();
        }
    }
    const string UnlockSkinsKey = "Debug.UnlockAllSkins";

    /// <summary>Either debug unlock is on (ALL SKINS, or UNLOCK ALL / ALL LEVELS, which opens the characters too).</summary>
    public static bool AllSkinsOpenDebug => UnlockAllSkinsDebug || UnlockAllDebug;

    // Both debug unlocks off: a skin that was only worn through them goes back to the default.
    static void UnequipUnboughtSkin()
    {
        if (AllSkinsOpenDebug) return;
        SaveData d = Data;
        if (d.ownedSkins.Contains(d.equippedSkin)) return;
        d.equippedSkin = DefaultSkin;
        MarkDirty();
    }

    public static void GrantSkin(string skinId)
    {
        if (string.IsNullOrEmpty(skinId) || ReallyOwns(skinId)) return;
        data.ownedSkins.Add(skinId);
        MarkDirty();
    }

    public static bool Equip(string skinId)
    {
        if (!Owns(skinId)) return false;
        if (data.equippedSkin == skinId) return true;
        data.equippedSkin = skinId;
        MarkDirty();
        return true;
    }

    // ------------------------------------------------------------------ dev

    /// <summary>Dev / tests: switch to another save file (the current one is written first). Null = the real save.</summary>
    public static void UseFile(string name)
    {
        Flush();
        fileName = string.IsNullOrEmpty(name) ? FileName : name;
        data = null;
        dirty = false;
    }

    /// <summary>Dev only: forget everything (the file is rewritten with defaults).</summary>
    public static void ResetAll()
    {
        data = new SaveData();
        MarkDirty();
        Flush();
    }

    /// <summary>
    /// Settings > RESET GAME: back to a first launch - coins, levels, characters, best scores, the tutorial and the
    /// first-encounter hints, and what the auto difficulty learned. The player's preferences stay (music, sound,
    /// haptics, controls, difficulty mode). The caller reloads the scene.
    /// </summary>
    public static void ResetGame()
    {
        SaveSettings keepSettings = Data.settings;
        ControlMode keepControls = ControlSettings.Mode;
        DifficultyMode312 keepDifficulty = DifficultySettings312.Mode;
        string keepAbForce = StartLevelAB.DebugForce;   // a forced start-level A/B group (debug) stays forced

        // PlayerPrefs hold the tutorial / hint flags, every best score (keys built from scene + level), death counts
        // and the debug unlock switches: all progress, so all of it goes; the two preferences are put back below.
        PlayerPrefs.DeleteAll();
        ControlSettings.Mode = keepControls;
        DifficultySettings312.Mode = keepDifficulty;
        PlayerPrefs.Save();
        StartLevelAB.AfterReset(keepAbForce);   // a new player again: the start-level group is rolled again
        AdaptiveEasing.Forget();

        // what the auto difficulty / skill profile learned about this player
        foreach (string f in new[] { "difficulty312.json", "skill311.json" })
        {
            try { string p = Path.Combine(Application.persistentDataPath, f); if (File.Exists(p)) File.Delete(p); }
            catch (Exception e) { Debug.LogWarning("[SaveSystem] reset could not delete " + f + ": " + e.Message); }
        }

        data = new SaveData { settings = keepSettings };
        MarkDirty();
        Flush();
    }
}
