using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra
{
    /// <summary>Material slots (sub-meshes) of a generated car.</summary>
    public enum CarSlot { Paint = 0, Glass = 1, Trim = 2, Alloy = 3, Tyre = 4, HeadLight = 5, TailLight = 6, Plate = 7 }

    public enum CarStyle { Sedan, Suv, Hatchback, Ev }

    /// <summary>Dimensions of a generated car, in metres. Distances marked "from front" are measured from the front bumper.</summary>
    [Serializable]
    public class CarSpec
    {
        public string name = "Car";
        public CarStyle style = CarStyle.Sedan;
        public float length = 4.75f, width = 1.84f, roofHeight = 1.45f, clearance = 0.15f;
        public float wheelRadius = 0.33f, wheelWidth = 0.23f, wheelbase = 2.8f, frontOverhang = 0.95f;
        public float noseHeight = 0.66f, hoodHeight = 0.88f, beltHeight = 0.98f, deckHeight = 0.98f, tailHeight = 0.82f;
        public float windshieldBase = 1.45f, roofFront = 2.15f, roofRear = 3.25f, rearGlassBase = 3.95f;  // from front
        public float tumblehome = 0.78f, squareness = 4.5f;
        public bool glassRoof, lightBar, cladding;

        public float WheelTrack => width / 2f - wheelWidth / 2f - 0.03f;
    }

    /// <summary>
    /// Builds car meshes procedurally: lofted body with wheel arches, greenhouse with pillars and glass,
    /// lights, plate, mirrors, door gaps, and lathe-turned wheels with alloy spokes.
    /// Car origin: centre of the footprint on the ground, +Z forward.
    /// </summary>
    public static class CarModelBuilder
    {
        public const int SlotCount = 8;

        class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<int>[] T = new List<int>[SlotCount];
            public Builder() { for (int i = 0; i < SlotCount; i++) T[i] = new List<int>(); }

            public int Add(Vector3 p) { V.Add(p); return V.Count - 1; }

            public void Tri(int a, int b, int c, Vector3 outward, CarSlot slot)
            {
                var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (n.sqrMagnitude < 1e-14f) return;
                var t = T[(int)slot];
                if (Vector3.Dot(n, outward) < 0f) { t.Add(a); t.Add(c); t.Add(b); }
                else { t.Add(a); t.Add(b); t.Add(c); }
            }

            public void Quad(int a, int b, int c, int d, Vector3 outward, CarSlot slot)
            {
                Tri(a, b, c, outward, slot);
                Tri(a, c, d, outward, slot);
            }

            /// <summary>Flat quad with its own vertices (hard edges), for lights, plates, gaps.</summary>
            public void Patch(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, CarSlot slot)
            {
                Quad(Add(a), Add(b), Add(c), Add(d), outward, slot);
            }

            public void Box(Vector3 center, Vector3 axisX, Vector3 axisY, Vector3 axisZ, Vector3 half, CarSlot slot)
            {
                Vector3 X = axisX.normalized * half.x, Y = axisY.normalized * half.y, Z = axisZ.normalized * half.z;
                Vector3[] dirs = { X, -X, Y, -Y, Z, -Z };
                Vector3[] us = { Y, Y, Z, Z, X, X };
                Vector3[] vs = { Z, Z, X, X, Y, Y };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 c0 = center + dirs[f], u = us[f], v = vs[f];
                    Patch(c0 - u - v, c0 + u - v, c0 + u + v, c0 - u + v, dirs[f], slot);
                }
            }

            public void Append(Builder other, Matrix4x4 m)
            {
                int offset = V.Count;
                foreach (var p in other.V) V.Add(m.MultiplyPoint3x4(p));
                for (int s = 0; s < SlotCount; s++)
                    foreach (int i in other.T[s]) T[s].Add(i + offset);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V);
                var uv = new Vector2[V.Count];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(V[i].z * 0.25f, V[i].y * 0.25f);
                m.uv = uv;
                m.subMeshCount = SlotCount;
                for (int s = 0; s < SlotCount; s++) m.SetTriangles(T[s], s);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        // ------------------------------------------------------------------ helpers

        static float Spow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Piecewise smoothstep through (x, y) keys sorted by x.</summary>
        static float Curve(float x, Vector2[] k)
        {
            if (x <= k[0].x) return k[0].y;
            for (int i = 1; i < k.Length; i++)
                if (x <= k[i].x)
                {
                    float t = (x - k[i - 1].x) / Mathf.Max(1e-5f, k[i].x - k[i - 1].x);
                    return Mathf.Lerp(k[i - 1].y, k[i].y, Smooth(t));
                }
            return k[k.Length - 1].y;
        }

        struct Section { public float yb, yt, w; public float Ym => (yb + yt) * 0.5f; public float Hh => (yt - yb) * 0.5f; }

        class Profile
        {
            readonly CarSpec s;
            readonly Vector2[] top;
            readonly float[] wheelD;
            public Profile(CarSpec spec)
            {
                s = spec;
                float L = s.length;
                bool notch = s.style == CarStyle.Sedan || s.style == CarStyle.Ev;
                var k = new List<Vector2>
                {
                    new Vector2(0f, s.noseHeight),
                    new Vector2(0.4f, Mathf.Lerp(s.noseHeight, s.hoodHeight, 0.82f)),
                    new Vector2(s.windshieldBase, s.hoodHeight),
                    new Vector2(s.roofFront, s.beltHeight),
                };
                if (notch)
                {
                    k.Add(new Vector2(s.rearGlassBase, s.deckHeight));
                    k.Add(new Vector2(L - 0.3f, s.deckHeight));
                }
                else k.Add(new Vector2(L - 0.15f, s.beltHeight));
                k.Add(new Vector2(L, s.tailHeight));
                top = k.ToArray();
                wheelD = new[] { s.frontOverhang, s.frontOverhang + s.wheelbase };
            }

            public float Z(float d) => s.length / 2f - d;

            public Section At(float d)
            {
                float L = s.length;
                float yb = s.clearance + 0.13f * Smooth(1f - d / 0.38f) + 0.16f * Smooth(1f - (L - d) / 0.42f);
                float archR = s.wheelRadius + 0.07f;
                foreach (float wd in wheelD)
                {
                    float dx = d - wd;
                    if (Mathf.Abs(dx) < archR)
                        yb = Mathf.Max(yb, s.wheelRadius + Mathf.Sqrt(archR * archR - dx * dx) * 0.97f);
                }
                float yt = Curve(d, top);
                float w = s.width / 2f * (1f - 0.09f * Smooth(1f - d / 0.5f) - 0.07f * Smooth(1f - (L - d) / 0.45f));
                return new Section { yb = Mathf.Min(yb, yt - 0.08f), yt = yt, w = w };
            }

            public Vector3 Point(float d, float theta, float n)
            {
                var sec = At(d);
                float e = 2f / n;
                return new Vector3(sec.w * Spow(Mathf.Cos(theta), e), sec.Ym + sec.Hh * Spow(Mathf.Sin(theta), e), Z(d));
            }
        }

        // ------------------------------------------------------------------ body

        static void BuildBody(Builder b, CarSpec s, Profile p)
        {
            const int NS = 96, M = 40;
            float n = s.squareness;
            var grid = new int[NS + 1, M];
            for (int i = 0; i <= NS; i++)
            {
                float d = s.length * i / NS;
                for (int j = 0; j < M; j++) grid[i, j] = b.Add(p.Point(d, 2f * Mathf.PI * j / M, n));
            }
            for (int i = 0; i < NS; i++)
            {
                float d = s.length * (i + 0.5f) / NS;
                var sec = p.At(d);
                for (int j = 0; j < M; j++)
                {
                    int j2 = (j + 1) % M;
                    var c = (b.V[grid[i, j]] + b.V[grid[i + 1, j2]]) * 0.5f;
                    var outward = new Vector3(c.x, c.y - sec.Ym, 0f);
                    b.Quad(grid[i, j], grid[i + 1, j], grid[i + 1, j2], grid[i, j2], outward, CarSlot.Paint);
                }
            }
            // end caps (hard edges)
            foreach (int i in new[] { 0, NS })
            {
                float d = s.length * i / NS;
                var sec = p.At(d);
                var dir = i == 0 ? Vector3.forward : Vector3.back;
                int center = b.Add(new Vector3(0f, sec.Ym, p.Z(d)));
                var ring = new int[M];
                for (int j = 0; j < M; j++) ring[j] = b.Add(b.V[grid[i, j]]);
                for (int j = 0; j < M; j++) b.Tri(center, ring[j], ring[(j + 1) % M], dir, CarSlot.Paint);
            }
        }

        static void BuildGreenhouse(Builder b, CarSpec s, Profile p)
        {
            const int NG = 64, PJ = 40;
            float d0 = s.windshieldBase - 0.04f, d1 = s.rearGlassBase + 0.04f;
            var roof = new[]
            {
                new Vector2(d0, 0f), new Vector2(s.roofFront, 1f), new Vector2(s.roofRear, 1f), new Vector2(d1, 0f),
            };
            var grid = new int[NG + 1, PJ + 1];
            var ymid = new float[NG + 1];
            for (int i = 0; i <= NG; i++)
            {
                float d = Mathf.Lerp(d0, d1, i / (float)NG);
                var sec = p.At(d);
                float baseY = sec.yt - 0.02f;
                float t = Curve(d, roof);
                float shaped = d < s.roofFront ? Mathf.Pow(t, 0.8f) : Mathf.Pow(t, 0.7f);
                float h = Mathf.Max(0.002f, (s.roofHeight - baseY) * shaped);
                float wb = sec.w * 0.95f, wt = sec.w * s.tumblehome;
                ymid[i] = baseY;
                for (int j = 0; j <= PJ; j++)
                {
                    float phi = Mathf.PI * j / PJ;
                    float c = Mathf.Cos(phi), sn = Mathf.Max(0f, Mathf.Sin(phi));   // Sin(PI) is slightly negative: Pow would give NaN
                    float lift = Mathf.Pow(sn, 0.4f);
                    float x = Spow(c, 0.4f) * Mathf.Lerp(wb, wt, lift) * Mathf.Lerp(1f, 0.92f, 1f - t);
                    grid[i, j] = b.Add(new Vector3(x, baseY + h * lift, p.Z(d)));
                }
            }
            float bPillar = Mathf.Lerp(s.roofFront, s.roofRear, s.style == CarStyle.Hatchback ? 0.42f : 0.48f);
            for (int i = 0; i < NG; i++)
            {
                float d = Mathf.Lerp(d0, d1, (i + 0.5f) / NG);
                for (int j = 0; j < PJ; j++)
                {
                    float phi = (j + 0.5f) * 180f / PJ;
                    float side = Mathf.Min(phi, 180f - phi);           // 0 at the belt, 90 on the roof centre
                    CarSlot slot = CarSlot.Glass;
                    bool roofZone = d > s.roofFront + 0.06f && d < s.roofRear - 0.06f;
                    if (side < 4f) slot = CarSlot.Trim;                                         // window seal
                    else if (roofZone && side > 58f) slot = s.glassRoof ? CarSlot.Glass : CarSlot.Paint;
                    else if (roofZone && side > 46f) slot = s.glassRoof ? CarSlot.Trim : CarSlot.Paint;   // roof edge
                    else if (d < s.roofFront + 0.1f && side > 13f && side < 25f) slot = s.style == CarStyle.Ev ? CarSlot.Trim : CarSlot.Paint; // A-pillar
                    else if (d > s.roofRear - 0.12f && side > 9f && side < (s.style == CarStyle.Sedan ? 40f : 24f)) slot = CarSlot.Paint; // C/D-pillar
                    else if (Mathf.Abs(d - bPillar) < 0.06f && side < 58f) slot = CarSlot.Trim; // B-pillar
                    var c = (b.V[grid[i, j]] + b.V[grid[i + 1, j + 1]]) * 0.5f;
                    var outward = new Vector3(c.x, c.y - ymid[i] + 0.05f, 0f);
                    b.Quad(grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], outward, slot);
                }
            }
        }

        static void BuildDetails(Builder b, CarSpec s, Profile p)
        {
            float L = s.length;
            // ---- front face
            var f = p.At(0f);
            float zf = L / 2f + 0.006f;
            Vector3 F(float xr, float yr) => new Vector3(f.w * xr, f.Ym + f.Hh * yr, zf);
            if (s.lightBar)
            {
                b.Patch(F(-0.9f, 0.5f), F(0.9f, 0.5f), F(0.9f, 0.6f), F(-0.9f, 0.6f), Vector3.forward, CarSlot.HeadLight);
                foreach (float sx in new[] { -1f, 1f })
                    b.Patch(F(sx * 0.62f, 0.18f), F(sx * 0.9f, 0.18f), F(sx * 0.9f, 0.4f), F(sx * 0.62f, 0.4f), Vector3.forward, CarSlot.HeadLight);
                b.Patch(F(-0.5f, -0.72f), F(0.5f, -0.72f), F(0.5f, -0.3f), F(-0.5f, -0.3f), Vector3.forward, CarSlot.Trim);
            }
            else
            {
                foreach (float sx in new[] { -1f, 1f })
                    b.Patch(F(sx * 0.52f, 0.12f), F(sx * 0.92f, 0.18f), F(sx * 0.92f, 0.62f), F(sx * 0.52f, 0.5f), Vector3.forward, CarSlot.HeadLight);
                b.Patch(F(-0.46f, -0.05f), F(0.46f, -0.05f), F(0.46f, 0.45f), F(-0.46f, 0.45f), Vector3.forward, CarSlot.Trim);   // grille
                b.Patch(F(-0.6f, -0.8f), F(0.6f, -0.8f), F(0.6f, -0.45f), F(-0.6f, -0.45f), Vector3.forward, CarSlot.Trim);       // lower intake
            }
            b.Patch(F(-0.24f, -0.42f), F(0.24f, -0.42f), F(0.24f, -0.12f), F(-0.24f, -0.12f), Vector3.forward * 1.01f, CarSlot.Plate);

            // ---- rear face
            var r = p.At(L);
            float zr = -L / 2f - 0.006f;
            Vector3 R(float xr, float yr) => new Vector3(r.w * xr, r.Ym + r.Hh * yr, zr);
            if (s.style == CarStyle.Suv)
            {
                foreach (float sx in new[] { -1f, 1f })
                    b.Patch(R(sx * 0.7f, -0.05f), R(sx * 0.93f, -0.05f), R(sx * 0.93f, 0.75f), R(sx * 0.7f, 0.75f), Vector3.back, CarSlot.TailLight);
            }
            else
            {
                float y0 = s.lightBar ? 0.42f : 0.3f, y1 = s.lightBar ? 0.55f : 0.62f;
                b.Patch(R(-0.93f, y0), R(0.93f, y0), R(0.93f, y1), R(-0.93f, y1), Vector3.back, CarSlot.TailLight);
            }
            b.Patch(R(-0.26f, -0.5f), R(0.26f, -0.5f), R(0.26f, -0.1f), R(-0.26f, -0.1f), Vector3.back, CarSlot.Plate);
            b.Patch(R(-0.85f, -0.95f), R(0.85f, -0.95f), R(0.85f, -0.62f), R(-0.85f, -0.62f), Vector3.back, CarSlot.Trim); // diffuser

            // ---- side details: door gaps, cladding, mirrors
            float n = s.squareness;
            var gaps = new List<float> { s.windshieldBase + 0.05f, Mathf.Lerp(s.roofFront, s.roofRear, 0.48f) };
            if (s.style != CarStyle.Ev) gaps.Add(Mathf.Min(s.rearGlassBase, s.roofRear + 0.25f));
            foreach (float side in new[] { 0f, Mathf.PI })
            {
                foreach (float gd in gaps)
                    for (int k = 0; k < 10; k++)
                    {
                        float t0 = Mathf.Lerp(-0.62f, 0.62f, k / 10f), t1 = Mathf.Lerp(-0.62f, 0.62f, (k + 1) / 10f);
                        Vector3 a = p.Point(gd - 0.006f, side + t0, n), bb = p.Point(gd + 0.006f, side + t0, n);
                        Vector3 c = p.Point(gd + 0.006f, side + t1, n), d = p.Point(gd - 0.006f, side + t1, n);
                        var o = new Vector3(Mathf.Cos(side), 0f, 0f) * 0.003f;
                        b.Patch(a + o, bb + o, c + o, d + o, o, CarSlot.Trim);
                    }
                if (s.cladding)
                {
                    float sign = side == 0f ? 1f : -1f;
                    for (int i = 0; i < 80; i++)
                    {
                        float d0 = 0.15f + (L - 0.3f) * i / 80f, d1 = 0.15f + (L - 0.3f) * (i + 1) / 80f;
                        float ta = side - sign * 1.25f, tb = side - sign * 0.95f;
                        var o = new Vector3(sign, -0.4f, 0f) * 0.004f;
                        b.Patch(p.Point(d0, ta, n) + o, p.Point(d1, ta, n) + o, p.Point(d1, tb, n) + o, p.Point(d0, tb, n) + o, o, CarSlot.Trim);
                    }
                }
                // mirror
                float sgn = side == 0f ? 1f : -1f;
                var ms = p.At(s.windshieldBase + 0.15f);
                var mc = new Vector3(sgn * (ms.w + 0.1f), ms.yt + 0.12f, p.Z(s.windshieldBase + 0.15f));
                b.Box(mc, Vector3.right, Vector3.up, Vector3.forward, new Vector3(0.1f, 0.06f, 0.07f), CarSlot.Paint);
                b.Box(mc + new Vector3(sgn * 0.002f, 0f, -0.072f), Vector3.right, Vector3.up, Vector3.forward, new Vector3(0.085f, 0.048f, 0.004f), CarSlot.Glass);
            }
        }

        // ------------------------------------------------------------------ wheel

        /// <summary>Wheel with its axle on local Y (like Unity's cylinder); the rim faces +Y when rimSide = +1.</summary>
        public static Mesh BuildWheelMesh(CarSpec s, float rimSide, string name) => BuildWheel(s, rimSide).ToMesh(name);

        static Builder BuildWheel(CarSpec s, float rimSide)
        {
            var b = new Builder();
            float R = s.wheelRadius, hw = s.wheelWidth / 2f, rIn = R * 0.68f;
            const int SEG = 40;
            // tyre: lathe of a rounded profile (r, y)
            var prof = new[]
            {
                new Vector2(rIn, -hw), new Vector2(R - 0.035f, -hw), new Vector2(R - 0.008f, -hw + 0.025f), new Vector2(R, -hw + 0.05f),
                new Vector2(R, hw - 0.05f), new Vector2(R - 0.008f, hw - 0.025f), new Vector2(R - 0.035f, hw), new Vector2(rIn, hw),
            };
            var g = new int[SEG + 1, prof.Length];
            for (int i = 0; i <= SEG; i++)
            {
                float a = 2f * Mathf.PI * i / SEG;
                for (int j = 0; j < prof.Length; j++) g[i, j] = b.Add(new Vector3(Mathf.Cos(a) * prof[j].x, prof[j].y, Mathf.Sin(a) * prof[j].x));
            }
            for (int i = 0; i < SEG; i++)
                for (int j = 0; j < prof.Length - 1; j++)
                {
                    var c = (b.V[g[i, j]] + b.V[g[i + 1, j + 1]]) * 0.5f;
                    b.Quad(g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1], c, CarSlot.Tyre);
                }

            Vector3 P(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            void Ring(float r0, float r1, float y, Vector3 o, CarSlot slot)
            {
                for (int i = 0; i < SEG; i++)
                {
                    float a0 = 2f * Mathf.PI * i / SEG, a1 = 2f * Mathf.PI * (i + 1) / SEG;
                    b.Patch(P(a0, r0, y), P(a1, r0, y), P(a1, r1, y), P(a0, r1, y), o, slot);
                }
            }
            float sd = rimSide;
            var outY = new Vector3(0f, sd, 0f);
            Ring(0f, rIn, sd * hw * 0.3f, outY, CarSlot.Trim);             // dark wheel well behind the spokes
            Ring(0f, rIn, -sd * hw * 0.5f, -outY, CarSlot.Trim);           // inner face
            Ring(rIn - 0.03f, rIn + 0.004f, sd * hw * 0.93f, outY, CarSlot.Alloy);   // rim lip
            // barrel between lip and well
            for (int i = 0; i < SEG; i++)
            {
                float a0 = 2f * Mathf.PI * i / SEG, a1 = 2f * Mathf.PI * (i + 1) / SEG;
                var o = -(P(a0, 1f, 0f) + P(a1, 1f, 0f));
                b.Patch(P(a0, rIn - 0.03f, sd * hw * 0.93f), P(a1, rIn - 0.03f, sd * hw * 0.93f), P(a1, rIn - 0.03f, sd * hw * 0.3f), P(a0, rIn - 0.03f, sd * hw * 0.3f), o, CarSlot.Alloy);
            }
            // spokes
            const int SPOKES = 5;
            for (int k = 0; k < SPOKES; k++)
            {
                float a = 2f * Mathf.PI * k / SPOKES;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var tangent = Vector3.Cross(Vector3.up, radial);
                float r0 = 0.06f, r1 = rIn - 0.025f;
                var center = radial * ((r0 + r1) / 2f) + Vector3.up * sd * hw * 0.72f;
                b.Box(center, radial, tangent, Vector3.up, new Vector3((r1 - r0) / 2f, 0.028f, 0.022f), CarSlot.Alloy);
            }
            Ring(0f, 0.075f, sd * hw * 0.8f, outY, CarSlot.Alloy);           // hub cap
            return b;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Body only (no wheels): for the drivable car, whose wheels are animated separately.</summary>
        public static Mesh BuildBodyMesh(CarSpec s)
        {
            var b = new Builder();
            var p = new Profile(s);
            BuildBody(b, s, p);
            BuildGreenhouse(b, s, p);
            BuildDetails(b, s, p);
            return b.ToMesh(s.name + "_Body");
        }

        /// <summary>Body and four static wheels in one mesh: cheap enough for traffic.</summary>
        public static Mesh BuildCompleteMesh(CarSpec s)
        {
            var b = new Builder();
            var p = new Profile(s);
            BuildBody(b, s, p);
            BuildGreenhouse(b, s, p);
            BuildDetails(b, s, p);
            var left = BuildWheel(s, 1f);
            var right = BuildWheel(s, -1f);
            float zf = s.length / 2f - s.frontOverhang, zr = zf - s.wheelbase;
            foreach (float z in new[] { zf, zr })
                foreach (float x in new[] { -s.WheelTrack, s.WheelTrack })
                {
                    var m = Matrix4x4.TRS(new Vector3(x, s.wheelRadius, z), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                    b.Append(x < 0f ? left : right, m);
                }
            return b.ToMesh(s.name + "_Complete");
        }

        public static CarSpec[] DefaultSpecs() => new[]
        {
            new CarSpec { name = "Sedan", style = CarStyle.Sedan },
            new CarSpec
            {
                name = "SUV", style = CarStyle.Suv, length = 4.7f, width = 1.9f, roofHeight = 1.72f, clearance = 0.22f,
                wheelRadius = 0.38f, wheelWidth = 0.25f, wheelbase = 2.8f, frontOverhang = 0.92f,
                noseHeight = 0.84f, hoodHeight = 1.06f, beltHeight = 1.14f, deckHeight = 1.14f, tailHeight = 1.08f,
                windshieldBase = 1.3f, roofFront = 1.95f, roofRear = 4.15f, rearGlassBase = 4.55f, tumblehome = 0.86f, squareness = 5.5f, cladding = true,
            },
            new CarSpec
            {
                name = "Hatchback", style = CarStyle.Hatchback, length = 4.1f, width = 1.76f, roofHeight = 1.48f,
                wheelRadius = 0.31f, wheelWidth = 0.21f, wheelbase = 2.6f, frontOverhang = 0.85f,
                noseHeight = 0.64f, hoodHeight = 0.87f, beltHeight = 0.97f, deckHeight = 0.97f, tailHeight = 0.9f,
                windshieldBase = 1.2f, roofFront = 1.85f, roofRear = 3.5f, rearGlassBase = 3.98f, tumblehome = 0.8f,
            },
            new CarSpec
            {
                name = "AmraEV", style = CarStyle.Ev, length = 4.7f, width = 1.9f, roofHeight = 1.42f,
                wheelRadius = 0.36f, wheelWidth = 0.25f, wheelbase = 2.9f, frontOverhang = 0.9f,
                noseHeight = 0.6f, hoodHeight = 0.82f, beltHeight = 0.93f, deckHeight = 0.93f, tailHeight = 0.88f,
                windshieldBase = 1.2f, roofFront = 2.0f, roofRear = 3.3f, rearGlassBase = 4.25f, tumblehome = 0.76f,
                glassRoof = true, lightBar = true,
            },
        };
    }
}
