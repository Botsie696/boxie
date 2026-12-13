using UnityEditor;

namespace CurveLevel.EditorTools
{
    /// <summary>Editor switch between the side quests' two cameras (takes effect at the next Play).</summary>
    static class CurveCameraMenu
    {
        const string Regular = "Tools/Curve Level/Camera: Regular (main game M-K, closer)";
        const string Backup = "Tools/Curve Level/Camera: Backup (old curve camera)";

        [MenuItem(Regular, false, 300)]
        static void UseRegular() => Set(true);

        [MenuItem(Backup, false, 301)]
        static void UseBackup() => Set(false);

        [MenuItem(Regular, true)]
        static bool RegularCheck() { Menu.SetChecked(Regular, EditorPrefs.GetBool(CurveRegularCamera.PrefKey, true)); return true; }

        [MenuItem(Backup, true)]
        static bool BackupCheck() { Menu.SetChecked(Backup, !EditorPrefs.GetBool(CurveRegularCamera.PrefKey, true)); return true; }

        static void Set(bool regular)
        {
            EditorPrefs.SetBool(CurveRegularCamera.PrefKey, regular);
            CurveRegularCamera.Use = regular;
            UnityEngine.Debug.Log("[CurveCamera] side quests use the " + (regular ? "REGULAR (main game M-K, closer)" : "BACKUP (old curve)") + " camera");
        }
    }
}
