using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// The inside of the car for the driver's view, from the interior of car.glb: only what can be seen from the seat, in few pieces.
public static class Inside
{
    const string Scene = "Assets/Game/Desert.unity";

    /// Adds it, and the one of the Dune Ranger, to the finished scene, without building everything again.
    [MenuItem("Game/Add inside view")]
    public static void AddToScene()
    {
        var scene = EditorSceneManager.OpenScene(Scene); var all = Object.FindAnyObjectByType<PlayerCar>().vehicles; Fit(all[0]); InsideRanger.Fit(all[1]);
        EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); Debug.Log("Inside view added");
    }

    public static void Fit(CarView car)
    {
        if (car.inside) Object.DestroyImmediate(car.inside);
        var src = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/car.glb")); src.transform.SetParent(car.body, false);
        var root = new GameObject("Inside").transform; root.SetParent(car.body, false);
        var hub = src.GetComponentsInChildren<Transform>(true).First(t => t.name == "InteriorSteeringCylinder"); var axis = car.body.InverseTransformDirection(hub.up);
        // Turned so that a positive turn about z is to the left, as the driver sees it.
        var wheel = new GameObject("Wheel").transform; wheel.SetParent(root, false); wheel.localPosition = car.body.InverseTransformPoint(hub.position); wheel.localRotation = Quaternion.LookRotation(-axis, Vector3.up);
        var pivot = new GameObject("Turn").transform; pivot.SetParent(wheel, false);
        var parts = src.GetComponentsInChildren<MeshFilter>(true); int tris = 0; var mats = new Dictionary<string, Material>();
        // The cage is left out: its front bar crosses the sky.
        Merge(parts.Where(f => Regex.IsMatch(f.name, "^Interior(DashMid|DashSides|Mid|Door|SteeringBase|SteeringDash|SteeringHandle)")), root, "Cabin");
        Merge(parts.Where(f => Regex.IsMatch(f.name, "^InteriorSteering(Cylinder|Wheel)")), pivot, "Wheel");
        Object.DestroyImmediate(src);
        // The instruments: a wide screen behind the wheel, facing the driver.
        car.eye = new Vector3(0, 1.13f, .3f); wheel.localPosition += Vector3.up * .025f; // the high seat would hide the wheel
        var dash = new GameObject("Instruments").AddComponent<Dash>(); var d = dash.transform; d.SetParent(root, false);
        d.localPosition = new Vector3(0, .812f, 1.2f); d.localRotation = Quaternion.LookRotation(d.localPosition - car.eye, Vector3.up); d.localScale = Vector3.one * (.8125f / Dash.Width); dash.view = car;
        car.inside = root.gameObject; car.insideWheel = pivot; car.notInside = car.body.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Glass").ToArray();
        root.gameObject.SetActive(false); EditorUtility.SetDirty(car); Debug.Log($"Inside view: {tris} triangles, {root.GetComponentsInChildren<MeshRenderer>(true).Length} pieces");

        void Merge(IEnumerable<MeshFilter> filters, Transform parent, string label)
        {
            var by = new Dictionary<string, List<CombineInstance>>();
            foreach (var f in filters)
            {
                var ms = f.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < f.sharedMesh.subMeshCount; i++)
                {
                    string key = ms[i].name.StartsWith("Interior 3") ? "Red" : ms[i].name.StartsWith("Hardware") ? "Metal" : "Black";
                    if (!by.TryGetValue(key, out var l)) by[key] = l = new(); l.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = parent.worldToLocalMatrix * f.transform.localToWorldMatrix });
                }
            }
            foreach (var (key, l) in by)
            {
                var m = new Mesh { name = $"Inside {label} {key}", indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(l.ToArray(), true, true); m.uv = null; m.tangents = null; m.colors = null; MeshUtility.Optimize(m); tris += (int)m.GetIndexCount(0) / 3;
                // The model's black is so dark that no shape can be seen.
                if (!mats.TryGetValue(key, out var mat)) mats[key] = mat = DesertBuilder.Lit("Inside " + key, key == "Red" ? new Color(.46f, .04f, .035f) : key == "Metal" ? new Color(.27f, .27f, .27f) : new Color(.045f, .047f, .052f), 0, key == "Metal" ? .5f : .35f);
                var g = new GameObject(key, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = DesertBuilder.Save(m, $"Inside_{label}_{key}.asset");
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
