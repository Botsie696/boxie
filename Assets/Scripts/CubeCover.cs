using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put on any character worn over the runner's cube that does not hide the cube itself (the Boxy characters such as Neko -
/// HeroCharacter, SoulCharacter and PlayerTotem already do this on their own). Every frame:
///   - the runner's own cube, the totem and anything else drawn on the runner that is not this character (a hat, an old
///     overlay) are kept from drawing (forceRenderingOff), so whatever the game re-enables later - the door, a restart, the
///     visual rig rebuilding the cube on CubeMesh - never pops a white box over the character
///   - this character shows and hides WITH the cube's enabled flag, so a death shatter, a checkpoint start and the door hide
///     and show it exactly as they do the cube
/// Added by SkinApplier and by the 3.12 debug character spawn. Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(2100)]   // after SkinApplier (2000) and the game's own show / hide calls
public class CubeCover : MonoBehaviour
{
    CubeRailRunner runner;
    MeshRenderer cube;
    Transform cubeRoot;
    readonly List<Renderer> mine = new List<Renderer>();
    readonly List<Renderer> scan = new List<Renderer>();
    bool shown = true;

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner == null) { enabled = false; return; }
        foreach (PlayerTotem t in runner.GetComponentsInChildren<PlayerTotem>(true)) t.gameObject.SetActive(false);
        Transform cubeMesh = FindDeep(runner.transform, "CubeMesh");
        cubeRoot = cubeMesh != null ? cubeMesh : runner.transform;
        cube = cubeRoot.GetComponent<MeshRenderer>();
        GetComponentsInChildren(true, mine);
        // A spawn that switched our own renderers off (the old debug path) starts visible: the cube decides from here on.
        foreach (Renderer r in mine) if (r != null) { r.forceRenderingOff = false; }
    }

    void LateUpdate()
    {
        if (runner == null) return;
        // Everything drawn on the cube (the cube, totem, hat, the white RunnerRim) that is not ours: never drawn. Re-checked
        // every frame, since the rig, the door and skins create or re-enable renderers after we started. Only the cube's own
        // branch - the runner's effects (boost / slow-mo glow, shield, trail) live elsewhere and keep drawing.
        if (cubeRoot != null)
        {
            cubeRoot.GetComponentsInChildren(true, scan);
            for (int i = 0; i < scan.Count; i++)
            {
                Renderer r = scan[i];
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (r.transform.IsChildOf(transform)) continue;
                if (!r.forceRenderingOff) r.forceRenderingOff = true;
            }
        }
        bool show = cube == null || cube.enabled;
        if (show == shown) return;
        shown = show;
        foreach (Renderer r in mine) if (r != null) r.enabled = show;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
        return null;
    }
}
