using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Attached to every baked car prefab. Knows which material slots are body paint so traffic
    /// and the player car can be repainted, and carries the model's CC-BY credit line.
    /// </summary>
    public class CarVisual : MonoBehaviour
    {
        public Renderer detailRenderer;          // LOD0: the high-detail model
        public int[] paintSlots = new int[0];
        public Renderer lowRenderer;             // LOD1: procedural stand-in for distance (paint = slot 0)
        public float length = 4.7f;
        [TextArea] public string credit;

        public void SetPaint(Material paint)
        {
            if (!paint) return;
            if (detailRenderer && paintSlots.Length > 0)
            {
                var mats = detailRenderer.sharedMaterials;
                foreach (int s in paintSlots) if (s >= 0 && s < mats.Length) mats[s] = paint;
                detailRenderer.sharedMaterials = mats;
            }
            if (lowRenderer)
            {
                var mats = lowRenderer.sharedMaterials;
                if (mats.Length > 0) { mats[0] = paint; lowRenderer.sharedMaterials = mats; }
            }
        }
    }
}
