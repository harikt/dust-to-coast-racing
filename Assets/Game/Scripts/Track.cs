using System;
using UnityEngine;

/// Road path and terrain height, ported from the browser demo's src/track.js.
/// Works in the demo's right-handed space: heading 0 faces +z and +x is LEFT.
/// Convert with ToUnity (negates x) only when placing things in the scene.
public static class Track
{
    public const float Half = 6f, Rail = 7.5f;
    public const int StartIndex = 40;
    // The circuit in use. All of this is replaced by Use().
    public static int N { get; private set; }
    public static float Length { get; private set; }
    public static float Ds { get; private set; }
    public static float[] X, Y, Z, TX, TZ, K;
    /// Racing line: sideways offset (+ is left) and its curvature at each sample.
    public static float[] Line, LineK;
    /// Side needing a guard rail at each sample: +1 left, -1 right, 0 none.
    public static int[] RailSide;
    /// Height of the water at the coast. Only the view uses it: cars are stopped 24 m from the middle of the road, before the beach ends.
    public static float Sea { get; private set; }

    public struct Loc { public int i; public float s, lat, d, y; }

    /// What makes one circuit. Mesas are flat-topped hills with steep sides: x, z, height, radius.
    class Circuit
    {
        public string name, about; public double[,] points, hills, mesas = new double[0, 4], river = new double[0, 3]; public bool coast, green; public float map, fadeFrom = 560, fadeTo = 690, bendBrake = 1;
        public Data data; // worked out when first used
    }
    class Data { public int n; public float length, ds, sea; public float[] x, y, z, tx, tz, k, line, lineK; public int[] rail; public short[] grid; }

    static readonly double[,] CoastPoints =
    {
        {0,-300},{170,-320},{300,-230},{310,-80},{200,20},{230,150},{340,260},{270,380},
        {90,400},{-40,310},{-120,190},{-280,210},{-390,90},{-340,-70},{-210,-120},{-150,-240}
    };
    static readonly double[,] CoastHills =
    {
        {60,-120,26,75},{90,250,34,85},{-230,30,30,70},{430,60,46,95},{-190,400,50,110},
        {-430,-260,55,130},{180,-470,40,100},{470,430,45,110},{-560,200,48,100}
    };

    static readonly double[,] PassPoints =
    {
        {167,-352},{-53,-359},{-264,-343},{-396,-264},{-414,-141},{-326,-62},{-194,-88},{-84,-180},{13,-123},{-40,0},{-176,62},{-326,79},
        {-431,167},{-405,308},{-264,361},{-123,282},{18,317},{150,264},{158,132},{273,53},{387,79},{466,-18},{431,-176},{326,-308}
    };

    static readonly Circuit[] circuits =
    {
        new() { name = "The Coast", about = "Desert road by the sea", points = CoastPoints, hills = CoastHills, coast = true, map = .00104f },
        new()
        {
            name = "The Pass", about = "Green valley and river", points = PassPoints, map = .00098f, fadeFrom = 720, fadeTo = 830, bendBrake = .3f, green = true,
            hills = new double[,] { {-330,280,17,215} },
            mesas = new double[,]
            {
                {190,-150,48,105},{-210,-215,34,66},{330,240,46,90},{-510,20,40,75},{-60,480,42,85},{520,230,50,100},{-470,-440,45,90},{100,-520,40,95},{-100,170,26,55},{-335,205,30,52},
                {-560,330,58,100},{640,-120,60,110},{-650,-200,55,110},{-260,610,62,110},{270,560,50,100},{-250,-600,55,105},{600,-420,58,120},{-680,120,50,80}
            },
            // Beside the start straight, on the outside: x, z, height of the water.
            river = new double[,]
            {
                {830,-690,4.5},{640,-600,3.8},{480,-535,3.2},{350,-450,2.7},{250,-402,1.9},{167,-390,1},{60,-394,-.3},{-53,-397,-1.5},{-160,-395,-2.3},{-275,-384,-3.2},{-370,-345,-3.5},{-440,-310,-3.6},{-540,-330,-3.8},{-650,-350,-4},{-830,-330,-4.2}
            }
        }
    };
    public static int Count => circuits.Length;
    public static string Name(int c) => circuits[c].name;
    public static string About(int c) => circuits[c].about;
    /// Which circuit is in use, and what belongs to it.
    public static int Current { get; private set; } = -1;
    public static bool HasCoast => circuits[Current].coast;
    /// A green valley: meadows, woods and a river in place of the desert. The mesas are drawn as round hills there.
    public static bool Green => circuits[Current].green;
    /// The hardest that rivals and the autopilot brake while turning (1 = no limit).
    public static float BendBrake => circuits[Current].bendBrake;
    /// Size of a metre on the small map (which is 1 wide), so that each circuit fills it.
    public static float MapScale => circuits[Current].map;

    const int Cell = 10, Grid = 150;
    static double[,] P, Hills, Mesas; static float[,] river = new float[0, 3]; static short[] grid; static float fadeFrom, fadeTo; static bool coast;

    public static Vector3 ToUnity(float x, float y, float z) => new Vector3(-x, y, z);
    public static int Mod(int i, int n) => ((i % n) + n) % n;
    public static int Mod(int i) => Mod(i, N);
    /// Shortest signed distance along the lap.
    public static float Wrap(float d) { d %= Length; return d > Length / 2 ? d - Length : d < -Length / 2 ? d + Length : d; }
    /// The first bend that starts within `reach` metres of s, or the one s is in: 1 left, -1 right, 0 none. The same bends as the road signs.
    public static int BendAhead(float s, float reach)
    {
        int i = Mathf.FloorToInt(s / Ds + .5f);
        for (int d = 0; d * Ds <= reach; d++) { int a = Turn(i + d); if (a != 0 && a == Turn(i + d + 4)) return a; }
        return 0;
        // A bend needs less than about 155 km/h.
        static int Turn(int j) { j = Mod(j); float k = Mathf.Max(Mathf.Abs(K[j]), Mathf.Abs(LineK[j])); return Mathf.Abs(K[j]) > .003f && k > 10.8f / (43 * 43) ? K[j] > 0 ? 1 : -1 : 0; }
    }
    public static float SStep(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    static Track() => Use(0);

    /// Switch to another circuit. Cars must be placed again afterwards. The first use of a circuit takes a moment to work it out.
    public static void Use(int c)
    {
        c = Math.Clamp(c, 0, circuits.Length - 1); if (c == Current) return;
        var o = circuits[c]; Current = c; P = o.points; Hills = o.hills; Mesas = o.mesas; coast = o.coast; fadeFrom = o.fadeFrom; fadeTo = o.fadeTo; river = Smooth(o.river);
        if (o.data == null)
        {
            grid = new short[Grid * Grid]; Calculate();
            o.data = new Data { n = N, length = Length, ds = Ds, sea = Sea, x = X, y = Y, z = Z, tx = TX, tz = TZ, k = K, line = Line, lineK = LineK, rail = RailSide, grid = grid };
            return;
        }
        var d = o.data; N = d.n; Length = d.length; Ds = d.ds; Sea = d.sea; X = d.x; Y = d.y; Z = d.z; TX = d.tx; TZ = d.tz; K = d.k; Line = d.line; LineK = d.lineK; RailSide = d.rail; grid = d.grid;
    }

    /// The middle of the river, every few metres: x, z, height of the water. Empty without one.
    public static float[,] River => river;
    public const float RiverHalf = 9;
    static float[,] Smooth(double[,] p)
    {
        const int steps = 14; int n = p.GetLength(0); if (n == 0) return new float[0, 3];
        var o = new float[(n - 1) * steps + 1, 3];
        for (int i = 0; i < o.GetLength(0); i++)
        {
            int b = Math.Min(i / steps, n - 2), a = Math.Max(b - 1, 0), c = b + 1, d = Math.Min(b + 2, n - 1); double t = (double)i / steps - b;
            for (int k = 0; k < 3; k++) o[i, k] = (float)(.5 * (2 * p[b, k] + (p[c, k] - p[a, k]) * t + (2 * p[a, k] - 5 * p[b, k] + 4 * p[c, k] - p[d, k]) * t * t + (3 * p[b, k] - p[a, k] - 3 * p[c, k] + p[d, k]) * t * t * t));
        }
        return o;
    }
    /// Metres to the middle of the river, and the height of the water there.
    public static float RiverAt(float x, float z, out float level)
    {
        float best = 1e9f; level = -99;
        for (int i = 0; i < river.GetLength(0) - 1; i++)
        {
            float ax = river[i, 0], az = river[i, 1], bx = river[i + 1, 0] - ax, bz = river[i + 1, 1] - az, t = Mathf.Clamp01(((x - ax) * bx + (z - az) * bz) / (bx * bx + bz * bz));
            float dx = x - ax - bx * t, dz = z - az - bz * t, d = dx * dx + dz * dz; if (d < best) { best = d; level = Mathf.Lerp(river[i, 2], river[i + 1, 2], t); }
        }
        return Mathf.Sqrt(best);
    }

    static void Calculate()
    {
        // Centripetal Catmull-Rom through the control points, resampled by arc length.
        int n = P.GetLength(0), div = 3000;
        var cum = new double[div + 1];
        double px, pz; Point(0, out px, out pz);
        for (int i = 1; i <= div; i++)
        {
            Point((double)i / div, out double x, out double z);
            cum[i] = cum[i - 1] + Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
            px = x; pz = z;
        }
        double len = cum[div];
        Length = (float)len; N = (int)Math.Round(len / 2); Ds = (float)(len / N);
        X = new float[N]; Y = new float[N]; Z = new float[N]; TX = new float[N]; TZ = new float[N]; K = new float[N]; RailSide = new int[N];
        for (int i = 0, k = 0; i < N; i++)
        {
            double want = len * i / N;
            while (k < div - 1 && cum[k + 1] < want) k++;
            double t = (k + (want - cum[k]) / (cum[k + 1] - cum[k])) / div;
            Point(t, out double x, out double z); X[i] = (float)x; Z[i] = (float)z;
            Point(Math.Max(0, t - 1e-4), out double ax, out double az);
            Point(Math.Min(1, t + 1e-4), out double bx, out double bz);
            double l = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            TX[i] = (float)((bx - ax) / l); TZ[i] = (float)((bz - az) / l);
        }
        var raw = new double[N];
        for (int i = 0; i < N; i++) raw[i] = Base(X[i], Z[i]);
        const int W = 34;
        for (int i = 0; i < N; i++)
        {
            double s = 0, w = 0;
            for (int k = -W; k <= W; k++) { double g = Math.Cos((double)k / W * Math.PI / 2); s += raw[Mod(i + k)] * g; w += g; }
            Y[i] = (float)(s / w);
        }
        for (int i = 0; i < N; i++)
        {
            int a = Mod(i - 4), b = Mod(i + 4);
            K[i] = -Mathf.Asin(Mathf.Clamp(TX[a] * TZ[b] - TZ[a] * TX[b], -1, 1)) / (8 * Ds);
        }
        for (int j = 0; j < Grid; j++) for (int i = 0; i < Grid; i++)
        {
            float x = (i + .5f - Grid / 2) * Cell, z = (j + .5f - Grid / 2) * Cell, bd = 1e9f; int b = 0;
            for (int k = 0; k < N; k += 2) { float d = (X[k] - x) * (X[k] - x) + (Z[k] - z) * (Z[k] - z); if (d < bd) { bd = d; b = k; } }
            grid[j * Grid + i] = (short)b;
        }
        for (int i = 0; i < N; i++)
        {
            float m = 0;
            for (int k = -14; k <= 14; k += 2) { float q = K[Mod(i + k)]; if (Mathf.Abs(q) > Mathf.Abs(m)) m = q; }
            RailSide[i] = Mathf.Abs(m) > 1f / 125 ? -Math.Sign(m) : 0;
        }

        Sea = coast ? 99 : -99; if (coast) for (int i = 0; i < N; i++) if (Offshore(X[i], Z[i]) > -130) Sea = Mathf.Min(Sea, Y[i] - 2.5f);

        Line = new float[N]; LineK = new float[N]; RacingLine();

        void Point(double t, out double x, out double z)
        {
            double p = n * t; int i = (int)Math.Floor(p); double w = p - i;
            int a = Mod(i - 1, n), b = Mod(i, n), c = Mod(i + 1, n), d = Mod(i + 2, n);
            double d0 = Knot(a, b), d1 = Knot(b, c), d2 = Knot(c, d);
            x = Cubic(P[a, 0], P[b, 0], P[c, 0], P[d, 0], d0, d1, d2, w);
            z = Cubic(P[a, 1], P[b, 1], P[c, 1], P[d, 1], d0, d1, d2, w);
        }
        double Knot(int a, int b)
        {
            double x = P[a, 0] - P[b, 0], z = P[a, 1] - P[b, 1];
            return Math.Pow(x * x + z * z, .25);
        }
    }

    // Sideways offsets that minimise bending, solved on every fourth sample and then interpolated.
    static void RacingLine()
    {
        const int st = 4, W = 7; int n = N / st; double lim = Half - 1.9;
        double[] o = new double[n], px = new double[n], pz = new double[n];
        for (int i = 0; i < n; i++) Put(i);
        for (int it = 0; it < 9000; it++) for (int i = 0; i < n; i++)
        {
            int a = i >= 2 ? i - 2 : i + n - 2, b = i >= 1 ? i - 1 : n - 1, c = i + 1 < n ? i + 1 : 0, d = i + 2 < n ? i + 2 : i + 2 - n, q = i * st;
            double gx = px[a] - 4 * px[b] + 6 * px[i] - 4 * px[c] + px[d], gz = pz[a] - 4 * pz[b] + 6 * pz[i] - 4 * pz[c] + pz[d];
            o[i] = Math.Min(lim, Math.Max(-lim, o[i] - .15 * (gx * TZ[q] - gz * TX[q]))); Put(i);
        }
        for (int i = 0; i < N; i++) { double f = (double)i / N * n; int a = (int)f % n; Line[i] = (float)Mix(o[a], o[(a + 1) % n], f - Math.Floor(f)); }
        for (int i = 0; i < N; i++)
        {
            At(i - W, out double a, out double b); At(i, out double c, out double d); At(i + W, out double e, out double f);
            double q = Math.Atan2(e - c, f - d) - Math.Atan2(c - a, d - b); q = Math.Atan2(Math.Sin(q), Math.Cos(q));
            LineK[i] = (float)(q / (Math.Sqrt((e - a) * (e - a) + (f - b) * (f - b)) / 2));
        }
        void Put(int i) { int q = i * st; px[i] = X[q] + TZ[q] * o[i]; pz[i] = Z[q] - TX[q] * o[i]; }
        void At(int i, out double x, out double z) { i = Mod(i); x = X[i] + (double)TZ[i] * Line[i]; z = Z[i] - (double)TX[i] * Line[i]; }
    }

    static double Cubic(double x0, double x1, double x2, double x3, double d0, double d1, double d2, double t)
    {
        double t1 = ((x1 - x0) / d0 - (x2 - x0) / (d0 + d1) + (x2 - x1) / d1) * d1;
        double t2 = ((x2 - x1) / d1 - (x3 - x1) / (d1 + d2) + (x3 - x2) / d2) * d1;
        return x1 + t1 * t + (-3 * x1 + 3 * x2 - 2 * t1 - t2) * t * t + (2 * x1 - 2 * x2 + t1 + t2) * t * t * t;
    }

    static double Hash(double x, double z)
    {
        unchecked
        {
            int h = (int)x * 374761393 + (int)z * 668265263;
            h = (h ^ (int)((uint)h >> 13)) * 1274126177;
            return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
        }
    }
    static double Mix(double a, double b, double t) => a + (b - a) * t;
    static double Noise(double x, double z)
    {
        double i = Math.Floor(x), j = Math.Floor(z), u = x - i, v = z - j;
        u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
        return Mix(Mix(Hash(i, j), Hash(i + 1, j), u), Mix(Hash(i, j + 1), Hash(i + 1, j + 1), u), v) * 2 - 1;
    }

    /// Terrain height before the road is cut into it.
    public static float Base(float fx, float fz) => Land(fx, fz, false);
    static float Land(float fx, float fz, bool round)
    {
        double x = fx, z = fz, fade = 1 - SStep(fadeFrom, fadeTo, (float)Math.Sqrt(x * x + z * z));
        double h = 7 * Noise(x / 230 + 9, z / 230) + 2.2 * Noise(x / 70, z / 70 + 5) + .35 * Noise(x / 14, z / 14);
        for (int k = 0; k < Hills.GetLength(0); k++)
        {
            double a = x - Hills[k, 0], b = z - Hills[k, 1], q = Math.Sqrt(a * a + b * b) / Hills[k, 3];
            if (q < 2.2) h += Hills[k, 2] * Math.Exp(-q * q * 1.6) * (1 + .28 * Noise(x / 22, z / 22) + .13 * Noise(x / 8, z / 8));
        }
        for (int k = 0; k < Mesas.GetLength(0); k++)
        {
            double a = x - Mesas[k, 0], b = z - Mesas[k, 1], q = Math.Sqrt(a * a + b * b) / Mesas[k, 3];
            if (q > 1.7) continue;
            if (round)
            {
                q += .2 * Noise(x / 60, z / 60) + .05 * Noise(x / 19, z / 19); bool outer = Math.Abs(Mesas[k, 0]) + Math.Abs(Mesas[k, 1]) > 640;
                h += Mesas[k, 2] * (outer ? 1.5 : 1.1) * (1 - SStep(0, 1.35f, (float)q)); continue;
            }
            if (q > 1.45) continue;
            q += .16 * Noise(x / 34, z / 34) + .05 * Noise(x / 11, z / 11); // uneven outline
            // Two steps of rock with a shelf between them, and a nearly flat top.
            h += Mesas[k, 2] * (.45 * (1 - SStep(.9f, 1.2f, (float)q)) + .55 * (1 - SStep(.5f, .72f, (float)q))) * (1 + .05 * Noise(x / 25, z / 25));
        }
        return (float)(h * fade);
    }

    /// Metres past the shoreline, which runs along the +x side of the circuit; negative is inland.
    public static float Offshore(float x, float z) => !coast ? -9999 : x - (352 + 38 * SStep(80, 230, z) + 6 * Mathf.Sin(z / 47));

    /// The ground with the beach and sea bed. The road's own height comes from Base, so the coast does not change the circuit.
    static float Ground(float x, float z)
    {
        float h = Land(x, z, Green), o = Offshore(x, z);
        return o < -45 ? h : Mathf.Lerp(h, Sea - Mathf.Min(6, o < 0 ? .07f * o : .09f * o), SStep(-45, -8, o));
    }

    public static Loc Locate(float x, float z)
    {
        int gi = Mathf.Clamp(Mathf.FloorToInt(x / Cell + Grid / 2), 0, Grid - 1), gj = Mathf.Clamp(Mathf.FloorToInt(z / Cell + Grid / 2), 0, Grid - 1);
        int g = grid[gj * Grid + gi], b = g; float bd = 1e9f;
        for (int k = -9; k <= 9; k++)
        {
            int q = Mod(g + k); float d = (X[q] - x) * (X[q] - x) + (Z[q] - z) * (Z[q] - z);
            if (d < bd) { bd = d; b = q; }
        }
        float al = (x - X[b]) * TX[b] + (z - Z[b]) * TZ[b];
        int n = Mod(b + (al >= 0 ? 1 : -1)); float t = Mathf.Clamp01(Mathf.Abs(al) / Ds);
        float tx = Mathf.Lerp(TX[b], TX[n], t), tz = Mathf.Lerp(TZ[b], TZ[n], t), cx = Mathf.Lerp(X[b], X[n], t), cz = Mathf.Lerp(Z[b], Z[n], t);
        Loc o; o.i = b; o.s = b * Ds + al; o.lat = (x - cx) * tz - (z - cz) * tx; // + = left
        o.d = Mathf.Max(Mathf.Abs(o.lat), Mathf.Sqrt(bd) - Ds); o.y = Mathf.Lerp(Y[b], Y[n], t);
        return o;
    }

    public static float Height(float x, float z)
    {
        Loc o = Locate(x, z);
        if (o.d <= Half) return o.y;
        float h = Mathf.Lerp(o.y - .1f * SStep(Half, Half + 1.5f, o.d), Ground(x, z), SStep(10, 48, o.d));
        if (river.Length == 0 || o.d < 9) return h;
        // The river bed and its banks. Nothing changes on the road's own shoulder.
        float r = RiverAt(x, z, out float level); if (r > 44) return h;
        float bank = level + (r < RiverHalf ? -1.4f * (1 - r * r / (RiverHalf * RiverHalf)) : .07f * (r - RiverHalf));
        return Mathf.Lerp(h, bank, (1 - SStep(RiverHalf + 3, 44, r)) * SStep(9, 20, o.d));
    }
}
