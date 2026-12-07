using UnityEngine;

/// <summary>
/// The assets the game scene uses (textures, meshes, materials, shaders, sounds, looks ...), listed so the journey menu
/// can load them in the background before PLAY is tapped (GameAssetPreload). Written by the editor at every build
/// (GameAssetPreloadBuilder, Tools > Mobile Perf > Rebuild Game Preload List) into
/// Assets/Resources/GamePreload/GameScenePreload.asset. Nothing is duplicated in the build: an asset used by the scene and
/// listed here is stored once.
/// </summary>
public class GameAssetPreloadList : ScriptableObject
{
    [Tooltip("The game scene the list was made from (GameLaunchRequest.PlayScene at build time).")]
    public string scene;
    [Tooltip("Main assets the scene depends on (scripts and scenes left out).")]
    public Object[] assets = new Object[0];
}
