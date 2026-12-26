using UnityEngine;

/// All game sound. The player's engine blends loops recorded at different speeds; rivals use one
/// loop each, placed in 3D. Clips are made by Tools/make_sounds.py.
public class CarAudio : MonoBehaviour
{
    [Tooltip("Idle, low, mid, high")] public AudioClip[] engine;
    public AudioClip wind, gravel, scrape, squeal, crashBig, crashSmall, thud, beep, go;

    static readonly float[] LayerRpm = { 728, 5019, 6407, 7623 }; // printed by make_sounds.py
    static readonly float[] Gears = { 0, 55, 95, 140, 185, 225, 300 }; // top speed of each gear, km/h

    AudioSource[] layers, rivals; AudioSource windS, gravelS, scrapeS, squealS, shots; AudioLowPassFilter tone;
    int gear = 1, lastCount; float rpm = 900, cut; bool muted;

    public int Gear => gear;
    public float Rpm => rpm;
    public bool Muted
    {
        get => muted;
        set { muted = value; AudioListener.volume = muted ? 0 : 1; PlayerPrefs.SetInt("muted", muted ? 1 : 0); }
    }

    void Awake()
    {
        Muted = PlayerPrefs.GetInt("muted", 0) == 1;
        // One child holds the engine so that a single filter shapes all its layers.
        var g = new GameObject("Engine"); g.transform.SetParent(transform, false);
        layers = new AudioSource[engine.Length];
        for (int i = 0; i < engine.Length; i++) layers[i] = Loop(engine[i], g);
        tone = g.AddComponent<AudioLowPassFilter>(); tone.lowpassResonanceQ = 1;
        windS = Loop(wind, gameObject); gravelS = Loop(gravel, gameObject); scrapeS = Loop(scrape, gameObject); squealS = Loop(squeal, gameObject);
        shots = gameObject.AddComponent<AudioSource>(); shots.playOnAwake = false;
    }

    static AudioSource Loop(AudioClip clip, GameObject on)
    {
        var s = on.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.volume = 0; s.playOnAwake = false;
        s.time = Random.value * clip.length * .9f; s.Play(); return s;
    }

    public void Silence() { foreach (var s in FindObjectsByType<AudioSource>()) s.volume = 0; }

    static float Rev(float kmh, float gas, int gear)
    {
        float lo = Gears[gear - 1] * .62f, hi = Gears[gear];
        return 1100 + Mathf.Clamp01((kmh - lo) / (hi - lo)) * 6300 + (kmh < 4 ? gas * 2600 : 0);
    }

    static void To(AudioSource s, float volume, float dt, float seconds = .05f) => s.volume = Mathf.Lerp(s.volume, volume, 1 - Mathf.Exp(-dt / seconds));

    public void Tick(float dt, Race race)
    {
        var c = race.player.Sim; float speed = c.Speed, kmh = speed * 3.6f;
        // Gearbox: a short lift of the throttle on each upshift.
        if (cut > 0) cut -= dt;
        else if (gear < 6 && kmh > Gears[gear]) { gear++; cut = .13f; }
        else if (gear > 1 && kmh < Gears[gear - 1] * .84f) gear--;
        rpm = Mathf.Lerp(rpm, Rev(kmh, c.gas, gear), 1 - Mathf.Exp(-14 * dt));
        float gas = cut > 0 ? .15f : c.gas, loud = .3f + .35f * gas;
        for (int i = 0; i < layers.Length; i++)
        {
            // Equal-power blend between the two loops nearest in speed; idle hands over early.
            float w = 0;
            if (i > 0 && rpm < LayerRpm[i]) w = Mathf.InverseLerp(Lower(i - 1), Upper(i), rpm);
            else if (i < layers.Length - 1 && rpm >= LayerRpm[i]) w = 1 - Mathf.InverseLerp(Lower(i), Upper(i + 1), rpm);
            else if (i == layers.Length - 1) w = 1;
            layers[i].volume = Mathf.Sin(w * Mathf.PI / 2) * loud; layers[i].pitch = Mathf.Clamp(rpm / LayerRpm[i] * race.player.view.voice, .3f, 3);
        }
        tone.cutoffFrequency = Mathf.Lerp(tone.cutoffFrequency, 700 + rpm * .35f + gas * 5000, 1 - Mathf.Exp(-dt / .05f));

        float skid = Mathf.Max(0, c.slip - .09f) * 4 + (c.brake > .7f && speed > 9 ? .1f : 0);
        To(squealS, c.dirt || speed < 5 ? 0 : Mathf.Min(.4f, skid), dt); squealS.pitch = .85f + Mathf.Min(.45f, speed * .009f);
        To(windS, Mathf.Min(.5f, speed * speed / 4900 * .6f), dt, .1f); windS.pitch = .8f + speed * .009f;
        To(gravelS, c.dirt ? Mathf.Min(.9f, speed * .045f) : 0, dt, .06f); gravelS.pitch = .8f + Mathf.Min(.5f, speed * .012f);
        To(scrapeS, c.scrape > 0 ? Mathf.Min(.5f, speed * .02f) : 0, dt, .03f);

        if (rivals == null) MakeRivals(race);
        for (int i = 0; i < rivals.Length; i++)
        {
            if (!race.rivals[i].view.gameObject.activeSelf) continue; // knocked out
            if (!rivals[i].isPlaying) rivals[i].Play();
            var s = race.rivals[i].view.sim; float k = s.Speed * 3.6f; int q = 1; while (q < 6 && k > Gears[q]) q++;
            rivals[i].pitch = Mathf.Lerp(rivals[i].pitch, Rev(k, s.gas, q) / LayerRpm[2] * (1 + i * .017f), 1 - Mathf.Exp(-14 * dt));
            To(rivals[i], .35f + .4f * s.gas, dt);
        }

        Vector3 ear = race.player.cam.transform.position;
        foreach (var e in race.All)
        {
            float near = e.Me ? 1 : Mathf.Min(1, 9 / (Vector3.Distance(e.view.transform.position, ear) + 4));
            if (e.sim.thud > 0) shots.PlayOneShot(thud, near * (.3f + .5f * e.sim.thud));
            if (e.sim.hit > 1.2f && near > .05f) shots.PlayOneShot(e.sim.hit > 7 ? crashBig : crashSmall, near * (.25f + .75f * Mathf.Min(1, e.sim.hit / 14)));
        }

        int count = race.State == Race.Phase.Count ? race.Countdown > 3 ? 4 : Mathf.CeilToInt(race.Countdown) : 0;
        if (count != lastCount) { if (count > 0 && count < 4) shots.PlayOneShot(beep, .5f); else if (count == 0) shots.PlayOneShot(go, .5f); lastCount = count; }
    }

    // Blend zones. The step from idle to the first driving loop is large, so it is made low down.
    static float Lower(int i) => i == 0 ? 1300 : LayerRpm[i];
    static float Upper(int i) => i == 1 ? 2400 : LayerRpm[i];

    void MakeRivals(Race race)
    {
        rivals = new AudioSource[race.rivals.Length];
        for (int i = 0; i < rivals.Length; i++)
        {
            var s = rivals[i] = Loop(engine[2], race.rivals[i].view.gameObject);
            s.spatialBlend = 1; s.dopplerLevel = .4f; s.minDistance = 5; s.maxDistance = 160; s.rolloffMode = AudioRolloffMode.Logarithmic; s.spread = 40;
        }
    }
}
