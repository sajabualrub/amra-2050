using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Amra.EditorTools
{
    /// <summary>Pictures of the story's house and pipe without starting the game.</summary>
    public static class StoryLook
    {
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
        public static void House(string name, float year, int cols, params (Vector3 p, Vector3 l, float fov)[] v)
        {
            var g = Object.Instantiate(Object.FindFirstObjectByType<WaterStory>().gameObject); g.name = "TEMP_Story"; g.hideFlags = HideFlags.DontSave; var s = g.GetComponent<WaterStory>(); var sun = Sun(2.2f);
            try { Call(s, "BuildSite"); Call(s, "SetYear", year); for (int i = 0; i < v.Length; i++) { v[i].p += WaterStory.O; v[i].l += WaterStory.O; } Shots.Sheet(name, 640, 400, cols, v); }
            finally { Object.DestroyImmediate(g); Object.DestroyImmediate(sun); }
        }
        static object Call(object s, string m, params object[] a) => typeof(WaterStory).GetMethod(m, F).Invoke(s, a);
        static GameObject Sun(float k) { var l = new GameObject("TEMP_Sun") { hideFlags = HideFlags.DontSave }.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = k; l.transform.rotation = Quaternion.Euler(42, 30, 0); l.shadows = LightShadows.Soft; return l.gameObject; }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        public static void Both()
        {
            foreach (int y in new[] { 2026, 2051 }) House("house" + y, y, 3, (V(-9, 6, -19), V(4, 1, -3), 55), (V(5.8f, 1.7f, -12.5f), V(5f, 1.4f, -5f), 60), (V(16, 8, -16), V(4, 1.5f, -1), 55), (V(-7, 5, 13), V(3, 1.2f, 0), 60), (V(-3.5f, 1.7f, -14f), V(1.5f, 1f, -7f), 60), (V(9, 5.4f, 6), V(2, 3, -1), 65));
        }
    }
}
