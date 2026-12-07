# Remote Config - change the live game without an app update

Added 2026-12-05. Firebase project **bloop-ca080**, GA4 property **567046339**.

Players' games check Firebase for new values when they launch. A value you publish is used on the player's **next launch**.
It never changes during a run. With nothing set, every player gets the game exactly as built.

## Three ways to change something

1. **Ask Claude** ("make level 1 easier", "test fewer forks on half the new players", "how is the lvl1 test going?").
   Claude uses the `remote-config` skill, which runs `rc.mjs` below. It checks the value against the safe range, gets Firebase
   to validate the change, publishes it and keeps a before/after copy.
2. **Run the tool yourself**:
   ```
   node RemoteConfig/rc.mjs keys                 what can change (built-in value, safe range, what it does)
   node RemoteConfig/rc.mjs status               what is live now
   node RemoteConfig/rc.mjs set diff_firstLevelSpeedRise315 0.25 --note "level 1 easier"
   node RemoteConfig/rc.mjs reset diff_firstLevelSpeedRise315
   node RemoteConfig/rc.mjs ab start lvl1 diff_firstLevelSpeedRise315=0.15 auto_stuckFrom=1 --new-users
   node RemoteConfig/rc.mjs ab report lvl1
   node RemoteConfig/rc.mjs ab end lvl1 --keep B
   node RemoteConfig/rc.mjs history / rollback <version>
   ```
   Add `--dry` to any change to see it and have Firebase check it without publishing.
3. **Firebase console**: console.firebase.google.com > bloop-ca080 > **Remote Config**. The parameters are in groups
   (Difficulty, Auto learning, Modes, Forks, Ads, A/B tests). Click one, change "Default value", **Save**, then
   **Publish changes** (top right). Use only keys from `catalog.json` and stay inside their ranges. The game ignores
   unknown keys and clamps values. Don't edit `ab_*` or the conditions named `ab_*` by hand: use `ab end`.
   Firebase's own **A/B Testing** page (Engage > A/B Testing > Create experiment > Remote Config) also works with these
   keys. Its results show on that page, not in `ab report`.

## What can change (catalog.json)

| Prefix | What | Read by |
|---|---|---|
| `diff_` | level 1 after the tutorial (speed rise, reaction time, leg time, hazards, length) + the ease limits | the difficulty profile on the 3.15 generator, applied at scene load |
| `auto_` | how Auto learns each player: start level, target run length, stuck relief, heat, breathers | `Difficulty312.tuning`, in its Awake |
| `mode_` | D of Easy / Medium / Hard / Ultra | `DifficultySettings312.FixedLevel` |
| `fork_` | 3.15 forks on/off, chance, per level, spacing | the path generator, before it lays the path |
| `ads_` | interstitial pacing, app-open switch (built-in OFF) | `AdsConfig` |

`diff_` and `auto_` also take any other public number/bool field of those classes (`--force`). You **cannot** add new
levels, art, characters, music or code, or reorder levels. Those still need an app update.

## A/B tests

`ab start <name>` adds two Remote Config conditions (random split `percent('ab_<name>')`, optionally new installs only)
and a label key `ab_<name>` = A / B. The game sends the label to Analytics as the user property **ab** (e.g. `lvl1=B`)
and in the `remote_config` event. `ab report` reads GA4 by that property: players, new players (started the tutorial),
day 1/3/7 returns, minutes and sessions per player, runs, new levels cleared, tutorial finished, rage quits, plus a
day-1 significance check. GA4 runs about 1 day behind. Allow ~200 new players per group before calling a winner.
Run one test at a time when you can (the label holds 36 characters). Every report ends with a **level funnel** per
group (players, first clears and quits after a death at each level, with the world played there).

### Start-level A/B ("start", built into the app - no `ab start` needed)

3.15 builds split NEW installs on their first launch: **A** starts at level 1 (Start), **B** skips level 1's world and
starts in Crimson (real level 2's world), 18 levels. Difficulty stays by position: B's level N is exactly as hard as
A's level N (same lessons, speed, reaction time, level 1's safety rules). Groups are sticky; players who had played
before the build are not in it. Code: `Assets/StartLevelAB/StartLevelAB.cs`; editor menu Tools > Start Level A-B
(force a group, self-test).
- **2026-12-07: three groups, a third each.** **C** starts in Overgrown Ruins (real level 3), then Verdant Spires,
  Storybook Keep, **Crimson** (moved, not dropped), Blossom Vale ... (18 levels, Start skipped, difficulty by position).
- Shares of new players: `set start_bShare <0-100>` (B, built in 33) and `set start_cShare <0-100>` (C, built in 33);
  A gets the rest (34). 0 + 0 = new players all start at level 1 again.
- Results: `ab report start --since <date the build went live>` (labels `start=A` / `start=B` / `start=C`; B and C are
  each compared with A on day-1 return).
- Where players are + how long each level took + average vs top 10% / 1% players: `players [--since YYYY-MM-DD]
  [--ab start] [--days 7] [--testers]` (testers and debug builds left out by default; GA4 has no per-player rows).
- Per level / world for everyone: `levels [--since YYYY-MM-DD] [--ab start]`. Needs the GA4 event dimensions
  "level" and "world" (registered by `ga4-setup` 2026-12-05; data counts from then on).

## Testing in the editor (no Firebase)

`node RemoteConfig/rc.mjs local set diff_firstLevelSpeedRise315 0.2 ab_lvl1 B`, then press Play (3.15 scene). The console shows
`[RemoteConfig] ...` lines for each changed field. Asset values are put back when play stops.
`local clear` turns it off. Development builds on a phone read `remote_override.json` in persistentDataPath.
Remove Ads sheet > DEBUG > ANALYTICS shows a "remote config" line (source, values, ab group, rev).

## What the user needs to do (once)

1. **Service account key** (for rc.mjs): Firebase console > Project settings (gear) > **Service accounts** >
   **Generate new private key**. Put the downloaded .json in `RemoteConfig/secrets/`. It is git-ignored and never goes
   in Assets. It can change Firebase, so don't share it.
2. **Google Cloud APIs** (console.cloud.google.com, project bloop-ca080 > APIs & Services > Enable): *Firebase Remote
   Config API* (usually already on), *Google Analytics Data API* (for `ab report`), *Google Analytics Admin API* (only for
   `ga4-setup`).
3. **GA4 access for reports**: Firebase console > Analytics > (GA4) Admin > Property access management > + > the
   service account e-mail (`node RemoteConfig/rc.mjs auth` prints it) as **Viewer**, or **Editor** to let `ga4-setup`
   register the `ab` dimension. Without Editor, register it by hand: Admin > Custom definitions > Create custom
   dimension: name "AB test group", scope **User**, user property **ab**. Register it **before** the first test. GA4
   only counts data from then on.
4. **Firebase Unity SDK** (go-live, together with Analytics): from firebase.google.com/download/unity import
   **FirebaseAnalytics.unitypackage + FirebaseRemoteConfig.unitypackage** (same version, no Crashlytics). Then in Player
   Settings > Scripting Define Symbols (iOS + Android) add `FIREBASE_SDK;FIREBASE_REMOTE_CONFIG`. Android: External
   Dependency Manager > Android Resolver > Force Resolve. See GO_LIVE_CHECKLIST.txt section 4.

`rc.mjs auth` checks steps 1-3 in one go.

## Files

- `Assets/RemoteConfig/Scripts/RemoteTuning.cs`: front door, cache (`persistentDataPath/remote_config.json`), apply + lock.
- `Assets/RemoteConfig/Scripts/FirebaseRemoteTuningBackend.cs`: Firebase fetch (`#if FIREBASE_REMOTE_CONFIG`).
- `Assets/Analytics/Scripts/FirebaseBoot.cs`: one Firebase dependency check shared with Analytics.
- Hooks: `Difficulty312.Awake` (one line), `DifficultySettings312.FixedLevel`, `AdsConfig` (pacing values are properties now).
- `RemoteConfig/rc.mjs` (tool), `catalog.json` (keys), `secrets/` (key, git-ignored), `history/` (before/after copies,
  git-ignored), `local_override.json` (editor test values, git-ignored).
