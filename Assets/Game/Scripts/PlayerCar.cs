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
    /// The brake warning blinks twice a second, starting with the bright half. Not faster: quick red flashes can harm some people.
    public bool Blink => Mathf.Repeat(Time.time - fastSince, .5f) < .3f;
    float fastSince;
    public bool HelpOn { get => help; set { help = value; PlayerPrefs.SetInt("help", value ? 1 : 0); } }
    bool help; int brakeLevel;
    /// Slows the car when it is too fast for the bend ahead: 0 = off, 1 = light (later and softer, the player still has to brake), 2 = full.
    /// Until the player picks one it is light with tilt and off with buttons. Setting -1 goes back to that.
    public int BrakeLevel { get => brakeLevel >= 0 ? brakeLevel : DriveInput.Tilting ? 1 : 0; set => PlayerPrefs.SetInt("brakeLevel", brakeLevel = Mathf.Clamp(value, -1, 2)); }
    /// True while braking help brakes harder than the player.
    public bool Braked => Time.time < brakedUntil;
    float brakedUntil, settling; const float SettleTime = 1.5f; // after being put back, tilt steering comes in over this time
    public CarSim Sim => view.sim;
    /// While the car faces well away from the road: 1 turn left, 2 U-turn to the left, -1 and -2 the same to the right. Otherwise 0.
    public int WayBack { get; private set; }
    /// True with WayBack when reversing leads back to the road.
    public bool RoadBehind { get; private set; }
    float lostFor;
    /// The driver's view instead of the one from behind. Remembered; only for vehicles that have one.
    public bool Inside { get => seat && view.inside; set { seat = value; PlayerPrefs.SetInt("inside", value ? 1 : 0); } }
    bool seat; CarView seated;
    /// Metres driven by the player with this vehicle, all races together.
    public float Driven { get; private set; }
    public readonly Driver pilot = new Driver { slip = 0 };

    public const int RockLayer = 8, TreeLayer = 9;
    float yaw, steerIn, brakeIn, camY, shake, lean, look;

    void Awake()
    {
        seat = PlayerPrefs.GetInt("inside", 0) == 1;
        help = PlayerPrefs.GetInt("help", 1) == 1; brakeLevel = Mathf.Clamp(PlayerPrefs.GetInt("brakeLevel", -1), -1, 2);
        // Small things far away cost time and are hardly visible.
        var far = new float[32]; far[RockLayer] = 220; far[TreeLayer] = 500;
        cam.layerCullDistances = far;
    }

    /// The vehicle to race with.
    public void Use(int i) { Sit(null); view = vehicles[i]; view.Tune(); Show(i); Driven = PlayerPrefs.GetFloat("driven " + view.title, 0); }
    /// Shows a vehicle where the player's stands. In the menu this may be another one than in the paused race.
    void Show(int i)
    {
        vehicles[i].transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
        for (int k = 0; k < vehicles.Length; k++) if (vehicles[k].gameObject.activeSelf != (k == i)) vehicles[k].gameObject.SetActive(k == i);
    }

    // Switches between the outside and the inside of a vehicle.
    void Sit(CarView v)
    {
        if (seated == v) return;
        if (seated) Set(seated, false); if (v) Set(v, true); seated = v; cam.nearClipPlane = v ? .2f : .3f;
        static void Set(CarView c, bool on) { c.inside.SetActive(on); foreach (var r in c.notInside) r.enabled = !on; }
    }

    /// Call before saving the settings.
    public void Keep() => PlayerPrefs.SetFloat("driven " + view.title, Driven);

    public void ToggleAuto() { Auto = !Auto; pilot.Forget(); }

    /// Call after the car has been moved to a new place.
    public void Snap()
    {
        WayBack = 0; RoadBehind = false; lostFor = 0; yaw = Sim.h; steerIn = brakeIn = lean = brakedUntil = 0; settling = SettleTime; pilot.Forget(); view.Settle();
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
    /// early, 0 to 1: starts sooner and builds up more slowly (tilt, with the phone held nearly straight).
    public static float Help(CarSim s, float steerIn, float early = 0)
    {
        float Ahead = .75f + .4f * early, Free = 3.4f - .8f * early; // seconds looked ahead, metres from the centre line left alone
        if (s.vx < 5) return steerIn;
        float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h);
        float soon = Track.Locate(s.x + (sn * s.vx + cs * s.vy) * Ahead, s.z + (cs * s.vx - sn * s.vy) * Ahead).lat;
        float weight = Mathf.Clamp01((Mathf.Abs(soon) - Free) / (2.4f + 1.2f * early)) * .8f;
        if (weight <= 0) return steerIn;
        int q = Track.Mod(Mathf.RoundToInt((s.loc.s + 7 + s.vx * .42f) / Track.Ds)); float lat = Mathf.Clamp(s.loc.lat, -Free, Free);
        float tx = Track.X[q] + Track.TZ[q] * lat - s.x, tz = Track.Z[q] - Track.TX[q] * lat - s.z, a = Mathf.Atan2(tx, tz) - s.h;
        float angle = Mathf.Atan(2 * CarSim.L * Mathf.Sin(a) / Mathf.Sqrt(tx * tx + tz * tz)), want = Mathf.Clamp(angle / CarSim.SteerLimit(s.vx), -1, 1), mix = Mathf.Lerp(steerIn, want, weight);
        return soon > 0 ? Mathf.Min(steerIn, mix) : Mathf.Max(steerIn, mix); // +1 steers left, towards +lat
    }

    /// With tilt, help may take the player's steering away but not turn it round: that feels like the car doing the
    /// opposite. Only with the phone held nearly straight does it steer by itself.
    public static float Gentle(float steerIn, float helped)
    {
        float most = 1 - Mathf.Clamp01(Mathf.Abs(steerIn) / .3f);
        return steerIn > 0 ? Mathf.Max(helped, -most) : Mathf.Min(helped, most);
    }

    /// Braking help: 0 = none, up to .7 of the brake (light .4). Below 0 to -1 it is only near the limit, where the gas is eased.
    public static float BrakeHelp(CarSim s, int level) => level == 0 || s.vx < 12 || s.dirt ? -1 :
        level == 1 ? Mathf.Clamp((s.vx - 3 - Driver.SafeSpeed(s.loc.s + s.vx * .1f, 10.8f, 8, true)) / 5, -1, .4f) :
        Mathf.Clamp((s.vx - Driver.SafeSpeed(s.loc.s + s.vx * .25f, 10.3f, 6.5f, true)) / 4, -1, .7f);

    /// Where the road goes on, in degrees from the way the car points: + is left. Looks further ahead at speed, so that running wide is not taken for being lost.
    public static float RoadAt(CarSim s)
    {
        int q = Track.Mod(s.loc.i + Mathf.RoundToInt((12 + Mathf.Max(s.vx, 0) * .5f) / Track.Ds));
        return Mathf.DeltaAngle(s.h * Mathf.Rad2Deg, Mathf.Atan2(Track.X[q] - s.x, Track.Z[q] - s.z) * Mathf.Rad2Deg);
    }

    // The limits differ for showing and hiding, so that the sign does not flicker.
    void FindRoad(float dt)
    {
        var s = Sim; float to = RoadAt(s), off = Mathf.Abs(to); lostFor = off > (WayBack != 0 ? 30 : 50) ? lostFor + dt : 0;
        if (lostFor <= 0 || WayBack == 0 && lostFor < .5f) { WayBack = 0; RoadBehind = false; return; }
        int side = WayBack != 0 && off > 150 ? System.Math.Sign(WayBack) : to > 0 ? 1 : -1; // straight behind, both sides are as good: keep the first
        WayBack = side * (off > (Mathf.Abs(WayBack) == 2 ? 105 : 120) ? 2 : 1);
        // How much the car points out from the middle of the road, 1 = straight out: with its nose against a rail it has to reverse as well.
        int i = s.loc.i; float outward = (Mathf.Sin(s.h) * Track.TZ[i] - Mathf.Cos(s.h) * Track.TX[i]) * Mathf.Sign(s.loc.lat);
        RoadBehind = Mathf.Abs(WayBack) == 2 || Mathf.Abs(s.loc.lat) > 3 && outward > .7f;
    }

    static bool Warn(CarSim s, bool was) => s.vx > 12 && s.vx > Driver.SafeSpeed(s.loc.s + s.vx * .5f, 10.8f, 8, true) + (was ? 0 : 1.5f);

    /// Behind the menu: the car stands to the right of the panel.
    public void MenuView(int vehicle)
    {
        Sit(null); Show(vehicle); var v = vehicles[vehicle]; var t = v.transform; float far = v.eyeBack / 5.5f; var at = t.TransformPoint(-2.6f * far, 1.5f * far, -5.2f * far); at.y = Mathf.Max(at.y, Track.Height(-at.x, at.z) + .6f);
        cam.fieldOfView = 46; cam.transform.position = at; cam.transform.LookAt(t.TransformPoint(0, v.lookUp - .42f, 0)); cam.transform.Rotate(0, -19, 0, Space.World);
    }

    float leanTo;
    public void Drive(float dt, List<CarSim> cars)
    {
        var c = DriveInput.Read(); leanTo = 0;
        if (Auto && c.any) Auto = false;
        bool fast = !Auto && Warn(Sim, TooFast); if (fast && !TooFast) fastSince = Time.time; TooFast = fast;
        if (Auto)
        {
            WayBack = 0; RoadBehind = false; lostFor = 0;
            Sim.steady = false;
            pilot.Drive(Sim, cars, dt, out float angle, out float gas, out float brake);
            Sim.Step(dt, angle, gas, brake, true);
            if (pilot.Rescue(Sim, cars, dt)) Snap();
            return;
        }
        Driven += Sim.Speed * dt;
        steerIn = c.tilt ? c.steer * DriveInput.AtSpeed(Sim.Speed) : Ramp(steerIn, c.steer, Sim.Speed, dt);
        Sim.steady = true;
        float ease = BrakeHelp(Sim, BrakeLevel); if (ease > .05f && ease > c.brake) brakedUntil = Time.time + .25f;
        // The phone is often still turned when the car is put back; without this it would leave the road again at once.
        settling = Mathf.Max(0, settling - dt); if (c.tilt) steerIn *= 1 - settling / SettleTime;
        brakeIn = Brake(Sim, brakeIn, Mathf.Max(c.brake, ease), dt);
        float steer = help ? Help(Sim, steerIn, c.tilt ? 1 - Mathf.Clamp01(Mathf.Abs(steerIn) / .3f) : 0) : steerIn; if (help && c.tilt) steer = Gentle(steerIn, steer);
        leanTo = c.tilt ? steerIn : 0;
        // The brake wins when a thumb rests on both pedals.
        Sim.Step(dt, steer, c.brake > .1f ? 0 : c.gas * Mathf.Clamp01(-ease * 2), brakeIn);
        FindRoad(dt);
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
        Sit(Inside ? view : null);
        if (seated)
        {
            // In the seat: the view moves with the car's body, and looks a little towards the bend.
            var b = view.body; float turn = s.steer / CarSim.SteerLimit(Mathf.Abs(s.vx));
            view.insideWheel.localRotation = Quaternion.Euler(0, 0, Mathf.Clamp(turn, -1, 1) * 100);
            look = Mathf.Lerp(look, Mathf.Clamp(turn, -1, 1), 1 - Mathf.Exp(-5 * dt)); cam.fieldOfView = 60;
            var eye = b.TransformPoint(view.eye + new Vector3(across, up, 0) * .25f); cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(b.TransformPoint(-look * .7f, view.eye.y - .23f, 9) - eye, b.up)); return;
        }
        cam.transform.position = Track.ToUnity(x + cs * across, camY + up, z - sn * across);
        // With tilt the view leans and looks into the bend with the player's hands, + is left. The car itself hardly shows a turn from behind.
        lean = Mathf.Lerp(lean, leanTo * Mathf.InverseLerp(2, 12, s.Speed), 1 - Mathf.Exp(-7 * dt)); float side = lean * .6f;
        cam.transform.LookAt(Track.ToUnity(s.x + sn * 4 + cs * side, y + view.lookUp + up * .4f, s.z + cs * 4 - sn * side)); if (lean != 0) cam.transform.Rotate(0, 0, lean * 6);
        cam.fieldOfView = 46 + k * 15;
    }
}
