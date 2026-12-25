using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra
{
    /// <summary>
    /// GPU-instanced stadium crowd. Each fan is a Mixamo character baked into a few animation frames
    /// (sitting idle / clapping / cheering), drawn with RenderMeshInstanced: near LOD close to the camera,
    /// a clustered low-poly LOD further away. Kits are the Jordan national team red and white.
    /// Submesh order of every baked mesh: 0 skin, 1 top (kit), 2 bottoms, 3 hair, 4 shoes.
    /// </summary>
    [ExecuteAlways]
    public class StadiumCrowd : MonoBehaviour
    {
        [System.Serializable]
        public class Clip { public Mesh[] near; public Mesh[] far; public float fps = 10f; }

        public Clip[] clips;
        public Material[] skin;     // skin-tone variants
        public Material[] kit;      // Jordan kit variants
        public Material bottoms, hair, shoes;
        public float nearDistance = 38f;
        public int phases = 3;

        // per fan
        public Matrix4x4[] fan;
        public byte[] clipOf, skinOf, kitOf, phaseOf;

        class Bucket { public int clip, skin, kit, phase; public List<int> idx = new List<int>(); public List<Matrix4x4> near = new List<Matrix4x4>(), far = new List<Matrix4x4>(); }
        List<Bucket> buckets;
        Bounds bounds;

        void OnEnable()
        {
            Rebuild();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Draw; }

        public void Rebuild()
        {
            buckets = null;
            if (fan == null || clips == null || clips.Length == 0 || skin == null || kit == null) return;
            var map = new Dictionary<int, Bucket>();
            bounds = new Bounds(fan.Length > 0 ? (Vector3)fan[0].GetColumn(3) : transform.position, Vector3.zero);
            for (int i = 0; i < fan.Length; i++)
            {
                int key = ((clipOf[i] * 8 + skinOf[i]) * 8 + kitOf[i]) * 8 + phaseOf[i];
                if (!map.TryGetValue(key, out var b))
                    map[key] = b = new Bucket { clip = clipOf[i], skin = skinOf[i], kit = kitOf[i], phase = phaseOf[i] };
                b.idx.Add(i);
                bounds.Encapsulate((Vector3)fan[i].GetColumn(3));
            }
            bounds.Expand(4f);
            buckets = new List<Bucket>(map.Values);
        }

        void Draw(ScriptableRenderContext ctx, Camera cam)
        {
            if (buckets == null || !isActiveAndEnabled) return;
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView) return;
            Vector3 cp = cam.transform.position;
            // the bowl hides the crowd from the street: draw it only from inside, or thinned out when looking down over the rim
            var hall = bounds; hall.Expand(new Vector3(24f, 0f, 24f)); bool inside = cp.x > hall.min.x && cp.x < hall.max.x && cp.z > hall.min.z && cp.z < hall.max.z; int stride = 1;
            if (!inside) { float over = cp.y - bounds.max.y, away = Mathf.Sqrt(bounds.SqrDistance(cp)); if (over < 12f || over < away * 0.2f) return; stride = away > 120f ? 4 : 2; }
            float nd2 = nearDistance * nearDistance;
            float t = Application.isPlaying ? Time.time : (float)Time.realtimeSinceStartupAsDouble;

            foreach (var b in buckets)
            {
                b.near.Clear(); b.far.Clear();
                for (int n = 0; n < b.idx.Count; n += stride)
                {
                    int i = b.idx[n];
                    Vector3 p = fan[i].GetColumn(3);
                    if ((p - cp).sqrMagnitude < nd2) b.near.Add(fan[i]); else b.far.Add(fan[i]);
                }
                var c = clips[b.clip];
                int frames = c.near.Length;
                int f = ((int)(t * c.fps) + b.phase * frames / Mathf.Max(1, phases)) % frames;
                Submit(cam, c.near[f], b, b.near);
                Submit(cam, c.far[f], b, b.far);
            }
        }

        void Submit(Camera cam, Mesh mesh, Bucket b, List<Matrix4x4> list)
        {
            if (list.Count == 0 || mesh == null) return;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                Material m = s == 0 ? skin[b.skin] : s == 1 ? kit[b.kit] : s == 2 ? bottoms : s == 3 ? hair : shoes;
                if (!m) continue;
                var rp = new RenderParams(m)
                {
                    camera = cam,
                    layer = gameObject.layer,
                    worldBounds = bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                };
                Graphics.RenderMeshInstanced(rp, mesh, s, list);
            }
        }
    }
}
