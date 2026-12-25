using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Amra.EditorTools
{
    /// <summary>Imports the Mixamo character + clips, builds the player Animator, and bakes the Jordan-kit stadium crowd.</summary>
    public static class CharacterSetup
    {
        public const int Version = 1;
        const string Root = "Assets/Amra/Characters";
        const string RemyPath = Root + "/Remy/Remy.fbx";
        const string AnimDir = Root + "/Anims";
        const string MatDir = Root + "/Materials";
        const string CrowdDir = "Assets/Amra/Meshes/Crowd";

        // ------------------------------------------------------------------ 1. import settings
        public static string Import()
        {
            var log = "";
            var mi = (ModelImporter)AssetImporter.GetAtPath(RemyPath);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.materialSearch = ModelImporterMaterialSearch.Local;
            string texDir = Root + "/Remy/Textures";
            if (!AssetDatabase.IsValidFolder(texDir)) AssetDatabase.CreateFolder(Root + "/Remy", "Textures");
            mi.ExtractTextures(texDir);
            mi.SaveAndReimport();
            AssetDatabase.Refresh();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(RemyPath);
            Avatar av = null;
            foreach (var o in avatar) if (o is Avatar a) av = a;
            log += "avatar " + (av ? av.name + " human=" + av.isHuman : "none") + "\n";

            foreach (var f in Directory.GetFiles(AnimDir, "*.fbx"))
            {
                string p = f.Replace('\\', '/');
                var ai = (ModelImporter)AssetImporter.GetAtPath(p);
                ai.animationType = ModelImporterAnimationType.Human;
                ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                ai.sourceAvatar = av;
                ai.materialImportMode = ModelImporterMaterialImportMode.None;
                ai.importAnimation = true;
                var clips = ai.defaultClipAnimations;
                bool jump = p.Contains("Jump");
                bool sit = p.Contains("Sitting");
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].name = Path.GetFileNameWithoutExtension(p).Replace("Remy@", "");
                    clips[i].loopTime = !jump;
                    clips[i].loopPose = !jump;
                    clips[i].lockRootRotation = true; clips[i].keepOriginalOrientation = true;
                    clips[i].lockRootHeightY = true; clips[i].keepOriginalPositionY = true;
                    clips[i].lockRootPositionXZ = sit || p.Contains("Idle"); clips[i].keepOriginalPositionXZ = true;
                }
                ai.clipAnimations = clips;
                ai.SaveAndReimport();
                log += "clip " + p + "\n";
            }
            return log;
        }

        // ------------------------------------------------------------------ 2. URP materials
        static Material Mat(string name, Texture tex, Color c, float smooth, Texture normal = null)
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
            string p = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D FindTex(string part, string kind)
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Remy/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                string n = Path.GetFileNameWithoutExtension(p).ToLower();
                if (n.Contains(part.ToLower()) && n.Contains(kind.ToLower())) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            return null;
        }

        static void MarkNormal(Texture2D t)
        {
            if (!t) return;
            var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        }

        public struct Mats { public Material body, top, bottom, hair, shoes, lash; }

        public static Mats Materials()
        {
            string[] parts = { "Body", "Top", "Bottom", "Hair", "Shoes" };
            foreach (var p in parts) MarkNormal(FindTex(p, "normal"));
            var r = new Mats
            {
                body = Mat("Remy_Body", FindTex("Body", "diffuse"), Color.white, 0.35f, FindTex("Body", "normal")),
                top = Mat("Remy_Top", FindTex("Top", "diffuse"), Color.white, 0.25f, FindTex("Top", "normal")),
                bottom = Mat("Remy_Bottoms", FindTex("Bottom", "diffuse"), Color.white, 0.2f, FindTex("Bottom", "normal")),
                hair = Mat("Remy_Hair", FindTex("Hair", "diffuse"), Color.white, 0.4f, FindTex("Hair", "normal")),
                shoes = Mat("Remy_Shoes", FindTex("Shoes", "diffuse"), Color.white, 0.45f, FindTex("Shoes", "normal")),
            };
            r.lash = Mat("Remy_Lash", FindTex("Body", "diffuse"), new Color(0.05f, 0.04f, 0.03f), 0.1f);
            AssetDatabase.SaveAssets();
            return r;
        }

        static Material For(Mats m, string smr)
        {
            switch (smr)
            {
                case "Tops": return m.top;
                case "Bottoms": return m.bottom;
                case "Hair": return m.hair;
                case "Shoes": return m.shoes;
                case "Eyelashes": return m.lash;
                default: return m.body;
            }
        }

        static void ApplyMats(GameObject go, Mats m)
        {
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.sharedMaterial = For(m, r.name);
        }

        static AnimationClip Clip(string file)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AnimDir + "/" + file + ".fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) return c;
            return null;
        }

        // ------------------------------------------------------------------ 3. player
        public static string Player()
        {
            var m = Materials();
            string cp = Root + "/AmraPlayer.controller";
            AssetDatabase.DeleteAsset(cp);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(cp);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            var ps = ac.parameters; ps[1].defaultBool = true; ac.parameters = ps;
            var sm = ac.layers[0].stateMachine;
            var loco = ac.CreateBlendTreeInController("Locomotion", out BlendTree bt, 0);
            bt.blendParameter = "Speed"; bt.useAutomaticThresholds = false;
            bt.AddChild(Clip("Remy@Breathing Idle"), 0f);
            bt.AddChild(Clip("Loco_Walk"), 2.2f);
            bt.AddChild(Clip("Loco_Run"), 7.5f);
            var jump = sm.AddState("Jump");
            jump.motion = Clip("Loco_Jump");
            jump.speed = 1.25f;
            var tj = loco.AddTransition(jump); tj.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded"); tj.hasExitTime = false; tj.duration = 0.12f; tj.offset = 0.28f;
            var tl = jump.AddTransition(loco); tl.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); tl.hasExitTime = false; tl.duration = 0.18f;
            sm.defaultState = loco;
            AssetDatabase.SaveAssets();

            var pc = Object.FindFirstObjectByType<Amra.PlayerController>(FindObjectsInactive.Include);
            if (!pc) return "no player";
            var player = pc.transform;
            var old = player.Find("Avatar"); if (old) Object.DestroyImmediate(old.gameObject);
            // strip the capsule visuals (VehicleInteraction re-enables every child renderer on exit)
            foreach (var r in player.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh && (mf.sharedMesh.name.Contains("Capsule") || mf.sharedMesh.name.Contains("Cube") || mf.sharedMesh.name.Contains("Sphere")))
                { Object.DestroyImmediate(mf); Object.DestroyImmediate(r); }
            }
            var cc = player.GetComponent<CharacterController>();
            float feet = cc.center.y - cc.height * 0.5f;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RemyPath);
            var av = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player);
            av.name = "Avatar";
            av.transform.localPosition = new Vector3(0, feet, 0);
            av.transform.localRotation = Quaternion.identity;
            ApplyMats(av, m);
            var anim = av.GetComponent<Animator>(); if (!anim) anim = av.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var r in av.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
            var pa = av.GetComponent<Amra.PlayerAvatar>(); if (!pa) pa = av.AddComponent<Amra.PlayerAvatar>();
            pa.anim = anim;

            // scale the character to 1.78 m
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            float h = head ? (head.position.y - av.transform.position.y) + 0.12f : 1.8f;
            float s = 1.78f / Mathf.Max(0.1f, h);
            av.transform.localScale = Vector3.one * s;
            return "player avatar ok, height " + h.ToString("F2") + " scale " + s.ToString("F3") + " feet " + feet;
        }

        // ------------------------------------------------------------------ 4. crowd
        class Baked { public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int>[] t = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() }; }

        static int SubOf(string smr)
        {
            switch (smr)
            {
                case "Tops": return 1;
                case "Bottoms": return 2;
                case "Hair": return 3;
                case "Shoes": return 4;
                case "Eyelashes": return -1;
                default: return 0;
            }
        }

        static Baked BakeFrame(GameObject go, float scale)
        {
            var b = new Baked();
            var root = go.transform;
            var tmp = new Mesh();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int sub = SubOf(smr.name);
                if (sub < 0) continue;
                smr.BakeMesh(tmp, true);
                var M = root.worldToLocalMatrix * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                int o = b.v.Count;
                var vs = tmp.vertices; var ns = tmp.normals; var us = tmp.uv;
                float push = sub == 3 ? 0.012f : 0f;   // hair shell pushed out to cover the scalp
                for (int i = 0; i < vs.Length; i++)
                {
                    b.v.Add(M.MultiplyPoint3x4(vs[i] + ns[i] * push) * scale);
                    b.n.Add(M.MultiplyVector(ns[i]).normalized);
                    b.uv.Add(i < us.Length ? us[i] : Vector2.zero);
                }
                foreach (int i in tmp.triangles) b.t[sub].Add(o + i);
            }
            Object.DestroyImmediate(tmp);
            return b;
        }

        /// <summary>Vertex clustering decimation (per submesh, so materials keep their boundaries).</summary>
        static Baked Cluster(Baked src, float cell)
        {
            var dst = new Baked();
            for (int s = 0; s < 5; s++)
            {
                var map = new Dictionary<long, int>();
                var remap = new Dictionary<int, int>();
                var tri = src.t[s];
                foreach (int vi in tri)
                {
                    if (remap.ContainsKey(vi)) continue;
                    Vector3 p = src.v[vi];
                    long key = ((long)Mathf.FloorToInt(p.x / cell) + 4096) << 42 | ((long)Mathf.FloorToInt(p.y / cell) + 4096) << 21 | ((long)Mathf.FloorToInt(p.z / cell) + 4096);
                    if (!map.TryGetValue(key, out int ni))
                    {
                        ni = dst.v.Count; map[key] = ni;
                        dst.v.Add(p); dst.n.Add(src.n[vi]); dst.uv.Add(src.uv[vi]);
                    }
                    else dst.n[ni] += src.n[vi];
                    remap[vi] = ni;
                }
                for (int i = 0; i + 2 < tri.Count; i += 3)
                {
                    int a = remap[tri[i]], b = remap[tri[i + 1]], c = remap[tri[i + 2]];
                    if (a == b || b == c || a == c) continue;
                    dst.t[s].Add(a); dst.t[s].Add(b); dst.t[s].Add(c);
                }
            }
            for (int i = 0; i < dst.n.Count; i++) dst.n[i] = dst.n[i].normalized;
            return dst;
        }

        static Mesh Save(Baked b, string name)
        {
            if (!AssetDatabase.IsValidFolder(CrowdDir)) AssetDatabase.CreateFolder("Assets/Amra/Meshes", "Crowd");
            string p = CrowdDir + "/" + name + ".asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            bool isNew = !m;
            if (isNew) m = new Mesh();
            m.Clear();
            m.name = name;
            m.indexFormat = b.v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv);
            m.subMeshCount = 5;
            for (int s = 0; s < 5; s++) m.SetTriangles(b.t[s], s);
            m.RecalculateBounds(); m.RecalculateTangents();
            m.UploadMeshData(false);
            if (isNew) AssetDatabase.CreateAsset(m, p); else EditorUtility.SetDirty(m);
            return m;
        }

        public static string Crowd()
        {
            var m = Materials();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RemyPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            var anim = go.GetComponent<Animator>();
            string log = "";

            string[] files = { "Remy@Sitting Idle", "Remy@Sitting Clap", "Remy@Cheering While Sitting" };
            int[] frameCount = { 6, 10, 10 };
            var clips = new List<Amra.StadiumCrowd.Clip>();
            var hipOff = new List<Vector3>();
            float scale = 1f;
            for (int c = 0; c < files.Length; c++)
            {
                var clip = Clip(files[c]);
                if (!clip) { log += "missing " + files[c] + "\n"; continue; }
                var cc = new Amra.StadiumCrowd.Clip { near = new Mesh[frameCount[c]], far = new Mesh[frameCount[c]] };
                cc.fps = frameCount[c] / Mathf.Max(0.3f, clip.length);
                for (int f = 0; f < frameCount[c]; f++)
                {
                    clip.SampleAnimation(go, clip.length * f / frameCount[c]);
                    if (c == 0 && f == 0)
                    {
                        var head = anim.GetBoneTransform(HumanBodyBones.Head);
                        var hips0 = anim.GetBoneTransform(HumanBodyBones.Hips);
                        float sitHead = head.position.y - hips0.position.y;   // hip->head while seated (~0.75 m at real scale)
                        scale = 0.72f / Mathf.Max(0.05f, sitHead);
                        log += "hip->head " + sitHead.ToString("F3") + " scale " + scale.ToString("F3") + "\n";
                    }
                    if (f == 0)
                    {
                        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                        hipOff.Add(go.transform.InverseTransformPoint(hips.position) * scale);
                    }
                    var bk = BakeFrame(go, scale);
                    var lo = Cluster(bk, 0.012f);
                    var fa = Cluster(bk, 0.055f);
                    cc.near[f] = Save(lo, "Fan_" + c + "_" + f + "_near");
                    cc.far[f] = Save(fa, "Fan_" + c + "_" + f + "_far");
                    if (f == 0) log += files[c] + " verts " + bk.v.Count + " near " + lo.v.Count + " far " + fa.v.Count + "\n";
                }
                clips.Add(cc);
            }
            Object.DestroyImmediate(go);

            // fan materials: two skin tones, Jordan kit white (home) + red (away)
            var skin = new[]
            {
                Mat("Fan_Skin_A", m.body.GetTexture("_BaseMap"), new Color(0.93f, 0.83f, 0.75f), 0.3f),
                Mat("Fan_Skin_B", m.body.GetTexture("_BaseMap"), new Color(0.74f, 0.58f, 0.48f), 0.3f),
            };
            var kit = new[]
            {
                Mat("Fan_Kit_JordanWhite", null, new Color(0.93f, 0.93f, 0.92f), 0.35f),
                Mat("Fan_Kit_JordanRed", null, new Color(0.72f, 0.04f, 0.08f), 0.35f),
            };
            var bottoms = Mat("Fan_Bottoms", null, new Color(0.13f, 0.15f, 0.2f), 0.15f, m.bottom.GetTexture("_BumpMap"));
            var hair = Mat("Fan_Hair", null, new Color(0.075f, 0.058f, 0.048f), 0.3f, m.hair.GetTexture("_BumpMap"));
            var shoes = Mat("Fan_Shoes", m.shoes.GetTexture("_BaseMap"), Color.white, 0.4f);

            // seats
            var seats = StadiumBuilder.SeatSpots();
            var rnd = new System.Random(2050);
            var mats = new List<Matrix4x4>(); var cl = new List<byte>(); var sk = new List<byte>(); var kt = new List<byte>(); var ph = new List<byte>();
            foreach (var s in seats)
            {
                double fill = s.tier == 0 ? 0.62 - s.row * 0.006 : 0.48 - s.row * 0.005;
                if (rnd.NextDouble() > fill) continue;
                int c = rnd.Next(10) < 3 ? 0 : (rnd.Next(2) == 0 ? 1 : 2);
                if (c >= clips.Count) c = 0;
                var rot = Quaternion.LookRotation(s.face, Vector3.up) * Quaternion.Euler(0, (float)(rnd.NextDouble() * 16 - 8), 0);
                Vector3 pos = s.hip + Vector3.up * 0.1f - rot * hipOff[c];
                float sc = 0.94f + (float)rnd.NextDouble() * 0.12f;
                mats.Add(Matrix4x4.TRS(pos, rot, Vector3.one * sc));
                cl.Add((byte)c);
                sk.Add((byte)(rnd.Next(3) == 0 ? 1 : 0));
                kt.Add((byte)(rnd.Next(100) < 55 ? 0 : 1));
                ph.Add((byte)rnd.Next(3));
            }

            var show = Object.FindFirstObjectByType<Amra.StadiumShow>(FindObjectsInactive.Include);
            Transform parent = show ? show.transform : null;
            var existing = Object.FindFirstObjectByType<Amra.StadiumCrowd>(FindObjectsInactive.Include);
            GameObject cgo = existing ? existing.gameObject : new GameObject("StadiumCrowd");
            if (!existing && parent) cgo.transform.SetParent(parent, false);
            var crowd = cgo.GetComponent<Amra.StadiumCrowd>(); if (!crowd) crowd = cgo.AddComponent<Amra.StadiumCrowd>();
            crowd.clips = clips.ToArray();
            crowd.skin = skin; crowd.kit = kit; crowd.bottoms = bottoms; crowd.hair = hair; crowd.shoes = shoes;
            crowd.fan = mats.ToArray(); crowd.clipOf = cl.ToArray(); crowd.skinOf = sk.ToArray(); crowd.kitOf = kt.ToArray(); crowd.phaseOf = ph.ToArray();
            crowd.Rebuild();
            EditorUtility.SetDirty(crowd);
            AssetDatabase.SaveAssets();
            log += "seats " + seats.Count + " fans " + mats.Count + " parent " + (parent ? parent.name : "none");
            return log;
        }
    }
}
