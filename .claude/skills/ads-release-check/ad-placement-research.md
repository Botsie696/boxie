# Bloop - Ad placement research & plan (2026-12-02)

Status (2026-12-05): **WIRED IN 3.15 ONLY** with Google's TEST ad units (see §9 for exactly what is live and where).
3.12 / 3.13 / 3.14 scenes have no ad placements. Changes to placements: edit §9 and the code together.

User's goal (their words): "medium to lower side of disturbing players ... but still higher end to earn".
=> Strategy in one line: **rewarded-first, gentle interstitials, no banners in play, a long new-player grace period.**

---------------------------------------------------------------------------------------------------------------------
## 1. Why rewarded-first (the money math)

| Format | Typical eCPM (global, AdMob-ish, 2025) | Annoyance | Notes |
|---|---|---|---|
| Rewarded video (opt-in) | ~$8-18 (US/UK iOS can be $20-40) | lowest - player chooses it | Best eCPM AND players like it (Deloitte/AdMob 2025: players tolerate ads that give a reward) |
| Rewarded interstitial (AdMob format) | between rewarded and interstitial | low-medium | Intro screen with "No thanks" is REQUIRED by AdMob; always skippable |
| Interstitial (forced, full screen) | ~$2.5-5 | high | #1 churn driver when shown at a bad moment; only at natural breaks |
| App open ad | ~interstitial | medium-high | Google: never on the first app open, only on a loading screen |
| Banner | ~$0.10-1 | low per view but always there | Tiny money, accidental-click policy risk, eats screen in a runner |

Numbers are vendor ranges (Appodeal, Playwire, AppFollow), they disagree - treat as direction, not promises.
Key point: one rewarded view is worth ~3-5 interstitials and ~30-100 banner impressions, and it doesn't push players away.
So the revenue lever is **giving players many good reasons to WANT to watch** (revive, 2x coins, free boost, free coins),
and keeping forced interstitials few and well-timed.

Rough example (mixed iOS/Android, Tier-1-heavy): 1,000 DAU x 1.5 rewarded/day x $12 = $18/day; + 2.5 interstitials/day
x $4 = $10/day; banners would add ~$1-2/day. Rewarded carries the game.

---------------------------------------------------------------------------------------------------------------------
## 2. Hard rules (never break these)

1. **Never during a run.** Not mid-leg, not on corners, not while the runner moves. Only on screens where play has stopped.
2. **Never in the tutorial** (3.13 coach) and never before the player's first real run ends.
3. **Never at app launch / app exit** (AdMob policy: "unexpected launch interstitials" are a violation).
4. **No accidental clicks** (AdMob policy - account can be suspended): our death screen is "TAP TO RESTART" anywhere, so
   an interstitial must NOT appear under a finger that is already tapping. Show it on the restart tap, after a short
   input lock (~0.5-0.8 s after the death screen appears, which Retry312's count-up mostly gives us), and never put a
   banner or ad button where a restart tap lands.
5. **Rewarded always opt-in**: a clear button "▶ Watch ad" with what they get; if no ad is loaded, hide the button
   (don't show a button that fails). Give the reward only on the earned callback.
6. **Remove Ads ($1.99)** removes interstitials + banners + app-open. Rewarded stays (player chooses it) - say so on the
   purchase sheet ("Optional reward videos stay").
7. **Test ad units only** on our own devices (`AdsConfig.UseGoogleTestUnits`) - tapping real ads on our own phone =
   invalid traffic = ban risk.

---------------------------------------------------------------------------------------------------------------------
## 3. New-player grace period ("honeymoon")

What the user asked for: no ads at first install / first 2-3 games / first legs of a run.

| Player state | Interstitials | Rewarded offers | Banner / app-open |
|---|---|---|---|
| First session, first 3 finished runs | **none** | revive ad offer ok from run 2 (it helps them) | none |
| Until **4 runs AND 4 minutes** of total play | none | yes | none |
| Rest of day 0 (first install day) | gentle: 1 per 3 runs, >= 120 s apart | yes | none |
| Day 1+ (normal) | 1 per 2 runs, >= 90 s apart | yes | none (see §6) |
| Bought anything (any IAP) | none (or 1 per 5 runs if no Remove Ads - decide later) | yes | none |
| Remove Ads owned | none | yes | none |

"Run" = a run that lasted at least ~15-20 s. Instant deaths (fall at the first corner) still count towards the run
counter, but the TIME gate (90-120 s) keeps them from spamming ads on quick-restart players.
**Within a run**: nothing in the first legs - all ads live on stop-screens anyway, so this is automatic.

Current AdsConfig pacing (first after 3 runs, every 2 runs, >= 75 s, 45 s after a rewarded) is close; suggested changes:
- first interstitial after 4 runs AND 240 s total play time (add a play-time counter)
- day-0 spacing 120 s / 1 per 3 runs; then 90 s / 1 per 2 runs
- after a rewarded view: no interstitial for 90 s (rewarded "earns" a break - players notice and like it)
- hard cap ~6 interstitials per hour, ~20 per day
- skip the interstitial right after a big moment (new record, level unlocked, celebration) - show it on the NEXT break
  instead; ruining the best moment of a session costs more than one ad earns.

---------------------------------------------------------------------------------------------------------------------
## 4. Placement map for Bloop (what goes where)

Existing hooks in the game: `Revive312` (SECOND CHANCE with 75 diamonds, 1/run, ~1 death in 3), `EarlyBoostOffer`
(BOOST for coins / 2x COINS for diamonds at run start, 1 run in 4-5), the 3.12 death screen (`RunnerHUD.Retry312`:
count-up score, journey strip, unlock card), `ShopController` (skins, coins), journey menu (Remove Ads pill).

### Rewarded (the earners) - by priority
| # | Placement id | Where | Offer | Caps |
|---|---|---|---|---|
| R1 | `revive` | Revive312 second-chance ring | add "▶ FREE" next to the 75-diamond price (or show the ad option when they can't afford it - which also makes the offer appear more often) | 1 revive per run total (keep), ad revive max 1/run. Subway Surfers allows 2 |
| R2 | `double_coins` | death screen, after the coin count-up | "▶ x2 COINS" button | only if run coins >= ~20 and the 2x diamond doubler wasn't used this run; every run |
| R3 | `free_boost` | EarlyBoostOffer BOOST button | "▶ FREE" instead of the coin price, alternating with the coin price | 1 run in 4 (as now) |
| R4 | `shop_coins` | Shop | "▶ +N coins" / "+N diamonds" free button | 3-5 per day, 5-10 min cooldown, show a timer |
| R5 | `unlock_now` | death screen unlock card / journey map locked level | "▶ unlock now" or "▶ +50% progress" | 1-2 per day per level, never for the very next level before they've tried it a few times |
| R6 | `skin_trial` | Shop, premium hero/skin | "▶ try for 1 run" - also sells the skin (IAP/coins) | 1-2 per day |
| R7 | `daily_gift` | journey menu, once per day | gift box; "▶ x3" on the claim | 1 per day |

R1 + R2 are where runner games make most rewarded money (death = the moment the player wants something).

### "A popup they can close instantly with X" (the user's ask)
Two ways, both low-annoyance:
- **Our own offer popup** (rewarded, opt-in): small card "Watch a short ad for 30 coins?" [▶ WATCH] [X]. Shown at a
  break (menu return, after a run without a revive). Costs nothing if closed. Max ~1 per 3 runs, stop showing it for
  the session after 2 X's in a row.
- **AdMob Rewarded interstitial**: Google's format built for this - we must show an intro screen with a countdown
  ("Ad in 5... for 20 coins - NO THANKS"); if they don't tap NO it plays and they get the reward; ads are always
  skippable. Good replacement for SOME forced interstitials (e.g. every 2nd interstitial slot becomes a rewarded
  interstitial) - earns more than a plain interstitial and feels fairer.
Note: in a plain AdMob interstitial WE don't control when the X appears (video creatives can make you wait ~5 s).
To make interstitials gentler you can set the AdMob interstitial unit to **Display (image) ads only** - instant X,
but lower eCPM. Recommendation: start with display+video, A/B test display-only for day-0 players.

### Interstitial (forced) - one slot only
| # | Placement id | Where | Rule |
|---|---|---|---|
| I1 | `restart` | on TAP TO RESTART (between death screen and the new run) | pacing from §3; never under the tap (input lock) |
| I2 | `to_menu` | on MENU from the death screen | same pacing counter as I1 (one shared budget) |
Not on: level select, shop open/close, settings, pause, resume, revive, app start.
Order matters: show the death screen FIRST (score, coins, x2 offer), ad on leaving it - players hate an ad that hides
their score (and a case study saw +24% interstitial revenue just from fixing ad order in the flow).

### Banner - recommendation: **none at launch**
- Not during runs (full-screen runner, distracts, policy risk near tap areas).
- Not on the death screen (whole screen is a tap-to-restart area = accidental-click violation).
- Optional later test: small adaptive banner only inside the Shop/Settings screens. Expect only a few % of ad revenue.
Many top runners (Subway Surfers, Crossy Road) run without gameplay banners; banner-heavy is the Ketchapp/Voodoo
hyper-casual style, which is the "annoying" end the user wants to avoid.

### App open ad - **off at launch**, maybe test later
Google's own guidance: never on the first app start, only from a loading screen on cold start, only for users who open
the app often (more than once every 4 h), never right next to another ad. Our start goes straight to the journey menu,
so it would need a loading screen. Revisit when there's data.

---------------------------------------------------------------------------------------------------------------------
## 5. How other games do it

| Game / style | What they do | Annoyance |
|---|---|---|
| Subway Surfers | rewarded revive (up to 2/run), x2 coins after run, rewarded gifts; interstitials after runs | medium |
| Crossy Road | mostly opt-in "watch for coins" gifts on a timer + IAP; few forced ads. Reported early on: roughly half its revenue from ads, mostly optional videos | low |
| Voodoo / Ketchapp hyper-casual (Helix Jump, Stack...) | interstitial almost every death (time-capped ~30-60 s), always-on banner, rewarded "continue" | high |
| CrazyGames web rules | max 1 midgame ad every 3 min, no ad at game start | low-medium |
| Bloop target | Subway/Crossy style: rewarded at every death moment, interstitial 1 per 2 runs >= 90 s, no banner, 4-run/4-min honeymoon | medium-low |

---------------------------------------------------------------------------------------------------------------------
## 6. Remove Ads & IAP interplay

- Soft prompt "Tired of ads? Remove them for $1.99" right AFTER an interstitial closes, max once every 3 days, from
  the ~5th interstitial seen. Converts best when the pain was just felt.
- Remove Ads keeps rewarded - and remove-ads buyers often watch MORE rewarded (Crossy Road model).
- Any IAP buyer: think about turning interstitials off for them (payers are worth more than ads).
- Check revive/x2 ads don't kill diamond sales: if diamond purchases drop, keep the ad revive only for players who
  can't afford the diamond revive (one case study found a failed-level rewarded ad cannibalised IAP for some groups).

---------------------------------------------------------------------------------------------------------------------
## 7. Make the numbers tunable & measure

- Put pacing numbers (first-after runs/seconds, spacing, caps, which placements on) in **Firebase Remote Config** (or a
  JSON we download) so they can be tuned without an App Store update. AdsConfig consts are the fallback defaults.
- Log events per placement: `ad_offer_shown`, `ad_offer_accepted`, `ad_shown`, `ad_reward`, `ad_failed`, with placement id.
- Watch: D1/D7 retention, runs per session, session length, rewarded opt-in % per placement (healthy: 20-50%
  of offers on revive/x2), impressions per DAU, ARPDAU. If D1 drops after a pacing change, roll it back.
- A/B test one thing at a time: (a) interstitial every 2 vs 3 runs, (b) display-only vs video interstitials for day 0,
  (c) ad revive always shown vs only when they can't afford diamonds.
- Later revenue boost without more annoyance: **AdMob mediation** (add AppLovin, Unity Ads, Liftoff, Mintegral, Pangle
  as bidding networks inside AdMob) - more buyers per impression = higher eCPM, often +20-40% (vendor claims). Also make
  sure UMP consent and the iOS ATT prompt are set up: non-personalized ads pay much less.

---------------------------------------------------------------------------------------------------------------------
## 8. Suggested rollout phases (apply one at a time, when the user says)

1. **Phase 1 (launch)**: R1 revive ad, R2 x2 coins, I1/I2 interstitial with the §3 honeymoon + pacing, Remove Ads. No banner.
2. **Phase 2**: R3 free boost, R4 shop free coins, R7 daily gift, the Remove Ads soft prompt, analytics events.
3. **Phase 3**: rewarded interstitial in some interstitial slots, R5/R6, Remote Config tuning, mediation networks.
4. **Maybe**: shop-only banner test, app-open ad test for returning players.

Code mapping: `Ads.ShowRewarded("<placement id>", earned => ...)`, `Ads.RunFinished()` at game over,
`Ads.TryInterstitial("restart" | "to_menu", next)` before starting the next run / going to the menu. Pacing lives in
`Ads.cs` + `AdsConfig.cs` (add: play-time counter, day-0 rule, hourly/daily caps, payer rule, "skip after celebration").
Death screen edits go in RunnerHUD.Retry312.cs (another agent edits RunnerHUD - keep edits small).

---------------------------------------------------------------------------------------------------------------------
## 9. LIVE in 3.15 (built 2026-12-05, user: "go for it")

Everything is gated by `Scene315.Active` (game scene) / `Scene315.InBuild` (menu side) and runs on Google TEST units
(`AdsConfig.UseGoogleTestUnits = true`, also in Xcode builds) through the Google Mobile Ads plugin (v11.7.0, define
`GOOGLE_MOBILE_ADS`, iOS + Android). In the editor: fake TEST AD cards (DebugAdsBackend) unless
Tools > Ads > Editor: Use Google Plugin Placeholders. Every number below is a Remote Config key (`ads_*`).

| Placement | Where / when | Rules |
|---|---|---|
| **Revive (R1)** | Revive312 card "SECOND CHANCE?" | short of diamonds -> **REVIVE FREE** video only; enough diamonds -> ALWAYS both, SIDE BY SIDE in one row under the timer ring (user 12-05): green [play FREE / WATCH VIDEO] (OR disc) gold [gem 75 / USE DIAMONDS], "you have N" under the gold; no video loaded -> diamonds only. Ring pauses while the video plays; video closed early = back to the card (ring carries on, diamonds still there). Still the 3.15 40% rule + one revive per run |
| **x2 coins (R2)** | death screen, green button between journey strip and TAP TO RESTART (which drops 150 px while it shows) | after ~1.15 s and after any level-unlock celebration; run coins >= `ads_doubleCoinsMinCoins` (15); not when the diamond 2x COINS doubler ran; not in the tutorial. Paid straight to the wallet (never onto the run counter, so CharacterBonus does not pay on it); coins fly into the coin row and it counts up; button turns gold "COINS DOUBLED!" |
| **Shop free coins (R4)** | green + (video badge, red dot when ready) at the left of the shop's coin counter -> FREE COINS card | +`ads_shopCoinsAmount` (1,000) per video, `ads_shopCoinsPerDay` (5) per local day, `ads_shopCoinsCooldownMinutes` (5) apart; shows "N OF 5 LEFT TODAY" / countdown |
| **Video characters (R5)** | shop: soul_gloop 2, soul_fuzzo 2, soul_pip 3, pixel 3 videos (`AdsConfig.AdUnlockSkins`, `ads_adUnlockOn`) | tile "(video) 1/3" + green FREE flag; big button = green UNLOCK FREE with one pip per video; last video = the purchase reveal |
| **Daily x2 (R7)** | DailyHub315: after claiming, the claim button becomes DOUBLE TODAY'S REWARD (x2 tag) | once per day, doubles that day's coins + diamonds (`ads_dailyDoubleOn`) |
| **Interstitial (I1)** | TAP TO RESTART only (AdsRun315 via RunnerHUD.tapBlocker) - never MENU, never in a run | tutorial done + >= 5 counted runs (>= 8 s each) + >= 5 min played; every 3 runs (day 0: every 4), >= 120 s apart (day 0: 180 s), >= 120 s after any rewarded, max 6 / hour, 20 / day; skipped on a death that unlocked a level |
| **Remove Ads prompt** | right after an interstitial closes | from the 5th interstitial, at most every 3 days: TIRED OF ADS? REMOVE ADS $1.99 / NO THANKS |
| **App-open** | cold start, BOSS splash -> menu (AppOpenAds) | ON since 12-05: never first launch / tutorial; after 3 deaths or a relaunch past the tutorial; >= 30 min apart; counts as an interstitial for the 120 s gap |

No banners. Analytics: every placement logs `ad_offer` (placement, action: shown / accepted / earned / closed_early ...)
via `Ads.Offer`; video characters log `skin_unlocked_by_video`.
Run-start BOOST (coins) and 2x COINS (diamonds) cards: NO video there (user 2026-12-05) - coins / diamonds only.
**3.16 changes 2026-12-12 (user: "more ads, not annoying, stay safe"; gated by Scene316, 3.15 unchanged; not play-tested):**
- Revive, 3.16 levels (endless as 3.15): < 25% no offer; 25-40% REVIVE FREE video only, 50% roll, never two deaths in a
  row; 40-85% as before (diamonds / video / both) with a 60% -> 85% chance; >= 85% video only on EVERY death (no roll,
  no "not twice in a row"); no video loaded at >= 85% -> the normal diamond roll. Still 1 revive per run.
  Keys `ads_reviveVideoFrom316` 0.25, `ads_reviveSureVideoFrom316` 0.85 (1.01 = off), `ads_reviveEarlyChance316` 0.5.
- Interstitial session-start block `ads_interstitialSessionGraceMinutes` 6 -> 3 min (3.16 built-in).
- Interstitial gap from day 1 `ads_interstitialMinSeconds` 120 -> 90 s (3.16 built-in). Day 0 180 s, every 3 runs (day 0: 4),
  120 s after a rewarded, 6 / hour, 20 / day, honeymoon 5 runs + 5 min - all unchanged, so the hourly ceiling is still 6.
- Rollback without an update: `node RemoteConfig/rc.mjs set ads_interstitialMinSeconds 120` (etc.).
Watch after release: D1/D7 retention, `ad_offer` revive shown/accepted, interstitials per DAU.

**Review 2026-12-05 (play-tested in the editor with the fake backend, all passed):** video character 0->1->2 videos =
unlocked + equipped; shop FREE COINS +1000, 4 left, 5 min cooldown (button stays, grey, with the clock); daily x2 paid
+250 coins +5 diamonds once; revive by video revived, early close back to the card; death x2 paid exactly the run's coins;
restart tap -> AD BREAK (0.75 s, taps eaten) -> interstitial -> new run; Remove Ads blocks interstitial + app-open + stops
interstitial requests, rewarded stays. Best practices in code: one ad of each kind preloaded + reloaded after each show;
stale (> 50 min) or unshowable cached ads dropped + reloaded; an ad that never opens is given up after 6 s (no frozen
screen); reward arriving after the close (Android) waited for 0.3 s; offline first launch re-asks consent quietly every
30 s; back-off 2..64 s on no fill; "NO INTERNET" on video buttons offline; MaxAdContentRating PG; AdsConfig.TestDeviceIds;
x2 button ignores taps in its first 0.4 s (no accidental videos); paid x2 button = a normal restart tap; x2 + TAP TO
RESTART move down under the HARD BONUS chip when it shows.
Tests: Tools > Ads (pacing off, reset all, status, revive by video / both, death x2 now, shop free
coins card, select a video character, Remove Ads prompt). Code: Assets/Monetization/Scripts/{AdsRun315, AdRewards, AdUI}.cs,
ShopController.Ads315.cs, Revive312, DailyHub315, RunnerHUD (retryDrop).

Extra research behind the 12-05 numbers:
- First interstitial after a few minutes AND a few sessions/runs; day-0 lighter; 2-3 min floor between forced ads:
  udonis interstitial guide, Unity interstitial best practices, Felix Braberg (substack), monetizationguy first-time setup.
- Rewarded: opt-in, show the reward on the button, never more than one offer at a time, no ad at the first death; revive
  and x2 are the top earners; a daily cap on shop videos keeps currency balanced: AppSamurai, CrazyGames rewarded deep dive,
  Adjust rewarded best practices, Poki monetization guide, Unity rewarded fundamentals.
- AdMob rewarded policy (clear opt-in, reward stated, no forced rewarded): https://support.google.com/admob/answer/7313578

---------------------------------------------------------------------------------------------------------------------
## Sources
- AdMob policy, unexpected/disallowed interstitials: https://support.google.com/admob/answer/6201362
- AdMob blog, splash pages vs launch interstitials: https://blog.google/products/admob/using-splash-pages-to-avoid-unexpected-launch-interstitials/
- Google Play better ad experiences (natural breaks e.g. end of a level): https://support.google.com/googleplay/android-developer/answer/12271244
- AdMob app open ad guidance: https://support.google.com/admob/answer/9341964
- AdMob rewarded interstitial (intro screen + opt-out required): https://support.google.com/admob/answer/9884467 , https://developers.google.com/admob/android/rewarded-interstitial
- Deloitte x AdMob "Quality Drives Value" 2025: https://www.deloitte.com/us/en/industries/tmt/articles/improve-mobile-game-advertising.html , https://www.emarketer.com/content/poor-in-game-ads-push-1-5-mobile-gamers-quit-threaten-brand-loyalty
- Ad experiments (flow order +24%, revive cannibalising IAP): https://www.pocketgamer.biz/what-five-in-game-ad-experiments-taught-us-about-player-behaviour-and-revenue/
- Unity, 8 ad placements for hyper-casual: https://unity.com/pt/blog/8-ad-placements-to-boost-your-hyper-casual-ltv-meta-gameplay
- Adjust, video ads in games (bad timing = churn): https://www.adjust.com/blog/guide-to-mobile-video-ads-in-gaming-apps/
- CrazyGames midgame pacing: https://docs.crazygames.com/resources/midgame-ads-pacing/
- eCPM ranges: https://appodeal.com/the-mobile-ecpm-report-updated-q4-2024-view , https://www.playwire.com/blog/admob-ecpm-benchmarks-what-publishers-should-expect , https://appfollow.io/blog/mobile-game-ads-formats-monetization
- Rewarded placements / Subway Surfers pattern: https://www.blog.udonis.co/mobile-marketing/mobile-games/rewarded-video-ad-placements
- Sensor Tower monetization + retention: https://sensortower.com/blog/best-mobile-game-monetization-retention-practices
- Interstitial timing (first ad after minutes + sessions): https://www.blog.udonis.co/mobile-marketing/mobile-games/interstitial-ads
- Unity, interstitial best practices: https://unity.com/how-to/best-practices-interstitial-ads
- Rewarded fundamentals: https://unity.com/how-to/rewarded-ads-fundamentals
- AppSamurai rewarded placements: https://appsamurai.com/blog/rewarded-video-ads-placement/
- CrazyGames rewarded deep dive: https://docs.crazygames.com/resources/rewarded-ads-deep-dive/
- Adjust rewarded best practices: https://www.adjust.com/blog/rewarded-video-ads-best-practices/
- Poki monetization guide: https://developers.poki.com/guide/monetization
- AdMob rewarded ads policy: https://support.google.com/admob/answer/7313578
- Google Mobile Ads Unity plugin releases: https://github.com/googleads/googleads-mobile-unity/releases
- Felix Braberg, 7 best practices for interstitials: https://felixbraberg.substack.com/p/7-best-practices-for-interstitial
- monetizationguy, mobile game ads first-time setup: https://monetizationguy.com/articles/mobile-game-ads-first-time-setup
- Shop / no-interrupt monetization example: https://hackernoon.com/how-i-monetize-morning-words-without-interrupting-players-after-every-level
