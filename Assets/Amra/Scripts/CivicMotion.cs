using UnityEngine;

namespace Amra
{
    /// <summary>Small ambient motion for the civic quarter: drifting water ripples and a flag waving in the wind.</summary>
    public class CivicMotion : MonoBehaviour
    {
        public enum Kind { Water, Flag }
        public Kind kind;
        public int submesh = 0;
        public Vector2 flow = new Vector2(0.02f, 0.013f);
        public float amplitude = 0.55f, speed = 5.5f;

        Renderer rend; Material rt; Mesh mesh; Vector3[] src, dst; float width = 1f;

        void Start()
        {
            rend = GetComponent<Renderer>();
            if (kind == Kind.Water)
            {
                var m = rend.sharedMaterials; rt = new Material(m[submesh]); m[submesh] = rt; rend.sharedMaterials = m;
            }
            else
            {
                var mf = GetComponent<MeshFilter>();
                mesh = Instantiate(mf.sharedMesh); mesh.MarkDynamic(); mf.sharedMesh = mesh;
                src = mesh.vertices; dst = new Vector3[src.Length]; width = mesh.bounds.max.x;
            }
        }

        void Update()
        {
            if (!rend.isVisible) return;
            if (kind == Kind.Water) { rt.SetTextureOffset("_BaseMap", flow * Time.time); return; }
            for (int i = 0; i < src.Length; i++) dst[i] = Wave(src[i], width, Time.time * speed, amplitude);
            mesh.vertices = dst; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        }

        /// <summary>Cloth offset: pinned at the hoist (x = 0), travelling wave growing toward the fly end.</summary>
        public static Vector3 Wave(Vector3 p, float w, float t, float amp)
        {
            float k = p.x / w;
            float z = Mathf.Sin(p.x * 1.25f - t + p.y * 0.35f) * amp * k + Mathf.Sin(p.x * 2.7f - t * 1.7f + p.y) * amp * 0.25f * k;
            return new Vector3(p.x * (1f - 0.04f * k), p.y - 0.5f * k * k + 0.06f * Mathf.Sin(p.x - t) * k, z);
        }

        void OnDestroy() { if (rt) Destroy(rt); if (mesh) Destroy(mesh); }
    }
}
