#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Android test APK, the twin of NeonIosBuild: every enabled build scene -> Builds/Android_3_21/Bloop_3_21.apk
/// (APK, not AAB; IL2CPP ARM64; debug keystore; ads / store switches exactly as in AdsConfig), one-line result in
/// Builds/Android_3_21_result.txt.
/// SwitchAndBuild(backToIos): switches the editor to Android, builds once the reload is done (the Google Mobile Ads
/// manifest step is #if UNITY_ANDROID editor code, so the build must not run before the reload), then switches back
/// to iOS (the project's normal target) when the build succeeded. VulkanOnly builds Vulkan only (GLES3 variants of the
/// leg shader take ~260 s each with HLSLcc - DXC does not cover GLES) and puts the Graphics API list back afterwards.</summary>
public static class NeonAndroidBuild
{
    public static string OutDir = "Builds/Android_3_21";
    public static string ApkName = "Bloop_3_21.apk";
    public static string ResultFile = "Builds/Android_3_21_result.txt";
    public static bool VulkanOnly = true;
    /// <summary>12-08: a Development APK (debug tools) instead of a release one.</summary>
    public static bool Development = false;

    // ---- 12-08: the Google Play STORE build (release .aab signed with the upload key) ----
    /// <summary>True: Run builds the Play Store App Bundle (release, upload key, data in an install-time asset pack).</summary>
    public static bool StoreBundle = false;
    public static string BundleName = "Bloop.aab";
    /// <summary>Game data in an install-time asset pack. OFF: that build crashed at launch (see Run).</summary>
    public static bool StoreSplitBinary = false;
    /// <summary>The upload keystore + KEYSTORE_INFO.txt (passwords) live outside the project: %USERPROFILE%/BloopKeystore.</summary>
    public static string KeystoreFolder => System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "BloopKeystore");
    const string KeystoreFile = "bloop-upload.keystore", KeystoreInfo = "KEYSTORE_INFO.txt";

    [MenuItem("Tools/Neon Levels/Build Google Play Store Bundle (.aab, back to iOS after)")]
    public static void StoreMenu() => BuildPlayStoreBundle("Builds/Android_Store_1_0", true);

    /// <summary>Release .aab for Google Play: Builds/Android_Store_*/Bloop-&lt;version&gt;-&lt;code&gt;.aab, signed with the upload key.</summary>
    public static void BuildPlayStoreBundle(string outDir, bool backToIos)
    {
        StoreBundle = true;
        Development = false;
        OutDir = outDir;
        BundleName = "Bloop-" + PlayerSettings.bundleVersion + "-" + PlayerSettings.Android.bundleVersionCode + ".aab";
        ResultFile = outDir + "_result.txt";
        SessionState.SetBool(StoreKey, true);
        SessionState.SetString(StoreDirKey, outDir);
        NoResolverPrompt();
        SwitchAndBuild(backToIos);
    }

    /// <summary>EDM asks "resolve now?" in a modal dialog before auto-resolving after the switch to Android, which would
    /// hold an unattended build: it resolves without asking (EDM > Android Resolver > Settings, "Prompt Before Auto-Resolution").</summary>
    public static void NoResolverPrompt()
    {
        try
        {
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
                                                     | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                                                     | System.Reflection.BindingFlags.FlattenHierarchy;
            var t = System.Type.GetType("EDMResolverSettings, Unity.ExternalDependencyManager.Editor");
            object inst = t.GetProperty("instance", all).GetValue(null);
            object android = t.GetField("android", all).GetValue(inst);
            object setting = android.GetType().GetField("promptBeforeAutoResolution", all).GetValue(android);
            var value = setting.GetType().GetField("value", all);
            if (!(bool)value.GetValue(setting)) return;
            value.SetValue(setting, false);
            t.GetMethod("Save", all, null, System.Type.EmptyTypes, null).Invoke(inst, null);
            Debug.Log("[NeonAndroidBuild] EDM: auto-resolution no longer asks first");
        }
        catch (System.Exception e) { Debug.LogWarning("[NeonAndroidBuild] EDM prompt setting not changed: " + e.Message); }
    }
    const string StoreKey = "NeonAndroidBuild.Store", StoreDirKey = "NeonAndroidBuild.StoreDir", TestKey = "NeonAndroidBuild.Test";

    /// <summary>Reads the keystore passwords from KEYSTORE_INFO.txt; null when all is set, else why not.</summary>
    static string ApplyKeystore()
    {
        string ks = System.IO.Path.Combine(KeystoreFolder, KeystoreFile), info = System.IO.Path.Combine(KeystoreFolder, KeystoreInfo);
        if (!System.IO.File.Exists(ks) || !System.IO.File.Exists(info)) return "keystore not found in " + KeystoreFolder;
        string pass = null, alias = null;
        foreach (string line in System.IO.File.ReadAllLines(info))
        {
            int c = line.IndexOf(':');
            if (c < 0) continue;
            string k = line.Substring(0, c).Trim(), v = line.Substring(c + 1).Trim();
            if (k == "Store password") pass = v;
            else if (k == "Key alias") alias = v;
        }
        if (string.IsNullOrEmpty(pass) || string.IsNullOrEmpty(alias)) return "no password / alias in " + info;
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = ks.Replace('\\', '/');
        PlayerSettings.Android.keystorePass = pass;
        PlayerSettings.Android.keyaliasName = alias;
        PlayerSettings.Android.keyaliasPass = pass;
        return null;
    }

    static void ClearKeystore()   // the project keeps no path or password to the key
    {
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.Android.keystoreName = "";
        PlayerSettings.Android.keyaliasName = "";
        PlayerSettings.Android.keystorePass = "";
        PlayerSettings.Android.keyaliasPass = "";
    }

    const string FirebaseJson = "Assets/ServiceKeys/Firebase/Android/google-services.json";
    const string FirebaseLib = "Assets/Plugins/Android/FirebaseApp.androidlib";

    /// <summary>12-08: Firebase on Android reads its ids (google_app_id ...) from res/values/google-services.xml in
    /// FirebaseApp.androidlib. Firebase's editor did not make it here (the first store .aab had none = no analytics /
    /// Remote Config on Android), so the build makes it from google-services.json with Firebase's own tool when missing
    /// or older than the json. The xml holds the same keys as the json: gitignored like it. Null = ready.</summary>
    static string FirebaseAndroidConfig()
    {
        string xml = FirebaseLib + "/res/values/google-services.xml";
        if (!System.IO.File.Exists(FirebaseJson)) return "no " + FirebaseJson + " (Firebase > Project settings > Android app > download)";
        string pkg = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
        if (!System.IO.File.ReadAllText(FirebaseJson).Contains("\"" + pkg + "\"")) return FirebaseJson + " has no Android app " + pkg;
        if (!System.IO.File.Exists(xml) || System.IO.File.GetLastWriteTimeUtc(xml) < System.IO.File.GetLastWriteTimeUtc(FirebaseJson))
        {
            System.IO.Directory.CreateDirectory(FirebaseLib + "/res/values");
            if (!System.IO.File.Exists(FirebaseLib + "/AndroidManifest.xml"))
                System.IO.File.WriteAllText(FirebaseLib + "/AndroidManifest.xml",
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"\n" +
                    "    package=\"com.google.firebase.app.unity\"\n    android:versionCode=\"1\"\n    android:versionName=\"1.0\">\n</manifest>\n");
            if (!System.IO.File.Exists(FirebaseLib + "/project.properties"))
                System.IO.File.WriteAllText(FirebaseLib + "/project.properties", "target=android-9\nandroid.library=true\n");
            var psi = new System.Diagnostics.ProcessStartInfo(System.IO.Path.GetFullPath("Assets/Firebase/Editor/generate_xml_from_google_services_json.exe"),
                "-i \"" + System.IO.Path.GetFullPath(FirebaseJson) + "\" -o \"" + System.IO.Path.GetFullPath(xml) + "\" -p " + pkg)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            using (var pr = System.Diagnostics.Process.Start(psi))
            {
                string err = pr.StandardError.ReadToEnd();
                pr.WaitForExit(60000);
                if (pr.ExitCode != 0) return "Firebase xml tool failed: " + err;
            }
            AssetDatabase.Refresh();
            Debug.Log("[NeonAndroidBuild] Firebase Android config made: " + xml);
        }
        return System.IO.File.ReadAllText(xml).Contains("google_app_id") ? null : xml + " has no google_app_id";
    }

    /// <summary>Unity asks "App Bundle bigger than 150 MB - compute download sizes?" in a modal dialog after a big
    /// .aab is written, which holds an unattended build. Our .aab is ~190 MB on purpose (base ~71 MB + install-time
    /// data pack ~118 MB, both under Google's limits), so the question is off (Player Settings > Android > Publishing).</summary>
    static void NoSizePopup()
    {
        var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
        var p = so.FindProperty("AndroidValidateAppBundleSize");
        if (p == null || !p.boolValue) return;
        p.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>External Dependency Manager: writes Firebase / Ads / UMP into mainTemplate.gradle for this build.</summary>
    static void ResolveAndroidDependencies()
    {
        var t = System.Type.GetType("GooglePlayServices.PlayServicesResolver, Google.JarResolver");
        var m = t != null ? t.GetMethod("ResolveSync", new[] { typeof(bool) }) : null;
        if (m == null) { Debug.LogWarning("[NeonAndroidBuild] External Dependency Manager not found - gradle template as it is"); return; }
        object ok = m.Invoke(null, new object[] { true });
        Debug.Log("[NeonAndroidBuild] Android dependencies resolved: " + ok);
    }
    const string PendingKey = "NeonAndroidBuild.Pending";   // 1 = build, 2 = build + back to iOS

    [MenuItem("Tools/Neon Levels/Build Android Test APK (back to iOS after)")]
    public static void Menu() => SwitchAndBuild(true);

    public static void SwitchAndBuild(bool backToIos)
    {
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = false;
        if (System.IO.File.Exists(ResultFile)) System.IO.File.Delete(ResultFile);
        SessionState.SetInt(PendingKey, backToIos ? 2 : 1);
        // a test build's settings survive the reload the platform switch makes (statics reset)
        if (!StoreBundle) SessionState.SetString(TestKey, (Development ? "1" : "0") + "|" + OutDir + "|" + ApkName + "|" + ResultFile);
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) { Hook(); return; }
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
    }

    [InitializeOnLoadMethod]
    static void AfterReload()
    {
        if (SessionState.GetBool(StoreKey, false))   // statics are reset by the reload
        {
            StoreBundle = true;
            Development = false;
            OutDir = SessionState.GetString(StoreDirKey, "Builds/Android_Store_1_0");
            BundleName = "Bloop-" + PlayerSettings.bundleVersion + "-" + PlayerSettings.Android.bundleVersionCode + ".aab";
            ResultFile = OutDir + "_result.txt";
        }
        else if (SessionState.GetInt(PendingKey, 0) != 0)
        {
            string[] t = SessionState.GetString(TestKey, "").Split('|');
            if (t.Length == 4) { Development = t[0] == "1"; OutDir = t[1]; ApkName = t[2]; ResultFile = t[3]; }
        }
        if (SessionState.GetInt(PendingKey, 0) != 0 && EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) Hook();
    }

    static void Hook() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }

    /// <summary>Create this file to cancel a pending build: the editor switches back to iOS instead (if asked to).</summary>
    public static string CancelFile = "Builds/Android_build.cancel";

    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= Tick;
        int p = SessionState.GetInt(PendingKey, 0);
        SessionState.EraseInt(PendingKey);
        if (p == 0) return;
        if (System.IO.File.Exists(CancelFile))
        {
            System.IO.File.Delete(CancelFile);
            System.IO.File.WriteAllText(ResultFile, "CANCELLED (no build)");
            Debug.Log("[NeonAndroidBuild] cancelled - no build");
            if (p == 2)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
                System.IO.File.AppendAllText(ResultFile, "\nSWITCHED back to " + EditorUserBuildSettings.activeBuildTarget);
            }
            return;
        }
        Run(p == 2);
    }

    /// <summary>Compiles the leg shader's ForwardLit fragment for Vulkan. Null if it compiles quickly (DXC), else why.</summary>
    public static string VulkanLegShaderCheck()
    {
        const string path = "Assets/PixelCheckpoint/Shaders/FlatFaceBlockPixel.shader";
        var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (sh == null) return null;
        // 3.16 Android leg split (LegDesignKeywords316): the door pairs must match the current level line-up.
        if (LegSplitStripper316.SplitOnAndroid)
        {
            string pairsReport;
            if (LegSplitPairsBuilder316.Build(out pairsReport))
                return "leg split pairs changed with the level line-up (LegSplitPairs316.cs rewritten) - start the build again after the recompile\n" + pairsReport;
            Debug.Log("[NeonAndroidBuild] leg split pairs up to date: " + LegSplitPairs316.Pairs.Length);
        }
        var sub = ShaderUtil.GetShaderData(sh).GetSerializedSubshader(0);
        for (int i = 0; i < sub.PassCount; i++)
        {
            var pass = sub.GetPass(i);
            if (pass.Name != "ForwardLit") continue;
            var t0 = System.DateTime.Now;
            var info = pass.CompileVariant(ShaderType.Fragment, new string[0], ShaderCompilerPlatform.Vulkan, BuildTarget.Android, true);
            double s = (System.DateTime.Now - t0).TotalSeconds;
            if (!info.Success)
            {
                string err = "leg shader ForwardLit does not compile for Vulkan (" + s.ToString("F0") + " s):";
                if (info.Messages != null) foreach (var m in info.Messages) err += "\n  " + m.message;
                return err;
            }
            if (s > 90) return "leg shader ForwardLit took " + s.ToString("F0") + " s on Vulkan (not DXC?) - variants could time out in the build; keep '#pragma use_dxc metal vulkan'";
            Debug.Log("[NeonAndroidBuild] leg shader Vulkan fragment OK in " + s.ToString("F1") + " s");
        }
        return null;
    }

    public static void Run(bool backToIos)
    {
        if (System.IO.File.Exists(ResultFile)) System.IO.File.Delete(ResultFile);
        string msg;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            msg = "ABORTED active target is " + EditorUserBuildSettings.activeBuildTarget + " - switch to Android first";
            System.IO.File.WriteAllText(ResultFile, msg);
            Debug.LogError("[NeonAndroidBuild] " + msg);
            return;
        }
        string leg = VulkanLegShaderCheck();
        if (leg != null)
        {
            System.IO.File.WriteAllText(ResultFile, "ABORTED " + leg);
            Debug.LogError("[NeonAndroidBuild] ABORTED " + leg);
            return;
        }
        bool store = StoreBundle;
        SessionState.EraseBool(StoreKey);
        if (store)
        {
            string why = ApplyKeystore();
            if (why != null)
            {
                System.IO.File.WriteAllText(ResultFile, "ABORTED " + why);
                Debug.LogError("[NeonAndroidBuild] ABORTED " + why);
                return;
            }
            ResolveAndroidDependencies();
            why = FirebaseAndroidConfig();
            if (why != null)
            {
                ClearKeystore();
                System.IO.File.WriteAllText(ResultFile, "ABORTED " + why);
                Debug.LogError("[NeonAndroidBuild] ABORTED " + why);
                return;
            }
            NoSizePopup();
        }
        System.IO.Directory.CreateDirectory(OutDir);
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var sc in EditorBuildSettings.scenes) if (sc.enabled) scenes.Add(sc.path);
        EditorUserBuildSettings.buildAppBundle = store;
        bool split = PlayerSettings.Android.splitApplicationBinary;
        // 12-08: NO split binary. With the game data in an install-time asset pack (split = true) the store build crashed
        // on launch on the S22 (JNI null object in AssetPackManager::Init, Unity 6000.3.3f1). One base module instead,
        // like the test APKs that run fine; it must stay under Play's 200 MB base download limit (check bundletool get-size).
        if (store) PlayerSettings.Android.splitApplicationBinary = StoreSplitBinary;
        var opts = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(), locationPathName = OutDir + "/" + (store ? BundleName : ApkName),
            target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android,
            options = !store && Development ? BuildOptions.Development : BuildOptions.None,
        };
        bool autoApis = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool ok = false;
        try
        {
            if (VulkanOnly)
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            }
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            ok = rep.summary.result == BuildResult.Succeeded;
            msg = rep.summary.result + " errors=" + rep.summary.totalErrors + " warnings=" + rep.summary.totalWarnings +
                  " size=" + (rep.summary.totalSize / (1024 * 1024)) + "MB time=" + rep.summary.totalTime +
                  " gfx=" + string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)) +
                  " scenes=" + string.Join(",", scenes);
            foreach (var st in rep.steps)
                foreach (var m in st.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) msg += "\nERR " + m.content;
        }
        catch (System.Exception e) { msg = "EXCEPTION " + e; }
        finally
        {
            if (VulkanOnly)
            {
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, apis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, autoApis);
            }
            if (store)
            {
                ClearKeystore();
                PlayerSettings.Android.splitApplicationBinary = split;
                EditorUserBuildSettings.buildAppBundle = false;
                StoreBundle = false;
            }
        }
        System.IO.File.WriteAllText(ResultFile, msg);
        Debug.Log("[NeonAndroidBuild] " + msg);
        if (ok && backToIos)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
            System.IO.File.AppendAllText(ResultFile, "\nSWITCHED back to " + EditorUserBuildSettings.activeBuildTarget);
        }
    }
}
#endif
