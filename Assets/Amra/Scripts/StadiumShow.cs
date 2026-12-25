using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Runtime light show for Amra Arena: the cushion skin slowly cycles through the Jordanian flag colours
    /// (red, white, green, white), brighter at golden hour and night; the halo screen scrolls its content.
    /// Works on runtime clones so the project materials are never modified in Play mode.
    /// </summary>
    public class StadiumShow : MonoBehaviour
    {
        public Renderer shell;
        public int shellSubmesh = 0;
        public Renderer halo;
        public float cycleSeconds = 28f;
        public float scrollSpeed = 0.015f;

        static readonly Color[] Palette =
        {
            new Color(0.85f, 0.05f, 0.08f),   // red
            new Color(0.95f, 0.95f, 1.00f),   // white
            new Color(0.00f, 0.55f, 0.25f),   // green
            new Color(0.95f, 0.95f, 1.00f),   // white
        };

        Material shellRt, haloRt;
        AmraAtmosphere atmo;

        void Start()
        {
            atmo = FindFirstObjectByType<AmraAtmosphere>();
            if (shell)
            {
                var mats = shell.sharedMaterials;
                if (shellSubmesh < mats.Length && mats[shellSubmesh])
                {
                    shellRt = new Material(mats[shellSubmesh]) { name = mats[shellSubmesh].name + " (show)" };
                    mats[shellSubmesh] = shellRt;
                    shell.sharedMaterials = mats;
                }
            }
            if (halo && halo.sharedMaterial)
            {
                haloRt = new Material(halo.sharedMaterial) { name = halo.sharedMaterial.name + " (show)" };
                halo.sharedMaterial = haloRt;
            }
        }

        void Update()
        {
            if (shellRt)
            {
                float t = Time.time / cycleSeconds * Palette.Length;
                int i = Mathf.FloorToInt(t) % Palette.Length;
                float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Mathf.Floor(t)) * 3f - 2f));   // hold, then blend
                Color c = Color.Lerp(Palette[i], Palette[(i + 1) % Palette.Length], f);
                int preset = atmo ? atmo.current : 1;
                float k = preset == 2 ? 1.6f : preset == 1 ? 0.7f : 0.08f;
                shellRt.SetColor("_EmissionColor", c * k);
            }
            if (haloRt)
                haloRt.SetTextureOffset("_BaseMap", new Vector2(Time.time * scrollSpeed % 1f, 0f));
        }
    }
}
