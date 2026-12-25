using System.IO;
using UnityEngine;

namespace Amra.EditorTools
{
    /// <summary>Puts saved screenshots side by side in one small picture.</summary>
    public static class ShotSheet
    {
        public static void Make(string file, params string[] names)
        {
            int rows = (names.Length + 2) / 3; var s = new Texture2D(1920, 360 * rows, TextureFormat.RGB24, false); for (int i = 0; i < names.Length; i++) { var p = Shots.Dir + "t_" + names[i] + ".png"; if (!File.Exists(p)) continue; var q = new Texture2D(2, 2); q.LoadImage(File.ReadAllBytes(p)); var r = RenderTexture.GetTemporary(640, 360, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(q, r); RenderTexture.active = r; s.ReadPixels(new Rect(0, 0, 640, 360), i % 3 * 640, 360 * (rows - 1 - i / 3)); RenderTexture.active = null; RenderTexture.ReleaseTemporary(r); Object.DestroyImmediate(q); } File.WriteAllBytes(Shots.Dir + file + ".jpg", s.EncodeToJPG(88)); Object.DestroyImmediate(s);
        }
    }
}
