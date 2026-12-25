using UnityEngine; using UnityEditor; using System.IO; using System.Linq;
public static class CoastPreview
{
    public static void Run()
    {
        DesertBuilder.Build(); Shots();
    }
    public static void Shots()
    {
        if (!Object.FindAnyObjectByType<PlayerCar>()) UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Game/Desert.unity");
        var near = Enumerable.Range(0, Track.N).Where(i => Track.Offshore(Track.X[i], Track.Z[i]) > -130).ToArray();
        Debug.Log($"COAST sea {Track.Sea} length {Track.Length} near samples {near.Length} ({near[0]}..{near[^1]}) roadY {near.Min(i => Track.Y[i])}..{near.Max(i => Track.Y[i])} closest {near.Max(i => Track.Offshore(Track.X[i], Track.Z[i]))}");
        float low = 99; foreach (int i in near) for (float o = -24; o <= 24; o += 2) low = Mathf.Min(low, Track.Height(Track.X[i] + Track.TZ[i] * o, Track.Z[i] - Track.TX[i] * o) - Track.Sea);
        Debug.Log($"COAST lowest drivable ground above the sea {low}");
        var cam = Object.FindAnyObjectByType<Camera>(); var car = Object.FindAnyObjectByType<PlayerCar>().transform; cam.fieldOfView = 58;
        var rt = new RenderTexture(2340, 1080, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; var tex = new Texture2D(2340, 1080, TextureFormat.RGB24, false);
        string dir = System.Environment.GetEnvironmentVariable("SHOTS");
        void Shot(string name) { cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 2340, 1080), 0, 0); File.WriteAllBytes($"{dir}/{name}.png", tex.EncodeToPNG()); }
        int before = QualitySettings.GetQualityLevel(); QualitySettings.SetQualityLevel(System.Array.IndexOf(QualitySettings.names, "Mobile"), true); // as on the phone
        Debug.Log($"COAST pipeline {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, ambient {RenderSettings.ambientMode}");
        ShaderUtil.allowAsyncCompilation = false; for (int k = 0; k < 3; k++) cam.Render(); // the first frame after loading has wrong light
        // Tyre marks: a player's car brakes from 160 km/h, straight and in a bend. The scene is not saved.
        var marks = Object.FindAnyObjectByType<TyreMarks>(); marks.Clear();
        foreach (var (name, at, turn) in new[] { ("marks_straight", 100, 0f), ("marks_bend", 150, .25f) })
        {
            var sim = new CarSim { steady = true }; sim.Place(at, 1); sim.vx = 44; float brake = 0; int f = 0;
            for (; f < 200 && sim.vx > 3.5f; f++) { brake = PlayerCar.Brake(sim, brake, f > 5 ? 1 : 0, 1 / 30f); sim.Step(1 / 30f, PlayerCar.Help(sim, -turn), 0, brake); marks.Tick(sim); }
            Debug.Log($"COAST {name}: {f} frames, ended s={sim.loc.s:F0} lat={sim.loc.lat:F1} v={sim.vx:F1}");
            var p = Object.FindAnyObjectByType<PlayerCar>().view; float sn = Mathf.Sin(sim.h), cs = Mathf.Cos(sim.h);
            car.SetPositionAndRotation(Track.ToUnity(sim.x, sim.loc.y + .015f, sim.z), Quaternion.LookRotation(Track.ToUnity(sn, 0, cs)));
            cam.transform.position = car.TransformPoint(0, 2.2f, -13); cam.transform.LookAt(car.TransformPoint(0, .5f, 0)); Shot(name);
            cam.transform.position = car.TransformPoint(2, 3, 9); cam.transform.LookAt(car.TransformPoint(0, 0, -12)); Shot(name + "_back");
        }
        for (int k = 0; k < 9; k++)
        {
            int q = near[k * (near.Length - 1) / 8];
            car.SetPositionAndRotation(Track.ToUnity(Track.X[q], Track.Y[q] + .015f, Track.Z[q]), Quaternion.LookRotation(Track.ToUnity(Track.TX[q], 0, Track.TZ[q])));
            cam.transform.position = car.TransformPoint(0, 1.5f, -6); cam.transform.LookAt(car.TransformPoint(0, .92f, 4)); Shot($"coast{k}_i{q}");
        }
        int c = near.OrderByDescending(i => Track.Offshore(Track.X[i], Track.Z[i])).First();
        Vector3 At(float o, float up) => Track.ToUnity(Track.X[c] + Track.TZ[c] * o, Track.Y[c] + up, Track.Z[c] - Track.TX[c] * o);
        cam.transform.position = At(0, 2); cam.transform.LookAt(At(60, -4)); Shot("coast_side");
        cam.transform.position = At(22, 2); cam.transform.LookAt(Track.ToUnity(Track.X[c] + Track.TZ[c] * 45, Track.Sea, Track.Z[c] + 40)); Shot("coast_beach");
        cam.transform.position = Track.ToUnity(150, 130, -250); cam.transform.LookAt(Track.ToUnity(400, 0, 80)); Shot("coast_air"); QualitySettings.SetQualityLevel(before, true);
    }
}
