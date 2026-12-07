#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Editor test (Play mode, from the JourneyMenu scene): screenshots of the menu, card, settings, shop and a level at
/// big-screen sizes - landscape, a rotation to portrait and back - into Temp/ScreenFitShots, then the Game view size goes
/// back to what it was. Start: ScreenFitShots.Run(). "done.txt" is written last.
/// </summary>
public class ScreenFitShots : MonoBehaviour
{
    public static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ScreenFitShots"));

    public static void Run(bool game = true)
    {
        var go = new GameObject("ScreenFitShots");
        DontDestroyOnLoad(go);
        go.AddComponent<ScreenFitShots>().StartCoroutine(go.GetComponent<ScreenFitShots>().Go(game));
    }

    static void View(int w, int h) => UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "ScreenFit " + w + "x" + h);

    IEnumerator Shot(string name, float wait)
    {
        yield return new WaitForSecondsRealtime(wait);
        yield return new WaitForEndOfFrame();
        string p = Path.Combine(Dir, name + ".png");
        ScreenCapture.CaptureScreenshot(p);
        Debug.Log("[ScreenFitShots] " + name + " " + Screen.width + "x" + Screen.height + " wide=" + ScreenFit.Wide);
        yield return new WaitForSecondsRealtime(0.4f);
    }

    IEnumerator Go(bool game)
    {
        Directory.CreateDirectory(Dir);
        foreach (string f in Directory.GetFiles(Dir)) File.Delete(f);
        UnityEditor.PlayModeWindow.GetRenderingResolution(out uint w0, out uint h0);
        var menu = FindFirstObjectByType<JourneyMenuController>();
        int lv = Mathf.Max(1, SaveSystem.RealHighestCheckpoint);

        View(2732, 2048);                                  // iPad Pro 12.9 landscape
        yield return Shot("01_menu_ipad_land", 3f);
        if (menu != null)
        {
            menu.DebugOpenCard(lv);
            yield return Shot("02_card_ipad_land", 1.4f);
            menu.DebugCloseCard();
            menu.DebugSettings(true);
            yield return Shot("03_settings_ipad_land", 1.2f);
            menu.DebugSettings(false);
        }
        View(2048, 2732);                                  // rotated to portrait
        yield return Shot("04_menu_ipad_port", 2f);
        View(2560, 1600);                                  // Android tablet 16:10 landscape
        yield return Shot("05_menu_tab16x10_land", 2f);
        View(2853, 2007);                                  // iPhone Duo open, landscape
        yield return Shot("06_menu_duo_land", 2f);
        View(2732, 2048);
        yield return Shot("07_menu_ipad_land_again", 2f);
        if (menu != null)
        {
            menu.DebugShop();
            yield return Shot("08_shop_ipad_land", 2.5f);
        }
        if (game)
        {
            GameLaunchRequest.LoadGame(lv);
            yield return Shot("09_game_ipad_land", 7f);
            yield return Shot("10_game_ipad_land", 6f);
            yield return Shot("11_game_ipad_land", 8f);
            View(2048, 2732);
            yield return Shot("12_game_ipad_port", 2f);
        }
        View((int)w0, (int)h0);
        File.WriteAllText(Path.Combine(Dir, "done.txt"), "ok");
        Destroy(gameObject);
    }
}
#endif
