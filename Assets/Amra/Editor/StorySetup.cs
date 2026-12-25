using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Amra.EditorTools
{
    /// <summary>Puts the water story on the water project's object and hands it its models and materials.</summary>
    public static class StorySetup
    {
        static T A<T>(string p) where T : Object { var a = AssetDatabase.LoadAssetAtPath<T>("Assets/Amra/" + p); if (!a) Debug.LogError("StorySetup: missing " + p); return a; }
        static Material C(string n) => A<Material>("Materials/City/" + n + ".mat");
        static GameObject P(string n) => A<GameObject>("Home/Baked/" + n + ".prefab");
        [MenuItem("Amra/Water Story Setup")]
        public static void Run()
        {
            var w = Object.FindFirstObjectByType<WaterWork>(FindObjectsInactive.Include); var s = w.GetComponent<WaterStory>(); if (!s) s = w.gameObject.AddComponent<WaterStory>(); s.water = w;
            s.home = P("Home"); s.washer = P("Washer"); s.tankModel = P("RoofTank"); s.jug = P("Jug"); s.robotModel = P("Robot"); s.pipeLong = P("Pipe_Long"); s.pipeTee = P("Pipe_Tee"); s.pipeShort = P("Pipe_Short"); s.pipeBend = P("Pipe_Bend"); s.homeSolid = A<Mesh>("Home/Baked/Home_Solid.asset"); s.lining = A<Material>("Home/Baked/PipeLining.mat");
            s.palm = A<Mesh>("Meshes/City/Palm_0.asset"); foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) if (f.sharedMesh == s.palm) { s.palmMats = f.GetComponent<Renderer>().sharedMaterials; break; }
            s.stone = C("Bldg_Stone_White"); s.honed = C("Stone_Honed"); s.roofMat = C("RoofMembrane"); s.wood = C("Mosque_Wood"); s.block = C("Site_Block"); s.paver = C("Paver"); s.asphalt = C("Asphalt_Luxe"); s.soil = C("Park_Soil"); s.grass = C("Park_GrassA"); s.leaves = C("TreeLeaves"); s.bark = C("TreeBark"); s.plants = C("Park_Plants"); s.hedge = C("Grand_Hedge"); s.mashrabiya = C("Bldg_Mashrabiya");
            s.credits = new[] { "\"Appartement\" by SrMonteiro (sketchfab.com/crispimrafael), CC BY 4.0", "\"Game-Ready: Washing Machine\" by Melon Polygons (sketchfab.com/Melonpolygons), CC BY 4.0", "\"Plastic Water Tank\" by Akshat (sketchfab.com/shooter24994), CC BY 4.0", "\"Plastic Water Jug\" by Pixel Life (sketchfab.com/pixellife), CC BY 4.0", "\"Millitary Surveillance Robot 3D Model\" by Dumb Yet Creative (sketchfab.com/Dumb_Yet_Creative), CC BY 4.0", "\"Modular Sewer Pipes\" by FrodoUndead (sketchfab.com/FrodoUndead), CC BY 4.0" };
            EditorUtility.SetDirty(s); EditorSceneManager.MarkSceneDirty(w.gameObject.scene);
        }
    }
}
