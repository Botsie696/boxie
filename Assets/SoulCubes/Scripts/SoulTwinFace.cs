using UnityEngine;

/// <summary>
/// Two-faced soul cubes (Duo, Jinx - TotemTribeBuilder): the SoulCharacter animates one face (source, on one side wall);
/// this copies every pose of it onto the twin face on the opposite wall each frame. The twin sits under a pivot mirrored
/// in x (scale -1), so a straight copy of the local poses gives a mirror-image face whose pupils look the same way in the
/// world. The mouth and lips meshes the character generates at runtime are shared, not copied.
/// Runs after SoulCharacter (its LateUpdate) so the twin never lags a frame.
/// </summary>
[DefaultExecutionOrder(200)]
public class SoulTwinFace : MonoBehaviour
{
    public SoulCharacter character;
    public Transform source;
    public Transform twin;
    public MeshFilter twinMouth, twinLips;

    Transform[] src, dst;

    void Awake() => Map();

    void Map()
    {
        if (source == null || twin == null) { enabled = false; return; }
        src = source.GetComponentsInChildren<Transform>(true);
        dst = twin.GetComponentsInChildren<Transform>(true);
        if (src.Length != dst.Length) Debug.LogWarning("[SoulTwinFace] " + name + ": twin has " + dst.Length + " parts, source " + src.Length);
    }

    void LateUpdate()
    {
        if (src == null) Map();
        int n = Mathf.Min(src.Length, dst.Length);
        for (int i = 0; i < n; i++)
        {
            Transform a = src[i], b = dst[i];
            if (a == null || b == null) continue;
            b.localPosition = a.localPosition;
            b.localRotation = a.localRotation;
            b.localScale = a.localScale;
            if (b.gameObject.activeSelf != a.gameObject.activeSelf) b.gameObject.SetActive(a.gameObject.activeSelf);
        }
        if (character == null) return;
        if (twinMouth != null && character.mouth != null && twinMouth.sharedMesh != character.mouth.sharedMesh) twinMouth.sharedMesh = character.mouth.sharedMesh;
        if (twinLips != null && character.lips != null && twinLips.sharedMesh != character.lips.sharedMesh) twinLips.sharedMesh = character.lips.sharedMesh;
    }

    /// <summary>Editor stills (shop icons, previews) never run LateUpdate: copy once by hand.</summary>
    public void SyncNow() { Map(); LateUpdate(); }
}
