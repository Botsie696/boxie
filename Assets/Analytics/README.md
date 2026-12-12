# Analytics, crashes and soft-launch tracking (Bloop)

Firebase Analytics + Crashlytics, wired through one front door (`Telemetry`). **Mode: DEBUG**: events are printed to the
Unity console and written to `telemetry_log.jsonl` on the device (editor / Development builds only). Nothing is sent
until the Firebase files arrive and the switch is flipped. You can watch it live in a Development build:
**Journey menu > NO ADS > DEBUG > ANALYTICS (FIREBASE LOG)**.

| File (`Assets/Analytics/Scripts`) | What |
|---|---|
| `TelemetryConfig.cs` | switches (`UseDebugAnalytics`), session timeout, milestone lists, rage-quit / quick-restart / low-fps thresholds |
| `Telemetry.cs` | `Telemetry.Event / SetUserProperty / SetCrashKey / Breadcrumb / SetConsent`, the debug backend (console + file) |
| `FirebaseTelemetryBackend.cs` | Firebase Analytics + Crashlytics, `#if FIREBASE_SDK`, queues calls until Firebase is ready |
| `TelemetryStats.cs` | per-install numbers (`telemetry_stats.json`): install date, hours, sessions, days, streak, runs, deaths... survives RESET GAME |
| `TelemetrySession.cs` | launch, sessions, playtime, retention days, streaks, screens, errors, low memory |
| `TelemetryGameHooks.cs` | runs, levels, deaths, economy, skins, challenges, tutorial, shop, FTUE funnel - listens to the game, edits none of it |
| `TelemetryDebugPanel.cs` | the in-game DEBUG viewer |
| `../Editor/IosInfoPlistPostBuild.cs` | every iOS export: `ITSAppUsesNonExemptEncryption = NO`, Firebase auto screen reporting off |

Monetization events come from `Assets/Monetization` (Ads, Remove Ads sheet, AdMob consent). The only game file touched is
`ShopController.cs` (a read-only `IsOpen`).

## What I need from you

1. A Firebase project (console.firebase.google.com), Analytics on (link a Google Analytics account).
2. In it: an **iOS app** with bundle id `com.botsie.boxicle` and an **Android app** with package `com.botsie.boxicle` (lowercase since 2026-12-08, the Play Console app id; the old `com.Botsie.Boxicle` Firebase app stays but is unused)
   (as in Player Settings now; change them first if the store ids will differ).
3. The two config files: **GoogleService-Info.plist** (iOS) - received 2026-12-02 - and **google-services.json** (Android) - received 2026-12-04.
Analytics linked 2026-12-04: GA4 property 567046339 (2 app streams).
4. Crashlytics enabled in the console (Release & Monitor > Crashlytics > Enable).
5. Later, for ad revenue in the same dashboards: link AdMob to the Firebase project (AdMob > Settings > Linked services).

## Go live (only when you say so)

1. Config files live in `Assets/ServiceKeys/Firebase/iOS/GoogleService-Info.plist` (in, project `bloop-ca080`) and
   `Assets/ServiceKeys/Firebase/Android/google-services.json` (in since 2026-12-04). `Assets/ServiceKeys/README.md` maps every key.
2. Import the Firebase Unity SDK: `FirebaseAnalytics.unitypackage` + `FirebaseRemoteConfig.unitypackage` (same version,
   from firebase.google.com/download/unity; Crashlytics SKIPPED by the user 2026-12-04 - its calls only compile with the
   `FIREBASE_CRASHLYTICS` define). Android: Assets > External Dependency Manager > Android Resolver > Force Resolve.
3. Player Settings > Scripting Define Symbols, **iOS and Android**: add `FIREBASE_SDK;FIREBASE_REMOTE_CONFIG`
   (Remote Config: RemoteConfig/README.md at the project root).
4. `TelemetryConfig.UseDebugAnalytics = false`.
5. Build to a phone, open it, then check **Firebase > DebugView**:
   - iOS: Xcode > Product > Scheme > Edit Scheme > Run > Arguments: add `-FIRDebugEnabled`
   - Android: `adb shell setprop debug.firebase.analytics.app com.botsie.boxicle`
6. Crashlytics: force one test crash in a Development build, reopen the app, see it in the console (takes a few minutes).
7. GA4 > Admin > Custom definitions: register the parameters below (otherwise they are only in DebugView / BigQuery).
8. Optional but strongly advised for soft launch: Firebase > Project settings > Integrations > **BigQuery** (raw events,
   every parameter, SQL for session length / death maps).

## Soft-launch dashboard: what to look at

| Question | Where | Healthy casual runner (rough) |
|---|---|---|
| Do players come back? | Firebase Retention (cohorts) / `retention_d1`, `retention_d7`, `retention_d30` counts vs installs | D1 35-45%, D7 12-20%, D30 4-8% |
| How long do they play? | `session_finish.duration_s` (take MAX per `session_number`), Firebase engagement time | 6-12 min per session, 2-4 sessions a day |
| Where are players, how long did each level take, average vs top players? | `node RemoteConfig/rc.mjs players --since <live date> [--ab start]` (first clears + `minutes_bucket`, `playtime_milestone`, user props `highest_level` / `playtime_bucket`) | - |
| How many hours in total? | user property `playtime_bucket`, `playtime_milestone` (5 min ... 100 h) | - |
| Habit / "addiction" | `day_return`, `streak_reached`, `run_start.quick_restart` share, `run_in_session`, `session_milestone` | quick restarts > 60% of runs |
| Where do new players drop? | Explore > Funnel: `ftue_01` ... `ftue_12` | ftue_04 (first run) > 90% of installs |
| Is a level too hard? | `level_first_clear.attempts` / `deaths_on_level` by level; `run_end` level + `leg_index` (death map) | smooth rise, no wall |
| How far do players get in level 1 / 2, how many tries to clear, at what difficulty? | Explore > Funnel: `level_progress` (level 1, pct 10 > 25 > 50 > 75 > 90) > `level_first_clear` (level 1), same for level 2; deaths: `level_end` success 0 by `pct_bucket` + `difficulty`; tries: `level_first_clear.attempts` / `level_minutes` by `difficulty` | most of level 1 within 3 tries |
| Frustration / churn risk | `quit_after_death` per death, `death_streak`, `quit_mid_run` | quit_after_death < 10% of deaths |
| Economy | `earn_virtual_currency` vs `spend_virtual_currency`, `skin_unlock` (minutes played at first buy) | first skin within the first 1-2 sessions |
| Money | `ad_rewarded`, `ad_interstitial`, `remove_ads_*`, Firebase `in_app_purchase` (automatic on real stores), AdMob link (`ad_impression`) | - |
| Stability | Crashlytics crash-free users, `client_error`, `low_memory`, `perf_low_fps` (device / GPU) | crash-free > 99.5% |

Filter testers out: user properties `build = release` and `tester = no`.

## Events

Every name and parameter follows Firebase rules (lowercase, <= 40 chars, <= 25 params, strings <= 100 chars).
Booleans are sent as numbers 1 / 0 so they can be summed. Firebase adds its own automatically: `first_open`,
`session_start`, `user_engagement` (engagement time), `app_update`, `os_update`, `app_remove` (Android), `in_app_purchase`,
`ad_impression` (once AdMob is linked), device, country, app version.

**Lifecycle / retention** (TelemetrySession)

| Event | When | Parameters |
|---|---|---|
| `app_launch` | every cold start | launch_count, first_launch, days_since_install, version, build, platform, startup_s, memory_mb, lang |
| `session_begin` | cold start, or back after >= 5 min away | session_number, reason, days_since_install, hours_since_last, days_played, streak, minutes_played |
| `session_finish` | every trip to the background / quit | session_number, reason, duration_s, pause_index, runs, deaths, levels_cleared, coins, best_score, today_minutes, total_minutes, screen |
| `day_return` | first session of each new local day after install day | day, days_played, streak, minutes_played, highest_level |
| `retention_d1/d2/d3/d7/d14/d30/d60/d90` | came back on exactly that day (once) | days_played, minutes_played, runs, highest_level |
| `streak_reached` | 2, 3, 5, 7, 14, 30 days in a row | days, day |
| `playtime_milestone` | total play passes 5, 15, 30, 60, 120, 300, 600, 1200, 3000, 6000 min | minutes, hours, days_since_install, sessions, runs, highest_level |
| `session_milestone` | 2nd, 3rd, 5th, 10th, 20th, 50th, 100th... session | sessions, days_since_install |
| `screen_view` | scene load (menu / game / game_314) and the shop | screen_name, screen_class |
| `client_error` | exception / Debug.LogError (first 5 per session) | type, message, where, screen, session_s |
| `low_memory` | OS memory warning (max 3 per session) | screen, level, session_s, device_memory_mb, used_mb |

**First-time user funnel** (once per install, each with minutes_played, days_since_install, session_number)

`ftue_01_first_launch` > `ftue_02_tutorial_begin` > `ftue_03_tutorial_complete` > `ftue_04_first_run` >
`ftue_05_first_death` > `ftue_06_second_run` > `ftue_07_score_10` > `ftue_08_level_1_clear` > `ftue_09_first_shop_visit` >
`ftue_10_first_skin_buy` > `ftue_11_level_3_reached` > `ftue_12_level_5_reached`

**Gameplay** (TelemetryGameHooks)

| Event | When | Parameters |
|---|---|---|
| `run_start` | a run begins (tutorial excluded) | level, from_checkpoint, run_number, run_in_session, since_death_s, quick_restart, deaths_in_row, skin, difficulty, scene |
| `run_end` | death / restart / left the scene | reason, level, start_level, levels_cleared, score, legs, leg_index, seconds, coins, close_calls, rescues, corners, was_flying, new_best, deaths_in_row, deaths_on_level, run_number, fps_avg, hitches, skin, difficulty, difficulty_level, level_pct |
| `level_start` / `level_end` | each level in a run (Firebase standard) | level_name, level, attempt, difficulty, difficulty_level, stuck_relief, breather / success, seconds, score, run_seconds, attempt, difficulty, difficulty_level, stuck_relief; on a clear also auto_grade (DOMINANT / EASY / OK / STRUGGLE / REVIVED / none); on a death also level_pct, pct_bucket (`30-39`), best_pct, deaths_on_level. difficulty_level = the D that level attempt was played at (Difficulty312.PlayedLevelAt), stuck_relief = D it was eased by for repeated deaths there |
| `level_progress` | first time (per install) a run gets 10 / 25 / 50 / 75 / 90 % through level 1 or 2 (`TelemetryConfig.ProgressFunnelLevels`) | level, pct, attempt, deaths_on_level, level_minutes, minutes_played, difficulty, difficulty_level, skin |
| `level_first_clear` | a level cleared for the first time | level, attempts, deaths_on_level, seconds, minutes_played, minutes_bucket, days_since_install, skin, level_minutes (all attempts summed), best_pct_before, difficulty, difficulty_level |
| `level_up` | a new level unlocked on the map | level, character, minutes_played, days_since_install |
| `post_score` | new personal best | score, level, character |
| `runs_milestone` | 1, 5, 10, 25, 50, 100... runs | runs, minutes_played, days_since_install |
| `death_streak` | 5, 10, 20, 40 deaths without a clear | deaths, level, best_score, minutes_played |
| `quit_after_death` | app left <= 20 s after a death, no new run | level, score, seconds_after_death, deaths_in_row, deaths_on_level, best_score |
| `quit_mid_run` | app left during a run | level, run_seconds, score |
| `perf_low_fps` | a run averaged < 40 fps (once per session) | fps_avg, hitches, level, device, gpu, memory_mb |
| `tutorial_begin` / `tutorial_complete` / `tutorial_exit` | the tutorial | replay / seconds |
| `difficulty_change` | difficulty picked | mode, highest_level |
| `shop_close` | shop closed (open = `screen_view` shop) | seconds, bought, coins |

**Economy**

| Event | When | Parameters |
|---|---|---|
| `earn_virtual_currency` | wallet goes up (summed per burst) | virtual_currency_name (coins / diamonds), value, source (run / challenge / level_unlock / other), balance |
| `spend_virtual_currency` | wallet goes down | virtual_currency_name, value, item_name (skin_<id> / in_game / other), balance |
| `skin_unlock` | a character bought | skin, price, currency, coins_left, skins_owned, minutes_played, highest_level |
| `skin_equip` | a character worn | skin, previous |
| `challenge_complete` / `challenge_set_complete` | challenges | kind, tier, target, reward_coins, reward_diamonds, set, minutes_played |

**Monetization** (Assets/Monetization)

| Event | When | Parameters |
|---|---|---|
| `ad_rewarded` | rewarded ad asked for | placement, result (not_ready / earned / skipped), seconds, backend, watched_total |
| `ad_interstitial` | interstitial shown | placement, runs_finished, backend, shown_total |
| `ad_app_open` | app-open ad shown (cold start, after the splash; `AppOpenAds`) | placement (launch / debug), backend, launches, deaths |
| `ad_app_open_skipped` | this launch earned an app-open ad but it had not loaded in time | reason (not_loaded), backend |
| `remove_ads_view` / `remove_ads_tap` / `remove_ads_result` | the Remove Ads sheet | already_removed, price, runs_finished, screen / ok, result, minutes_played |
| `restore_purchases_tap` / `restore_purchases_result` | RESTORE PURCHASES | already_removed / ok, result |
| `consent_result` | UMP consent answered (real ads only) | can_request_ads, status, form_error |
| `remote_config` | Remote Config values locked for this session (game scene load; `RemoteTuning`) | source (built-in / cache / firebase [+ local]), values, ab, rev, fetch |

**User properties** (max 25 in Firebase): build, tester, install_date, install_week, first_version, days_played, streak,
playtime_bucket, sessions_bucket, runs_bucket, highest_level, payer, difficulty, tutorial_done, equipped_skin,
skins_owned, ads_removed, ab (Remote Config A/B group, e.g. `lvl1=B`, `none`; RemoteConfig/README.md).

**Crashlytics** custom keys on every crash: build, launches, session, scene, level, run_number, skin, playtime_min; every
event above is also a breadcrumb line (the last steps before the crash).

**Register in GA4 custom definitions** (event-scoped dimensions): level, reason, skin, difficulty, placement, result,
source, item_name, screen, kind, mode, pct_bucket. Metrics: score, seconds, coins, duration_s, attempts, deaths_on_level, fps_avg,
value, minutes_played, pct, level_pct, best_pct, best_pct_before, attempt, level_minutes, difficulty_level. User-scoped: all the user properties above.

## Permissions

| | iOS | Android |
|---|---|---|
| Analytics / Crashlytics | none (no prompt); no IDFA unless ads add AdSupport | INTERNET, ACCESS_NETWORK_STATE, WAKE_LOCK - merged by the Firebase SDK |
| Ads (when live) | App Tracking Transparency prompt (NSUserTrackingUsageDescription via Google Mobile Ads settings; UMP shows the explainer), SKAdNetwork ids | `com.google.android.gms.permission.AD_ID` (merged by the SDKs) - declare "Advertising ID: yes" in Play Console |
| Store forms | App Privacy label: Identifiers (device / install id), Usage data (product interaction; advertising data with ads), Diagnostics (crash, performance); tracking only once ads are live. Check each answer against Firebase's and Google Mobile Ads' own disclosure pages when filling it in | Data safety: App activity, App info & performance (crash logs, diagnostics), Device or other IDs |
| Export compliance | `ITSAppUsesNonExemptEncryption = NO` set on every export (IosInfoPlistPostBuild) | - |

No location, camera, contacts, microphone or notification permission is requested.

## Not built yet (worth it before / during soft launch)

- **Remote Config** (Firebase): tune difficulty, interstitial pacing and prices without an app update; A/B test them.
- **Local notifications** (`com.unity.mobile.notifications` is already installed): a "your streak / daily reward" ping on
  day 1 and 3 lifts D1 / D7. Needs the iOS notification permission prompt (and POST_NOTIFICATIONS on Android 13+).
- **In-app review prompt** after a good moment (first level 3 clear, a new best).
