using UnityEngine;

namespace Amra
{
    public enum InfraType { Water, Sewer, Storm, Power, Telecom, Foundation }

    /// <summary>Data attached to every inspectable underground element (pipe, duct, foundation).</summary>
    public class InfraElement : MonoBehaviour
    {
        public InfraType type;
        public string title;
        [TextArea(3, 8)] public string specs;

        public static readonly Color[] Colors =
        {
            new Color(0.15f, 0.55f, 1f),    // Water
            new Color(0.62f, 0.4f, 0.16f),  // Sewer
            new Color(0.1f, 0.85f, 0.75f),  // Storm
            new Color(1f, 0.55f, 0.05f),    // Power
            new Color(0.72f, 0.38f, 0.95f), // Telecom
            new Color(0.78f, 0.78f, 0.8f),  // Foundation
        };

        public string DisplayTitle => UI.Arabic ? InfraArabic.Title(title) : title;
        public string DisplaySpecs => UI.Arabic ? InfraArabic.Specs(specs) : specs;
        public static string NameOf(int type) => UI.Arabic ? InfraArabic.Names[type] : Names[type];

        public static readonly string[] Names =
        {
            "Water supply",
            "Sewer",
            "Stormwater drainage",
            "Power 11 kV",
            "Telecom / fibre",
            "Foundations",
        };
    }
}
