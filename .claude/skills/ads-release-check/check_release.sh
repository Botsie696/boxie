#!/usr/bin/env bash
# Release / debug state report for Bloop (cube-rail runner): ads, Remove Ads IAP, debug unlocks, build flags.
# Read-only. Usage (from anywhere):
#   bash ".claude/skills/ads-release-check/check_release.sh"                      # project only
#   bash ".claude/skills/ads-release-check/check_release.sh" Builds/iOS_Xcode_3_18  # + an Xcode export
#   bash ".claude/skills/ads-release-check/check_release.sh" path/to/app.aab|.apk|gradle-export-dir
# Each line: [OK] / [DEBUG] / [TODO] / [WARN] / [INFO]. Exit code = number of [WARN] lines (0 = nothing alarming).

ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
A="$ROOT/Assets"
CFG="$A/Monetization/Scripts/AdsConfig.cs"
STORE="$A/Monetization/Scripts/Store.cs"
PS="$ROOT/ProjectSettings/ProjectSettings.asset"
MAN="$ROOT/Packages/manifest.json"
BUILD="$1"
warn=0
ok()   { echo "[OK]    $*"; }
dbg()  { echo "[DEBUG] $*"; }
todo() { echo "[TODO]  $*"; }
wrn()  { echo "[WARN]  $*"; warn=$((warn+1)); }
info() { echo "[INFO]  $*"; }
val()  { grep -m1 -E "$1" "$CFG" | sed -E 's/.*= *"?([^";]*)"?;.*/\1/'; }

echo "== Ads / Remove Ads (Assets/Monetization) =="
if [ ! -f "$CFG" ]; then wrn "AdsConfig.cs missing - monetization scaffold gone?"; else
  da=$(val 'bool UseDebugAds *='); ds=$(val 'bool UseDebugStore *=')
  [ "$da" = "true" ] && dbg "UseDebugAds = true  (fake TEST AD overlay, no revenue)" || ok "UseDebugAds = false (real Google AdMob)"
  # 2026-12-07: the store switch can be per platform (#if UNITY_IOS ... false / #else ... true)
  ds_ios="$ds"; ds_and="$ds"
  if grep -qE '^#if UNITY_IOS' "$CFG" && [ "$(grep -cE 'bool UseDebugStore *=' "$CFG")" -ge 2 ]; then
    ds_ios=$(grep -E 'bool UseDebugStore *=' "$CFG" | sed -n 1p | grep -oE '= *(true|false)' | grep -oE 'true|false')
    ds_and=$(grep -E 'bool UseDebugStore *=' "$CFG" | sed -n 2p | grep -oE '= *(true|false)' | grep -oE 'true|false')
    # 2026-12-08: "#if UNITY_IOS || UNITY_ANDROID" = both phones share the first value (the #else is other platforms)
    awk '/^#if/{l=$0} /bool UseDebugStore *=/{print l; exit}' "$CFG" | grep -q 'UNITY_ANDROID' && ds_and="$ds_ios"
  fi
  [ "$ds_ios" = "true" ] && dbg "iPhone: UseDebugStore = true (fake store sheet, no money)" || ok "iPhone: UseDebugStore = false (real App Store)"
  [ "$ds_and" = "true" ] && dbg "Android: UseDebugStore = true (fake store sheet, no money)" || ok "Android: UseDebugStore = false (real Google Play)"
  # 2026-12-07: test vs real units is automatic - UseGoogleTestUnits => ForceTestAdsEverywhere || DevBuild.On
  if grep -qE 'UseGoogleTestUnits *=> *ForceTestAdsEverywhere *\|\| *DevBuild\.On' "$CFG"; then
    fte=$(val 'bool ForceTestAdsEverywhere *=')
    [ "$fte" = "true" ] && wrn "ForceTestAdsEverywhere = true - the App Store copy would show Google TEST ads (no revenue)" \
      || ok "ad units automatic (DevBuild): editor + Xcode-installed phones = Google TEST ads, App Store / TestFlight = REAL units"
  else
    tu=$(val 'bool UseGoogleTestUnits *=')
    [ "$tu" = "true" ] && dbg "UseGoogleTestUnits = true (Google test ad units, no revenue - right for testing builds)" || ok "UseGoogleTestUnits = false (real ad units)"
  fi
  ao=$(val 'bool AppOpenEnabled *=')
  [ "$ao" = "true" ] && info "AppOpenEnabled = true (app-open ad after the splash on cold starts)" || info "AppOpenEnabled = false (app-open ad code only, never shown)"
  for k in IosAdMobAppId AndroidAdMobAppId IosInterstitialId IosRewardedId AndroidInterstitialId AndroidRewardedId; do
    v=$(val "const string $k *=")
    if [ -z "$v" ]; then [ "$da" = "true" ] && todo "$k empty" || wrn "$k empty while real ads are on"; else ok "$k set"; fi
  done
  info "Remove Ads product id = $(val 'RemoveAdsProductId *='), price label $(val 'RemoveAdsFallbackPrice *=')"
fi
if [ -d "$A/GoogleMobileAds" ]; then ok "Google Mobile Ads plugin imported (Assets/GoogleMobileAds)"; else
  [ "$da" = "false" ] && wrn "UseDebugAds=false but the Google Mobile Ads plugin is NOT imported" || todo "Google Mobile Ads plugin not imported yet"; fi
for plat in iPhone Android; do
  line=$(awk '/scriptingDefineSymbols:/{f=1;next} f&&/^  [a-zA-Z]/{f=0} f' "$PS" | grep -m1 "^ *$plat:")
  if echo "$line" | grep -q GOOGLE_MOBILE_ADS; then ok "GOOGLE_MOBILE_ADS define on $plat"; else
    [ "$da" = "false" ] && wrn "GOOGLE_MOBILE_ADS define missing on $plat (AdMobAdsBackend not compiled -> debug ads ship!)" || todo "GOOGLE_MOBILE_ADS define not on $plat yet"; fi
done
if grep -q '"com.unity.purchasing"' "$MAN"; then ok "Unity IAP package installed"; else
  [ "$ds" = "false" ] && wrn "UseDebugStore=false but Unity IAP (com.unity.purchasing) not installed" || todo "Unity IAP not installed yet"; fi
if grep -qE '^\s*if \(!AdsConfig.UseDebugStore\) backend = new UnityIapBackend' "$STORE"; then ok "Store uses UnityIapBackend when not debug (buy + launch restore + RESTORE PURCHASES)"; else
  [ "$ds" = "false" ] && wrn "Store.cs still has the UnityIapBackend line commented out -> debug store ships" || todo "UnityIapBackend not written yet"; fi
for plat in iPhone Android; do
  [ "$plat" = "iPhone" ] && ds="$ds_ios" || ds="$ds_and"
  line=$(awk '/scriptingDefineSymbols:/{f=1;next} f&&/^  [a-zA-Z]/{f=0} f' "$PS" | grep -m1 "^ *$plat:")
  if echo "$line" | grep -q UNITY_IAP; then ok "UNITY_IAP define on $plat"; else
    [ "$ds" = "false" ] && wrn "UNITY_IAP define missing on $plat (UnityIapBackend not compiled -> FAKE store ships!)" || todo "UNITY_IAP define not on $plat yet"; fi
done

n=$(grep -rlE "Ads\.(ShowRewarded|TryInterstitial|RunFinished)" "$A" --include=*.cs | grep -v "/Monetization/" | wc -l)
[ "$n" -gt 0 ] && info "ad placements wired in $n gameplay file(s): $(grep -rlE 'Ads\.(ShowRewarded|TryInterstitial|RunFinished)' "$A" --include=*.cs | grep -v /Monetization/ | sed "s|$A/||" | tr '\n' ' ')" \
               || todo "no ad placements in gameplay yet (death screen continue / double coins / restart interstitial)"
[ -f "$A/Monetization/Scripts/AdsRun315.cs" ] && info "3.15 death screen: x2 COINS video + restart interstitial + Remove Ads prompt (AdsRun315)"
grep -q "UseGoogleTestUnits *= *true" "$A/Monetization/Scripts/AdsConfig.cs" 2>/dev/null && info "AdMob runs Google TEST ad units (UseGoogleTestUnits = true) - expected for test builds, flip only for the store build"
[ -f "$A/Scripts/DevBuild.cs" ] && grep -q "get-task-allow" "$A/Scripts/DevBuild.cs" && info "DevBuild: tester copy = editor / Development build / installed from Xcode (development profile); store copy = App Store + TestFlight"
echo; echo "== Analytics / crashes (Assets/Analytics, Firebase) =="
TCFG="$A/Analytics/Scripts/TelemetryConfig.cs"
if [ ! -f "$TCFG" ]; then wrn "TelemetryConfig.cs missing - analytics scaffold gone?"; else
  dan=$(grep -m1 -E 'bool UseDebugAnalytics *=' "$TCFG" | sed -E 's/.*= *([a-z]+);.*/\1/')
  # 2026-12-07: per platform (#if UNITY_IOS && !UNITY_EDITOR false / #else true): iPhone sends, editor + Android stay local
  dan_ios="$dan"; dan_and="$dan"
  if [ "$(grep -cE 'bool UseDebugAnalytics *=' "$TCFG")" -ge 2 ]; then
    dan_ios=$(grep -E 'bool UseDebugAnalytics *=' "$TCFG" | sed -n 1p | grep -oE '= *(true|false)' | grep -oE 'true|false')
    dan_and=$(grep -E 'bool UseDebugAnalytics *=' "$TCFG" | sed -n 2p | grep -oE '= *(true|false)' | grep -oE 'true|false')
    # 2026-12-08: "#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR" = both phones send (the #else is the editor)
    awk '/^#if/{l=$0} /bool UseDebugAnalytics *=/{print l; exit}' "$TCFG" | grep -q 'UNITY_ANDROID' && dan_and="$dan_ios"
  fi
  [ "$dan_ios" = "true" ] && dbg "iPhone: UseDebugAnalytics = true (console + local file only, nothing reaches Firebase)" || ok "iPhone: UseDebugAnalytics = false (Firebase Analytics; Crashlytics skipped)"
  [ "$dan_and" = "true" ] && dbg "Android: UseDebugAnalytics = true (console + local file only, nothing reaches Firebase)" || ok "Android: UseDebugAnalytics = false (Firebase Analytics)"
  [ "$dan_ios" = "false" ] || [ "$dan_and" = "false" ] && dan=false
  if [ -d "$A/Firebase" ]; then ok "Firebase Unity SDK imported (Assets/Firebase)"; else
    [ "$dan" = "false" ] && wrn "UseDebugAnalytics=false but the Firebase SDK is NOT imported" || todo "Firebase SDK not imported yet (FirebaseAnalytics + FirebaseCrashlytics)"; fi
  for cf in GoogleService-Info.plist google-services.json; do
    if find "$A" -name "$cf" -not -path "*/Library/*" | grep -q .; then ok "$cf present"; else
      [ "$dan" = "false" ] && wrn "$cf missing - Firebase cannot start on that platform" || todo "$cf not added yet"; fi
  done
  for plat in iPhone Android; do
    [ "$plat" = "iPhone" ] && dp="$dan_ios" || dp="$dan_and"
    line=$(awk '/scriptingDefineSymbols:/{f=1;next} f&&/^  [a-zA-Z]/{f=0} f' "$PS" | grep -m1 "^ *$plat:")
    if echo "$line" | grep -q FIREBASE_SDK; then ok "FIREBASE_SDK define on $plat"; else
      [ "$dp" = "false" ] && wrn "FIREBASE_SDK define missing on $plat (no analytics, no crash reports!)" || todo "FIREBASE_SDK define not on $plat yet"; fi
  done
  [ -f "$A/Analytics/Editor/IosInfoPlistPostBuild.cs" ] && ok "iOS post-build sets ITSAppUsesNonExemptEncryption=NO" || info "no iOS Info.plist post-build"
  if [ -n "$BUILD" ] && [ -f "$BUILD/Unity-iPhone.xcodeproj/project.pbxproj" ] && grep -q "FIREBASE_SDK" <(awk '/scriptingDefineSymbols:/{f=1;next} f&&/^  [a-zA-Z]/{f=0} f' "$PS" | grep -m1 "^ *iPhone:"); then
    grep -q "GoogleService-Info.plist" "$BUILD/Unity-iPhone.xcodeproj/project.pbxproj" && [ -f "$BUILD/GoogleService-Info.plist" ] && ok "Xcode export has GoogleService-Info.plist" || wrn "Xcode export has NO GoogleService-Info.plist - Firebase will not start"
    grep -q "firebase-ios-sdk" "$BUILD/Unity-iPhone.xcodeproj/project.pbxproj" && ok "Xcode export has the firebase-ios-sdk Swift package" || wrn "Xcode export lacks the firebase-ios-sdk Swift package (EDM iOS resolution did not run?)"
  fi
fi

echo; echo "== Debug unlocks & tools (editor, Development builds + Xcode-installed phones only: DevBuild.On / Debug.isDebugBuild) =="
info "Journey menu Settings: ALL LEVELS (PlayerPrefs Debug.UnlockAllLevels), DEV +1000, REPLAY UNLOCK"
info "Old MainUi settings: ALL SKINS (Debug.UnlockAllSkins); Remove Ads sheet: DEBUG ads/store block"
info "A fresh install never has those PlayerPrefs; they only matter on a device that was used for testing."
for f in "$A/JourneyMenu/Scripts/JourneyMenuController.cs" "$A/Checkpoints/Menu/MainMenuController.cs" "$A/Monetization/Scripts/RemoveAdsUI.cs"; do
  grep -qE "Debug.isDebugBuild|DevBuild.On" "$f" && ok "debug UI gated (DevBuild.On / isDebugBuild): ${f#$A/}" || wrn "no DevBuild.On / isDebugBuild gate found in ${f#$A/} - debug UI may ship"
done
# anything forced on in code
if grep -nE "UnlockAllDebug *=> *true|AllSkinsOpenDebug *=> *true|HighestCheckpoint *=> *AllLevels" "$A/Checkpoints/Scripts/SaveSystem.cs" >/dev/null; then wrn "SaveSystem has a debug unlock hard-coded ON"; else ok "no debug unlock hard-coded in SaveSystem"; fi
# player-facing buttons that must be debug-only in a live build (user 2026-12-04: gate them, never delete them)
gated_near() { # file, text, lines to look back: "yes" if isDebugBuild / if (dbg) appears just above the text
  awk -v pat="$2" -v back="$3" '{l[NR]=$0} index($0,pat){r="no"; for(i=NR-back;i<NR;i++) if(i>0 && (l[i] ~ /isDebugBuild|DevBuild\.On|if \(dbg\)|if \(dev\)/)) r="yes"; print r; exit}' "$1"; }
[ "$(gated_near "$A/Scene312/Difficulty/DifficultyUI312.cs" 'NewImage(c, "UnlockAll"' 25)" = yes ] && ok "difficulty panel UNLOCK ALL gated" || wrn "difficulty panel UNLOCK ALL button shows in release builds (Scene312/Difficulty/DifficultyUI312.cs) - gate behind Debug.isDebugBuild before going live"
[ "$(gated_near "$A/JourneyMenu/Scripts/JourneyMenuController.cs" 'WideButton(sheetRt, "RESET GAME"' 4)" = yes ] && ok "Journey Settings RESET GAME gated" || wrn "Journey Settings RESET GAME shows in release builds (JourneyMenuController.cs) - gate behind Debug.isDebugBuild before going live"
[ "$(gated_near "$A/Checkpoints/Menu/MainMenuController.cs" 'rgl.text = "RESET GAME"' 12)" = yes ] && ok "old menu RESET GAME gated" || wrn "old menu Settings RESET GAME shows in release builds (MainMenuController.cs) - gate behind Debug.isDebugBuild before going live"
bo=$(grep -m1 -oE "options = BuildOptions\.[A-Za-z| .]*" "$A/NeonCheckpoints/Editor/NeonIosBuild.cs")
echo "$bo" | grep -q Development && dbg "NeonIosBuild: $bo (Development -> debug panels visible)" || ok "NeonIosBuild: $bo (release -> debug panels hidden)"

echo; echo "== Versions / ids (ProjectSettings) =="
info "bundleVersion $(grep -m1 'bundleVersion:' "$PS" | awk '{print $2}'), iOS build $(awk '/buildNumber:/{f=1;next} f&&/iPhone:/{print $2;exit}' "$PS"), Android versionCode $(grep -m1 AndroidBundleVersionCode "$PS" | awk '{print $2}')"
info "ids: $(awk '/applicationIdentifier:/{f=1;next} f&&/^  [a-zA-Z]/{f=0} f' "$PS" | tr -s ' ' | tr '\n' ' ')"

if [ -n "$BUILD" ]; then
  echo; echo "== Build: $BUILD =="
  [ -e "$BUILD" ] || BUILD="$ROOT/$BUILD"
  if [ -f "$BUILD/Classes/Preprocessor.h" ]; then
    dev=$(grep -m1 "define UNITY_DEVELOPER_BUILD" "$BUILD/Classes/Preprocessor.h" | awk '{print $3}')
    [ "$dev" = "1" ] && dbg "Xcode export is a DEVELOPMENT build (debug panels + DEBUG ads block visible)" || ok "Xcode export is a release build (UNITY_DEVELOPER_BUILD 0)"
    P="$BUILD/Info.plist"
    info "Info.plist version $(grep -A1 CFBundleShortVersionString "$P" | tail -1 | sed -E 's/.*<string>(.*)<\/string>.*/\1/') build $(grep -A1 '<key>CFBundleVersion' "$P" | tail -1 | sed -E 's/.*<string>(.*)<\/string>.*/\1/') name $(grep -A1 CFBundleDisplayName "$P" | tail -1 | sed -E 's/.*<string>(.*)<\/string>.*/\1/')"
    # 2026-12-07 user: NO tracking request (AdsConfig.AskForTracking = false) - the key must be ABSENT (App Review rejects the text without the alert)
    att=$(grep -m1 "AskForTracking = " "$A/Monetization/Scripts/AdsConfig.cs" | sed -E "s/.*= (true|false).*/\1/")
    if [ "$att" = "false" ]; then grep -q NSUserTrackingUsageDescription "$P" && wrn "NSUserTrackingUsageDescription in Info.plist but AskForTracking = false - App Review rejects it (IosInfoPlistPostBuild should strip it)" || ok "no tracking request (AskForTracking = false, no NSUserTrackingUsageDescription) - AdMob IDFA explainer must be unpublished";
    else grep -q NSUserTrackingUsageDescription "$P" && ok "ATT text (NSUserTrackingUsageDescription) present" || { [ "$da" = "false" ] && wrn "no NSUserTrackingUsageDescription - ATT prompt will fail review" || todo "no ATT text yet (Google Mobile Ads Settings > User Tracking Usage Description)"; }; fi
    sk=$(grep -c SKAdNetworkIdentifier "$P")
    [ "$sk" -gt 0 ] && ok "SKAdNetworkItems: $sk ids" || { [ "$da" = "false" ] && wrn "no SKAdNetworkItems in Info.plist (iOS ad revenue drops a lot)" || todo "no SKAdNetwork ids yet"; }
    grep -q GADApplicationIdentifier "$P" && ok "AdMob GADApplicationIdentifier present" || { [ "$da" = "false" ] && wrn "no GADApplicationIdentifier - AdMob SDK crashes at launch" || todo "no AdMob app id yet"; }
    # EDM can hand the Google SDKs to Xcode as Swift packages (SPM) instead of CocoaPods: then the Podfile is empty on purpose
    PBX="$BUILD/Unity-iPhone.xcodeproj/project.pbxproj"
    if grep -qs "swift-package-manager-google-mobile-ads" "$PBX"; then
      ok "Google Mobile Ads SDK comes as a Swift package ($(grep -o 'minimumVersion = [0-9.]*' "$PBX" | head -1 | sed 's/minimumVersion = //')): open Unity-iPhone.xcodeproj, Xcode fetches it - no pod install"
    else
      [ -d "$BUILD/Pods" ] || [ -f "$BUILD/Podfile" ] && info "Podfile present: run 'pod install' on the Mac and open the .xcworkspace" || true
      grep -rqs "Google-Mobile-Ads-SDK" "$BUILD/Podfile" && ok "Podfile pulls Google-Mobile-Ads-SDK" || { [ "$da" = "false" ] && wrn "Google Mobile Ads SDK in neither the Podfile nor a Swift package" || true; }
    fi
  elif [ -f "$BUILD" ] && echo "$BUILD" | grep -qiE '\.(apk|aab)$'; then
    tmp=$(mktemp -d); unzip -q -o "$BUILD" 'AndroidManifest.xml' 'base/manifest/*' 'assets/bin/Data/boot.config' 'base/assets/bin/Data/boot.config' -d "$tmp" 2>/dev/null
    bc=$(find "$tmp" -name boot.config | head -1)
    [ -n "$bc" ] && info "boot.config: $(tr '\n' ' ' < "$bc")" && grep -q "player-connection" "$bc" && dbg "looks like a DEVELOPMENT build (player-connection in boot.config)"
    # 2026-12-08: look inside the compiled code (classes*.dex; base/dex/ in an .aab) - file names never show the SDK
    dexhas() { for d in $(unzip -l "$BUILD" | awk '{print $4}' | grep -E '^(base/dex/)?classes[0-9]*.dex$'); do unzip -p "$BUILD" "$d" | grep -aq "$1" && return 0; done; return 1; }
    dexhas 'Lcom/google/android/gms/ads/MobileAds;' && ok "Google Mobile Ads packaged (SDK in the dex)" || { [ "$da" = "false" ] && wrn "no Google Mobile Ads in the package"; }
    dexhas 'Lcom/google/firebase/analytics/FirebaseAnalytics;' && ok "Firebase Analytics packaged" || { [ "$dan_and" = "false" ] && wrn "no Firebase Analytics in the package"; }
    dexhas 'Lcom/android/billingclient/api/BillingClient;' && ok "Google Play Billing packaged" || { [ "$ds_and" = "false" ] && wrn "no Google Play Billing in the package"; }
    if echo "$BUILD" | grep -qi '.aab$'; then
      BT=$(ls "C:/Program Files/Unity/Hub/Editor/"*/Editor/Data/PlaybackEngines/AndroidPlayer/Tools/bundletool-all-*.jar 2>/dev/null | tail -1)
      JV=$(dirname "$(dirname "$BT")")/OpenJDK/bin/java.exe
      if [ -n "$BT" ] && [ -x "$JV" ]; then
        man=$("$JV" -jar "$BT" dump manifest --bundle "$BUILD" 2>/dev/null)
        echo "$man" | grep -q 'gms.ads.APPLICATION_ID" android:value="ca-app-pub-' && ok "AdMob APPLICATION_ID in the manifest" || wrn "no AdMob APPLICATION_ID in the manifest (crash at launch)"
        echo "$man" | grep -q 'debuggable="true"' && dbg "android:debuggable = true (Play rejects it)" || ok "not debuggable"
        info "$(echo "$man" | grep -oE 'versionCode="[0-9]+"|versionName="[^"]*"|targetSdkVersion="[0-9]+"' | tr '
' ' ')"
        fb=$("$JV" -jar "$BT" dump resources --bundle "$BUILD" --resource string/google_app_id --values 2>/dev/null | grep -a 'STR')
        [ -n "$fb" ] && ok "Firebase google_app_id in the bundle (google-services.xml)" || { [ "$dan_and" = "false" ] && wrn "no google_app_id: Firebase cannot start on Android (FirebaseApp.androidlib/res/values/google-services.xml missing)"; }
      fi
      KT=$(dirname "$JV")/keytool.exe
      [ -x "$KT" ] && { own=$("$KT" -printcert -jarfile "$BUILD" 2>/dev/null | grep -m1 'Owner'); echo "$own" | grep -qi 'Android Debug' && wrn "signed with the DEBUG key (Play rejects it)" || info "signed by: ${own:-unsigned?}"; }
    else
      info "binary manifest: check APPLICATION_ID (AdMob) with 'bundletool dump manifest' if real ads are on"
    fi
    rm -rf "$tmp"
  elif [ -d "$BUILD" ]; then
    m=$(find "$BUILD" -name AndroidManifest.xml | head -3)
    for f in $m; do grep -q "com.google.android.gms.ads.APPLICATION_ID" "$f" && ok "AdMob APPLICATION_ID in ${f#$BUILD/}"; done
    grep -rqs "isDebuggable\|android:debuggable=\"true\"" $m && dbg "debuggable manifest (development build)"
    grep -rqs "play-services-ads" "$BUILD" --include=*.gradle && ok "gradle pulls play-services-ads" || { [ "$da" = "false" ] && wrn "gradle without play-services-ads"; }
  else wrn "build path not found: $BUILD"; fi
fi

echo; echo "warnings: $warn"
exit $warn
