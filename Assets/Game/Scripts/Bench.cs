using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Measures what each graphics feature costs on the phone. Idle unless started with:
/// adb shell am start -n com.tanvish.carracing/com.unity3d.player.UnityPlayerGameActivity --ez bench true
/// Add --ei at 197 for the view along the beach (a track sample; the default is in the desert).
/// Results are BENCH lines in logcat. The view is fixed so the lines can be compared.
public class Bench : MonoBehaviour
{
    public PlayerCar car;
    public Race race;
    public int trackIndex = 760, rounds = 2;

    public static bool Requested()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        using var intent = activity.Call<AndroidJavaObject>("getIntent");
        return intent.Call<bool>("getBooleanExtra", "bench", false);
#else
        return false;
#endif
    }

    static int At(int usual)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
        using var intent = activity.Call<AndroidJavaObject>("getIntent");
        return intent.Call<int>("getIntExtra", "at", usual);
#else
        return usual;
#endif
    }

    IEnumerator Start()
    {
        if (!Requested()) yield break;
        yield return null;
        trackIndex = At(trackIndex);
        Application.targetFrameRate = 60;
        race.enabled = false; race.sound.Silence(); car.Hold(trackIndex);
        for (int i = 0; i < race.rivals.Length; i++) { var v = race.rivals[i].view; v.sim.Place(trackIndex + 5 + i * 4, i % 2 == 0 ? 2.7f : -2.7f); v.Settle(); }
        var rp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var all = FindObjectsByType<MeshRenderer>();
        var hud = FindAnyObjectByType<Hud>();
        float scale = rp.renderScale, shadow = rp.shadowDistance; int msaa = rp.msaaSampleCount;

        var tests = new (string name, Action on, Action off)[]
        {
            ("baseline", () => { }, () => { }),
            ("scale 0.55", () => rp.renderScale = .55f, () => rp.renderScale = scale),
            ("no msaa", () => rp.msaaSampleCount = 1, () => rp.msaaSampleCount = msaa),
            ("no shadows", () => rp.shadowDistance = 0, () => rp.shadowDistance = shadow),
            ("no hud", () => hud.GetComponent<Canvas>().enabled = false, () => hud.GetComponent<Canvas>().enabled = true),
            Hide("no terrain", r => r.name.StartsWith("Terrain")),
            Hide("no coast", r => r.name is "TerrainSea" or "TerrainSand" or "VergeSand"),
            Hide("no verge+road", r => r.name.StartsWith("Verge") || r.name == "Road"),
            Hide("no rocks+trees", r => r.name.StartsWith("namaq") || r.name.StartsWith("quiver")),
            Hide("no car", r => r.GetComponentInParent<CarView>() == car.view),
            Hide("no rivals", r => r.GetComponentInParent<CarView>() && r.GetComponentInParent<CarView>() != car.view),
        };
        for (int round = 0; round < rounds; round++)
            foreach (var t in tests)
            {
                t.on();
                yield return new WaitForSecondsRealtime(.6f);
                int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(3);
                float ms = (Time.realtimeSinceStartup - t0) * 1000 / (Time.frameCount - f0);
                t.off();
                Debug.Log($"BENCH round={round} {t.name}: {ms:F1} ms");
            }
        Debug.Log("BENCH done");
        Application.targetFrameRate = hud.targetFps; race.enabled = true; race.Restart(); // hand the game back

        (string, Action, Action) Hide(string name, Func<MeshRenderer, bool> which)
        {
            var list = all.Where(which).ToArray();
            return (name, () => { foreach (var r in list) r.enabled = false; }, () => { foreach (var r in list) r.enabled = true; });
        }
    }
}
