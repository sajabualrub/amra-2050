using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Amra.EditorTools
{
    /// <summary>Pictures from a temporary camera, to check the look without touching the scene.</summary>
    public static class Shots
    {
        public const string Dir = "C:/Users/(msi)/AppData/Local/Temp/claude/s/659861706230/scratchpad/";
        /// <summary>Several views side by side on one sheet: position, look-at, field of view.</summary>
        public static void Sheet(string file, int w, int h, int cols, params (Vector3 p, Vector3 l, float fov)[] v)
        {
            int rows = (v.Length + cols - 1) / cols; var sheet = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false); var g = new GameObject("TmpShot"); var c = g.AddComponent<Camera>(); c.nearClipPlane = 0.05f; c.farClipPlane = 1500f; var a = g.AddComponent<UniversalAdditionalCameraData>(); a.renderPostProcessing = true; a.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var hdr = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.DefaultHDR); var ldr = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.targetTexture = hdr; var old = RenderTexture.active;
            for (int i = 0; i < v.Length; i++) { g.transform.position = v[i].p; g.transform.rotation = Quaternion.LookRotation(v[i].l - v[i].p, Mathf.Abs((v[i].l - v[i].p).normalized.y) > 0.98f ? Vector3.forward : Vector3.up); c.fieldOfView = v[i].fov; c.Render(); Graphics.Blit(hdr, ldr); RenderTexture.active = ldr; sheet.ReadPixels(new Rect(0, 0, w, h), (i % cols) * w, (rows - 1 - i / cols) * h); }
            RenderTexture.active = old; sheet.Apply(); File.WriteAllBytes(Dir + file + ".jpg", sheet.EncodeToJPG(88)); c.targetTexture = null; RenderTexture.ReleaseTemporary(hdr); RenderTexture.ReleaseTemporary(ldr); Object.DestroyImmediate(sheet); Object.DestroyImmediate(g);
        }
    }
}
