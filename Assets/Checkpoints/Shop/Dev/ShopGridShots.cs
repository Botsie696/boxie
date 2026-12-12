#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Editor test for the grid shop (2026-12-11): from the JourneyMenu scene in Play mode, opens the shop at phone / small
/// phone / iPad sizes and saves half-size screenshots into Temp/ShopGridShots (done.txt last), then stops Play.
/// Start: ShopGridShots.Arm() before entering Play (or Run() while playing).
/// </summary>
public class ShopGridShots : MonoBehaviour
{
    public static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ShopGridShots"));
    const string Key = "ShopGridShots.Armed";

    public static void Arm() => UnityEditor.SessionState.SetBool(Key, true);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoRun()
    {
        if (!UnityEditor.SessionState.GetBool(Key, false)) return;
        UnityEditor.SessionState.SetBool(Key, false);
        Run();
    }

    public static void Run()
    {
        var go = new GameObject("ShopGridShots");
        DontDestroyOnLoad(go);
        go.AddComponent<ShopGridShots>().StartCoroutine(go.GetComponent<ShopGridShots>().Go());
    }

    static void View(int w, int h) => UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "Shop " + w + "x" + h);

    // a notch phone's safe area (iPhone 15: 47 pt top, 34 pt bottom at 3x)
    static void Notch(bool on) => SafeArea.debugNormalized = on ? new Rect(0f, 102f / 2532f, 1f, 1f - (102f + 141f) / 2532f) : default;

    IEnumerator Shot(string name, float wait)
    {
        yield return new WaitForSecondsRealtime(wait);
        yield return new WaitForEndOfFrame();
        Texture2D full = ScreenCapture.CaptureScreenshotAsTexture();
        // half size on the CPU (a straight 2x2 box, no sRGB round trip)
        int w = full.width / 2, h = full.height / 2;
        Color32[] src = full.GetPixels32(), dst = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * 2) * full.width + x * 2;
                Color32 a = src[i], b = src[i + 1], c = src[i + full.width], d = src[i + full.width + 1];
                dst[y * w + x] = new Color32((byte)((a.r + b.r + c.r + d.r) / 4), (byte)((a.g + b.g + c.g + d.g) / 4), (byte)((a.b + b.b + c.b + d.b) / 4), 255);
            }
        var half = new Texture2D(w, h, TextureFormat.RGBA32, false);
        half.SetPixels32(dst);
        File.WriteAllBytes(Path.Combine(Dir, name + ".png"), half.EncodeToPNG());
        Destroy(full); Destroy(half);
        var shop = FindFirstObjectByType<ShopController>();
        Debug.Log("[ShopGridShots] " + name + " " + Screen.width + "x" + Screen.height + " cols=" + (shop != null ? shop.DebugColumnsNow : -1) + " wide=" + ScreenFit.Wide);
    }

    IEnumerator Go()
    {
        Directory.CreateDirectory(Dir);
        foreach (string f in Directory.GetFiles(Dir)) File.Delete(f);
        UnityEditor.PlayModeWindow.GetRenderingResolution(out uint w0, out uint h0);
        ShopController.DebugRealOwnership = true;
        string pin0 = ShopController.PinnedGoal;
        ShopController.DebugCoins = 1000;
        ShopController.PinnedGoal = "";
        View(1170, 2532);
        Notch(true);
        yield return new WaitForSecondsRealtime(3f);
        var shop = FindFirstObjectByType<ShopController>();
        if (shop == null) { File.WriteAllText(Path.Combine(Dir, "done.txt"), "no shop"); yield break; }
        shop.Open();
        yield return Shot("01_phone_open", 1.6f);

        // a character still out of reach, then one the wallet can pay for, then the end of the grid
        SkinCatalog cat = SkinCatalog.Load();
        int locked = -1, afford = -1;
        for (int i = 0; i < cat.skins.Count; i++)
        {
            CubeSkin s = cat.skins[i];
            if (SaveSystem.ReallyOwns(s.id)) continue;
            bool can = s.ForDiamonds ? SaveSystem.Diamonds >= s.diamondPrice : ShopController.DebugCoins >= s.Price;
            if (can && afford < 0) afford = i;
            if (!can && locked < 0 && i > 8) locked = i;
        }
        if (locked >= 0)
        {
            shop.DebugTap(locked);
            yield return Shot("02_phone_locked_" + cat.skins[locked].id, 1.2f);
            shop.DebugPinSelected();
            yield return Shot("02b_phone_pinned", 0.5f);
        }
        if (afford >= 0) { shop.DebugTap(afford); yield return Shot("03_phone_afford_" + cat.skins[afford].id, 1.2f); }
        int tall = cat.IndexOf("pal_raffi");
        if (tall >= 0 && cat.skins[tall].id == "pal_raffi") { shop.DebugTap(tall); yield return Shot("03b_phone_raffi", 1.4f); }
        shop.DebugScroll(0.5f);
        yield return Shot("03c_phone_middle", 1f);
        shop.DebugScroll(0f);
        yield return Shot("04_phone_end", 1f);
        shop.DebugTap(shop.DebugCellCount - 1);
        yield return Shot("05_phone_last_selected", 1f);

        // a small phone: 3 a row
        ShopController.DebugColumns = 3;
        Notch(false);
        View(750, 1334);
        yield return new WaitForSecondsRealtime(0.5f);
        shop.DebugRelayout();
        shop.DebugScroll(1f);
        yield return Shot("06_se_3col", 1.2f);
        ShopController.DebugColumns = 0;

        // tablets
        View(2048, 2732);
        yield return new WaitForSecondsRealtime(0.5f);
        shop.DebugRelayout();
        yield return Shot("07_ipad_port", 1.2f);
        View(2732, 2048);
        yield return new WaitForSecondsRealtime(0.8f);
        shop.DebugRelayout();
        yield return Shot("08_ipad_land", 1.2f);

        View((int)w0, (int)h0);
        Notch(false);
        ShopController.DebugRealOwnership = false;
        ShopController.PinnedGoal = pin0;
        ShopController.DebugCoins = -1;
        shop.Close();
        yield return new WaitForSecondsRealtime(0.6f);
        File.WriteAllText(Path.Combine(Dir, "done.txt"), "ok");
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
#endif
