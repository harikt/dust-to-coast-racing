using System;
using System.Collections.Generic;
using UnityEngine;

/// Race against the rivals: grid, countdown, laps, positions, damage and results. Ported from
/// src/race.js. Not ported yet: time trial.
public class Race : MonoBehaviour
{
    [Serializable] public class Rival { public string name; public CarView view; public Color color; public float pace, nerve, slip; }
    public class Entry
    {
        public string name; public Color color; public CarSim sim; public CarView view; public CarDamage damage; public Driver driver;
        public float prog, last, end; public int lap;
        /// Damage state: seconds until repaired, protected time after a repair, time knocked out (-1 = not).
        public float wreck, safe, outAt, sting, took, clean; public bool gone;
        public bool Me => driver == null; public bool Done => end >= 0; public bool Out => outAt >= 0; public bool Down => wreck > 0 || Out;
    }
    public enum Phase { Count, Run, Finished }
    public enum DamageMode { Off, Respawn, Knockout }

    public PlayerCar player;
    public Rival[] rivals;
    public CarAudio sound;
    public CrashEffects effects;
    public TyreMarks marks;
    /// Road, ground and scenery of each circuit, in the order of Track. Only the one in use is switched on.
    public GameObject[] worlds;

    public static readonly string[] LevelNames = { "Easy", "Medium", "Hard" };
    static readonly float[] LevelPace = { .8f, .91f, 1 };
    // Health the player loses, against what the same hit costs a rival: on/off buttons are hard to be precise with.
    static readonly float[] LevelHurt = { .5f, .67f, 1 };

    // Menu choices. They are remembered, and take effect when a race starts.
    public int Level { get => PlayerPrefs.GetInt("level", 1); set => PlayerPrefs.SetInt("level", value); }
    public int Circuit { get => Mathf.Clamp(PlayerPrefs.GetInt("track", 0), 0, Track.Count - 1); set => PlayerPrefs.SetInt("track", value); }
    public int Vehicle { get => Mathf.Clamp(PlayerPrefs.GetInt("vehicle", 0), 0, player.vehicles.Length - 1); set { PlayerPrefs.SetInt("vehicle", value); if (MenuOpen) player.MenuView(Vehicle); } }
    public int Laps { get => PlayerPrefs.GetInt("laps", 3); set => PlayerPrefs.SetInt("laps", value); }
    public DamageMode Damage { get => (DamageMode)PlayerPrefs.GetInt("damage", 1); set => PlayerPrefs.SetInt("damage", (int)value); }
    public string PlayerPlate { get => PlayerPrefs.GetString("plate", "RACER 01"); set { PlayerPrefs.SetString("plate", value); Mark(); } }
    public string PlayerNumber { get => PlayerPrefs.GetString("number", "1"); set { PlayerPrefs.SetString("number", value); Mark(); } }
    void Mark() { foreach (var v in player.vehicles) v.GetComponent<CarMarks>().Set(PlayerPlate, PlayerNumber); }

    public int RaceLaps { get; private set; } = 3;
    public DamageMode RaceDamage { get; private set; }
    int raceLevel = 1;
    /// The menu has choices that only the next race will use.
    public bool Changed => CanResume && (Circuit != Track.Current || player.vehicles[Vehicle] != player.view || Level != raceLevel || Laps != RaceLaps || Damage != RaceDamage);
    public bool MenuOpen { get; private set; }
    public bool CanResume { get; private set; }
    public Phase State { get; private set; }
    public float Countdown { get; private set; }
    public float Clock { get; private set; }
    public Entry Me { get; private set; }
    public string Message => Time.time < messageUntil ? message : "";
    public readonly List<Entry> order = new();
    public int Position => order.IndexOf(Me) + 1;
    public IReadOnlyList<Entry> All => all;

    readonly List<Entry> all = new();
    readonly List<CarSim> cars = new(); // cars still on the track
    Comparison<Entry> byPlace;
    string message = ""; float messageUntil;

    void Say(string s) { message = s; messageUntil = Time.time + 1.8f; }

    void Start()
    {
        // Finished cars first, then those still racing, then knocked-out ones (last to go out first).
        byPlace = (a, b) =>
            a.Out || b.Out ? !a.Out ? -1 : !b.Out ? 1 : b.outAt.CompareTo(a.outAt) :
            a.Done && b.Done ? a.end.CompareTo(b.end) : a.Done ? -1 : b.Done ? 1 : b.prog.CompareTo(a.prog);
        foreach (var r in rivals)
        {
            r.view.sim.power = 360000 * (.95f + .05f * r.pace);
            all.Add(new Entry { name = r.name, color = r.color, view = r.view, sim = r.view.sim, damage = r.view.GetComponent<CarDamage>(), driver = new Driver() });
        }
        all.Add(Me = new Entry { name = "You", color = new Color(.77f, .13f, .17f), view = player.view, sim = player.Sim, damage = player.view.GetComponent<CarDamage>() });
        Mark(); Restart(); OpenMenu(); CanResume = false;
    }

    /// Opening the menu pauses the race.
    public void OpenMenu() { CanResume = State != Phase.Finished; MenuOpen = true; sound.Silence(); player.MenuView(Vehicle); player.Keep(); PlayerPrefs.Save(); }
    public void CloseMenu() { MenuOpen = false; player.Return(); DriveInput.Centre(); }
    /// Start a race with the menu's choices, the player driving.
    public void Begin() { player.Auto = false; player.Keep(); if (DriveInput.Tilting) PlayerPrefs.SetInt("tiltRaces", PlayerPrefs.GetInt("tiltRaces", 0) + 1); Restart(); }

    void UseCircuit(int c)
    {
        Track.Use(c);
        for (int i = 0; i < worlds.Length; i++) if (i != c) worlds[i].SetActive(false);
        worlds[c].SetActive(true);
    }

    public void Restart()
    {
        UseCircuit(Circuit);
        player.Use(Vehicle); Me.view = player.view; Me.sim = player.Sim; Me.damage = player.view.GetComponent<CarDamage>();
        MenuOpen = false; raceLevel = Mathf.Clamp(Level, 0, 2); RaceLaps = Laps; RaceDamage = Damage;
        // Rivals start in random order with the player at the back.
        int n = rivals.Length; var grid = new int[n];
        for (int i = 0; i < n; i++) grid[i] = i;
        for (int i = n - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (grid[i], grid[j]) = (grid[j], grid[i]); }
        cars.Clear(); effects.Clear(); marks.Clear(); message = "";
        for (int k = 0; k < all.Count; k++)
        {
            var e = all[k]; int slot = e.Me ? n : grid[k];
            e.sim.Place(Mathf.RoundToInt(Track.StartIndex - (9 + slot * 8) / Track.Ds), slot % 2 == 1 ? -2.7f : 2.7f);
            e.sim.hp = 100; e.sim.hold = false; e.wreck = e.safe = e.sting = e.took = e.clean = 0; e.outAt = -1; e.gone = false;
            e.view.gameObject.SetActive(true); e.damage.Repair(); cars.Add(e.sim);
            e.last = e.sim.loc.s; e.prog = Track.Wrap(e.last - Track.StartIndex * Track.Ds); e.lap = 0; e.end = -1;
            if (!e.Me) { var r = rivals[k]; e.driver = new Driver { calm = CalmStart, pace = LevelPace[raceLevel] * r.pace, nerve = r.nerve, slip = r.slip }; }
            e.view.Settle();
        }
        parked = 0; stranded = behind = 0; player.pilot.parkAt = -1; player.pilot.calm = CalmStart; player.Snap();
        order.Clear(); order.AddRange(all); order.Sort(byPlace);
        Clock = 0; Countdown = 4.2f; State = Phase.Count;
    }

    // ---- after the finish: cars line up along the edge of the road before the first bend, the first
    // to finish furthest on, so that nobody has to pass a parked car and the road stays free.
    const float ParkFirst = 220, ParkGap = 11, ParkSide = 4.6f;
    int parked;

    void Park(Entry e)
    {
        var d = e.Me ? player.pilot : e.driver;
        if (e.Me) { d.Forget(e.sim.loc.lat); d.calm = 0; e.sim.steady = false; }
        d.parkAt = (Track.StartIndex * Track.Ds + ParkFirst - ParkGap * parked++) % Track.Length;
        d.parkLat = ParkSide;
    }

    void DriveToPark(Entry e, float dt)
    {
        var s = e.sim; var d = e.Me ? player.pilot : e.driver;
        if (s.hold) return;
        d.Drive(s, cars, dt, out float angle, out float gas, out float brake);
        s.Step(dt, angle, gas, brake, true);
        if (s.Speed < 1.2f && Track.Wrap(d.parkAt - s.loc.s) < 3) { s.vx = s.vy = s.r = 0; s.Step(dt, 0, 0, 0); s.hold = true; }
        else if (d.Rescue(s, cars, dt)) { if (e.Me) player.Snap(); else e.view.Settle(); }
    }

    const float CalmStart = 22; // seconds of careful driving while the field is bunched up

    public void ResetPlayer()
    {
        if (State == Phase.Count || Me.Down || Me.Done) return;
        player.Sim.Place(player.Sim.loc.i, Mathf.Clamp(player.Sim.loc.lat, -3, 3)); player.Snap();
    }

    // ---- health: each impact costs (speed into the obstacle)^1.8; clean driving wins a little back
    public void Hurt(Entry e, float v)
    {
        if (RaceDamage == DamageMode.Off || State == Phase.Count || e.Done || e.Down || e.safe > 0 || v < 2) return;
        // One crash touches for many frames: charge only its worst moment.
        float cost = .25f * Mathf.Pow(v, 1.8f) * (e.Me ? LevelHurt[raceLevel] : 1) * e.sim.frail, add = Mathf.Max(0, cost - (e.sting > 0 ? e.took : 0));
        if (add <= 0) return;
        e.took = Mathf.Max(cost, e.sting > 0 ? e.took : 0); e.sting = .35f; e.clean = 0;
        float was = e.sim.hp; e.sim.hp = Mathf.Max(0, was - add);
        if (was >= 25 && e.sim.hp < 25) { e.sim.pull = UnityEngine.Random.value < .5f ? -1 : 1; if (e.Me && e.sim.hp > 0) Say(player.view.title + " badly damaged"); }
        if (e.sim.hp > 0) return;
        if (RaceDamage == DamageMode.Knockout)
        {
            e.outAt = Clock; e.wreck = 4; Say(e.Me ? "Knocked out" : e.name + " is out");
            if (e.Me) State = Phase.Finished;
            Debug.Log($"RACE {e.name} knocked out at {Clock:F2}");
        }
        else { e.wreck = 5; if (e.Me) Say("Wrecked! Repairing"); Debug.Log($"RACE {e.name} wrecked at {Clock:F2}"); }
    }

    void Health(Entry e, float dt)
    {
        var s = e.sim; e.sting -= dt; e.safe -= dt;
        if (e.wreck > 0)
        {
            e.wreck -= dt;
            if (e.wreck > 0) return;
            e.wreck = 0;
            if (e.Out) { if (!e.Me) { e.gone = true; cars.Remove(s); e.view.gameObject.SetActive(false); } return; }
            // Back on the road where nobody is about to come through.
            if (FreeLane(s, out float y))
            {
                s.Place(Mathf.RoundToInt(s.loc.s / Track.Ds), y); s.hp = 100; s.hold = false; e.safe = 2; e.clean = 0; e.damage.Repair(); e.view.Settle();
                if (e.Me) { Say("Repaired"); player.Snap(); } else e.driver.Forget(y);
                return;
            }
            e.wreck = .2f; return;
        }
        if (e.Out) return;
        e.clean = s.loc.d < Track.Half + 1 && s.Speed > 14 ? e.clean + dt : Mathf.Min(e.clean, 3);
        if (e.clean > 5 && s.hp < 50) s.hp = Mathf.Min(50, s.hp + 1.5f * dt);
    }

    bool FreeLane(CarSim s, out float y)
    {
        for (int k = 0; k < 3; k++)
        {
            y = k == 0 ? 0 : k == 1 ? 3.2f : -3.2f; bool free = true;
            foreach (var c in cars) if (c != s) { float d = Track.Wrap(c.loc.s - s.loc.s); if (d > -26 && d < 9 && Mathf.Abs(c.loc.lat - y) < 2.8f) { free = false; break; } }
            if (free) return true;
        }
        y = 0; return false;
    }

    // The player's car standing still off the road (stopped, or pushing against something) goes back
    // to the road once nobody is about to come through.
    // The same goes for a car driving along the back of a guard rail, which cannot get through; it keeps its speed.
    const float StrandedTime = 3, BehindTime = 2;
    float stranded, behind;
    /// Countdown to the return to the road, or "". Starts after a moment, so that it does not flash up for a short stop.
    public string ReturnText
    {
        get
        {
            if (State != Phase.Run || Me.Down || player.Auto || Mathf.Max(stranded, behind) < .4f) return "";
            float left = Mathf.Min(stranded > 0 ? StrandedTime - stranded : 9, behind > 0 ? BehindTime - behind : 9);
            return left > 0 ? "Back to road in " + Mathf.CeilToInt(left) : "Waiting for a gap";
        }
    }
    void Unstrand(float dt)
    {
        var s = player.Sim; stranded = s.dirt && s.Speed < 1.5f ? stranded + dt : 0;
        behind = Mathf.Abs(s.loc.lat) > Track.Rail && Track.RailSide[s.loc.i] == (s.loc.lat > 0 ? 1 : -1) ? behind + dt : 0;
        if (stranded < StrandedTime && behind < BehindTime || !FreeLane(s, out float y)) return;
        float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h), along = (sn * s.vx + cs * s.vy) * Track.TX[s.loc.i] + (cs * s.vx - sn * s.vy) * Track.TZ[s.loc.i];
        s.Place(Mathf.RoundToInt(s.loc.s / Track.Ds), y); s.vx = Mathf.Clamp(along, 0, Driver.SafeSpeed(s.loc.s, 10.8f, 8, true)); player.Snap(); stranded = behind = 0; Say("Back on the road"); Debug.Log($"RACE You put back on the road at {Clock:F2}, s={s.loc.s:F0}");
    }

    static void Stop(CarSim s, float dt)
    {
        if (s.Speed < 1.5f) { s.hold = true; s.vx = s.vy = s.r = 0; }
        s.Step(dt, 0, 0, s.hold ? 0 : .5f);
    }

    void Update()
    {
        DriveInput.Hold(!MenuOpen);
        if (MenuOpen) return;
        float dt = Mathf.Min(Time.deltaTime, .05f);
        if (State == Phase.Count)
        {
            Countdown -= dt; DriveInput.Centre(dt);
            if (Countdown <= 0) State = Phase.Run;
        }
        else
        {
            Clock += dt;
            foreach (var e in all)
            {
                if (e.gone) continue;
                if (e.Down) { Stop(e.sim, dt); continue; }
                if (e.Done) { DriveToPark(e, dt); continue; }
                if (e.Me) { player.Drive(dt, cars); Unstrand(dt); continue; }
                e.driver.Drive(e.sim, cars, dt, out float angle, out float gas, out float brake);
                e.sim.Step(dt, angle, gas, brake, true);
                if (e.driver.Rescue(e.sim, cars, dt)) e.view.Settle();
            }
            for (int i = 0; i < cars.Count; i++) for (int j = i + 1; j < cars.Count; j++) CarSim.Collide(cars[i], cars[j]);
            foreach (var e in all) if (!e.gone) Health(e, dt);
            foreach (var e in all)
            {
                if (e.Out) continue;
                e.prog += Track.Wrap(e.sim.loc.s - e.last); e.last = e.sim.loc.s;
                if (e.prog < e.lap * Track.Length) continue;
                e.lap++;
                if (e.lap <= RaceLaps || e.Done) continue;
                e.end = Clock; Park(e);
                if (e.Me) State = Phase.Finished;
                Debug.Log($"RACE {e.name} finished at {Clock:F2}");
            }
        }
        foreach (var e in all) if (!e.gone) { e.view.Pose(dt); Impact(e, dt); if (State != Phase.Count) marks.Tick(e.sim); }
        if (State != Phase.Count) order.Sort(byPlace);
        player.Follow(dt);
        sound.Tick(dt, this);
        foreach (var e in all) e.sim.hit = e.sim.thud = 0;
    }

    // Dents, sparks, smoke and lost health from what the simulation reported this frame.
    void Impact(Entry e, float dt)
    {
        var s = e.sim; float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h); var v = Track.ToUnity(sn * s.vx + cs * s.vy, 0, cs * s.vx - sn * s.vy);
        if (s.hit > 1.2f)
        {
            float y = e.view.transform.position.y;
            Hurt(e, s.hit);
            e.damage.Hit(Track.ToUnity(s.hitX, y + .55f, s.hitZ), Track.ToUnity(s.hitNx, 0, s.hitNz), s.hit);
            if (s.hitMetal) effects.Burst(Track.ToUnity(s.hitX, y + .45f, s.hitZ), v, s.hit);
        }
        if (s.dirt && s.Speed > 5 && UnityEngine.Random.value < dt * (e.Me ? 22 : 8))
            effects.Dust(e.view.transform.TransformPoint(UnityEngine.Random.value < .5f ? -.95f : .95f, .2f, -1.5f), v);
        if (s.hp < 50 && UnityEngine.Random.value < dt * (s.hp <= 0 ? 24 : s.hp < 25 ? 14 : 6))
            effects.Puff(e.view.transform.TransformPoint(0, .85f, 1.7f), v, s.hp <= 0 ? .12f : s.hp < 25 ? .35f : .9f);
    }
}
