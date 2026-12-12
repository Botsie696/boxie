using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3.15 branches: while a fork waits, the other branch's legs are not in the generator's zones, so the level painters
/// (leg designs, stage colours, look materials) never see them. This copies, every frame after the painters, each main
/// leg cube's drawn state - material, property block (paint + PathDepthShading's tint), visibility, visual scale - onto the
/// cube at the same place on its twin, so both branches look the same. Once the other branch is chosen its legs join the
/// zones and the painters take them over. Added at run time by DynamicPathGenerator (ForkStart315), scene 3.15 only.
/// </summary>
[DefaultExecutionOrder(2000)]
public class PathForkMirror315 : MonoBehaviour
{
    DynamicPathGenerator gen;
    MaterialPropertyBlock block;
    readonly List<Renderer> src = new List<Renderer>(), dst = new List<Renderer>();

    void Awake()
    {
        gen = GetComponent<DynamicPathGenerator>();
        block = new MaterialPropertyBlock();
    }

    void LateUpdate()
    {
        if (gen == null || !gen.ForkWaiting) return;
        var zones = gen.Zones;
        for (int z = 0; z < zones.Count; z++)
        {
            var segs = zones[z].segments;
            for (int s = 0; s < segs.Count; s++)
            {
                DynamicPathGenerator.Segment m = segs[s];
                DynamicPathGenerator.Segment a = m != null ? m.forkAlt : null;
                if (a == null || m.cubes.Count == 0) continue;
                for (int k = 0; k < a.cubes.Count; k++)
                    Mirror(m.cubes[Mathf.Min(k, m.cubes.Count - 1)], a.cubes[k]);
            }
        }
    }

    void Mirror(GameObject from, GameObject to)
    {
        if (from == null || to == null) return;
        from.GetComponentsInChildren(true, src);
        to.GetComponentsInChildren(true, dst);
        for (int i = 0; i < src.Count; i++)
        {
            Renderer r = src[i];
            Renderer t = Match(r, from.transform, to.transform, i);
            if (t == null) continue;
            if (t.sharedMaterial != r.sharedMaterial) t.sharedMaterial = r.sharedMaterial;
            LegBatch316.ReadBlock(r, block);   // = r.GetPropertyBlock (3.16: incl. what moved to its copy)
            t.SetPropertyBlock(block);
            if (t.enabled != r.enabled) t.enabled = r.enabled;
            if (r.transform != from.transform && t.transform != to.transform)
            {
                t.transform.localScale = r.transform.localScale;
                t.transform.localPosition = r.transform.localPosition;
            }
        }
    }

    // The renderer on `to` at the same spot: the cube's own, or a child of the same name (PathDepthShading's "Visual").
    Renderer Match(Renderer r, Transform fromRoot, Transform toRoot, int i)
    {
        if (r.transform == fromRoot) return toRoot.GetComponent<Renderer>();
        if (i < dst.Count && dst[i] != null && dst[i].name == r.name && dst[i].transform.parent == toRoot) return dst[i];
        Transform c = toRoot.Find(r.name);
        return c != null ? c.GetComponent<Renderer>() : null;
    }
}
