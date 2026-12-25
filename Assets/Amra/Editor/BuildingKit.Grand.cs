using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MB = Amra.EditorTools.CityDresser.MB;

namespace Amra.EditorTools
{
    /// <summary>
    /// The architecture of the block the player builds: a limestone palace of eight storeys with a pointed arcade, an entrance portal,
    /// balconies, projecting mashrabiya windows, a tall glazed centre, an arched loggia under the cornice, crow-step merlons
    /// after the tombs of Petra, and a roof garden. Everything comes in parts, so it can be assembled piece by piece.
    /// </summary>
    public static partial class BuildingKit
    {
        const float GMargin = 1.2f, ArcD = 3.6f, PortalD = 4.9f;
        static F Side(MB mb, int s, float grow = 0f, int seed = 0)
        {
            Vector3[] c = { new Vector3(FX0 - grow, 0, FZ0 - grow), new Vector3(FX1 + grow, 0, FZ0 - grow), new Vector3(FX1 + grow, 0, FZ1 + grow), new Vector3(FX0 - grow, 0, FZ1 + grow) }, nn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            return new F { mb = mb, a = c[s], t = (c[(s + 1) % 4] - c[s]).normalized, n = nn[s], L = (c[(s + 1) % 4] - c[s]).magnitude, uOff = s * 50f, rnd = new System.Random(5150 + seed * 97 + s * 13) };
        }

        /// <summary>Wall with a pointed opening: face, jambs and the curved soffit.</summary>
        static void AW(F f, int s, float u0, float u1, float y0, float y1, float w, float spring, float rise, float D, float d0 = 0f, int seg = 8, int soffit = -1)
        {
            if (soffit < 0) soffit = s; float m = (u0 + u1) / 2f, a = m - w / 2f, b = m + w / 2f, k = 1f / StoneTile; f.Wall(s, u0, a, y0, y1, d0); f.Wall(s, b, u1, y0, y1, d0); var c = ArchCurve(w, spring, rise, seg); float run = 0f;
            for (int i = 0; i < c.Count - 1; i++)
            {
                Vector2 p = c[i], q = c[i + 1]; float len = (q - p).magnitude; Vector2 U(float x, float y) => new Vector2((m + x + f.uOff) * k, y * k);
                f.Quad(s, f.P(m + p.x, p.y, d0), f.P(m + q.x, q.y, d0), f.P(m + q.x, y1, d0), f.P(m + p.x, y1, d0), f.n, U(p.x, p.y), U(q.x, q.y), U(q.x, y1), U(p.x, y1));
                Vector2 e = (p + q) / 2f; Vector3 nn = (f.t * -e.x + Vector3.up * -(e.y - spring + 0.05f)).normalized; f.Quad(soffit, f.P(m + p.x, p.y, d0), f.P(m + q.x, q.y, d0), f.P(m + q.x, q.y, d0 + D), f.P(m + p.x, p.y, d0 + D), nn, new Vector2(run * k, 0), new Vector2((run + len) * k, 0), new Vector2((run + len) * k, D * k), new Vector2(run * k, D * k)); run += len;
            }
            f.Quad(soffit, f.P(a, y0, d0), f.P(a, y0, d0 + D), f.P(a, spring, d0 + D), f.P(a, spring, d0), f.t, new Vector2(0, y0 * k), new Vector2(D * k, y0 * k), new Vector2(D * k, spring * k), new Vector2(0, spring * k)); f.Quad(soffit, f.P(b, y0, d0), f.P(b, y0, d0 + D), f.P(b, spring, d0 + D), f.P(b, spring, d0), -f.t, new Vector2(0, y0 * k), new Vector2(D * k, y0 * k), new Vector2(D * k, spring * k), new Vector2(0, spring * k));
        }

        /// <summary>Fills a pointed opening; uv from an atlas cell, or in metres when the cell is empty.</summary>
        static void AFill(F f, int s, float m, float y0, float w, float spring, float rise, float d, Rect cell, int seg = 8)
        {
            var r = new List<Vector2> { new Vector2(-w / 2f, y0) }; r.AddRange(ArchCurve(w, spring, rise, seg)); r.Add(new Vector2(w / 2f, y0)); float H = spring + rise - y0;
            Vector2 U(Vector2 p) => cell.width > 0f ? new Vector2(cell.xMin + cell.width * Mathf.Lerp(0.03f, 0.97f, p.x / w + 0.5f), cell.yMin + cell.height * Mathf.Lerp(0.03f, 0.97f, (p.y - y0) / H)) : p; Vector2 cc = new Vector2(0, Mathf.Lerp(y0, spring, 0.6f)); int c0 = f.mb.V(f.P(m, cc.y, d), f.n, U(cc));
            for (int i = 0; i < r.Count; i++) { var p = r[i]; var q = r[(i + 1) % r.Count]; f.mb.Tri(s, c0, f.mb.V(f.P(m + p.x, p.y, d), f.n, U(p)), f.mb.V(f.P(m + q.x, q.y, d), f.n, U(q))); }
        }

        /// <summary>Moulded band round a pointed arch.</summary>
        static void ABand(F f, int s, float m, float y0, float w, float spring, float rise, float bw, float proud, int seg = 8)
        {
            var a = ArchCurve(w, spring, rise, seg); var b = ArchCurve(w + bw * 2f, spring, rise + bw * 1.25f, seg);
            for (int i = 0; i < a.Count - 1; i++)
            {
                f.Quad(s, f.P(m + a[i].x, a[i].y, -proud), f.P(m + a[i + 1].x, a[i + 1].y, -proud), f.P(m + b[i + 1].x, b[i + 1].y, -proud), f.P(m + b[i].x, b[i].y, -proud), f.n, a[i] / 2f, a[i + 1] / 2f, b[i + 1] / 2f, b[i] / 2f);
                Vector2 e = (b[i] + b[i + 1]) / 2f; Vector3 nn = (f.t * e.x + Vector3.up * (e.y - spring + 0.1f)).normalized; f.Quad(s, f.P(m + b[i].x, b[i].y, -proud), f.P(m + b[i + 1].x, b[i + 1].y, -proud), f.P(m + b[i + 1].x, b[i + 1].y, 0), f.P(m + b[i].x, b[i].y, 0), nn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); f.Quad(s, f.P(m + a[i].x, a[i].y, -proud), f.P(m + a[i + 1].x, a[i + 1].y, -proud), f.P(m + a[i + 1].x, a[i + 1].y, 0), f.P(m + a[i].x, a[i].y, 0), -nn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            if (spring > y0) for (int q = -1; q <= 1; q += 2) f.Box(s, m + q * (w + bw) / 2f, (y0 + spring) / 2f, -proud / 2f, new Vector3(bw, spring - y0, proud), 0.5f);
        }

        static int Bays(float L) => L > 45f ? 12 : 10;
        /// <summary>First and last bay of the three lifting sections of a side; the glazed centre stays in one piece.</summary>
        static void Section(int nb, int c, out int b0, out int b1) { int[] e = nb == 12 ? new[] { 0, 4, 8, 12 } : new[] { 0, 3, 7, 10 }; b0 = e[c]; b1 = e[c + 1]; }

        /// <summary>One storey of one side, bays b0..b1. trim: only what is fitted last (balconies, mashrabiya, lights).</summary>
        static void GrandStorey(F f, int k, int b0, int b1, bool trim)
        {
            int nb = Bays(f.L); float bay = (f.L - 2f * GMargin) / nb, y0 = Lvl(k), y1 = Lvl(k + 1); float U(int i) => i <= 0 ? 0f : i >= nb ? f.L : GMargin + i * bay;
            if (!trim)
            {
                for (int e = 0; e < 2; e++)
                {
                    if (e == 0 ? b0 > 0 : b1 < nb) continue; float c0 = e == 0 ? 0f : f.L - GMargin; f.Wall(S_STONE, c0, c0 + GMargin, y0, y1); if (k == 0) continue; int q = 0;
                    for (float y = y0 + 0.02f; y < y1 - 0.3f; y += 0.48f, q++) { float w = q % 2 == 0 ? 0.95f : 0.6f; f.Box(C_PLAIN, e == 0 ? w / 2f - 0.07f : f.L - w / 2f + 0.07f, y + 0.23f, -0.035f, new Vector3(w + 0.14f, 0.43f, 0.07f), 0.5f); }
                }
                float ua = U(b0), ub = U(b1), um = (ua + ub) / 2f, ul = ub - ua;
                if (k == 7 || k == 4) { f.Box(C_PLAIN, um, y0 - 0.02f, -0.11f, new Vector3(ul, 0.26f, 0.22f), 0.5f); f.Box(C_PLAIN, um, y0 + 0.17f, -0.2f, new Vector3(ul, 0.13f, 0.4f), 0.5f); for (float u = ua + 0.3f; u < ub; u += 0.6f) f.Box(C_PLAIN, u, y0 + 0.03f, -0.24f, new Vector3(0.2f, 0.17f, 0.12f), 0.5f); }
                else if (k > 0) f.Box(C_PLAIN, um, y0 + 0.02f, -0.06f, new Vector3(ul, 0.18f, 0.12f), 0.5f);
            }
            for (int i = b0; i < b1; i++)
            {
                float u0 = GMargin + i * bay, u1 = u0 + bay, m = (u0 + u1) / 2f; int j = Mathf.Min(i, nb - 1 - i), centre = nb / 2 - 1; var cell = WinCell(f.rnd);
                if (k == 0) { if (!trim) ShopBay(f, i, u0, u1, y0, y1, j == centre); continue; }
                if (k == 7) { LoggiaBay(f, u0, u1, y0, y1, i == 0, i == nb - 1, trim); continue; }
                if (j == centre) { if (i < nb / 2) Centre(f, k, u0, u0 + 2f * bay, y0, y1, trim); continue; }
                if (!trim) f.Box(S_STONE, i <= nb / 2 ? u0 : u1, (y0 + y1) / 2f + 0.05f, -0.08f, new Vector3(0.42f, y1 - y0 - 0.12f, 0.16f));
                if (j % 2 == 1)      // balcony with French doors
                {
                    if (trim) { Balcony(f, m, y0 + 0.02f, bay * 0.86f); for (int q = -1; q <= 1; q += 2) { f.Box(C_PLAIN, m + q * bay * 0.3f, y0 - 0.32f, -0.3f, new Vector3(0.22f, 0.28f, 0.6f), 0.5f); f.Box(C_PLAIN, m + q * bay * 0.3f, y0 - 0.55f, -0.15f, new Vector3(0.22f, 0.2f, 0.3f), 0.5f); } continue; }
                    float w = 2.1f; f.Opening(u0, u1, y0, y1, m - w / 2f, m + w / 2f, y0 + 0.08f, y0 + 2.6f, 0.32f, S_WIN, cell, true, false); Surround(f, m, y0 + 0.08f, y0 + 2.6f, w); continue;
                }
                if (j == 2)          // projecting mashrabiya
                {
                    float w = 2.0f, sy = y0 + 0.75f, hy = y0 + 2.75f; if (!trim) { f.Opening(u0, u1, y0, y1, m - w / 2f, m + w / 2f, sy, hy, 0.3f, S_WIN, cell, true, false); continue; }
                    float o = 0.62f, x0 = m - w / 2f - 0.12f, x1 = m + w / 2f + 0.12f, z0 = -o; f.Quad(S_MASH, f.P(x0, sy, z0), f.P(x1, sy, z0), f.P(x1, hy, z0), f.P(x0, hy, z0), f.n, Vector2.zero, new Vector2(x1 - x0, 0), new Vector2(x1 - x0, hy - sy), new Vector2(0, hy - sy));
                    f.Quad(S_MASH, f.P(x0, sy, z0), f.P(x0, sy, 0), f.P(x0, hy, 0), f.P(x0, hy, z0), -f.t, Vector2.zero, new Vector2(o, 0), new Vector2(o, hy - sy), new Vector2(0, hy - sy)); f.Quad(S_MASH, f.P(x1, sy, z0), f.P(x1, sy, 0), f.P(x1, hy, 0), f.P(x1, hy, z0), f.t, Vector2.zero, new Vector2(o, 0), new Vector2(o, hy - sy), new Vector2(0, hy - sy));
                    foreach (float u in new[] { x0, m, x1 }) f.Box(C_WOOD, u, (sy + hy) / 2f, z0, new Vector3(0.09f, hy - sy, 0.09f), 1f); f.Box(C_WOOD, m, sy + (hy - sy) * 0.42f, z0, new Vector3(x1 - x0, 0.07f, 0.1f), 1f);
                    f.Box(C_PLAIN, m, sy - 0.08f, -o / 2f - 0.03f, new Vector3(x1 - x0 + 0.2f, 0.16f, o + 0.12f), 0.5f); f.Box(C_PLAIN, m, hy + 0.07f, -o / 2f - 0.05f, new Vector3(x1 - x0 + 0.26f, 0.14f, o + 0.18f), 0.5f); f.Box(C_PLAIN, m, hy + 0.19f, -o / 2f, new Vector3(x1 - x0, 0.1f, o), 0.5f);
                    for (int q = 0; q < 3; q++) f.Box(C_PLAIN, m + (q - 1) * 0.85f, sy - 0.32f, -0.2f, new Vector3(0.2f, 0.34f, 0.4f), 0.5f); continue;
                }
                if (trim) continue;
                if (k == 6 || k == 3) { float w = 1.7f, sp = y0 + 1.95f, ri = 0.98f; AW(f, S_STONE, u0, u1, y0 + 0.75f, y1, w, sp, ri, 0.32f); f.Wall(S_STONE, u0, u1, y0, y0 + 0.75f); AFill(f, S_WIN, m, y0 + 0.75f, w, sp, ri, 0.32f, cell); f.FrameBar(m - 0.035f, m + 0.035f, y0 + 0.75f, sp + ri - 0.04f, 0.3f); f.FrameBar(m - w / 2f, m + w / 2f, sp - 0.03f, sp + 0.03f, 0.3f); ABand(f, C_PLAIN, m, y0 + 0.75f, w, sp, ri, 0.17f, 0.09f); f.Box(C_PLAIN, m, y0 + 0.69f, -0.02f, new Vector3(w + 0.55f, 0.12f, 0.36f), 0.5f); }
                else { float w = 1.75f; f.Opening(u0, u1, y0, y1, m - w / 2f, m + w / 2f, y0 + 0.75f, y0 + 2.65f, 0.32f, S_WIN, cell, true, true); Surround(f, m, y0 + 0.75f, y0 + 2.65f, w); }
            }
        }

        /// <summary>Honed stone frame round a window, with a cap and a keystone.</summary>
        static void Surround(F f, float m, float sy, float hy, float w)
        {
            for (int q = -1; q <= 1; q += 2) f.Box(C_PLAIN, m + q * (w / 2f + 0.09f), (sy + hy) / 2f, -0.04f, new Vector3(0.18f, hy - sy, 0.08f), 0.5f); f.Box(C_PLAIN, m, hy + 0.11f, -0.05f, new Vector3(w + 0.44f, 0.22f, 0.1f), 0.5f); f.Box(C_PLAIN, m, hy + 0.255f, -0.09f, new Vector3(w + 0.6f, 0.07f, 0.18f), 0.5f); f.Box(C_PLAIN, m, hy + 0.12f, -0.09f, new Vector3(0.26f, 0.3f, 0.1f), 0.5f);
        }

        static void ShopBay(F f, int i, float u0, float u1, float y0, float y1, bool door)
        {
            float a = u0 + 0.35f, b = u1 - 0.35f, top = y0 + 3.15f, D = 0.4f; var c = new Rect((i / 2 % 2) * 0.5f, (i / 4 % 2) * 0.5f, 0.5f, 0.5f); var cell = new Rect(c.xMin + c.width * 0.5f * (i % 2), c.yMin, c.width * 0.5f, c.height);
            f.Opening(u0, u1, y0, y1, a, b, y0 + 0.12f, top, D, door ? S_OFFICE : S_SHOP, door ? new Rect(0.1f * i, 0.255f, 0.3f, 0.24f) : cell, true, false); f.FrameBar(a, b, top - 0.62f, top - 0.56f, D - 0.015f); for (int q = 1; q < 4; q += 2) { float u = Mathf.Lerp(a, b, q / 4f); f.FrameBar(u - 0.03f, u + 0.03f, y0 + 0.12f, top, D - 0.015f); }
            if (door) for (int q = -1; q <= 1; q += 2) { float m = (a + b) / 2f + q * 0.5f; f.Box(C_WOOD, m, y0 + 1.33f, D - 0.08f, new Vector3(0.94f, 2.42f, 0.09f), 0.6f); for (int r = 0; r < 3; r++) f.Box(C_WOOD, m, y0 + 0.55f + r * 0.76f, D - 0.14f, new Vector3(0.68f, 0.6f, 0.05f), 0.6f); f.Box(C_GOLD, m - q * 0.36f, y0 + 1.2f, D - 0.18f, new Vector3(0.05f, 0.55f, 0.06f), 1f); }
            f.Box(S_METAL, (u0 + u1) / 2f, top + 0.3f, -0.03f, new Vector3(b - a, 0.5f, 0.06f), 1f); f.Box(S_SIGN, (u0 + u1) / 2f, top + 0.03f, -0.07f, new Vector3(b - a - 0.2f, 0.035f, 0.04f), 1f); f.Box(C_DARK, u0, y0 + 0.25f, -0.03f, new Vector3(0.72f, 0.5f, 0.06f), 0.5f); f.Box(C_PLAIN, u0, y0 + 3.55f, -0.04f, new Vector3(0.62f, 0.2f, 0.08f), 0.5f);
        }

        /// <summary>The tall glazed centre of each side, storeys 1 to 6, closed by a great pointed arch.</summary>
        static void Centre(F f, int k, float u0, float u1, float y0, float y1, bool trim)
        {
            float a = u0 + 0.75f, b = u1 - 0.75f, m = (a + b) / 2f, w = b - a, D = 0.75f;
            if (trim)
            {
                foreach (int q in new[] { -1, 1 }) { float c = m + q * w * 0.355f, h = w * 0.23f, t0 = y0 + 0.55f, t1 = k == 6 ? y0 + 1.7f : y1 - 0.05f, d = 0.34f; f.Quad(S_MASH, f.P(c - h / 2f, t0, d), f.P(c + h / 2f, t0, d), f.P(c + h / 2f, t1, d), f.P(c - h / 2f, t1, d), f.n, Vector2.zero, new Vector2(h, 0), new Vector2(h, t1 - t0), new Vector2(0, t1 - t0)); foreach (float e in new[] { -h / 2f, h / 2f }) f.Box(C_WOOD, c + e, (t0 + t1) / 2f, d, new Vector3(0.08f, t1 - t0, 0.09f), 1f); }
                f.Box(S_SIGN, m, y0 + 0.53f, 0.3f, new Vector3(w * 0.96f, 0.035f, 0.05f), 1f); return;
            }
            for (int q = -1; q <= 1; q += 2) { float c = q < 0 ? u0 + 0.36f : u1 - 0.36f; f.Box(C_PLAIN, c, (y0 + y1) / 2f, -0.2f, new Vector3(0.6f, y1 - y0, 0.4f), 0.5f); f.Box(C_PLAIN, c, y0 + 0.12f, -0.24f, new Vector3(0.72f, 0.2f, 0.5f), 0.5f); }
            float row = ((k * 7) % 4) * 0.25f, off = 0.17f * k, ks = 1f / StoneTile;
            if (k < 6)
            {
                f.Wall(S_STONE, u0, a, y0, y1); f.Wall(S_STONE, b, u1, y0, y1); f.Quad(C_PLAIN, f.P(a, y0, 0), f.P(a, y0, D), f.P(a, y1, D), f.P(a, y1, 0), f.t, new Vector2(0, y0 * ks), new Vector2(D * ks, y0 * ks), new Vector2(D * ks, y1 * ks), new Vector2(0, y1 * ks)); f.Quad(C_PLAIN, f.P(b, y0, 0), f.P(b, y0, D), f.P(b, y1, D), f.P(b, y1, 0), -f.t, new Vector2(0, y0 * ks), new Vector2(D * ks, y0 * ks), new Vector2(D * ks, y1 * ks), new Vector2(0, y1 * ks));
                f.Quad(S_OFFICE, f.P(a, y0, D), f.P(b, y0, D), f.P(b, y1, D), f.P(a, y1, D), f.n, new Vector2(off, row + 0.004f), new Vector2(off + w / 12f, row + 0.004f), new Vector2(off + w / 12f, row + 0.246f), new Vector2(off, row + 0.246f));
            }
            else { AW(f, S_STONE, u0, u1, y0, y1, w, y0 + 0.35f, 2.55f, D, 0f, 14, C_PLAIN); AFill(f, S_OFFICE, m, y0, w, y0 + 0.35f, 2.55f, D, new Rect(off, row + 0.004f, w / 12f, 0.24f), 14); ABand(f, C_PLAIN, m, y0 + 0.35f, w, y0 + 0.35f, 2.55f, 0.26f, 0.14f, 14); }
            int nm = 6; for (int i = 0; i <= nm; i++) { float x = Mathf.Lerp(a, b, i / (float)nm), rel = Mathf.Abs(x - m) / (w / 2f), top = k < 6 ? y1 : y0 + 0.35f + 2.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - rel)) * (1f - 0.12f * rel); f.Box(S_FRAME, x, (y0 + top) / 2f, D - 0.07f, new Vector3(0.07f, top - y0, 0.14f), 1f); }
            f.Box(C_PLAIN, m, y0 + 0.25f, D - 0.18f, new Vector3(w, 0.5f, 0.36f), 0.5f); for (int i = 0; i < 7; i++) f.mb.Box(C_COPPER, f.P(a + w * (i + 0.5f) / 7f, y0 + 0.25f, D - 0.37f), new Vector3(0.24f, 0.24f, 0.05f), f.Rot * Quaternion.Euler(0, 0, 45f), 1f);
        }

        /// <summary>Top storey: an open arched gallery in front of a glazed wall.</summary>
        static void LoggiaBay(F f, float u0, float u1, float y0, float y1, bool first, bool last, bool trim)
        {
            float m = (u0 + u1) / 2f, bay = u1 - u0, w = bay - 0.8f, sp = y0 + 1.62f, ri = 1.28f, D = 0.42f, B = 1.9f, k = 1f / StoneTile;
            if (trim) { f.Quad(S_RAIL, f.P(m - w / 2f, y0 + 0.12f, 0.2f), f.P(m + w / 2f, y0 + 0.12f, 0.2f), f.P(m + w / 2f, y0 + 1.05f, 0.2f), f.P(m - w / 2f, y0 + 1.05f, 0.2f), f.n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); f.Box(S_METAL, m, y0 + 1.08f, 0.2f, new Vector3(w, 0.05f, 0.07f), 1f); f.Box(S_SIGN, m, y1 - 0.34f, B - 0.12f, new Vector3(bay * 0.8f, 0.04f, 0.06f), 1f); return; }
            AW(f, S_STONE, u0, u1, y0, y1 - 0.05f, w, sp, ri, D); ABand(f, C_PLAIN, m, sp - 0.02f, w, sp, ri, 0.15f, 0.08f); for (int q = -1; q <= 1; q += 2) { f.Box(C_PLAIN, m + q * (w / 2f + 0.2f), sp - 0.02f, 0.17f, new Vector3(0.5f, 0.16f, D + 0.16f), 0.5f); f.Box(C_PLAIN, m + q * (w / 2f + 0.2f), y0 + 0.38f, 0.19f, new Vector3(0.48f, 0.24f, D + 0.1f), 0.5f); }
            float ua = first ? 0f : u0, ub = last ? f.L : u1; f.Quad(C_PLAIN, f.P(ua, y0 + 0.02f, 0), f.P(ub, y0 + 0.02f, 0), f.P(ub, y0 + 0.02f, B), f.P(ua, y0 + 0.02f, B), Vector3.up, new Vector2(ua, 0) * k, new Vector2(ub, 0) * k, new Vector2(ub, B) * k, new Vector2(ua, B) * k); f.Quad(S_WHITE, f.P(ua, y1 - 0.29f, D), f.P(ub, y1 - 0.29f, D), f.P(ub, y1 - 0.29f, B), f.P(ua, y1 - 0.29f, B), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            var c = WinCell(f.rnd); float h = y1 - 0.29f; f.Quad(S_WIN, f.P(u0, y0, B), f.P(u1, y0, B), f.P(u1, h, B), f.P(u0, h, B), f.n, new Vector2(c.xMin + 0.01f, c.yMin + 0.01f), new Vector2(c.xMax - 0.01f, c.yMin + 0.01f), new Vector2(c.xMax - 0.01f, c.yMax - 0.01f), new Vector2(c.xMin + 0.01f, c.yMax - 0.01f)); for (int i = 0; i < 4; i++) { float x = Mathf.Lerp(u0, u1, i / 3f); f.Box(S_FRAME, x, (y0 + h) / 2f, B - 0.05f, new Vector3(0.08f, h - y0, 0.1f), 1f); }
            f.Box(S_FRAME, m, y0 + 2.2f, B - 0.05f, new Vector3(bay, 0.07f, 0.1f), 1f); f.Wall(S_STONE, u0 - 0.4f, u0 + 0.4f, y0, h, D);      // back of the pier
        }

        /// <summary>Stepped merlon after the crow-step crowns of Petra.</summary>
        static void Merlon(F f, float u, float y, float d, float s = 1f) { for (int i = 0; i < 4; i++) f.Box(C_PLAIN, u, y + (0.15f + i * 0.3f) * s, d, new Vector3((1.5f - i * 0.4f) * s, 0.3f * s, 0.3f), 0.5f); }

        static void Crown(F f)
        {
            float y = Lvl(FLOORS), L = f.L; f.Box(C_PLAIN, L / 2f, y - 0.05f, -0.1f, new Vector3(L + 0.4f, 0.3f, 0.2f), 0.5f); f.Box(C_PLAIN, L / 2f, y + 0.2f, -0.24f, new Vector3(L + 0.96f, 0.2f, 0.5f), 0.5f); f.Box(C_PLAIN, L / 2f, y + 0.46f, -0.42f, new Vector3(L + 1.7f, 0.18f, 0.86f), 0.5f); f.Box(C_PLAIN, L / 2f, y + 0.61f, -0.47f, new Vector3(L + 1.9f, 0.12f, 0.96f), 0.5f);
            for (float u = 0.1f; u < L; u += 0.62f) f.Box(C_PLAIN, u, y + 0.29f, -0.6f, new Vector3(0.26f, 0.2f, 0.36f), 0.5f); f.Box(S_SIGN, L / 2f, y + 0.12f, -0.52f, new Vector3(L + 0.9f, 0.035f, 0.05f), 1f);
            int nb = Bays(L); float bay = (L - 2f * GMargin) / nb, p0 = y + 0.02f, p1 = y + 1.35f;
            for (int i = 0; i <= nb; i++) { float u = GMargin + i * bay; f.Box(S_STONE, u, (p0 + p1) / 2f + 0.05f, 0.15f, new Vector3(0.7f, p1 - p0 + 0.1f, 0.36f)); Merlon(f, u, p1 + 0.1f, 0.15f, i == 0 || i == nb ? 1.15f : 0.9f); if (i == nb) break; float a = u + 0.35f, b = u + bay - 0.35f; f.Box(S_STONE, (a + b) / 2f, y + 0.36f, 0.15f, new Vector3(b - a, 0.7f, 0.28f)); f.Box(C_PLAIN, (a + b) / 2f, p1 + 0.03f, 0.15f, new Vector3(b - a, 0.12f, 0.36f), 0.5f); f.Quad(S_MASH, f.P(a, y + 0.7f, 0.1f), f.P(b, y + 0.7f, 0.1f), f.P(b, p1, 0.1f), f.P(a, p1, 0.1f), f.n, Vector2.zero, new Vector2(b - a, 0), new Vector2(b - a, 0.65f), new Vector2(0, 0.65f)); f.Quad(S_MASH, f.P(a, y + 0.7f, 0.2f), f.P(b, y + 0.7f, 0.2f), f.P(b, p1, 0.2f), f.P(a, p1, 0.2f), -f.n, Vector2.zero, new Vector2(b - a, 0), new Vector2(b - a, 0.65f), new Vector2(0, 0.65f)); }
            for (int e = 0; e < 2; e++) f.Box(S_STONE, e == 0 ? 0.42f : L - 0.42f, (p0 + p1) / 2f + 0.05f, 0.15f, new Vector3(0.84f, p1 - p0 + 0.1f, 0.36f));
        }

        /// <summary>Arcade bays b0..b1 of side s; face stands 3.6 m in front of the shops.</summary>
        static int ArcBays(int s) => s % 2 == 0 ? 13 : 11;
        static void ArcadeBay(MB mb, int s, int i, List<Vector3> piers)
        {
            var f = Side(mb, s, ArcD); int nb = ArcBays(s); float bay = f.L / nb, u0 = i * bay, u1 = u0 + bay, m = (u0 + u1) / 2f, y0 = SG, y1 = Lvl(1) + 0.12f, w = bay - 0.95f, sp = y0 + 2.45f, ri = 1.72f, k = 1f / StoneTile;
            AW(f, S_STONE, u0, u1, y0, y1, w, sp, ri, 0.7f, 0f, 10); var g = new F { mb = mb, a = f.P(f.L, 0, 0.7f), t = -f.t, n = -f.n, L = f.L, uOff = f.uOff, rnd = f.rnd }; AW(g, S_STONE, f.L - u1, f.L - u0, y0, y1 - 0.4f, w, sp, ri, 0.01f, 0f, 10); ABand(f, C_PLAIN, m, sp, w, sp, ri, 0.2f, 0.1f, 10);
            foreach (float u in new[] { u0, u1 }) { if (u > u0 && i < nb - 1) continue; float pu = Mathf.Clamp(u, 0.47f, f.L - 0.47f); f.Box(C_DARK, pu, y0 + 0.22f, 0.35f, new Vector3(1.08f, 0.44f, 0.84f), 0.5f); f.Box(C_PLAIN, pu, y0 + 0.5f, 0.35f, new Vector3(1.03f, 0.12f, 0.8f), 0.5f); f.Box(C_PLAIN, pu, sp - 0.08f, 0.35f, new Vector3(1.12f, 0.2f, 0.9f), 0.5f); f.Box(C_PLAIN, pu, sp - 0.24f, 0.35f, new Vector3(1.02f, 0.1f, 0.8f), 0.5f); if (piers != null) piers.Add(f.P(pu, y0 + 2.3f, 0.35f)); }
            // diamond of copper between the arches, cornice, planted terrace edge
            f.mb.Box(C_COPPER, f.P(u0, y1 - 0.75f, -0.03f), new Vector3(0.34f, 0.34f, 0.07f), f.Rot * Quaternion.Euler(0, 0, 45f), 1f); f.Box(C_PLAIN, m, y1 - 0.05f, -0.12f, new Vector3(bay, 0.22f, 0.24f), 0.5f); f.Box(C_PLAIN, m, y1 + 0.12f, -0.2f, new Vector3(bay, 0.12f, 0.4f), 0.5f); f.Box(S_STONE, m, y1 + 0.42f, 0.3f, new Vector3(bay, 0.55f, 0.6f)); f.Box(C_PLAIN, m, y1 + 0.72f, 0.3f, new Vector3(bay, 0.08f, 0.7f), 0.5f); f.Box(C_HEDGE, m, y1 + 0.95f, 0.32f, new Vector3(bay - 0.5f, 0.42f, 0.42f), 0.6f);
            float c0 = Mathf.Max(u0, 0.7f), c1 = Mathf.Min(u1, f.L - 0.7f); if (i == 0) c0 = ArcD; if (i == nb - 1) c1 = f.L - ArcD;      // the corner fields belong to the long sides
            if (s % 2 == 0) { c0 = Mathf.Max(u0, 0.7f); c1 = Mathf.Min(u1, f.L - 0.7f); }
            void Flat(int sub, float y, Vector3 nn, float d0) => f.Quad(sub, f.P(c0, y, d0), f.P(c1, y, d0), f.P(c1, y, ArcD), f.P(c0, y, ArcD), nn, new Vector2(c0, d0) * k, new Vector2(c1, d0) * k, new Vector2(c1, ArcD) * k, new Vector2(c0, ArcD) * k);
            if (c1 > c0) { Flat(C_PAVER, y0 + 0.03f, Vector3.up, 0.5f); Flat(S_WHITE, y1 - 0.42f, Vector3.down, 0.7f); Flat(C_PLAIN, y1 + 0.05f, Vector3.up, 0.5f); f.Box(C_PLAIN, u0, y1 - 0.55f, (ArcD + 0.7f) / 2f, new Vector3(0.4f, 0.28f, ArcD - 0.7f), 0.5f); }
            float lz = 2.1f; f.Box(S_METAL, m, y1 - 0.8f, lz, new Vector3(0.03f, 0.76f, 0.03f), 1f); f.Box(C_GOLD, m, y1 - 1.18f, lz, new Vector3(0.3f, 0.05f, 0.3f), 1f); f.Box(C_GLOW, m, y1 - 1.38f, lz, new Vector3(0.22f, 0.34f, 0.22f), 1f); f.Box(C_GOLD, m, y1 - 1.58f, lz, new Vector3(0.3f, 0.05f, 0.3f), 1f); foreach (float x in new[] { -0.13f, 0.13f }) foreach (float z in new[] { -0.13f, 0.13f }) f.Box(C_GOLD, m + x, y1 - 1.38f, lz + z, new Vector3(0.03f, 0.38f, 0.03f), 1f);
        }

        /// <summary>Two-storey entrance portal in the middle of the north side.</summary>
        static void Portal(MB mb, List<Vector3> piers)
        {
            float half = 1.5f * (FX1 - FX0 + 2f * ArcD) / 13f, W = 2f * half, y0 = SG, y1 = SG + 8.7f, D = 1.05f, e = 3.35f, m = half; var f = new F { mb = mb, a = new Vector3(58.5f + half, 0, FZ1 + PortalD), t = Vector3.left, n = Vector3.forward, L = W, uOff = 3f, rnd = new System.Random(4) };
            AW(f, S_STONE, e, W - e, y0, y1, 5.0f, y0 + 3.9f, 3.65f, D, 0f, 16, C_PLAIN); ABand(f, C_PLAIN, m, y0 + 0.6f, 5.0f, y0 + 3.9f, 3.65f, 0.34f, 0.18f, 16); ABand(f, C_PLAIN, m, y0 + 3.9f, 5.95f, y0 + 3.9f, 4.1f, 0.14f, 0.1f, 16);
            for (int q = -1; q <= 1; q += 2)
            {
                float a = q < 0 ? 0f : W - e, c = a + e / 2f; AW(f, S_STONE, a, a + e, y0, y0 + 5.1f, 1.9f, y0 + 2.75f, 1.55f, D, 0f, 10, C_PLAIN); ABand(f, C_PLAIN, c, y0 + 0.6f, 1.9f, y0 + 2.75f, 1.55f, 0.2f, 0.12f, 10); AW(f, S_STONE, a, a + e, y0 + 5.1f, y1, 1.5f, y0 + 6.5f, 1.05f, 0.35f, 0f, 8, C_PLAIN); f.Box(C_PLAIN, c, y0 + 5.15f, -0.1f, new Vector3(e, 0.2f, 0.2f), 0.5f); AFill(f, S_MASH, c, y0 + 5.25f, 1.5f, y0 + 6.5f, 1.05f, 0.3f, new Rect(), 8); ABand(f, C_PLAIN, c, y0 + 5.25f, 1.5f, y0 + 6.5f, 1.05f, 0.14f, 0.08f);
                foreach (float u in new[] { q < 0 ? 0.36f : W - 0.36f, q < 0 ? e : W - e }) { f.Box(C_PLAIN, u, (y0 + y1) / 2f, -0.1f, new Vector3(0.5f, y1 - y0, 0.2f), 0.5f); f.Box(C_DARK, u, y0 + 0.3f, -0.12f, new Vector3(0.66f, 0.6f, 0.34f), 0.5f); f.Box(C_PLAIN, u, y1 - 1.1f, -0.14f, new Vector3(0.66f, 0.18f, 0.34f), 0.5f); f.Box(C_GLOW, u, y0 + 2.5f, -0.27f, new Vector3(0.14f, 0.6f, 0.12f), 1f); f.Box(C_GOLD, u, y0 + 2.84f, -0.27f, new Vector3(0.2f, 0.06f, 0.18f), 1f); f.Box(C_GOLD, u, y0 + 2.16f, -0.27f, new Vector3(0.2f, 0.06f, 0.18f), 1f); if (piers != null) piers.Add(f.P(u, y0 + 2.3f, D / 2f)); }
                // side walls, open to the arcade
                var g = new F { mb = mb, a = q < 0 ? f.P(0, 0, PortalD) : f.P(W, 0, 0), t = q < 0 ? Vector3.forward : Vector3.back, n = q < 0 ? Vector3.right : Vector3.left, L = PortalD, uOff = 9f, rnd = f.rnd }; AW(g, S_STONE, q < 0 ? 0f : 1.3f, q < 0 ? PortalD - 1.3f : PortalD, y0, y0 + 5.1f, 2.3f, y0 + 2.45f, 1.6f, 0.5f, 0f, 10, C_PLAIN); g.Wall(S_STONE, q < 0 ? PortalD - 1.3f : 0f, q < 0 ? PortalD : 1.3f, y0, y0 + 5.1f); g.Wall(S_STONE, 0, PortalD, y0 + 5.1f, y1);
            }
            // tympanum, ceiling, floor, crown
            AFill(f, S_MASH, m, y0 + 3.9f, 5.0f, y0 + 3.9f, 3.65f, 0.7f, new Rect(), 16); f.Box(C_PLAIN, m, y0 + 3.86f, 0.7f, new Vector3(5.0f, 0.34f, 0.36f), 0.5f); f.Box(S_SIGN, m, y0 + 3.67f, 0.66f, new Vector3(4.8f, 0.035f, 0.08f), 1f); for (int i = 0; i < 5; i++) f.mb.Box(C_GOLD, f.P(m - 1.8f + i * 0.9f, y0 + 3.86f, 0.5f), new Vector3(0.2f, 0.2f, 0.05f), f.Rot * Quaternion.Euler(0, 0, 45f), 1f);
            f.Quad(S_WHITE, f.P(0, y1 - 0.5f, D), f.P(W, y1 - 0.5f, D), f.P(W, y1 - 0.5f, PortalD), f.P(0, y1 - 0.5f, PortalD), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); f.Quad(C_PLAIN, f.P(0, y1 + 0.3f, 0), f.P(W, y1 + 0.3f, 0), f.P(W, y1 + 0.3f, PortalD), f.P(0, y1 + 0.3f, PortalD), Vector3.up, Vector2.zero, Vector2.right * 5f, Vector2.one * 5f, Vector2.up * 2f); f.Quad(C_GRANITE, f.P(m - 2.4f, y0 + 0.05f, -3f), f.P(m + 2.4f, y0 + 0.05f, -3f), f.P(m + 2.4f, y0 + 0.05f, PortalD), f.P(m - 2.4f, y0 + 0.05f, PortalD), Vector3.up, Vector2.zero, Vector2.right * 2f, new Vector2(2f, 3.3f), Vector2.up * 3.3f); f.Quad(C_PAVER, f.P(0, y0 + 0.03f, 0), f.P(W, y0 + 0.03f, 0), f.P(W, y0 + 0.03f, PortalD), f.P(0, y0 + 0.03f, PortalD), Vector3.up, Vector2.zero, Vector2.right * 5f, new Vector2(5f, 2f), Vector2.up * 2f);
            mb.Box(C_PLAIN, new Vector3(58.5f, y1 + 0.1f, FZ1 + PortalD / 2f + 0.15f), new Vector3(W + 0.7f, 0.22f, PortalD + 0.7f), Quaternion.identity, 0.5f); mb.Box(C_PLAIN, new Vector3(58.5f, y1 + 0.3f, FZ1 + PortalD / 2f + 0.25f), new Vector3(W + 1.2f, 0.16f, PortalD + 1f), Quaternion.identity, 0.5f); for (float u = 0.2f; u < W; u += 0.6f) f.Box(C_PLAIN, u, y1 - 0.09f, -0.14f, new Vector3(0.24f, 0.2f, 0.28f), 0.5f);
            for (int i = 0; i < 7; i++) Merlon(f, 0.8f + i * (W - 1.6f) / 6f, y1 + 0.38f, 0.1f, i == 3 ? 1.25f : 0.85f); f.Box(C_GOLD, m, y1 + 0.85f, -0.1f, new Vector3(0.5f, 0.5f, 0.08f), 1f); f.mb.Box(C_GOLD, f.P(m, y1 + 0.85f, -0.1f), new Vector3(0.5f, 0.5f, 0.08f), f.Rot * Quaternion.Euler(0, 0, 45f), 1f);
        }

        static void SolarRow(MB mb, float x0, float x1, float z)
        {
            float y = Lvl(FLOORS); var q = Quaternion.Euler(-24f, 0, 0);
            for (float x = x0 + 0.55f; x < x1; x += 1.12f) { mb.Box(S_SOLAR, new Vector3(x, y + 0.82f, z), new Vector3(1.06f, 0.05f, 1.9f), q, 1f); mb.Box(S_WHITE, new Vector3(x, y + 0.79f, z), new Vector3(1.09f, 0.04f, 1.93f), q, 1f); }
            for (float x = x0 + 0.2f; x <= x1; x += 2.2f) { mb.Box(S_FRAME, new Vector3(x, y + 0.62f, z + 0.72f), new Vector3(0.06f, 1.16f, 0.06f), Quaternion.identity, 1f); mb.Box(S_FRAME, new Vector3(x, y + 0.24f, z - 0.75f), new Vector3(0.06f, 0.44f, 0.06f), Quaternion.identity, 1f); mb.Box(C_GRANITE, new Vector3(x, y + 0.08f, z), new Vector3(0.3f, 0.12f, 1.9f), Quaternion.identity, 0.5f); }
        }

        static void RoofPlant(MB mb)
        {
            float y = Lvl(FLOORS), k = 1f / StoneTile; mb.Box(S_ROOF, new Vector3(58.5f, y + 0.01f, -64.5f), new Vector3(FX1 - FX0 - 0.5f, 0.04f, FZ1 - FZ0 - 0.5f), Quaternion.identity, k);
            foreach (float cx in CoreX) { mb.Box(S_STONE, new Vector3(cx, y + 1.7f, CoreZ), new Vector3(6.6f, 3.4f, 7.6f), Quaternion.identity, k); mb.Box(C_PLAIN, new Vector3(cx, y + 3.45f, CoreZ), new Vector3(7.3f, 0.2f, 8.3f), Quaternion.identity, 0.5f); for (int i = 0; i < 11; i++) mb.Box(S_FRAME, new Vector3(cx + 1.6f, y + 0.7f + i * 0.2f, CoreZ + 3.83f), new Vector3(2.4f, 0.05f, 0.14f), Quaternion.Euler(30, 0, 0), 1f); mb.Box(C_WOOD, new Vector3(cx - 1.6f, y + 1.1f, CoreZ + 3.83f), new Vector3(1.0f, 2.1f, 0.06f), Quaternion.identity, 1f); }
            // glass lantern over the stair hall between the cores
            Vector3 c = new Vector3(58.5f, y, CoreZ); mb.Box(C_PLAIN, c + Vector3.up * 0.4f, new Vector3(7f, 0.8f, 7.6f), Quaternion.identity, 0.5f); for (int s = 0; s < 4; s++) { var q = Quaternion.Euler(0, s * 90f, 0); float hw = s % 2 == 0 ? 3.3f : 3.6f, hd = s % 2 == 0 ? 3.6f : 3.3f; Vector3 a = c + q * new Vector3(-hw, 0.8f, hd), b = c + q * new Vector3(hw, 0.8f, hd), t = c + Vector3.up * 3.2f, n = (q * new Vector3(0, hd, 2.4f)).normalized; mb.Tri(S_OFFICE, mb.V(a, n, new Vector2(0, 0.26f)), mb.V(b, n, new Vector2(0.5f, 0.26f)), mb.V(t, n, new Vector2(0.25f, 0.48f))); for (int i = 0; i <= 4; i++) OBox(mb, S_FRAME, Vector3.Lerp(a, b, i / 4f), t, 0.07f, 0.07f); }
            // plant behind a louvred screen in the south east corner: cooling units and water tanks
            for (int i = 0; i < 4; i++) { var p = new Vector3(72.5f + i * 2.1f, y + 0.75f, -80.6f); mb.Box(S_WHITE, p, new Vector3(1.6f, 1.4f, 1.1f), Quaternion.identity, 1f); mb.Tube(S_METAL, new List<Vector3> { p + Vector3.up * 0.7f, p + Vector3.up * 0.82f }, new List<float> { 0.48f, 0.48f }, 16, 1f); mb.Tube(S_TANK, new List<Vector3> { p + new Vector3(0, -0.6f, 2.3f), p + new Vector3(0, 1.0f, 2.3f) }, new List<float> { 0.75f, 0.75f }, 18, 1f); }
            for (int i = 0; i < 14; i++) { mb.Box(S_FRAME, new Vector3(75.8f, y + 0.25f + i * 0.17f, -76.8f), new Vector3(9.6f, 0.04f, 0.16f), Quaternion.Euler(35, 0, 0), 1f); mb.Box(S_FRAME, new Vector3(70.9f, y + 0.25f + i * 0.17f, -79.4f), new Vector3(0.16f, 0.04f, 5.2f), Quaternion.Euler(0, 0, 35), 1f); }
        }

        static void RoofGarden(MB mb)
        {
            float y = Lvl(FLOORS) + 0.03f; mb.Box(C_PAVER, new Vector3(46f, y + 0.03f, -52.3f), new Vector3(20f, 0.08f, 11.2f), Quaternion.identity, 0.4f);      // terrace
            for (int i = 0; i < 6; i++) for (int j = 0; j < 2; j++) mb.Box(C_WOOD, new Vector3(38.5f + i * 2.4f, y + 1.35f, -55.4f + j * 5f), new Vector3(0.17f, 2.6f, 0.17f), Quaternion.identity, 1f);
            for (int j = 0; j < 2; j++) mb.Box(C_WOOD, new Vector3(44.5f, y + 2.7f, -55.4f + j * 5f), new Vector3(13.4f, 0.24f, 0.12f), Quaternion.identity, 1f); for (int i = 0; i < 34; i++) mb.Box(C_WOOD, new Vector3(38.2f + i * 0.385f, y + 2.9f, -52.9f), new Vector3(0.07f, 0.16f, 6.2f), Quaternion.identity, 1f);
            void Bed(float x, float z, float sx, float sz) { mb.Box(C_PLAIN, new Vector3(x, y + 0.27f, z), new Vector3(sx, 0.54f, sz), Quaternion.identity, 0.5f); mb.Box(C_GRASS, new Vector3(x, y + 0.55f, z), new Vector3(sx - 0.2f, 0.04f, sz - 0.2f), Quaternion.identity, 0.25f); mb.Box(C_HEDGE, new Vector3(x, y + 0.8f, z), new Vector3(sx - 0.45f, 0.5f, sz - 0.45f), Quaternion.identity, 0.6f); }
            Bed(46f, -47.3f, 19f, 1.1f); Bed(36.4f, -53f, 1.1f, 9f); Bed(46f, -57.4f, 16f, 1.1f); Bed(35.9f, -70f, 1.3f, 14f); Bed(58.5f, -80.9f, 22f, 1.2f);
            for (int i = 0; i < 3; i++) { float x = 40.5f + i * 4f; mb.Box(C_WOOD, new Vector3(x, y + 0.48f, -52.9f), new Vector3(1.9f, 0.08f, 0.6f), Quaternion.identity, 1f); mb.Box(C_PLAIN, new Vector3(x - 0.7f, y + 0.25f, -52.9f), new Vector3(0.16f, 0.4f, 0.5f), Quaternion.identity, 0.5f); mb.Box(C_PLAIN, new Vector3(x + 0.7f, y + 0.25f, -52.9f), new Vector3(0.16f, 0.4f, 0.5f), Quaternion.identity, 0.5f); }
        }

        /// <summary>Pool, lawns, hedges and benches in front of the block; simpler beds behind it.</summary>
        static int GrandGarden(MB mb)
        {
            float y = SG; Vector3 c = new Vector3(58.5f, y, -29.6f); mb.Box(C_GRANITE, c + new Vector3(0, 0.22f, 3.3f), new Vector3(13f, 0.44f, 0.45f), Quaternion.identity, 0.5f); mb.Box(C_GRANITE, c + new Vector3(0, 0.22f, -3.3f), new Vector3(13f, 0.44f, 0.45f), Quaternion.identity, 0.5f); for (int q = -1; q <= 1; q += 2) mb.Box(C_GRANITE, c + new Vector3(q * 6.3f, 0.22f, 0), new Vector3(0.45f, 0.44f, 6.3f), Quaternion.identity, 0.5f);
            QuadF(mb, C_WATER, c + new Vector3(-6.1f, 0.33f, -3.1f), c + new Vector3(-6.1f, 0.33f, 3.1f), c + new Vector3(6.1f, 0.33f, 3.1f), c + new Vector3(6.1f, 0.33f, -3.1f), 3f, Vector3.up);
            for (int i = 0; i < 3; i++) { float r = 1.5f - i * 0.5f; mb.Tube(C_PLAIN, new List<Vector3> { c + Vector3.up * (0.2f + i * 0.55f), c + Vector3.up * (0.62f + i * 0.55f), c + Vector3.up * (0.72f + i * 0.55f) }, new List<float> { r * 0.35f, r * 0.8f, r }, 28, 0.5f); }
            void Lawn(float x0, float x1, float z0, float z1)
            {
                Vector3 m = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2); mb.Box(C_GRANITE, m + Vector3.up * 0.09f, new Vector3(x1 - x0, 0.18f, z1 - z0), Quaternion.identity, 0.5f); mb.Box(C_GRASS, m + Vector3.up * 0.12f, new Vector3(x1 - x0 - 0.3f, 0.2f, z1 - z0 - 0.3f), Quaternion.identity, 0.25f);
                foreach (float z in new[] { z0 + 0.55f, z1 - 0.55f }) mb.Box(C_HEDGE, new Vector3(m.x, y + 0.48f, z), new Vector3(x1 - x0 - 0.9f, 0.6f, 0.55f), Quaternion.identity, 0.6f); foreach (float x in new[] { x0 + 0.55f, x1 - 0.55f }) mb.Box(C_HEDGE, new Vector3(x, y + 0.48f, m.z), new Vector3(0.55f, 0.6f, z1 - z0 - 0.9f), Quaternion.identity, 0.6f);
            }
            Lawn(21f, 34f, -37f, -27.5f); Lawn(37f, 49f, -37f, -27.5f); Lawn(68f, 80f, -37f, -27.5f); Lawn(83f, 96f, -37f, -27.5f); Lawn(21f, 48f, -99f, -91.5f); Lawn(69f, 96f, -99f, -91.5f); foreach (float x in new[] { 98f, 20f }) { Lawn(x, x + 7f, -61f, -44f); Lawn(x, x + 7f, -85f, -68f); }
            foreach (float x in new[] { 28f, 43f, 74f, 89f }) { mb.Box(C_WOOD, new Vector3(x, y + 0.47f, -26.3f), new Vector3(2f, 0.08f, 0.55f), Quaternion.identity, 1f); foreach (float e in new[] { -0.75f, 0.75f }) mb.Box(C_PLAIN, new Vector3(x + e, y + 0.22f, -26.3f), new Vector3(0.18f, 0.44f, 0.5f), Quaternion.identity, 0.5f); }
            for (int i = 0; i < 8; i++) { float x = i < 4 ? 50.2f : 66.8f, z = -25f - (i % 4) * 3.7f; mb.Box(S_METAL, new Vector3(x, y + 0.45f, z), new Vector3(0.16f, 0.9f, 0.16f), Quaternion.identity, 1f); mb.Box(C_GLOW, new Vector3(x, y + 0.98f, z), new Vector3(0.15f, 0.16f, 0.15f), Quaternion.identity, 1f); mb.Box(S_METAL, new Vector3(x, y + 1.08f, z), new Vector3(0.24f, 0.04f, 0.24f), Quaternion.identity, 1f); }
            return C_WATER;
        }
    }
}
