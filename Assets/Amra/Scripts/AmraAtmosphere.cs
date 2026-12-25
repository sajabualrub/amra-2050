using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Amra
{
    /// <summary>
    /// Time-of-day presets (Day / Golden hour / Night): sun, sky, ambient, fog, exposure,
    /// lit windows, street lamps and car lights. T cycles the preset in play mode.
    /// At runtime every material it changes is cloned first, so project assets are never modified.
    /// </summary>
    public class AmraAtmosphere : MonoBehaviour
    {
        [Serializable]
        public class Preset
        {
            public string name;
            public float sunPitch, sunYaw, sunIntensity;
            public Color sunColor;
            public float shadowStrength = 1f;
            public Color skyTint, groundColor;
            public float skyExposure, atmosphereThickness, sunSize;
            public Color ambientSky, ambientEquator, ambientGround;
            public Color fogColor;
            public float fogDensity;
            public float windowEmission, shopEmission, reflectionIntensity, postExposure;
            public bool lightsOn;
        }

        public Light sun;
        public Volume volume;
        public ReflectionProbe reflectionProbe;
        public Material[] windowMaterials;
        public Material[] shopMaterials;
        [Tooltip("Base (x1) emission per window / shop material; filled by the editor tools.")]
        public Color[] windowBase, shopBase;
        public Material lampGlowMaterial;
        public Transform lampLightsRoot;
        public Light[] carLights;
        public int current = 1;
        public Preset[] presets = DefaultPresets();

        Material sky;
        readonly Dictionary<Material, Color> baseEmission = new Dictionary<Material, Color>();
        readonly List<Material> windowsRt = new List<Material>(), shopsRt = new List<Material>();
        Material lampGlowRt;
        Light[] lampLights = new Light[0];
        EngineerMode eng;

        public string CurrentName => presets[current].name;

        public static Preset[] DefaultPresets() => new[]
        {
            new Preset
            {
                name = "Day", sunPitch = 50f, sunYaw = 325f, sunIntensity = 1.7f, sunColor = new Color(1f, 0.95f, 0.87f),
                skyTint = new Color(0.45f, 0.5f, 0.58f), groundColor = new Color(0.55f, 0.5f, 0.45f), skyExposure = 1.2f, atmosphereThickness = 0.9f, sunSize = 0.04f,
                ambientSky = new Color(0.62f, 0.7f, 0.82f), ambientEquator = new Color(0.62f, 0.58f, 0.52f), ambientGround = new Color(0.36f, 0.32f, 0.27f),
                fogColor = new Color(0.82f, 0.78f, 0.7f), fogDensity = 0.0009f,
                windowEmission = 0.15f, shopEmission = 0.4f, reflectionIntensity = 1f, postExposure = 0f, lightsOn = false
            },
            new Preset
            {
                name = "Golden hour", sunPitch = 15f, sunYaw = 62f, sunIntensity = 2.4f, sunColor = new Color(1f, 0.6f, 0.34f),
                skyTint = new Color(0.55f, 0.5f, 0.5f), groundColor = new Color(0.35f, 0.28f, 0.24f), skyExposure = 1.05f, atmosphereThickness = 1.5f, sunSize = 0.05f,
                ambientSky = new Color(0.55f, 0.58f, 0.68f), ambientEquator = new Color(0.62f, 0.5f, 0.4f), ambientGround = new Color(0.22f, 0.19f, 0.16f),
                fogColor = new Color(0.72f, 0.55f, 0.42f), fogDensity = 0.0016f,
                windowEmission = 1.6f, shopEmission = 2.2f, reflectionIntensity = 1f, postExposure = 0.2f, lightsOn = true
            },
            new Preset
            {
                name = "Night", sunPitch = 35f, sunYaw = 120f, sunIntensity = 0.6f, sunColor = new Color(0.55f, 0.65f, 1f), shadowStrength = 0.6f,
                skyTint = new Color(0.2f, 0.25f, 0.4f), groundColor = new Color(0.05f, 0.05f, 0.06f), skyExposure = 0.12f, atmosphereThickness = 0.6f, sunSize = 0.02f,
                ambientSky = new Color(0.24f, 0.28f, 0.4f), ambientEquator = new Color(0.2f, 0.21f, 0.26f), ambientGround = new Color(0.1f, 0.1f, 0.11f),
                fogColor = new Color(0.08f, 0.09f, 0.13f), fogDensity = 0.002f,
                windowEmission = 2.4f, shopEmission = 3f, reflectionIntensity = 0.4f, postExposure = 0.8f, lightsOn = true
            },
        };

        void Awake()
        {
            eng = FindFirstObjectByType<EngineerMode>();
            if (lampLightsRoot) lampLights = lampLightsRoot.GetComponentsInChildren<Light>(true);
            if (!Application.isPlaying) return;

            // runtime clones so play mode never edits the project's materials
            if (RenderSettings.skybox) RenderSettings.skybox = sky = new Material(RenderSettings.skybox);
            var swap = new Dictionary<Material, Material>();
            for (int i = 0; i < windowMaterials.Length; i++) { var m = windowMaterials[i]; if (m) { var c = Clone(m, Base(windowBase, i, m)); swap[m] = c; windowsRt.Add(c); } }
            for (int i = 0; i < shopMaterials.Length; i++) { var m = shopMaterials[i]; if (m) { var c = Clone(m, Base(shopBase, i, m)); swap[m] = c; shopsRt.Add(c); } }
            if (lampGlowMaterial) { lampGlowRt = Clone(lampGlowMaterial); swap[lampGlowMaterial] = lampGlowRt; }
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && swap.TryGetValue(mats[i], out var rep)) { mats[i] = rep; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
            Apply(current); gameObject.AddComponent<NightLights>().Init(this);
        }

        static Color Base(Color[] arr, int i, Material m) => arr != null && i < arr.Length ? arr[i] : m.GetColor("_EmissionColor");

        Material Clone(Material m) => Clone(m, m.GetColor("_EmissionColor"));

        Material Clone(Material m, Color baseCol)
        {
            var c = new Material(m) { name = m.name + " (runtime)" };
            baseEmission[c] = baseCol;
            return c;
        }

        void Update()
        {
            if (AmraInput.TimeOfDayPressed && !WaterStory.Busy && !(eng && eng.Active) && !IntersectionMission.Active)
                Apply((current + 1) % presets.Length);
        }

        /// <summary>Apply a preset. In edit mode it writes to the scene and materials (used to set the saved look).</summary>
        public void Apply(int index)
        {
            current = Mathf.Clamp(index, 0, presets.Length - 1);
            var p = presets[current];

            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(p.sunPitch, p.sunYaw, 0f);
                sun.color = p.sunColor;
                sun.intensity = p.sunIntensity;
                sun.shadowStrength = p.shadowStrength;
                RenderSettings.sun = sun;
            }

            var skyMat = Application.isPlaying ? sky : RenderSettings.skybox;
            if (skyMat)
            {
                skyMat.SetColor("_SkyTint", p.skyTint);
                skyMat.SetColor("_GroundColor", p.groundColor);
                skyMat.SetFloat("_Exposure", p.skyExposure);
                skyMat.SetFloat("_AtmosphereThickness", p.atmosphereThickness);
                skyMat.SetFloat("_SunSize", p.sunSize);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;
            if (reflectionProbe) reflectionProbe.intensity = p.reflectionIntensity;
            RenderSettings.reflectionIntensity = p.reflectionIntensity;

            if (Application.isPlaying)
            {
                foreach (var m in windowsRt) SetEmission(m, baseEmission[m], p.windowEmission);
                foreach (var m in shopsRt) SetEmission(m, baseEmission[m], p.shopEmission);
                if (lampGlowRt) SetEmission(lampGlowRt, baseEmission[lampGlowRt], p.lightsOn ? 1f : 0.05f);
                if (volume && volume.profile.TryGet(out ColorAdjustments ca)) ca.postExposure.Override(p.postExposure);
            }
            else
            {
                if (volume && volume.sharedProfile && volume.sharedProfile.TryGet(out ColorAdjustments ca)) ca.postExposure.Override(p.postExposure);
                // edit-mode preview of the lit windows (only materials with a recorded base, so nothing compounds)
                if (windowBase != null) for (int i = 0; i < windowMaterials.Length && i < windowBase.Length; i++) if (windowMaterials[i]) SetEmission(windowMaterials[i], windowBase[i], p.windowEmission);
                if (shopBase != null) for (int i = 0; i < shopMaterials.Length && i < shopBase.Length; i++) if (shopMaterials[i]) SetEmission(shopMaterials[i], shopBase[i], p.shopEmission);
            }

            foreach (var l in lampLights) if (l) l.enabled = p.lightsOn;
            if (carLights != null) foreach (var l in carLights) if (l) l.enabled = p.lightsOn;
        }

        static void SetEmission(Material m, Color baseColor, float k)
        {
            m.SetColor("_EmissionColor", baseColor * k);
        }
    }
}
