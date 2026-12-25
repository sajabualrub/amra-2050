using UnityEngine;

namespace Amra
{
    /// <summary>
    /// Good light after dark: floodlight masts at the corners of the building site, a floodlight on the crane that rises with the
    /// building, and a soft light that keeps the player readable everywhere in the city.
    /// </summary>
    public class NightLights : MonoBehaviour
    {
        AmraAtmosphere sky; Light hero, crane; readonly Light[] flood = new Light[4]; GameObject masts; Transform player; VehicleInteraction vi; Camera cam; ConstructionSite site; EngineerMode eng;

        public void Init(AmraAtmosphere a)
        {
            sky = a; var pc = FindFirstObjectByType<PlayerController>(); if (pc) player = pc.transform; vi = FindFirstObjectByType<VehicleInteraction>(); eng = FindFirstObjectByType<EngineerMode>(); cam = Camera.main; site = FindFirstObjectByType<ConstructionSite>();
            hero = Make("PlayerLight", transform, LightType.Point, 10f, 0f, new Color(1f, 0.95f, 0.87f)); if (!site) return;
            masts = new GameObject("FloodMasts"); masts.transform.SetParent(site.transform, false); var work = site.GetComponent<SiteWork>(); var steel = new Material(Shader.Find("Universal Render Pipeline/Lit")); steel.SetColor("_BaseColor", new Color(0.33f, 0.34f, 0.35f)); steel.SetFloat("_Metallic", 0.7f); steel.SetFloat("_Smoothness", 0.4f);
            var glow = work && work.ringMaterial ? new Material(work.ringMaterial) : steel; if (glow != steel) glow.SetColor("_BaseColor", new Color(3.2f, 3.1f, 2.8f));
            Vector3 mid = new Vector3(58.5f, 1f, -62f); int n = 0;
            foreach (var p in new[] { new Vector3(19f, 0.3f, -18.6f), new Vector3(107.4f, 0.3f, -18.6f), new Vector3(107.4f, 0.3f, -91f), new Vector3(17.6f, 0.3f, -107f) })
            {
                var m = new GameObject("FloodMast").transform; m.SetParent(masts.transform, false); m.position = p; Vector3 to = mid - p; to.y = 0f; m.rotation = Quaternion.LookRotation(to);
                Part(PrimitiveType.Cylinder, m, new Vector3(0, 6.5f, 0), new Vector3(0.22f, 6.5f, 0.22f), steel, true); Part(PrimitiveType.Cube, m, new Vector3(0, 0.25f, 0), new Vector3(1f, 0.5f, 1f), steel, true); Part(PrimitiveType.Cube, m, new Vector3(0, 12.9f, 0.05f), new Vector3(2.6f, 0.12f, 0.12f), steel, false);
                foreach (float x in new[] { -0.85f, 0.85f })
                {
                    var head = new GameObject("Head").transform; head.SetParent(m, false); head.localPosition = new Vector3(x, 12.9f, 0.25f); head.rotation = Quaternion.LookRotation(mid + m.right * x * 22f - head.position);
                    Part(PrimitiveType.Cube, head, Vector3.zero, new Vector3(0.8f, 0.55f, 0.22f), steel, false); Part(PrimitiveType.Cube, head, new Vector3(0, 0, 0.12f), new Vector3(0.7f, 0.45f, 0.02f), glow, false);
                    if (x > 0f) continue;      // one real light per mast is enough and keeps the game fast
                    var l = Make("Flood", head, LightType.Spot, 85f, 0f, new Color(1f, 0.96f, 0.88f)); l.transform.localPosition = Vector3.forward * 0.3f; l.transform.rotation = Quaternion.LookRotation(mid - l.transform.position); l.spotAngle = 100f; l.innerSpotAngle = 60f; flood[n++] = l;
                }
            }
            crane = Make("CraneFlood", masts.transform, LightType.Spot, 150f, 0f, new Color(1f, 0.96f, 0.88f)); crane.spotAngle = 70f; crane.innerSpotAngle = 45f;
        }

        static Light Make(string n, Transform p, LightType t, float range, float k, Color c) { var g = new GameObject(n); g.transform.SetParent(p, false); var l = g.AddComponent<Light>(); l.type = t; l.range = range; l.intensity = k; l.color = c; l.shadows = LightShadows.None; return l; }
        static void Part(PrimitiveType t, Transform p, Vector3 at, Vector3 size, Material m, bool solid) { var g = GameObject.CreatePrimitive(t); g.transform.SetParent(p, false); g.transform.localPosition = at; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m; if (!solid) Destroy(g.GetComponent<Collider>()); else g.layer = 2; }

        void LateUpdate()
        {
            if (!sky) return; bool night = sky.current == 2, lit = sky.presets[sky.current].lightsOn;
            if (hero) { bool on = night && player && cam && !(vi && vi.InVehicle) && !(eng && eng.Active); hero.enabled = on; if (on) { Vector3 to = cam.transform.position - player.position; to.y = 0f; hero.transform.position = player.position + Vector3.up * 3.1f + to.normalized * 1.9f; hero.intensity = 5.5f; } }
            if (!masts) return; bool site2 = site.phase < site.phases.Length - 1 || SiteWork.Instance && SiteWork.Instance.Working; if (masts.activeSelf != site2) masts.SetActive(site2); if (!site2) return;
            float k = night ? 1f : 0.3f; foreach (var l in flood) if (l) { l.enabled = lit; l.intensity = 1500f * k; }
            var w = SiteWork.Instance; float top = w ? w.Slab(Mathf.Clamp(w.Now.stage - 7, 0, 8)) : 0f; crane.enabled = lit; crane.intensity = 2000f * k; crane.transform.position = new Vector3(100.4f, Mathf.Max(24f, top + 15f), -99.4f); crane.transform.rotation = Quaternion.LookRotation(new Vector3(60f, top, -58f) - crane.transform.position);
        }
    }
}
