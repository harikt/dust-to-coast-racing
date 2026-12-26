using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Takes the pictures of the circuits for the start menu: Game > Take track pictures. Run it again after changing the scenery.
/// It changes ProjectSettings/QualitySettings.asset; restore that file afterwards.
public static class TrackPictures
{
    const int W = 1104, H = 472;
    // Where the car stands (metres along the lap, metres to the left of the middle), and the camera beside it: right, up, back, turn.
    static readonly (float s, float lat, Vector3 eye, float turn)[] views = { (310, -2.5f, new(-1.5f, 1.9f, -8), -8), (120, -2.5f, new(1.5f, 1.9f, -8), 8) };

    [MenuItem("Game/Take track pictures")]
    public static void Take()
    {
        for (int c = 0; c < Track.Count; c++) Shot(c, views[c].s, views[c].lat, views[c].eye, views[c].turn, $"Assets/Game/Art/track_{c}.jpg");
        AssetDatabase.Refresh(); EditorSceneManager.OpenScene("Assets/Game/Desert.unity");
    }

    public static void Shot(int c, float s, float lat, Vector3 eye, float turn, string file)
    {
        EditorSceneManager.OpenScene("Assets/Game/Desert.unity"); var race = UnityEngine.Object.FindAnyObjectByType<Race>();
        for (int k = 0; k < race.worlds.Length; k++) race.worlds[k].SetActive(k == c);
        foreach (var r in race.rivals) r.view.gameObject.SetActive(false);
        QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "Mobile"), true); ShaderUtil.allowAsyncCompilation = false; Track.Use(c);
        int i = Track.Mod(Mathf.RoundToInt(s / Track.Ds)); float x = Track.X[i] + Track.TZ[i] * lat, z = Track.Z[i] - Track.TX[i] * lat; var car = race.player.transform; var cam = race.player.GetComponentInChildren<Camera>() ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
        car.SetPositionAndRotation(Track.ToUnity(x, Track.Y[i] + .015f, z), Quaternion.LookRotation(Track.ToUnity(Track.TX[i], (Track.Y[Track.Mod(i + 1)] - Track.Y[i]) / Track.Ds, Track.TZ[i])));
        var rt = new RenderTexture(W * 2, H * 2, 24); cam.targetTexture = rt; cam.fieldOfView = 34; cam.transform.SetPositionAndRotation(car.TransformPoint(eye), car.rotation * Quaternion.Euler(4.5f, turn, 0));
        for (int k = 0; k < 3; k++) cam.Render();
        var small = RenderTexture.GetTemporary(W, H, 0); Graphics.Blit(rt, small); RenderTexture.active = small; var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null;
        File.WriteAllBytes(file, t.EncodeToJPG(92)); Track.Use(0); Debug.Log("PIC " + file);
    }
}
