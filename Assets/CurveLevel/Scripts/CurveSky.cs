using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level backdrop: a quad (child of the camera) that fills the orthographic view just in front of the far
    /// plane, wearing level 2's sky (PropLooks/RadialSky with Crimson's values). Sets the shader's _Aspect through a
    /// property block, so the material asset is never changed.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class CurveSky : MonoBehaviour
    {
        public Camera cam;
        [Range(0.5f, 0.99f)] public float depthShare = 0.95f;
        public float overscan = 1.08f;

        MeshRenderer rend;
        MaterialPropertyBlock block;
        static readonly int AspectId = Shader.PropertyToID("_Aspect");

        void LateUpdate()
        {
            if (cam == null) return;
            if (rend == null) rend = GetComponent<MeshRenderer>();
            if (block == null) block = new MaterialPropertyBlock();
            float h = cam.orthographic ? cam.orthographicSize * 2f : 2f * cam.farClipPlane * depthShare * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * cam.aspect;
            transform.localPosition = new Vector3(0f, 0f, cam.farClipPlane * depthShare);
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(w * overscan, h * overscan, 1f);
            if (rend != null)
            {
                rend.GetPropertyBlock(block);
                block.SetFloat(AspectId, cam.aspect);
                rend.SetPropertyBlock(block);
            }
        }
    }
}
