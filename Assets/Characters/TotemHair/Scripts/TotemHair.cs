using UnityEngine;

/// <summary>
/// Totem + hair characters (Dread / Curly / Lovely / Nova Totem): the default totem, exactly as the scene has it (its
/// colours, its level looks, its eye and cape), wearing another character's hair. Built by TotemHair.Build.
///
/// In a run the skin is a scene-character skin (the scene's own totem stays) and this hair comes in as the skin's
/// attachedParticles: it moves onto the runner's rolling cube (CubeMesh, where every character sits), so it rolls,
/// hops and squashes with the totem, and it shows / hides with the totem's body (game over, a checkpoint start, the
/// door). In the shop the preview prefab (totem + hair) wears its own copy (onShopTotem); the skin's attached copy that
/// the shop also spawns removes itself.
///
/// The hair chains (Hair_NN_k / LockNN_k bones) sway: they trail against the totem's motion, droop with gravity when
/// it rides a side or the bottom of a beam, and breathe a little at rest. Spring-smoothed, root to tip.
/// </summary>
[DefaultExecutionOrder(975)]   // after RunnerVisualRig and PlayerTotem (960): the cube has moved for this frame
public class TotemHair : MonoBehaviour
{
    [Tooltip("The copy inside the shop prefab (totem + hair): stays where it is.")]
    public bool onShopTotem;
    public Transform[] bones;      // hair chain bones, every chain root first, then their children (parents always first)
    public int[] depth;            // 0 at a chain root
    [Tooltip("How much the hair trails against the totem's motion.")]
    public float drag = 0.035f;
    [Tooltip("How much it droops toward the ground.")]
    public float gravity = 0.32f;
    [Tooltip("Spring speed (higher = snappier).")]
    public float stiffness = 9f;
    [Tooltip("Largest bend per bone, degrees (tips may bend a little more).")]
    public float maxBend = 30f;
    public float idleSway = 0.06f;

    Quaternion[] rest;
    Vector3[] restAxis;            // each bone's direction to its child, in its own space at rest
    Vector3[] bend, bendVel;
    Vector3 lastPos;
    bool hasLast;
    Renderer body;
    Renderer[] mine;
    bool shown = true;

    void Start()
    {
        var runner = GetComponentInParent<CubeRailRunner>();
        if (runner == null)
        {
            // Not in a run: the shop prefab's own copy stays; the skin's attached copy the shop spawns goes.
            if (!onShopTotem) { Destroy(gameObject); return; }
        }
        else if (!onShopTotem)
        {
            Transform cube = FindDeep(runner.transform, "CubeMesh");
            Transform parent = cube != null ? cube : runner.transform;
            transform.SetParent(parent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = parent.gameObject.layer;
            var totem = runner.GetComponentInChildren<PlayerTotem>(true);
            body = totem != null ? totem.body : null;
        }
        mine = GetComponentsInChildren<Renderer>(true);
        Capture();
    }

    void Capture()
    {
        int n = bones != null ? bones.Length : 0;
        rest = new Quaternion[n];
        restAxis = new Vector3[n];
        bend = new Vector3[n];
        bendVel = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Transform b = bones[i];
            if (b == null) continue;
            rest[i] = b.localRotation;
            Transform child = ChainChild(b);
            Vector3 dir = child != null ? child.position - b.position : (b.parent != null ? b.position - b.parent.position : b.up);
            restAxis[i] = dir.sqrMagnitude > 1e-8f ? b.InverseTransformDirection(dir.normalized) : Vector3.up;
        }
    }

    static Transform ChainChild(Transform b)
    {
        for (int i = 0; i < b.childCount; i++)
        {
            Transform c = b.GetChild(i);
            if (c.name.StartsWith("Hair_") || c.name.StartsWith("Lock")) return c;
        }
        return b.childCount > 0 ? b.GetChild(0) : null;
    }

    void LateUpdate()
    {
        // show / hide with the totem's body (it mirrors the runner's cube)
        if (body != null)
        {
            bool show = body.enabled && body.gameObject.activeInHierarchy;
            if (show != shown)
            {
                shown = show;
                foreach (Renderer r in mine) if (r != null) r.enabled = show;
            }
        }

        if (rest == null || bones == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;   // paused: keep the pose

        Vector3 pos = transform.position;
        Vector3 vel = hasLast ? (pos - lastPos) / dt : Vector3.zero;
        lastPos = pos;
        hasLast = true;
        if (vel.sqrMagnitude > 2500f) vel = Vector3.zero;   // a teleport (restart, rewind, door): no whip

        float tm = Time.time;
        Vector3 force = -vel * drag + Vector3.down * gravity
                        + new Vector3(Mathf.Sin(tm * 1.3f), 0f, Mathf.Cos(tm * 1.7f)) * idleSway;
        float smooth = 1f / Mathf.Max(0.5f, stiffness);

        for (int i = 0; i < bones.Length; i++)
        {
            Transform b = bones[i];
            if (b == null) continue;
            b.localRotation = rest[i];
            Vector3 axis = b.TransformDirection(restAxis[i]);
            Vector3 perp = force - Vector3.Dot(force, axis) * axis;
            float k = 1f + 0.6f * depth[i];
            bend[i] = Vector3.SmoothDamp(bend[i], perp * k, ref bendVel[i], smooth, Mathf.Infinity, dt);
            Vector3 target = (axis + bend[i]).normalized;
            float limit = maxBend * (1f + 0.3f * depth[i]);
            float ang = Vector3.Angle(axis, target);
            if (ang > limit) target = Vector3.Slerp(axis, target, limit / ang).normalized;
            b.rotation = Quaternion.FromToRotation(axis, target) * b.rotation;
        }
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
        return null;
    }
}
