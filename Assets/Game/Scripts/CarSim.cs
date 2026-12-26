using UnityEngine;

/// Car handling, ported from src/car.js. Pure simulation in the demo's space (see Track).
public class CarSim
{
    public const float LF = 1.485f, LR = 1.314f, L = LF + LR, G = 9.81f, WheelRadius = .384f, M = 1420, IZ = 2300;
    // Body outline at fence height, measured from the model: side, forward.
    static readonly Vector2[] Outline = { new(.82f, 2.43f), new(1.07f, 2.1f), new(1.15f, 1.65f), new(1.15f, .1f), new(1.15f, -1.5f), new(1.12f, -1.94f) };

    public float x, z, h, vx, vy, r, steer, ax, ay, stun, slip, gas, brake, scrape, power = 360000;
    /// What sets a vehicle apart; the car has 1 everywhere. traction = grip for driving off (four-wheel drive), drag = air,
    /// sandDrag = slowing on sand before it gets deep, sandGrip = grip there, frail = health lost in a crash.
    public float traction = 1, drag = 1, sandDrag = 1, sandGrip = 1, frail = 1;
    /// Events since they were last cleared: hardest impact (m/s), jolt over a low stone (0-1).
    public float hit, thud, jolt;
    public bool hitMetal;
    /// Where the hardest impact was and which way it pushed the car.
    public float hitX, hitZ, hitNx, hitNz;
    /// Health: under 50 the engine weakens, under 25 the steering pulls to one side. hold = parked.
    public float hp = 100, pull = 1;
    public bool hold;
    /// Brake balance for the player: braking takes little grip from the rear wheels. Without it (as in
    /// the demo) hard braking while steering spins the car.
    public bool steady;
    /// Player only: the brake button reverses once the car has stopped; until then it brakes, also when rolling backwards.
    public bool backing;
    bool rolled; // was rolling backwards under braking: stay stopped until the brake is released
    Solids.Item lastBump;
    public bool dirt;
    public Track.Loc loc;
    /// What the player's brake button does now: true = reverse, false = brake.
    public bool WillReverse => vx < .6f && (backing || !rolled && Speed < 1.5f);
    public float Speed => Mathf.Sqrt(vx * vx + vy * vy);

    public void Place(int i, float lat = 0)
    {
        i = Track.Mod(i);
        x = Track.X[i] + Track.TZ[i] * lat; z = Track.Z[i] - Track.TX[i] * lat;
        h = Mathf.Atan2(Track.TX[i], Track.TZ[i]);
        vx = vy = r = steer = ax = ay = stun = slip = hit = thud = jolt = scrape = gas = brake = 0; lastBump = null; backing = rolled = false;
        loc = Track.Locate(x, z);
    }

    /// steerIn: +1 is full left, or a wheel angle in radians when angle is true.
    public void Step(float dt, float steerIn, float gas, float brake, bool angle = false)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(dt / .004f));
        this.gas = gas; this.brake = brake;
        if (hold) return;
        for (int i = 0; i < n; i++) Sub(dt / n, steerIn, gas, brake, angle);
    }

    /// Largest wheel angle at a speed, in radians.
    public static float SteerLimit(float v) => Mathf.Lerp(.45f, .055f, Mathf.Pow(Mathf.Clamp01(v / 62), .55f));

    /// Player's braking on sand, in g. More than the tyres' grip there: locked wheels dig in.
    const float SandBrake = .98f;
    /// Deep sand: metres from the middle of the road where it starts and is deepest, and the slowing there in m/s2.
    const float DeepFrom = 8, DeepTo = 18, DeepRate = 10;

    static float Tire(float a, float d) => -d * Mathf.Sin(1.45f * Mathf.Atan(9.5f * a));
    static float Ease(float rate, float dt) => 1 - Mathf.Exp(-rate * dt);

    void Sub(float dt, float steerIn, float gas, float brake, bool angle)
    {
        loc = Track.Locate(x, z); dirt = loc.d > Track.Half + .6f;
        float mu = dirt ? .72f * sandGrip : 1.28f;
        stun = Mathf.Max(0, stun - dt); scrape = Mathf.Max(0, scrape - dt);
        float v = Mathf.Abs(vx), lim = SteerLimit(v);
        steer += Mathf.Clamp((angle ? Mathf.Clamp(steerIn, -.45f, .45f) : steerIn * lim) - steer, -1.7f * dt, 1.7f * dt);
        float shift = steady && ax < 0 ? .06f : .17f, fzf = M * G * LR / L - M * ax * shift, fzr = M * G * LF / L + M * ax * shift;
        float drive = gas * Mathf.Min(power * (hp < 50 ? .72f + .0056f * hp : 1) / Mathf.Max(v, 8), fzr * mu * .97f * traction), br = brake * M * G * (steady ? dirt ? SandBrake : mu * 1.06f : mu * .92f);
        if (brake <= 0) rolled = false; else if (vx < -1.5f && !backing) rolled = true;
        if (vx > .6f) backing = false; else if (brake > 0 && !rolled && Speed < 1.5f) backing = true;
        if (brake > 0 && vx < .6f && (backing || !steady)) { br = 0; drive = steady ? -brake * 9500 * Mathf.Clamp01((vx + 12) / 2) : -brake * 4200 * (vx > -9 ? 1 : 0); }
        float dir = Mathf.Clamp(vx, -1, 1);
        // Sand drags far more than in the demo, where it slowed the car no more than the road did.
        float res = .42f * drag * vx * v + (dirt ? (.1f * G + .0025f * v * v) * sandDrag * M : .014f * M * G) * dir + (gas > 0 || brake > 0 ? 0 : 900 * dir);
        // Traction control: spend only the grip cornering leaves over.
        float sg = ay / (mu * G);
        if (drive > 0) drive = Mathf.Min(drive, fzr * mu * traction * Mathf.Sqrt(Mathf.Max(.04f, 1 - sg * sg)));
        float fyf = 0, fyr = 0, vd = Mathf.Max(v, 3); bool dyn = Speed > 4;
        slip = 0;
        if (dyn)
        {
            float af = Mathf.Atan2(vy + LF * r, vd) - (steer + (hp < 25 ? .004f * pull : 0)) * JsSign(vx), ar = Mathf.Atan2(vy - LR * r, vd);
            float use = Mathf.Clamp((drive > 0 ? drive / traction : br * (steady ? .12f : .35f)) / (fzr * mu), 0, .94f);
            fyf = Tire(af, fzf * mu); fyr = Tire(ar, fzr * mu * 1.12f) * Mathf.Sqrt(1 - use * use * .75f);
            slip = Mathf.Max(Mathf.Abs(ar), Mathf.Abs(Mathf.Atan2(vy + LF * r, vd) - steer));
        }
        float a = (drive - br * JsSign(vx) - res - fyf * Mathf.Sin(steer)) / M;
        if (dyn)
        {
            float cs0 = Mathf.Cos(steer);
            ay = (fyf * cs0 + fyr) / M;
            vx += (a + vy * r) * dt; vy += (ay - vx * r) * dt; r += (LF * fyf * cs0 - LR * fyr) / IZ * dt;
            // Stability control, mostly lost for a moment after a hard hit.
            float e = stun > 0 ? .15f : 1, rm = mu * G / Mathf.Max(v, 6), rt = Mathf.Clamp(vx * Mathf.Tan(steer) / L, -rm, rm);
            r += (rt - r) * Ease(2.6f * e, dt); vy *= Mathf.Exp(-.9f * e * dt);
        }
        else
        {
            vx += a * dt; float k = Ease(12, dt);
            r = Mathf.Lerp(r, vx * Mathf.Tan(steer) / L, k); vy = Mathf.Lerp(vy, LR * r, k); ay = vx * r;
        }
        r = Mathf.Clamp(r, -4.5f, 4.5f); ax = Mathf.Lerp(ax, a, Ease(10, dt)); h += r * dt;
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h);
        x += (sn * vx + cs * vy) * dt; z += (cs * vx - sn * vy) * dt;
        loc = Track.Locate(x, z);
        if (Mathf.Abs(loc.d - Track.Rail) < 2.9f) Fence(sn, cs, loc.lat);
        if (loc.d > 7) Solids.Near(x, z, this);
        // Outer boundary of the drivable desert. The sand gets deeper towards it, but only for a car
        // heading out, so that driving or reversing back is not harder.
        float sd = JsSign(loc.lat), over = Mathf.Abs(loc.lat) - 24;
        float deep = Mathf.Clamp01((Mathf.Abs(loc.lat) - DeepFrom) / (DeepTo - DeepFrom));
        if (deep > 0)
        {
            float outward = sd * ((sn * vx + cs * vy) * Track.TZ[loc.i] - (cs * vx - sn * vy) * Track.TX[loc.i]);
            if (outward > 0) { float keep = Mathf.Max(0, 1 - DeepRate * deep * Mathf.Min(1, outward / 3) * dt / Mathf.Max(Speed, .5f)); vx *= keep; vy *= keep; }
        }
        if (over > 0)
        {
            float nx = Track.TZ[loc.i] * sd, nz = -Track.TX[loc.i] * sd; x -= nx * over; z -= nz * over;
            float wx = sn * vx + cs * vy, wz = cs * vx - sn * vy, vn = wx * nx + wz * nz;
            if (vn > 0) { wx = (wx - nx * vn) * .985f; wz = (wz - nz * vn) * .985f; vx = sn * wx + cs * wz; vy = cs * wx - sn * wz; }
        }
    }

    // Guard rail: test points around the body outline, from whichever side the car is on.
    void Fence(float sn, float cs, float lat)
    {
        float sd = JsSign(lat), dir = Mathf.Abs(lat) < Track.Rail ? 1 : -1, px = 0, pz = 0, worst = 0;
        foreach (var p in Outline) for (int side = -1; side <= 1; side += 2)
        {
            float w = p.x * side, rx = sn * p.y + cs * w, rz = cs * p.y - sn * w;
            var o = Track.Locate(x + rx, z + rz);
            if (Track.RailSide[o.i] != sd || JsSign(o.lat) != sd) continue;
            float pen = dir > 0 ? Mathf.Abs(o.lat) - (Track.Rail - .09f) : Track.Rail + .18f - Mathf.Abs(o.lat);
            if (pen <= 0) continue;
            float nx = -Track.TZ[o.i] * sd * dir, nz = Track.TX[o.i] * sd * dir;
            if (pen > worst) { worst = pen; px = nx; pz = nz; }
            float wx = sn * vx + cs * vy, wz = cs * vx - sn * vy, cx = wx + r * rz, cz = wz - r * rx, vn = cx * nx + cz * nz;
            scrape = .12f;
            if (vn >= 0) continue;
            float Arm(float ux, float uz) => rz * ux - rx * uz;
            float Inv(float ux, float uz) { float q = Arm(ux, uz); return 1 / M + q * q / IZ; }
            float tx = -nz, tz = nx, jn = -1.22f * vn / Inv(nx, nz), jt = Mathf.Clamp(-(cx * tx + cz * tz) / Inv(tx, tz), -.3f * jn, .3f * jn);
            float jx = nx * jn + tx * jt, jz = nz * jn + tz * jt;
            wx += jx / M; wz += jz / M; vx = sn * wx + cs * wz; vy = cs * wx - sn * wz;
            r = Mathf.Clamp(r + Arm(jx, jz) / IZ, -4.5f, 4.5f);
            if (-vn > 3) stun = Mathf.Max(stun, Mathf.Min(1.1f, -vn * .08f));
            Struck(-vn, true, x + rx, z + rz, nx, nz);
        }
        worst = Mathf.Min(worst, .3f); x += px * worst; z += pz * worst;
    }

    void Struck(float speed, bool metal, float px, float pz, float nx, float nz)
    {
        if (speed > hit) { hit = speed; hitMetal = metal; hitX = px; hitZ = pz; hitNx = nx; hitNz = nz; }
    }

    /// Rocks and tree trunks: immovable boxes. Knee-high stones only jolt the car.
    public void Touch(Solids.Item o)
    {
        Vector2 f = new(Mathf.Sin(h), Mathf.Cos(h)), side = new(f.y, -f.x), of = new(o.fx, o.fz), os = new(o.fz, -o.fx); // (x, z)
        Vector2 c = new Vector2(x, z) + f * Off, p = new(o.x, o.z), d = p - c, n = default;
        float reach = 2.6f + o.radius, dep = 1e9f;
        if (d.sqrMagnitude > reach * reach) return;
        for (int k = 0; k < 4; k++)
        {
            Vector2 m = k == 0 ? f : k == 1 ? side : k == 2 ? of : os; float g = Vector2.Dot(d, m);
            float e = HL * Mathf.Abs(Vector2.Dot(f, m)) + HW * Mathf.Abs(Vector2.Dot(side, m)) + o.b * Mathf.Abs(Vector2.Dot(of, m)) + o.a * Mathf.Abs(Vector2.Dot(os, m)) - Mathf.Abs(g);
            if (e <= 0) return;
            if (e < dep) { dep = e; n = g < 0 ? m : -m; }
        }
        if (o.kind == Solids.Kind.Bump)
        {
            if (lastBump == o) return;
            lastBump = o; float s = Speed; jolt = Mathf.Min(1, s / 20); vx *= .97f; if (s > 5) thud = jolt;
            return;
        }
        Vector2 at = default; int hits = 0;
        for (int i = -1; i <= 1; i += 2) for (int j = -1; j <= 1; j += 2)
        {
            Vector2 w = c + f * (HL * i) + side * (HW * j), u = w - p;
            if (Mathf.Abs(Vector2.Dot(u, of)) < o.b + .03f && Mathf.Abs(Vector2.Dot(u, os)) < o.a + .03f) { at += w; hits++; }
            w = p + of * (o.b * i) + os * (o.a * j); u = w - c;
            if (Mathf.Abs(Vector2.Dot(u, f)) < HL + .03f && Mathf.Abs(Vector2.Dot(u, side)) < HW + .03f) { at += w; hits++; }
        }
        at = hits > 0 ? at / hits : p;
        x += n.x * dep; z += n.y * dep;
        Vector2 ra = new(at.x - x, at.y - z), v = f * vx + side * vy, rel = new(v.x + r * ra.y, v.y - r * ra.x);
        float vn = Vector2.Dot(rel, n);
        if (vn >= 0) return;
        float Arm(Vector2 q) => ra.y * q.x - ra.x * q.y;
        float Inv(Vector2 q) { float g = Arm(q); return 1 / M + g * g / IZ; }
        Vector2 t = new(-n.y, n.x); float jn = -1.15f * vn / Inv(n), jt = Mathf.Clamp(-Vector2.Dot(rel, t) / Inv(t), -.4f * jn, .4f * jn);
        Vector2 J = n * jn + t * jt; v += J / M; vx = Vector2.Dot(v, f); vy = Vector2.Dot(v, side);
        r = Mathf.Clamp(r + Arm(J) / IZ, -4.5f, 4.5f);
        if (-vn > 3) stun = Mathf.Max(stun, Mathf.Min(1.1f, -vn * .08f));
        Struck(-vn, false, at.x, at.y, n.x, n.y);
    }

    // ---- contact between two cars: oriented boxes on the ground plane, one impulse with friction
    const float HW = 1.12f, HL = 2.18f, Off = .24f; // half width, half length, box centre ahead of the origin

    /// Separates two touching cars and returns the impact speed, or 0.
    public static float Collide(CarSim a, CarSim b)
    {
        if ((b.x - a.x) * (b.x - a.x) + (b.z - a.z) * (b.z - a.z) > 32) return 0;
        Vector2 fa = new(Mathf.Sin(a.h), Mathf.Cos(a.h)), fb = new(Mathf.Sin(b.h), Mathf.Cos(b.h)); // (x, z)
        Vector2 ca = new Vector2(a.x, a.z) + fa * Off, cb = new Vector2(b.x, b.z) + fb * Off, d = cb - ca, n = default;
        float dep = 1e9f;
        for (int k = 0; k < 4; k++)
        {
            Vector2 f = k < 2 ? fa : fb, m = k % 2 == 0 ? f : new Vector2(f.y, -f.x);
            float g = Vector2.Dot(d, m), o = Ext(fa, m) + Ext(fb, m) - Mathf.Abs(g);
            if (o <= 0) return 0;
            if (o < dep) { dep = o; n = g < 0 ? -m : m; }
        }
        // Contact point: average of corners lying inside the other box.
        Vector2 c = default; int count = 0;
        Corners(ca, fa, cb, fb, ref c, ref count); Corners(cb, fb, ca, fa, ref c, ref count);
        c = count > 0 ? c / count : (ca + cb) / 2;
        a.x -= n.x * dep / 2; a.z -= n.y * dep / 2; b.x += n.x * dep / 2; b.z += n.y * dep / 2;
        Vector2 va = World(a, fa), vb = World(b, fb), ra = new(c.x - a.x, c.y - a.z), rb = new(c.x - b.x, c.y - b.z);
        Vector2 rel = new(vb.x + b.r * rb.y - va.x - a.r * ra.y, vb.y - b.r * rb.x - va.y + a.r * ra.x);
        float vn = Vector2.Dot(rel, n);
        if (vn >= 0) return 0;
        Vector2 t = new(-n.y, n.x);
        float j = -1.18f * vn / Inv(n), jt = Mathf.Clamp(-Vector2.Dot(rel, t) / Inv(t), -.22f * j, .22f * j);
        Vector2 J = n * j + t * jt;
        Apply(a, fa, va, ra, -1); Apply(b, fb, vb, rb, 1);
        return -vn;

        static float Ext(Vector2 q, Vector2 m) => HL * Mathf.Abs(Vector2.Dot(q, m)) + HW * Mathf.Abs(q.y * m.x - q.x * m.y);
        static Vector2 World(CarSim s, Vector2 q) => new(q.x * s.vx + q.y * s.vy, q.y * s.vx - q.x * s.vy);
        static float Arm(Vector2 r, Vector2 u) => r.y * u.x - r.x * u.y;
        float Inv(Vector2 u) { float p = Arm(ra, u), q = Arm(rb, u); return 2 / M + p * p / IZ + q * q / IZ; }
        static void Corners(Vector2 s, Vector2 q, Vector2 o, Vector2 p, ref Vector2 sum, ref int hits)
        {
            for (int i = -1; i <= 1; i += 2) for (int k = -1; k <= 1; k += 2)
            {
                Vector2 w = s + q * (HL * i) + new Vector2(q.y, -q.x) * (HW * k), u = w - o;
                if (Mathf.Abs(Vector2.Dot(u, p)) < HL + .05f && Mathf.Abs(u.x * p.y - u.y * p.x) < HW + .05f) { sum += w; hits++; }
            }
        }
        void Apply(CarSim s, Vector2 q, Vector2 v, Vector2 r, float g)
        {
            Vector2 w = v + J * (g / M); s.vx = Vector2.Dot(q, w); s.vy = q.y * w.x - q.x * w.y;
            s.r = Mathf.Clamp(s.r + g * Arm(r, J) / IZ, -4.5f, 4.5f);
            if (-vn > 2.5f) s.stun = Mathf.Max(s.stun, Mathf.Min(1.3f, -vn * .09f));
            s.Struck(-vn, true, c.x, c.y, n.x * g, n.y * g);
        }
    }

    // Mathf.Sign(0) is 1; JavaScript's Math.sign(0) is 0, and braking at rest relies on that.
    static float JsSign(float v) => v > 0 ? 1 : v < 0 ? -1 : 0;
}
