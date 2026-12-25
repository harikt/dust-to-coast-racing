using UnityEngine; using UnityEditor; using System.IO; using System.Linq;
public static class CoastPreview
{
    public static void Run()
    {
        DesertBuilder.Build(); Shots();
    }
    public static void Shots()
    {
        var near = Enumerable.Range(0, Track.N).Where(i => Track.Offshore(Track.X[i], Track.Z[i]) > -130).ToArray();
        Debug.Log($"COAST sea {Track.Sea} length {Track.Length} near samples {near.Length} ({near[0]}..{near[^1]}) roadY {near.Min(i => Track.Y[i])}..{near.Max(i => Track.Y[i])} closest {near.Max(i => Track.Offshore(Track.X[i], Track.Z[i]))}");
        float low = 99; foreach (int i in near) for (float o = -24; o <= 24; o += 2) low = Mathf.Min(low, Track.Height(Track.X[i] + Track.TZ[i] * o, Track.Z[i] - Track.TX[i] * o) - Track.Sea);
        Debug.Log($"COAST lowest drivable ground above the sea {low}");
        var cam = Object.FindAnyObjectByType<Camera>(); var car = Object.FindAnyObjectByType<PlayerCar>().transform; cam.fieldOfView = 58;
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        string dir = System.Environment.GetEnvironmentVariable("SHOTS");
        void Shot(string name) { cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); File.WriteAllBytes($"{dir}/{name}.png", tex.EncodeToPNG()); }
        for (int k = 0; k < 7; k++)
        {
            int q = near[k * (near.Length - 1) / 6];
            car.SetPositionAndRotation(Track.ToUnity(Track.X[q], Track.Y[q] + .015f, Track.Z[q]), Quaternion.LookRotation(Track.ToUnity(Track.TX[q], 0, Track.TZ[q])));
            cam.transform.position = car.TransformPoint(0, 1.5f, -6); cam.transform.LookAt(car.TransformPoint(0, .92f, 4)); Shot($"coast{k}_i{q}");
        }
        cam.transform.position = Track.ToUnity(150, 130, -250); cam.transform.LookAt(Track.ToUnity(400, 0, 80)); Shot("coast_air");
    }
}
