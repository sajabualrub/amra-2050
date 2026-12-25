using System.Collections.Generic;
using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Every part of the building and the step in which it goes in (and comes out again, for formwork and props).
    /// The look is a pure function of (step, progress), so the job can be paused, saved and picked up anywhere.
    /// </summary>
    public class SitePieces : MonoBehaviour
    {
        public enum Move { Pop, Lower, GrowX, GrowY, Rise }

        [System.Serializable]
        public class Piece { public GameObject go; public int on, off = -1, mark = -1; public float a, b, offAt; public Move move; }

        public List<Piece> pieces = new List<Piece>();
        Vector3[] pos, scale; int last = -99;

        void Init() { if (pos != null && pos.Length == pieces.Count) return; pos = new Vector3[pieces.Count]; scale = new Vector3[pieces.Count]; for (int i = 0; i < pos.Length; i++) if (pieces[i].go) { pos[i] = pieces[i].go.transform.localPosition; scale[i] = pieces[i].go.transform.localScale; } }

        /// <summary>Shows step s at progress q (0..1). done: hand marks finished in this step; null = all.</summary>
        public void Apply(int s, float q, bool[] done)
        {
            Init(); bool full = s != last; last = s;
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i]; if (!p.go || (!full && p.on != s && p.off != s)) continue;
                bool marked = p.mark >= 0; float t = 1f; bool vis = s > p.on;
                if (s == p.on) { if (marked) vis = done == null || (p.mark < done.Length && done[p.mark]); else { vis = q >= p.a && (q > 0f || p.a <= 0f && p.b <= 0f); t = p.b > p.a ? Mathf.Clamp01((q - p.a) / (p.b - p.a)) : 1f; } }
                if (p.off >= 0 && (s > p.off || (s == p.off && q >= p.offAt))) vis = false;
                var tr = p.go.transform; if (full) { tr.localPosition = pos[i]; tr.localScale = scale[i]; }
                if (p.go.activeSelf != vis) p.go.SetActive(vis); if (!vis) continue; float e = 1f - (1f - t) * (1f - t) * (1f - t);
                switch (p.move)
                {
                    case Move.Lower: tr.localPosition = pos[i] + Vector3.up * (1f - e) * 5f; break;
                    case Move.Rise: tr.localPosition = pos[i] + Vector3.down * (1f - e) * 3f; break;
                    case Move.GrowX: tr.localScale = new Vector3(scale[i].x * Mathf.Max(0.01f, t), scale[i].y, scale[i].z); break;
                    case Move.GrowY: tr.localScale = new Vector3(scale[i].x, scale[i].y * Mathf.Max(0.01f, e), scale[i].z); break;
                }
            }
        }

        public void ShowFinished() { last = -99; Apply(SitePlan.Count, 0f, null); }
        public void Refresh() { last = -99; }
    }
}
