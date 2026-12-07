using UnityEditor;
using UnityEngine;

/// <summary>
/// Player Settings for ScreenFit: Auto Rotation with every orientation allowed (iOS + Android share these). The game
/// locks phones to portrait itself before the first scene (ScreenFit.Boot); iPad, unfolded foldables and Android tablets
/// keep all four. iOS keeps Requires Full Screen (no Split View sizes).
/// </summary>
public static class ScreenFitSettings
{
    [MenuItem("Tools/Screen Fit/Apply Orientation Settings")]
    public static void Apply()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.useAnimatedAutorotation = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[ScreenFit] Player Settings: Auto Rotation, all four orientations (phones lock to portrait at launch).");
    }

    [MenuItem("Tools/Screen Fit/Undo: Portrait Only")]
    public static void PortraitOnly()
    {
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        AssetDatabase.SaveAssets();
        Debug.Log("[ScreenFit] Player Settings: portrait only (as before).");
    }
}
