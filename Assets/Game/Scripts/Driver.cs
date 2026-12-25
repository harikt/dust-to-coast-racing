using System.Collections.Generic;
using UnityEngine;

/// Computer driver, ported from src/ai.js: follows the racing line, brakes for corners
/// and plans around the cars nearby.
public class Driver
{
    public float pace = 1, nerve = .5f, slip = .05f;
    public float next = 8; // seconds until the next chance of a mistake
    /// Seconds left of driving with extra room; used at the start, while the field is bunched up.
    public float calm;
    /// After the finish: distance along the track and side at which to stop. Negative = racing.
    public float parkAt = -1, parkLat;
    float line, off, hold, err, stuck; bool hasLine, hasOff;
    const float Edge = Track.Half - 1.25f;

    struct Near { public float ds, lat, v; }
    readonly List<Near> near = new();
    static readonly float[] Gaps = { 2.85f, -2.85f, 3.6f, -3.6f };

    public void Forget(float lat) { line = lat; hasLine = true; hasOff = false; stuck = 0; }
    public void Forget() { hasLine = hasOff = false; stuck = 0; }

    public void Drive(CarSim s, List<CarSim> cars, float dt, out float steerAngle, out float gas, out float brake)
    {
        float v = Mathf.Max(s.vx, 0), slat = s.loc.lat; int i = Mathf.FloorToInt(s.loc.s / Track.Ds + .5f), q = Track.Mod(i + Mathf.FloorToInt((7 + v * .42f) / Track.Ds + .5f));
        float ideal = Track.Line[q];
        if (!hasLine) { line = slat; hasLine = true; }
        hold -= dt; if (hold <= 0) hasOff = false;
        // Now and then a driver brakes too late and runs wide.
        calm -= dt; bool careful = calm > 0; float room = careful ? 3.5f : 0;
        next -= dt; if (next < 0 && !careful) { next = 5 + Random.value * 9; if (Random.value < slip * 4) err = 1.3f; }
        err -= dt;
        bool parking = parkAt >= 0; float left = parking ? Track.Wrap(parkAt - s.loc.s) : 0;
        float want = hasOff ? off : parking ? parkLat : ideal, cap = 99, beside = 0; bool hasBeside = false;
        near.Clear();
        foreach (var c in cars)
        {
            if (c == s) continue;
            float ds = Track.Wrap(c.loc.s - s.loc.s);
            if (ds > -16 && ds < 60) near.Add(new Near { ds = ds, lat = c.loc.lat, v = c.vx });
        }
        foreach (var n in near)
        {
            if (n.ds > 0)
            {
                float reach = 6 + v * .22f + Mathf.Max(0, v - n.v) * 1.7f;
                if (!(parking && n.ds > left + 5) && n.ds < reach && Mathf.Abs(n.lat - want) < 2.5f && v > n.v - 1.5f && hold < .5f)
                {
                    // Blocked: look for a gap on either side.
                    float best = 1e9f, pick = 0;
                    foreach (float g in Gaps)
                    {
                        float y = n.lat + g, cost = Mathf.Abs(y - slat) + .45f * Mathf.Abs(y - ideal);
                        if (cost < best && Free(y, n.ds + 9)) { best = cost; pick = y; }
                    }
                    if (best < 1e9f) { off = want = pick; hasOff = true; hold = 1.7f; }
                }
                if (Mathf.Abs(n.lat - slat) < 2.35f && n.ds < reach + 4 + room * 2) cap = Mathf.Min(cap, Mathf.Max(0, n.v + (n.ds - (6.6f - nerve + room)) * (careful ? .6f : .9f)));
            }
            else if (n.ds > -15 && n.ds < -5 && n.v > v + .5f && !hasOff && Mathf.Abs(Track.K[q]) < .004f && nerve > .55f && !careful)
                want += Mathf.Clamp(n.lat - want, -1.6f, 1.6f); // cover the inside once
            if (Mathf.Abs(n.ds) < 5.6f && (!hasBeside || Mathf.Abs(n.lat - slat) < Mathf.Abs(beside - slat))) { beside = n.lat; hasBeside = true; }
        }
        if (hasBeside) want = slat >= beside ? Mathf.Max(want, beside + 2.6f) : Mathf.Min(want, beside - 2.6f); // leave room side by side
        want = Mathf.Clamp(want, -Edge, Edge); line += Mathf.Clamp(want - line, -5 * dt, 5 * dt);

        float grip = 9.6f * pace * (careful ? .88f : 1) * (err > 0 ? 1.16f : 1), slow = 7.2f * pace, target = 70; bool offline = Mathf.Abs(line - ideal) > 1.4f;
        for (int d = 0; d < 200; d += 4)
        {
            int j = Track.Mod(i + Mathf.FloorToInt(d / Track.Ds + .5f)); float k = Mathf.Abs(Track.LineK[j]);
            if (offline) { float r = Track.K[j]; k = Mathf.Max(k, Mathf.Abs(r / (1 - r * line))); }
            target = Mathf.Min(target, Mathf.Sqrt(grip / Mathf.Max(k, .0004f) + 2 * slow * d));
        }
        if (s.dirt) target = Mathf.Min(target, 24);
        target = Mathf.Min(target, cap);
        if (parking) target = Mathf.Min(target, Mathf.Sqrt(13 * Mathf.Max(0, left)));
        float tx = Track.X[q] + Track.TZ[q] * line - s.x, tz = Track.Z[q] - Track.TX[q] * line - s.z, a = Mathf.Atan2(tx, tz) - s.h;
        steerAngle = Mathf.Atan(2 * 2.8f * Mathf.Sin(a) / Mathf.Sqrt(tx * tx + tz * tz));
        gas = Mathf.Clamp01((target - v) * .6f); brake = v > 1 ? Mathf.Clamp01((v - target) * .28f) : 0;
        // Full braking while turning spins the car. It matters where a fast road bends before the braking point, with cars close together.
        if (Track.BendBrake < 1 && v > 20)
            brake = Mathf.Min(brake, Mathf.Lerp(1, Track.BendBrake, Mathf.InverseLerp(.0003f, .0012f, Mathf.Abs(Track.K[Track.Mod(i)])))) * (1 - .7f * Mathf.InverseLerp(.1f, .25f, s.slip));
    }

    /// Speed at which the bends ahead can be taken: along the racing line, or following the middle of the road.
    public static float SafeSpeed(float s, float grip, float slow, bool middle = false)
    {
        int i = Mathf.FloorToInt(s / Track.Ds + .5f); float target = 70;
        for (int d = 0; d < 200; d += 4)
        {
            int j = Track.Mod(i + Mathf.FloorToInt(d / Track.Ds + .5f)); float k = Mathf.Abs(Track.LineK[j]);
            if (middle) k = Mathf.Max(k, Mathf.Abs(Track.K[j]));
            target = Mathf.Min(target, Mathf.Sqrt(grip / Mathf.Max(k, .0004f) + 2 * slow * d));
        }
        return target;
    }

    bool Free(float y, float ahead)
    {
        if (Mathf.Abs(y) > Edge) return false;
        foreach (var n in near) if (n.ds > -6.5f && n.ds < ahead && Mathf.Abs(n.lat - y) < 2.5f) return false;
        return true;
    }

    /// Puts a stranded car back on the road once there is room. True if it was moved.
    public bool Rescue(CarSim s, List<CarSim> cars, float dt)
    {
        int i = Track.Mod(Mathf.FloorToInt(s.loc.s / Track.Ds + .5f));
        float facing = Mathf.Cos(s.h - Mathf.Atan2(Track.TX[i], Track.TZ[i]));
        stuck = s.Speed < 2.5f || facing < -.2f || s.loc.d > Track.Half + 5 ? stuck + dt : 0;
        if (stuck < 3) return false;
        for (int k = 0; k < 3; k++)
        {
            float y = k == 0 ? 0 : k == 1 ? 3 : -3; bool free = true;
            foreach (var c in cars) if (c != s && Mathf.Abs(Track.Wrap(c.loc.s - s.loc.s)) < 9 && Mathf.Abs(c.loc.lat - y) < 2.6f) { free = false; break; }
            if (!free) continue;
            s.Place(i, y); Forget(y); return true;
        }
        return false;
    }
}
