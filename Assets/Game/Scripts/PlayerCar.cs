using System.Collections.Generic;
using UnityEngine;

/// The player's controls, autopilot and chase camera, for whichever vehicle is in use. Race calls these each frame.
public class PlayerCar : MonoBehaviour
{
    [Tooltip("The one in the race")] public CarView view;
    [Tooltip("All that can be picked, in the order of the menu")] public CarView[] vehicles;
    public Camera cam;
    public bool Auto;
    /// True while the car is too fast for the bend ahead (shown as a warning).
    public bool TooFast { get; private set; }
    public bool HelpOn { get => help; set { help = value; PlayerPrefs.SetInt("help", value ? 1 : 0); } }
    bool help;
    public CarSim Sim => view.sim;
    public readonly Driver pilot = new Driver { slip = 0 };

    public const int RockLayer = 8, TreeLayer = 9;
    float yaw, steerIn, brakeIn, camY, shake;

    void Awake()
    {
        help = PlayerPrefs.GetInt("help", 1) == 1;
        // Small things far away cost time and are hardly visible.
        var far = new float[32]; far[RockLayer] = 220; far[TreeLayer] = 500;
        cam.layerCullDistances = far;
    }

    /// The vehicle to race with.
    public void Use(int i) { view = vehicles[i]; view.Tune(); Show(i); }
    /// Shows a vehicle where the player's stands. In the menu this may be another one than in the paused race.
    void Show(int i)
    {
        vehicles[i].transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
        for (int k = 0; k < vehicles.Length; k++) if (vehicles[k].gameObject.activeSelf != (k == i)) vehicles[k].gameObject.SetActive(k == i);
    }

    public void ToggleAuto() { Auto = !Auto; pilot.Forget(); }

    /// Call after the car has been moved to a new place.
    public void Snap()
    {
        yaw = Sim.h; steerIn = brakeIn = 0; pilot.Forget(); view.Settle();
        camY = view.transform.position.y + view.eyeUp; Follow(0);
    }

    /// Park at a track sample with a fixed camera (used by Bench).
    public void Hold(int i) { Sim.Place(i); Snap(); }

    /// Buttons are all or nothing, so the steering builds up gradually and reaches less far at speed.
    /// Gentler than the demo (3.2, 5 and no limit), where a short tap moved the car 3 m sideways.
    public static float Ramp(float now, float want, float speed, float dt)
    {
        want *= Mathf.Lerp(1, .55f, Mathf.InverseLerp(15, 45, speed));
        bool more = want != 0 && now * want >= 0 && Mathf.Abs(want) > Mathf.Abs(now);
        return Mathf.MoveTowards(now, want, (more ? 1.8f : 4) * dt);
    }

    /// Brake button to brake force: builds up over a fifth of a second, and eases a little while
    /// cornering, more if the back steps out. It must stay strong: the player brakes in bends when
    /// already too fast. CarSim.steady does most of the work of keeping the car straight.
    public static float Brake(CarSim s, float now, float want, float dt)
    {
        if (s.vx > 4)
        {
            float turn = Mathf.Abs(s.ay) / ((s.dirt ? .72f * s.sandGrip : 1.28f) * CarSim.G), slide = Mathf.Abs(Mathf.Atan2(s.vy - CarSim.LR * s.r, s.vx));
            want *= Mathf.Lerp(1, .85f, turn) * Mathf.Lerp(1, s.dirt ? .85f : .6f, Mathf.InverseLerp(.12f, .3f, slide));
        }
        return Mathf.MoveTowards(now, want, (want > now ? 5 : 10) * dt);
    }

    /// Steering help: when the car is about to leave the middle of the road, blends in just enough
    /// steering to follow the road. It never works against a player already steering back harder.
    public static float Help(CarSim s, float steerIn)
    {
        const float Ahead = .75f, Free = 3.4f; // seconds looked ahead, metres from the centre line left alone
        if (s.vx < 5) return steerIn;
        float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h);
        float soon = Track.Locate(s.x + (sn * s.vx + cs * s.vy) * Ahead, s.z + (cs * s.vx - sn * s.vy) * Ahead).lat;
        float weight = Mathf.Clamp01((Mathf.Abs(soon) - Free) / 2.4f) * .8f;
        if (weight <= 0) return steerIn;
        int q = Track.Mod(Mathf.RoundToInt((s.loc.s + 7 + s.vx * .42f) / Track.Ds)); float lat = Mathf.Clamp(s.loc.lat, -Free, Free);
        float tx = Track.X[q] + Track.TZ[q] * lat - s.x, tz = Track.Z[q] - Track.TX[q] * lat - s.z, a = Mathf.Atan2(tx, tz) - s.h;
        float angle = Mathf.Atan(2 * CarSim.L * Mathf.Sin(a) / Mathf.Sqrt(tx * tx + tz * tz)), want = Mathf.Clamp(angle / CarSim.SteerLimit(s.vx), -1, 1), mix = Mathf.Lerp(steerIn, want, weight);
        return soon > 0 ? Mathf.Min(steerIn, mix) : Mathf.Max(steerIn, mix); // +1 steers left, towards +lat
    }

    static bool Warn(CarSim s, bool was) => s.vx > 12 && s.vx > Driver.SafeSpeed(s.loc.s + s.vx * .5f, 10.8f, 8, true) + (was ? 0 : 1.5f);

    /// Behind the menu: the car stands to the right of the panel.
    public void MenuView(int vehicle)
    {
        Show(vehicle); var v = vehicles[vehicle]; var t = v.transform; float far = v.eyeBack / 5.5f; var at = t.TransformPoint(-2.6f * far, 1.5f * far, -5.2f * far); at.y = Mathf.Max(at.y, Track.Height(-at.x, at.z) + .6f);
        cam.fieldOfView = 46; cam.transform.position = at; cam.transform.LookAt(t.TransformPoint(0, v.lookUp - .42f, 0)); cam.transform.Rotate(0, -19, 0, Space.World);
    }

    public void Drive(float dt, List<CarSim> cars)
    {
        var c = DriveInput.Read();
        if (Auto && c.any) Auto = false;
        TooFast = !Auto && Warn(Sim, TooFast);
        if (Auto)
        {
            Sim.steady = false;
            pilot.Drive(Sim, cars, dt, out float angle, out float gas, out float brake);
            Sim.Step(dt, angle, gas, brake, true);
            if (pilot.Rescue(Sim, cars, dt)) Snap();
            return;
        }
        steerIn = Ramp(steerIn, c.steer, Sim.Speed, dt);
        Sim.steady = true;
        brakeIn = Brake(Sim, brakeIn, c.brake, dt);
        // The brake wins when a thumb rests on both pedals.
        Sim.Step(dt, help ? Help(Sim, steerIn) : steerIn, c.brake > .1f ? 0 : c.gas, brakeIn);
    }

    /// Back from the menu to the vehicle in the race.
    public void Return() { Show(System.Array.IndexOf(vehicles, view)); Follow(1); }

    public void Follow(float dt)
    {
        var s = Sim;
        float k = Mathf.Clamp01(s.Speed / 60), want = s.h + Mathf.Atan2(s.vy, Mathf.Max(s.vx, 6)) * .6f;
        yaw += Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad * (1 - Mathf.Exp(-6.5f * dt));
        float dist = view.eyeBack + k * .7f, sn = Mathf.Sin(yaw), cs = Mathf.Cos(yaw), x = s.x - sn * dist, z = s.z - cs * dist, y = view.transform.position.y;
        camY = Mathf.Max(Track.Height(x, z) + .6f, Mathf.Lerp(camY, y + view.eyeUp, 1 - Mathf.Exp(-9 * dt)));
        // Rough ground shakes the view.
        float rough = s.dirt ? Mathf.Clamp01(s.Speed / 25) : 0; shake = Mathf.MoveTowards(shake, rough, 4 * dt);
        float t = Time.time * 13, up = (Mathf.PerlinNoise(t, 0) - .5f) * .16f * shake, across = (Mathf.PerlinNoise(0, t) - .5f) * .1f * shake;
        cam.transform.position = Track.ToUnity(x + cs * across, camY + up, z - sn * across);
        cam.transform.LookAt(Track.ToUnity(s.x + sn * 4, y + view.lookUp + up * .4f, s.z + cs * 4));
        cam.fieldOfView = 46 + k * 15;
    }
}
