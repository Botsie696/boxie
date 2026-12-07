---
name: remote-config
description: Change Bloop's live game without an app update through Firebase Remote Config (project bloop-ca080) and run / read A/B tests - difficulty (level 1 ease, Auto learning, stuck relief, Easy/Medium/Hard/Ultra D), 3.15 forks, ad pacing. Use when the user says "make level 1 easier/harder for players", "change X remotely / without an update", "A/B test ...", "test X on half the players", "how is the test going", "who is winning", "end the test", "roll back the config", "what's live in remote config", or asks what can be tweaked remotely.
---

# Remote Config (Bloop)

Tool: `node RemoteConfig/rc.mjs` (project root; Node 18+, no packages). Read `RemoteConfig/README.md` for the full picture.
Keys + built-in values + safe ranges: `RemoteConfig/catalog.json` (`rc.mjs keys [word]`). Game side:
`Assets/RemoteConfig/Scripts/RemoteTuning.cs`.

## Before anything
- `node RemoteConfig/rc.mjs auth` - no key in `RemoteConfig/secrets/` = stop and tell the user step 1 of README
  "What the user needs to do". GA4 not reachable = changes still work, only `ab report` doesn't.
- Remote Config only reaches players once the live build has the Firebase SDK + `FIREBASE_REMOTE_CONFIG` define
  (GO_LIVE_CHECKLIST.txt section 4). Before that, publishing works but no phone reads it: say so.
- `status` first, so you change what is actually live (another person may have used the console).

## Turning a request into a change
- Map plain words to keys with `keys <word>`: "level 1 easier" -> `diff_firstLevelSpeedRise315` down and/or
  `diff_firstLevelTHumanAdd315` up, `diff_firstLevelBudget315` down; "players stuck at walls" -> `auto_stuck*`;
  "Easy too hard" -> `mode_easyD` down; "fewer forks" -> `fork_chance` / `fork_maxPerLevel`; "fewer ads" -> `ads_interstitial*`.
  Auto in 3.15 learns per level attempt (`auto_attempts315`): "Auto too hard / easy" -> `auto_targetEarly315` (levels 1-3),
  `auto_targetMid315` (4-9), `auto_targetLate315` (10+) up = easier (share of tries cleared, ~0.05 a step); "Auto reacts
  too slowly / jumpy" -> `auto_step315`. The run-seconds keys (`auto_targetLow/High`, `auto_centreSeconds`, `auto_quickDeath*`,
  `auto_easeBias`, `auto_maxHarden/Ease`) do nothing while `auto_attempts315` is on.
- Move one step, not to the edge of the range. Say the old -> new value and what players will feel.
- A clear request ("set X to Y", "make level 1 easier") is the go-ahead: run with `--dry` first, show the diff, then
  publish with `--note "<the user's words>"`. A vague or large request (several areas, anything outside the
  catalog, `--force`): propose the exact keys/values and wait for a yes.
- App-open ads are ON in the code since 2026-12-05 (user asked for every AdMob format incl. the launch pop-up);
  `ads_appOpenEnabled false` is the quick remote kill switch. All 3.15 placements have an `ads_*On` switch (keys ads).
- Every publish prints the version and the undo command. Report both. Players get it on their **next launch**.

## A/B tests
- `ab start <name> key=value ... [--split 50] [--new-users]`: B gets the values, A keeps what is live. Use
  `--new-users` for anything about level 1 / the tutorial / early retention (old players already passed it).
  Name: short lowercase (`lvl1`, `forks`, `stuck`, `ads`). One test at a time when possible.
- The first test ever: run `ga4-setup` first (registers the `ab` user dimension; if it fails, give the user the manual
  steps it prints). GA4 only counts `ab` from then on.
- `ab report <name>`: give the numbers in plain words. Day-1 return is the main one, then minutes / player and new levels
  cleared. Under ~200 new players per group, or z < 1.96 = "too early, no winner yet". GA4 is ~1 day behind.
- `ab end <name> --keep B` (winner B becomes everyone's value) or `--keep A` (back to before). Ask which to keep
  unless the user said.
- **Start-level A/B/C ("start") is built into the app** (Assets/StartLevelAB, since 2026-12-05; 3 groups since 12-07):
  3.15 new installs, A = level 1 (Start) first, B = Crimson's world first, C = Overgrown Ruins first with Crimson moved to
  right after Storybook Keep (B and C skip Start's world; difficulty by position). Never `ab start start` (rc.mjs refuses).
  Shares: `set start_bShare N` (B, built in 33) and `set start_cShare N` (C, built in 33); A gets the rest (34). Results
  (B and C each vs A): `ab report start --since <live date>`; per
  level/world: `levels --ab start`. "Where are players / how long per level / top vs average players" = `players
  [--since <live date>] [--ab start]` (median + top 10% / 1%; no per-player names - that needs the BigQuery export). "Which level retains better" = the level funnel + `levels`.

## Undo / history
`history`, `rollback <version>` (restores that version as a new one). The before/after copy of every publish is in
`RemoteConfig/history/`.

## Never
- Never put the service account key in Assets, git, chat output or a request anywhere but Google's token endpoint.
- Never hand-edit `ab_*` keys/conditions in the template: use `ab start/end`.
- Don't claim a change is in players' hands until the go-live build with the SDK is out.

## Adding a new remote key (needs an app update for the build to read it)
Read it with `RemoteTuning.Float/Int/Bool("<prefix>_<name>", builtIn, min, max)` where it is used (or, for a public field of
the difficulty profile / AutoTuning312 / generator fork* fields, nothing to code: `diff_` / `auto_` / `fork_`), add the
key to `RemoteConfig/catalog.json` with builtIn/min/max/what, then run the check: every catalog key must exist in code.
