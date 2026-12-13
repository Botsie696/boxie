using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// A character standing on the beam away from the runner (a friend in its cage, then following the runner) shades by its
    /// OWN up: the face it stands on is the top of its flat tone (ShadeUp.hlsl reads _RunnerUp; this sets it per renderer,
    /// over the runner's global). Every character script that writes a property block reads it first, so nothing is lost.
    /// </summary>
    public sealed class ShadeUpPin : MonoBehaviour
    {
        static readonly int Id = Shader.PropertyToID("_RunnerUp");
        Renderer[] renderers;
        MaterialPropertyBlock block;
        int refreshIn;

        void OnEnable()
        {
            if (block == null) block = new MaterialPropertyBlock();
            renderers = GetComponentsInChildren<Renderer>(true);
            refreshIn = 30;
        }

        void LateUpdate()
        {
            if (--refreshIn <= 0) { renderers = GetComponentsInChildren<Renderer>(true); refreshIn = 30; }   // parts added later (auras, trails)
            Vector3 u = transform.up;
            var v = new Vector4(u.x, u.y, u.z, 1f);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                r.GetPropertyBlock(block);
                block.SetVector(Id, v);
                r.SetPropertyBlock(block);
            }
        }
    }
}
