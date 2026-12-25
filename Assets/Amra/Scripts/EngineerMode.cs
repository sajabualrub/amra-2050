using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Amra
{
    /// <summary>
    /// Engineer Mode (Tab): the city turns into a translucent "X-ray" view, the underground
    /// networks and foundations appear, and the player flies a drone camera to inspect them.
    /// Keys 1-6 toggle each network layer; aim at an element to read its specifications.
    /// </summary>
    public class EngineerMode : MonoBehaviour
    {
        public Transform cityRoot;
        public Transform undergroundRoot;
        public Material groundGhost;
        public Material buildingGhost;
        public float flySpeed = 25f;
        public float minHeight = -25f;
        public Color blueprintBackground = new Color(0.03f, 0.06f, 0.11f);

        CameraClearFlags savedClear;
        Color savedBg;
        bool savedFog;

        public bool Active { get; private set; }
        public InfraElement Hovered { get; private set; }

        readonly bool[] layerOn = { true, true, true, true, true, true };
        readonly Transform[] layerGroups = new Transform[6];

        struct Saved
        {
            public Renderer r;
            public Material[] mats;
            public ShadowCastingMode shadow;
            public bool enabled;
        }

        readonly List<Saved> saved = new List<Saved>();
        readonly List<Renderer> groundRenderers = new List<Renderer>();
        readonly List<Renderer> buildingRenderers = new List<Renderer>();
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();

        ThirdPersonCamera tpc;
        Camera cam;
        PlayerController pc;
        VehicleInteraction vi;
        float yaw, pitch;
        int undergroundMask;
        Renderer[] hoveredRenderers;
        MaterialPropertyBlock mpb;

        void Awake()
        {
            cam = Camera.main;
            tpc = FindFirstObjectByType<ThirdPersonCamera>();
            pc = FindFirstObjectByType<PlayerController>();
            vi = FindFirstObjectByType<VehicleInteraction>();
            mpb = new MaterialPropertyBlock();
            undergroundMask = LayerMask.GetMask("Underground");

            for (int i = 0; i < 6; i++)
                layerGroups[i] = undergroundRoot ? undergroundRoot.Find(((InfraType)i).ToString()) : null;

            Transform env = cityRoot ? cityRoot.Find("Environment") : null;
            if (cityRoot)
            {
                foreach (var r in cityRoot.GetComponentsInChildren<Renderer>(true))
                {
                    var t = r.transform;
                    if (undergroundRoot && t.IsChildOf(undergroundRoot)) continue;
                    if ((env && t.IsChildOf(env)) || IsUnder(t, "Vegetation") || IsUnder(t, "StreetFurniture") || r.name == "Dash" || r.name == "Zebra")
                        hiddenRenderers.Add(r);
                    else if (r.bounds.size.y < 0.5f)
                        groundRenderers.Add(r);
                    else
                        buildingRenderers.Add(r);
                }
            }
            if (undergroundRoot) undergroundRoot.gameObject.SetActive(false);
        }

        static bool IsUnder(Transform t, string groupName)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name == groupName) return true;
            return false;
        }

        void Update()
        {
            if (AmraInput.EngineerTogglePressed && !WaterStory.Busy && !IntersectionMission.Active && !ConstructionSite.PanelOpen && !EraSwitch.Busy)
            {
                if (Active) ExitMode(); else EnterMode();
            }
            if (!Active) return;

            for (int i = 0; i < 6; i++)
                if (AmraInput.LayerKeyPressed(i))
                {
                    layerOn[i] = !layerOn[i];
                    ApplyLayers();
                }

            if (AmraInput.EscapePressed) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (AmraInput.ClickPressed && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

            Fly();
            Pick();
        }

        void Fly()
        {
            Vector2 look = AmraInput.Look;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector2 m = AmraInput.Move;
            float v = AmraInput.FlyAxis;
            float speed = flySpeed * (AmraInput.Sprint ? 3f : 1f);
            Vector3 pos = cam.transform.position + (rot * new Vector3(m.x, 0f, m.y) + Vector3.up * v) * speed * Time.unscaledDeltaTime;
            pos.y = Mathf.Max(minHeight, pos.y);
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        void Pick()
        {
            Ray ray = Cursor.lockState == CursorLockMode.Locked
                ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : cam.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current != null ? (Vector3)UnityEngine.InputSystem.Mouse.current.position.ReadValue() : Vector3.zero);

            InfraElement hit = null;
            if (Physics.Raycast(ray, out RaycastHit info, 800f, undergroundMask, QueryTriggerInteraction.Collide))
                hit = info.collider.GetComponentInParent<InfraElement>();

            if (hit == Hovered) return;
            SetHighlight(false);
            Hovered = hit;
            hoveredRenderers = hit ? hit.GetComponentsInChildren<Renderer>() : null;
            SetHighlight(true);
        }

        void SetHighlight(bool on)
        {
            if (hoveredRenderers == null || Hovered == null) return;
            Color hc = Color.Lerp(InfraElement.Colors[(int)Hovered.type], Color.white, 0.45f);
            foreach (var r in hoveredRenderers)
            {
                if (!r) continue;
                if (on)
                {
                    mpb.Clear();
                    mpb.SetColor("_BaseColor", hc);
                    mpb.SetColor("_EmissionColor", hc * 1.2f);
                    r.SetPropertyBlock(mpb);
                }
                else r.SetPropertyBlock(null);
            }
        }

        void ApplyLayers()
        {
            for (int i = 0; i < 6; i++)
                if (layerGroups[i]) layerGroups[i].gameObject.SetActive(layerOn[i]);
            if (Hovered && !layerOn[(int)Hovered.type]) { SetHighlight(false); Hovered = null; hoveredRenderers = null; }
        }

        void Ghost(List<Renderer> list, Material mat)
        {
            foreach (var r in list)
            {
                if (!r) continue;
                saved.Add(new Saved { r = r, mats = r.sharedMaterials, shadow = r.shadowCastingMode, enabled = r.enabled });
                if (mat == null) { r.enabled = false; continue; }
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        void EnterMode()
        {
            Active = true;
            saved.Clear();
            Ghost(groundRenderers, groundGhost);
            Ghost(buildingRenderers, buildingGhost);
            Ghost(hiddenRenderers, null);
            foreach (var t in FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.drawHeightmap = false;   // the site's earth hides the pipes
            if (undergroundRoot) undergroundRoot.gameObject.SetActive(true);
            ApplyLayers();

            // blueprint look: dark solid background, no fog
            savedClear = cam.clearFlags; savedBg = cam.backgroundColor; savedFog = RenderSettings.fog;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = blueprintBackground;
            RenderSettings.fog = false;

            if (vi && vi.InVehicle) vi.Current.controlled = false;
            if (vi) vi.enabled = false;
            if (pc) pc.enabled = false;
            if (tpc) tpc.enabled = false;

            Vector3 start = cam.transform.position + Vector3.up * 25f - cam.transform.forward * 10f;
            yaw = cam.transform.eulerAngles.y;
            pitch = 40f;
            cam.transform.SetPositionAndRotation(start, Quaternion.Euler(pitch, yaw, 0f));
        }

        void ExitMode()
        {
            Active = false;
            SetHighlight(false);
            Hovered = null;
            hoveredRenderers = null;
            foreach (var s in saved)
            {
                if (!s.r) continue;
                s.r.sharedMaterials = s.mats;
                s.r.shadowCastingMode = s.shadow;
                s.r.enabled = s.enabled;
            }
            foreach (var t in FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None)) t.drawHeightmap = true;
            saved.Clear();
            if (undergroundRoot) undergroundRoot.gameObject.SetActive(false);
            cam.clearFlags = savedClear;
            cam.backgroundColor = savedBg;
            RenderSettings.fog = savedFog;

            if (vi) vi.enabled = true;
            if (vi && vi.InVehicle) vi.Current.controlled = true;
            else if (pc) pc.enabled = true;
            if (tpc) tpc.enabled = true;
        }

        static readonly string[,] Keys =
        {
            { "WASD", "الطيران", "Fly" }, { "Shift", "أسرع", "Faster" }, { "E", "صعود", "Up" }, { "Q", "نزول", "Down" },
            { "1-6", "إظهار الطبقات وإخفاؤها", "Toggle layers" }, { "Tab", "الرجوع إلى المدينة", "Back to the city" }, { "Esc", "تحرير الفأرة", "Free the mouse" },
        };

        void OnGUI()
        {
            if (!Active) return;
            AmraHUD.BeginScaledGUI();
            float VW = AmraHUD.VW, VH = AmraHUD.VH;
            var screen = new Rect(14f, 14f, VW - 28f, VH - 28f);
            int col = UI.Arabic ? 1 : 2;

            float hw = UI.Width(UI.T("وجّه المؤشر إلى أي عنصر تحت الأرض لقراءة مواصفاته", "Aim at anything underground to read its specifications"), 17f) + 48f;
            UI.Fill(new Rect((VW - hw) / 2f, 14f, hw, 76f), new Color(0f, 0f, 0f, 0.6f));
            UI.Text(new Rect(0, 14f, VW, 40f), UI.T("وضع المهندس", "ENGINEER MODE"), 28f, UI.Gold, true, UI.A.Center);
            UI.Text(new Rect(0, 56f, VW, 26f), UI.T("وجّه المؤشر إلى أي عنصر تحت الأرض لقراءة مواصفاته", "Aim at anything underground to read its specifications"), 17f, UI.Body, false, UI.A.Center);

            // layers, on the reading side
            float lw = 0f;
            for (int i = 0; i < 6; i++) lw = Mathf.Max(lw, UI.Width(InfraElement.NameOf(i), 18f, true));
            lw += 112f;
            var lr = UI.From(screen, 0f, 14f, lw, 58f + 6 * 36f);
            UI.Panel(lr);
            UI.Text(UI.From(lr, 20f, lr.y + 10f, lw - 40f, 30f), UI.T("طبقات البنية التحتية", "Infrastructure layers"), 18f, UI.Gold, true);
            for (int i = 0; i < 6; i++)
            {
                float y = lr.y + 48f + i * 36f;
                Color c = InfraElement.Colors[i]; if (!layerOn[i]) c.a = 0.25f;
                UI.KeyCap(UI.From(lr, 20f, y, 28f, 28f), (i + 1).ToString());
                UI.Fill(UI.From(lr, 58f, y + 6f, 18f, 18f), c);
                UI.Text(UI.From(lr, 88f, y, lw - 100f, 30f), InfraElement.NameOf(i), 18f, layerOn[i] ? UI.White : new Color(1f, 1f, 1f, 0.35f), true, UI.A.Start, true);
            }

            // controls, on the far side
            float kw = 0f, kt = 0f; int n = Keys.GetLength(0);
            for (int i = 0; i < n; i++) { kw = Mathf.Max(kw, UI.KeyWidth(Keys[i, 0], 28f)); kt = Mathf.Max(kt, UI.Width(Keys[i, col], 16f)); }
            float cwid = kw + kt + 46f;
            var cr = UI.From(screen, screen.width - cwid, 14f, cwid, n * 35f + 18f);
            UI.Fill(cr, new Color(0f, 0f, 0f, 0.5f));
            for (int i = 0; i < n; i++)
            {
                float y = cr.y + 10f + i * 35f;
                UI.KeyCap(UI.From(cr, 14f, y, UI.KeyWidth(Keys[i, 0], 28f), 28f), Keys[i, 0]);
                UI.Text(UI.From(cr, 14f + kw + 14f, y, kt + 4f, 28f), Keys[i, col], 16f, UI.Body, false, UI.A.Start, true);
            }

            // crosshair
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                UI.Fill(new Rect(VW / 2f - 10, VH / 2f - 1, 20, 2), Color.white);
                UI.Fill(new Rect(VW / 2f - 1, VH / 2f - 10, 2, 20), Color.white);
            }

            // inspector, under the layers
            if (Hovered)
            {
                const float w = 430f, tw = w - 44f;
                string title = Hovered.DisplayTitle, type = InfraElement.NameOf((int)Hovered.type), specs = Hovered.DisplaySpecs;
                float h = 34f + UI.Height(title, tw, 21f, true) + UI.LineH(16f) + 12f + UI.Height(specs, tw, 17f);
                var r = UI.From(screen, 0f, screen.yMax - h, w, h);
                Color tc = InfraElement.Colors[(int)Hovered.type];
                UI.Fill(r, UI.Dark);
                UI.Fill(new Rect(r.x, r.y, r.width, 5f), tc);
                float y = r.y + 16f;
                y += UI.Text(UI.From(r, 22f, y, tw, 30f), title, 21f, UI.White, true);
                y += UI.Text(UI.From(r, 22f, y, tw, 24f), type, 16f, Color.Lerp(tc, Color.white, 0.35f), true) + 10f;
                UI.Text(UI.From(r, 22f, y, tw, 200f), specs, 17f, UI.Body);
            }
        }
    }
}
