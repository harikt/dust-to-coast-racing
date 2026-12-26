using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Shape = CarKit.Shape;

/// The off-roader, modelled entirely from code: an own design, not a copy of any make.
/// Metres, origin on the ground, +z forward. Same outline and axles as the car, so CarSim fits both.
public static class OffRoader
{
    public const float WheelRadius = .43f, WheelX = .95f;
    const float Front = CarSim.LF, Rear = -CarSim.LR, Arch = .50f;

    /// Fills body and the four wheel parents (front left, front right, rear left, rear right; left is -x).
    public static void Make(Transform body, Transform[] wheels, Material paint)
    {
        Shape skin = new(), black = new(), glass = new(), metal = new(), lamp = new(), tail = new(), amber = new(), hook = new(), rubber = new(), under = new();

        // Dark inner box behind the panels: seen through the gaps and wheel arches.
        Box(under, -.62f, .62f, .46f, 1.02f, -1.72f, 2.0f, .02f);
        foreach (int s in new[] { -1, 1 })
        {
            // Panels, with real gaps between them.
            var wing = new List<Vector2> { new(.83f, .52f), new(.83f, 1.07f), new(2.02f, 1.02f), new(2.05f, .74f) };
            wing.AddRange(Arc(Front, .43f, Arch, 38, 169, 14)); Panel(skin, s, wing, .6f, .93f, .03f);
            Panel(skin, s, new() { new(-.07f, .52f), new(-.07f, 1.13f), new(.815f, 1.13f), new(.815f, .52f) }, .6f, .93f, .022f);
            var quarter = new List<Vector2> { new(-.085f, 1.13f), new(-.085f, .52f), new(-.83f, .52f) };
            quarter.AddRange(Arc(Rear, .43f, Arch, 11, 150, 14)); quarter.Add(new(-1.79f, .70f)); quarter.Add(new(-1.79f, 1.13f)); Panel(skin, s, quarter, .6f, .93f, .022f);
            // Wide arches and sill in black plastic.
            foreach (float z in new[] { Front, Rear })
            {
                var flare = Arc(z, .43f, Arch + .075f, -2, 182, 18); flare.AddRange(Arc(z, .43f, Arch - .012f, 182, -2, 18)); Panel(black, s, flare, .7f, 1.09f, .035f);
            }
            Box(black, s * .72f, s * .955f, .46f, .60f, -.76f, .93f, .02f);
            Tube(black, new(s * 1.03f, .43f, -.70f), new(s * 1.03f, .43f, .86f), .042f); // step
            foreach (float z in new[] { -.5f, .1f, .66f }) Tube(black, new(s * .6f, .50f, z), new(s * 1.03f, .43f, z), .024f);
            // Crease along the side, handle, hinges and fuel flap.
            Box(black, s * .92f, s * .945f, .620f, .65f, -.74f, .8f, .008f);
            Box(black, s * .92f, s * .965f, .99f, 1.025f, .02f, .21f, .01f);
            Box(black, s * .92f, s * .95f, .97f, 1.06f, -1.0f, -.88f, .012f);

            // Cabin: glass inside, pillars outside. Sides lean in towards the roof.
            Pillar(s, .80f, .46f, .085f); Pillar(s, -.06f, -.09f, .10f); Pillar(s, -.98f, -.98f, .10f); Pillar(s, -1.69f, -1.63f, .15f);
            Hexa(skin, i => new(s * (i.y == 0 ? .915f : .895f) - (i.x == 0 ? s * .10f : 0), i.y == 0 ? 1.115f : 1.165f, i.z == 0 ? -1.78f : .84f), .012f);
            Hexa(black, i => new(s * (i.x == 0 ? .70f : .815f), i.y == 0 ? 1.75f : 1.80f, i.z == 0 ? -1.73f : .46f), .015f);
            // Mirror.
            Box(black, s * .86f, s * 1.0f, 1.17f, 1.20f, .60f, .65f, .008f); Box(black, s * .97f, s * 1.13f, 1.15f, 1.34f, .57f, .67f, .03f);

            // Lamps: square, inside the wide grille.
            Box(metal, s * .47f, s * .75f, .785f, .985f, 2.05f, 2.095f, .02f); Box(under, s * .485f, s * .735f, .80f, .97f, 2.06f, 2.105f, .015f);
            Box(lamp, s * .50f, s * .72f, .925f, .95f, 2.07f, 2.115f, .006f); Box(lamp, s * .50f, s * .525f, .82f, .95f, 2.07f, 2.115f, .006f); Box(lamp, s * .56f, s * .69f, .83f, .895f, 2.07f, 2.112f, .012f);
            Box(amber, s * .79f, s * .90f, .84f, .93f, 2.0f, 2.05f, .01f);
            Box(tail, s * .765f, s * .905f, .80f, 1.08f, -1.825f, -1.77f, .014f); Box(black, s * .745f, s * .925f, .78f, 1.10f, -1.805f, -1.77f, .012f);
            // Front bumper ends, fog lamps, tow hooks; rear bumper ends.
            Hexa(black, i => new(s * (i.x == 0 ? .5f : i.z == 0 ? 1.02f : .84f), i.y == 0 ? (i.x == 0 ? .44f : .54f) : .70f, i.z == 0 ? 2.04f : i.x == 0 ? 2.38f : 2.22f), .025f);
            Box(lamp, s * .50f, s * .60f, .575f, .635f, 2.33f, 2.372f, .01f);
            Box(hook, s * .31f, s * .35f, .47f, .57f, 2.34f, 2.43f, .012f);
            Hexa(black, i => new(s * (i.x == 0 ? .3f : .94f), i.y == 0 ? .47f : .64f, i.z == 0 ? (i.x == 0 ? -1.94f : -1.90f) : -1.72f), .025f);
            Box(hook, s * .50f, s * .54f, .43f, .50f, -1.97f, -1.88f, .012f);
            // Hoop over the bumper.
            Tube(black, new(s * .36f, .66f, 2.30f), new(s * .33f, .90f, 2.24f), .026f);
            // Bonnet catches and vents, roof rack side rail.
            Box(black, s * .655f, s * .70f, 1.07f, 1.13f, 1.80f, 1.88f, .008f);
            Hexa(black, i => new(s * (i.x == 0 ? .42f : .56f), (i.z == 0 ? 1.193f : 1.166f) + (i.y == 0 ? -.03f : .012f), i.z == 0 ? 1.12f : 1.5f), .006f);
            Tube(black, new(s * .70f, 1.945f, -1.55f), new(s * .70f, 1.945f, .22f), .02f);
            foreach (float z in new[] { -1.5f, -.9f, -.3f, .18f }) Tube(black, new(s * .70f, 1.84f, z), new(s * .70f, 1.945f, z), .016f);
            // Frame, springs, exhaust.
            Box(under, s * .36f, s * .46f, .38f, .50f, -1.8f, 2.05f, .01f);
            foreach (float z in new[] { Front, Rear }) { Tube(metal, new(s * .56f, .42f, z - .1f), new(s * .52f, .82f, z - .12f), .03f); Tube(hook, new(s * .55f, .52f, z - .105f), new(s * .53f, .76f, z - .115f), .048f); }
        }
        Tube(metal, new(.62f, .38f, -1.5f), new(.66f, .37f, -1.93f), .036f);
        foreach (float z in new[] { Front, Rear }) { Tube(under, new(-.85f, .43f, z), new(.85f, .43f, z), .05f); Box(under, -.14f, .14f, .29f, .56f, z - .14f, z + .14f, .06f); }

        // Bonnet with a raised middle.
        Hexa(skin, i => new((i.x == 0 ? -1 : 1) * (i.z == 0 ? .80f : .755f), i.y == 0 ? 1.0f : i.z == 0 ? 1.185f : 1.095f, i.z == 0 ? .84f : 2.07f), .045f);
        Hexa(skin, i => new((i.x == 0 ? -1 : 1) * (i.z == 0 ? .36f : .30f), i.y == 0 ? 1.06f : i.z == 0 ? 1.225f : 1.135f, i.z == 0 ? .90f : 1.98f), .03f);
        Box(black, -.80f, .80f, 1.08f, 1.175f, .72f, .88f, .015f);
        // Wide grille: horizontal bars, all one dark panel with the lamps.
        Box(skin, -.79f, .79f, .73f, 1.045f, 1.96f, 2.065f, .03f); Box(under, -.755f, .755f, .765f, 1.0f, 2.0f, 2.075f, .015f);
        for (int i = 0; i < 4; i++) Box(black, -.45f, .45f, .785f + i * .055f, .815f + i * .055f, 2.06f, 2.1f, .008f);
        // Front bumper (the plate sits in the dark recess), skid plate, hoop.
        Box(black, -.52f, .52f, .44f, .70f, 2.04f, 2.38f, .03f); Box(under, -.24f, .24f, .53f, .63f, 2.36f, 2.386f, .008f);
        Hexa(metal, i => new((i.x == 0 ? -1 : 1) * .40f, i.z == 0 ? (i.y == 0 ? .31f : .34f) : i.y == 0 ? .44f : .47f, i.z == 0 ? 1.95f : 2.33f), .01f);
        Tube(black, new(-.345f, .90f, 2.24f), new(.345f, .90f, 2.24f), .026f);
        // Cabin glass, roof, rack, light bar.
        Hexa(glass, i => new((i.x == 0 ? -1 : 1) * (i.y == 0 ? .875f : .775f), i.y == 0 ? 1.12f : 1.78f, i.z == 0 ? (i.y == 0 ? -1.745f : -1.685f) : i.y == 0 ? .81f : .45f), .02f);
        Hexa(black, i => new((i.x == 0 ? -1 : 1) * (i.y == 0 ? .81f : .765f), i.y == 0 ? 1.765f : 1.845f, i.z == 0 ? -1.735f : i.y == 0 ? .51f : .42f), .03f);
        for (int i = 0; i < 7; i++) { float z = -1.55f + i * .295f; Tube(black, new(-.70f, 1.945f, z), new(.70f, 1.945f, z), .015f); }
        Box(black, -.60f, .60f, 1.865f, 1.955f, .27f, .35f, .015f); for (int i = 0; i < 8; i++) Box(lamp, -.575f + i * .145f, -.445f + i * .145f, 1.88f, 1.94f, .33f, .362f, .01f);
        Tube(black, new(-.55f, 1.185f, .815f), new(.02f, 1.33f, .75f), .01f); Tube(black, new(.05f, 1.185f, .815f), new(.60f, 1.33f, .75f), .01f); // wipers
        // Back door, window frame, bumper, high brake lamp.
        Box(skin, -.735f, .735f, .66f, 1.13f, -1.80f, -1.6f, .025f); Box(black, -.30f, .30f, .47f, .64f, -1.94f, -1.72f, .025f);
        Hexa(skin, i => new((i.x == 0 ? -1 : 1) * .90f, i.y == 0 ? 1.115f : 1.165f, i.z == 0 ? -1.79f : -1.6f), .015f);
        Box(tail, -.22f, .22f, 1.79f, 1.82f, -1.755f, -1.7f, .006f);
        Box(black, -.70f, -.52f, .93f, .97f, -1.83f, -1.79f, .01f);

        // Spare wheel, a little to the right of the middle, clear of the plate.
        Wheel(rubber, metal, under, black, new(.12f, 1.05f, -1.885f), 2);
        var dark = Mat("Off Black", new(.022f, .022f, .024f), 0, .28f); var tyre = Mat("Off Rubber", new(.035f, .035f, .035f), 0, .08f); var steel = Mat("Off Metal", new(.34f, .35f, .37f), .75f, .62f); var deep = Mat("Off Under", new(.010f, .010f, .011f), 0, .15f);
        Split(skin, .2f); Split(black, .25f); Split(glass, .3f); // enough points for dents
        Part(body, "Paint 1", skin, paint, true); Part(body, "Trim", black, dark, true); Part(body, "Glass", glass, Mat("Off Glass", new(.02f, .024f, .028f), 0, .97f), true); Part(body, "Metal", metal, steel, false);
        Part(body, "Under", under, deep, true); Part(body, "Spare", rubber, tyre, true); Part(body, "Hooks", hook, Mat("Off Red", new(.55f, .03f, .02f), 0, .5f), false); Part(body, "Amber", amber, Mat("Off Amber", new(.9f, .32f, .03f), 0, .8f), false);
        Part(body, "Headlight", lamp, Glow("Off Lamp", new(.85f, .87f, .9f), new(.75f, .82f, .95f)), false); Part(body, "Kit Light", tail, Glow("Off Tail", new(.35f, .01f, .01f), new(.42f, .008f, .004f)), false);
        // Front and rear wheels of a side share their meshes.
        for (int k = 0; k < 2; k++)
        {
            Shape r = new(), m = new(), u = new(), b = new(); int side = k == 0 ? -1 : 1; Wheel(r, m, u, b, Vector3.zero, side); string n = side < 0 ? "L" : "R";
            foreach (var (name, shape, mat, shadow) in new[] { ("Tyre", r, tyre, true), ("Rim", m, steel, false), ("Hub", u, deep, false), ("Spokes", b, dark, false) })
            {
                var mesh = DesertBuilder.Save(shape.Make("Off " + name + " " + n), $"Off_{name}_{n}.asset"); foreach (int w in new[] { k, k + 2 }) DesertBuilder.Add(wheels[w], name, mesh, mat, shadow);
            }
        }

        void Pillar(int s, float z0, float z1, float w) => Hexa(skin, i =>
        {
            float x = i.y == 0 ? .895f : .79f, z = (i.y == 0 ? z0 : z1) + (i.z == 0 ? -w / 2 : w / 2); return new(s * (x - (i.x == 0 ? .07f : 0)), i.y == 0 ? 1.13f : 1.785f, z);
        }, .012f);
    }

    /// The finished vehicle, ready to drive: a second choice beside the car, whose number, plate and shadow patch it shares.
    public static CarView Vehicle(CarView car)
    {
        var root = new GameObject("DuneRanger").transform; var body = new GameObject("Body").transform; body.SetParent(root, false);
        var v = root.gameObject.AddComponent<CarView>(); v.body = body; v.steerPivots = new Transform[4]; v.spinPivots = new Transform[4];
        v.title = "Dune Ranger"; v.about = "Strong start, tough, better on sand"; v.wheelRadius = WheelRadius; v.lean = 1.5f; v.voice = .8f;
        v.eyeUp = 3; v.eyeBack = 7; v.lookUp = 1.35f; // high enough to see the cars ahead over the roof
        v.power = Power; v.traction = Traction; v.drag = Drag; v.sandDrag = SandDrag; v.sandGrip = SandGrip; v.frail = Frail;
        string[] names = { "WheelFrontL", "WheelFrontR", "WheelRearL", "WheelRearR" };
        for (int i = 0; i < 4; i++)
        {
            var t = new GameObject(names[i]).transform; t.SetParent(root, false); t.localPosition = new((i % 2 == 0 ? -1 : 1) * WheelX, WheelRadius, i < 2 ? Front : Rear);
            var spin = new GameObject("Spin").transform; spin.SetParent(t, false); v.steerPivots[i] = t; v.spinPivots[i] = spin;
        }
        ColorUtility.TryParseHtmlString("#b5651d", out var c); Make(body, v.spinPivots, Mat("Off Paint", c, .35f, .7f));
        var blob = UnityEngine.Object.Instantiate(car.transform.Find("Blob").gameObject, root, false); blob.name = "Blob";
        var glow = root.gameObject.AddComponent<CarGlow>(); glow.view = v; glow.lamps = body.Find("Kit Light").GetComponent<Renderer>(); glow.normal = glow.lamps.sharedMaterial; glow.braking = Glow("Off Brake", new(1, .05f, .03f), new(1, .07f, .035f));
        root.gameObject.AddComponent<CarDamage>(); Marks(v, car.GetComponent<CarMarks>());
        return v;
    }
    // Found by driving laps with the autopilot: see HANDOFF.
    public const float Power = 330000, Traction = 1.3f, Drag = 1.5f, SandDrag = .75f, SandGrip = 1.1f, Frail = .65f;

    static void Marks(CarView v, CarMarks from)
    {
        Shape number = new(), plate = new();
        // As seen from outside: right and up on the surface.
        foreach (int s in new[] { -1, 1 }) Sign(number, new(s * .938f, .885f, .49f), new(0, 0, s), Vector3.up, .44f, .44f);
        Sign(number, new(0, 1.183f, 1.5f), Vector3.left, new Vector3(0, .083f, -1).normalized, .5f, .5f);
        Sign(plate, new(0, .572f, 2.396f), Vector3.left, Vector3.up, .5f, .11f); Sign(plate, new(0, .553f, -1.948f), Vector3.right, Vector3.up, .5f, .11f);
        Split(number, .15f); Split(plate, .15f);
        var k = v.gameObject.AddComponent<CarMarks>(); k.sheet = from.sheet; k.widths = from.widths; k.capHeight = from.capHeight;
        k.numberRenderer = Part(v.body, "Number", number, from.numberRenderer.sharedMaterial, false).GetComponent<Renderer>(); k.plateRenderer = Part(v.body, "Plate", plate, from.plateRenderer.sharedMaterial, false).GetComponent<Renderer>();
        static void Sign(Shape s, Vector3 c, Vector3 right, Vector3 up, float w, float h) { right *= w / 2; up *= h / 2; s.Quad(c - right - up, c + right - up, c + right + up, c - right + up, Vector3.Cross(up, right)); }
    }

    /// Cuts triangles until no edge is longer than the given length. Shared edges are cut alike, so no gaps open.
    static void Split(Shape s, float longest)
    {
        for (int round = 0; round < 6; round++)
        {
            var old = s.idx.ToArray(); s.idx.Clear(); var mids = new Dictionary<(int, int), int>(); bool any = false;
            int Mid(int a, int b)
            {
                if ((s.pos[a] - s.pos[b]).sqrMagnitude <= longest * longest) return -1;
                var key = a < b ? (a, b) : (b, a); any = true; if (!mids.TryGetValue(key, out int m)) mids[key] = m = s.V((s.pos[a] + s.pos[b]) / 2, s.nor[a] + s.nor[b], (s.uv[a] + s.uv[b]) / 2); return m;
            }
            void Add(int a, int b, int c) { s.idx.Add(a); s.idx.Add(b); s.idx.Add(c); }
            for (int i = 0; i < old.Length; i += 3)
            {
                int a = old[i], b = old[i + 1], c = old[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                for (int turn = 0; turn < 2 && !(ab >= 0 && (bc >= 0 || ca < 0)); turn++) (a, b, c, ab, bc, ca) = (b, c, a, bc, ca, ab);
                if (ab < 0) Add(a, b, c);
                else if (bc < 0) { Add(a, ab, c); Add(ab, b, c); }
                else if (ca < 0) { Add(ab, b, bc); Add(a, ab, bc); Add(a, bc, c); }
                else { Add(a, ab, ca); Add(ab, b, bc); Add(ca, bc, c); Add(ab, bc, ca); }
            }
            if (!any) return;
        }
    }

    static Material Mat(string n, Color c, float metallic, float smooth) => DesertBuilder.Lit(n, c, metallic, smooth);
    static Material Glow(string n, Color c, Color e) { var m = Mat(n, c, 0, .8f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", e); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission; return m; }
    static GameObject Part(Transform parent, string name, Shape s, Material m, bool shadow) => DesertBuilder.Add(parent, name, DesertBuilder.Save(s.Make("Off " + name), "Off_" + name.Replace(' ', '_') + ".asset"), m, shadow);

    // ---- wheel: side -1 or 1 = outer face to that side; 2 = spare, outer face backwards
    static void Wheel(Shape rubber, Shape metal, Shape dark, Shape black, Vector3 at, int side)
    {
        Vector3 Turn(Vector3 v) => side == 2 ? new Vector3(v.z, v.y, -v.x) : new Vector3(v.x * side, v.y, v.z);
        float wide = side == 2 ? .72f : 1; // the spare is drawn slimmer to stay near the car's outline
        Vector3 P(float x, float r, float a) => at + Turn(new Vector3(x * wide, r * Mathf.Cos(a), r * Mathf.Sin(a)));
        void Lathe(Shape s, int n, params Vector2[] p) // (axis, radius), outside on the left when going towards +axis
        {
            var nor = new Vector2[p.Length - 1]; for (int i = 0; i < nor.Length; i++) { var d = (p[i + 1] - p[i]).normalized; nor[i] = new(-d.y, d.x); }
            for (int i = 0; i < nor.Length; i++)
            {
                Vector2 a = i > 0 && Vector2.Dot(nor[i], nor[i - 1]) > .7f ? nor[i] + nor[i - 1] : nor[i], b = i < nor.Length - 1 && Vector2.Dot(nor[i], nor[i + 1]) > .7f ? nor[i] + nor[i + 1] : nor[i]; int first = s.pos.Count;
                for (int k = 0; k <= n; k++) { float t = k * Mathf.PI * 2 / n; s.V(P(p[i].x, p[i].y, t), P(a.x, a.y, t) - at); s.V(P(p[i + 1].x, p[i + 1].y, t), P(b.x, b.y, t) - at); }
                for (int k = 0; k < n; k++) { int q = first + k * 2; s.Tri(q, q + 1, q + 3); s.Tri(q, q + 3, q + 2); }
            }
        }
        // A block standing on the wheel at angle a: axis from x0 to x1, radius r0 to r1, half width w along the turn.
        void Block(Shape s, float a, float x0, float x1, float r0, float r1, float w0, float w1, float bevel, float skew = 0) => Hexa(s, i =>
        {
            float r = i.y == 0 ? r0 : r1, w = (i.y == 0 ? w0 : w1) * (i.z == 0 ? -1 : 1) + (i.x == 0 ? -skew : skew); return at + Turn(new Vector3((i.x == 0 ? x0 : x1) * wide, r * Mathf.Cos(a) - w * Mathf.Sin(a), r * Mathf.Sin(a) + w * Mathf.Cos(a)));
        }, bevel);
        const float R = WheelRadius;
        Lathe(rubber, 32, new(-.12f, .24f), new(-.145f, .29f), new(-.15f, .34f), new(-.135f, R - .035f), new(-.11f, R - .016f), new(.11f, R - .016f), new(.135f, R - .035f), new(.15f, .34f), new(.145f, .29f), new(.12f, .24f));
        for (int i = 0; i < 24; i++)
        {
            float a = i * Mathf.PI * 2 / 24, h = Mathf.PI / 24;
            Block(rubber, a, .012f, .078f, R - .02f, R, .036f, .032f, .004f, .014f); Block(rubber, a + h, -.078f, -.012f, R - .02f, R, .036f, .032f, .004f, .014f);
            Block(rubber, a + h, .092f, .152f, R - .055f, R - .004f, .034f, .030f, .006f); Block(rubber, a, -.152f, -.092f, R - .055f, R - .004f, .034f, .030f, .006f);
        }
        Lathe(dark, 24, new(-.12f, 0), new(-.12f, .245f), new(-.119f, .245f), new(.02f, .235f), new(.02f, 0));
        Lathe(metal, 32, new(.128f, .264f), new(.150f, .256f), new(.150f, .234f), new(.125f, .227f), new(.02f, .222f)); // rim lip, then the barrel, which faces the hub
        for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Block(metal, a - .17f, .055f, .115f, .055f, .238f, .020f, .024f, .008f); Block(metal, a + .17f, .055f, .115f, .055f, .238f, .020f, .024f, .008f); }
        for (int i = 0; i < 18; i++) Block(black, i * Mathf.PI / 9, .145f, .157f, .241f, .252f, .006f, .006f, .002f);
        Lathe(metal, 18, new(.05f, .088f), new(.118f, .082f), new(.124f, .074f), new(.124f, 0)); Lathe(black, 14, new(.12f, .044f), new(.146f, .040f), new(.150f, .034f), new(.150f, 0));
    }

    // ---- building blocks
    static List<Vector2> Arc(float z, float y, float r, float from, float to, int n) => Enumerable.Range(0, n + 1).Select(i => { float a = Mathf.Lerp(from, to, (float)i / n) * Mathf.Deg2Rad; return new Vector2(z + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); }).ToList();

    internal static void Box(Shape s, float x0, float x1, float y0, float y1, float z0, float z1, float bevel) => Hexa(s, i => new(i.x == 0 ? x0 : x1, i.y == 0 ? y0 : y1, i.z == 0 ? z0 : z1), bevel);

    /// A box with any eight corners (at(i) with 0 or 1 per axis) and rounded edges: flat faces, joined by strips that blend the shading.
    internal static void Hexa(Shape s, Func<Vector3Int, Vector3> at, float bevel)
    {
        var c = new Vector3[8]; var mid = Vector3.zero; for (int i = 0; i < 8; i++) { c[i] = at(new(i & 1, i >> 1 & 1, i >> 2)); mid += c[i] / 8; }
        var v = new int[8, 3]; // corner, axis of the face
        for (int ax = 0; ax < 3; ax++) for (int end = 0; end < 2; end++)
        {
            int u = 1 << (ax + 1) % 3, w = 1 << (ax + 2) % 3, o = end << ax; var n = Vector3.Cross(c[o | u | w] - c[o], c[o | u] - c[o | w]).normalized; if (Vector3.Dot(n, (c[o] + c[o | u] + c[o | w] + c[o | u | w]) / 4 - mid) < 0) n = -n;
            foreach (int k in new[] { o, o | u, o | w, o | u | w })
            {
                Vector3 e = c[k ^ u] - c[k], f = c[k ^ w] - c[k]; v[k, ax] = s.V(c[k] + e.normalized * Mathf.Min(bevel, e.magnitude * .45f) + f.normalized * Mathf.Min(bevel, f.magnitude * .45f), n);
            }
            s.Tri(v[o, ax], v[o | u, ax], v[o | u | w, ax]); s.Tri(v[o, ax], v[o | u | w, ax], v[o | w, ax]);
        }
        for (int ax = 0; ax < 3; ax++) for (int k = 0; k < 8; k++) if ((k >> ax & 1) == 0)
        {
            int d = k | 1 << ax, f = (ax + 1) % 3, g = (ax + 2) % 3; s.Tri(v[k, f], v[d, f], v[d, g]); s.Tri(v[k, f], v[d, g], v[k, g]);
        }
        for (int k = 0; k < 8; k++) s.Tri(v[k, 0], v[k, 1], v[k, 2]);
    }

    /// A flat panel on the side of the car: outline as (z, y), from x0 inside to x1 outside, with a rounded edge.
    static void Panel(Shape s, int side, List<Vector2> p, float x0, float x1, float bevel)
    {
        float area = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; area += p[i].x * q.y - q.x * p[i].y; }
        if (area < 0) p.Reverse();
        int n = p.Count; var outN = new Vector2[n]; for (int i = 0; i < n; i++) { var d = (p[(i + 1) % n] - p[i]).normalized; outN[i] = new(d.y, -d.x); }
        Vector3 At(Vector2 q, float x) => new(side * x, q.y, q.x); Vector3 Dir(Vector2 q, float x) => new(side * x, q.y, q.x);
        var inner = new Vector2[n]; var face = new int[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 a = outN[(i + n - 1) % n], b = outN[i], m = (a + b).normalized; inner[i] = p[i] - m * bevel / Mathf.Max(.5f, Vector2.Dot(m, b)); face[i] = s.V(At(inner[i], x1), Dir(m * .10f, 1)); // a little rounded in the shading
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n; Vector2 N(int k, int other) => Vector2.Dot(outN[i], outN[other]) > .75f ? (outN[i] + outN[other]).normalized : outN[i]; Vector2 a = N(i, (i + n - 1) % n), b = N(j, j);
            int r0 = s.V(At(p[i], x1 - bevel), Dir(a, .6f)), r1 = s.V(At(p[j], x1 - bevel), Dir(b, .6f)), o0 = s.V(At(p[i], x1 - bevel), Dir(a, 0)), o1 = s.V(At(p[j], x1 - bevel), Dir(b, 0)), w0 = s.V(At(p[i], x0), Dir(a, 0)), w1 = s.V(At(p[j], x0), Dir(b, 0));
            s.Tri(face[i], face[j], r1); s.Tri(face[i], r1, r0); s.Tri(o0, o1, w1); s.Tri(o0, w1, w0);
        }
        // Cut the face into triangles, ear by ear.
        var left = Enumerable.Range(0, n).ToList(); int guard = 0;
        while (left.Count > 2 && guard++ < 5000)
        {
            bool cut = false;
            for (int i = 0; i < left.Count; i++)
            {
                int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count]; Vector2 A = inner[a], B = inner[b], C = inner[c];
                if (Cross(B - A, C - B) <= 1e-9f || left.Any(k => k != a && k != b && k != c && Cross(B - A, inner[k] - A) >= 0 && Cross(C - B, inner[k] - B) >= 0 && Cross(A - C, inner[k] - C) >= 0)) continue;
                s.Tri(face[a], face[b], face[c]); left.RemoveAt(i); cut = true; break;
            }
            if (!cut) throw new Exception("Off-roader: a panel outline crosses itself");
        }
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }

    internal static void Tube(Shape s, Vector3 a, Vector3 b, float r)
    {
        const int n = 10; var d = (b - a).normalized; var u = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var w = Vector3.Cross(d, u); int first = s.pos.Count;
        for (int i = 0; i <= n; i++) { float t = i * Mathf.PI * 2 / n; var o = u * Mathf.Cos(t) + w * Mathf.Sin(t); s.V(a + o * r, o); s.V(b + o * r, o); }
        for (int i = 0; i < n; i++) { int q = first + i * 2; s.Tri(q, q + 1, q + 3); s.Tri(q, q + 3, q + 2); }
        foreach (var (c, e) in new[] { (a, -d), (b, d) }) { int k = s.V(c, e); for (int i = 0; i <= n; i++) { float t = i * Mathf.PI * 2 / n; s.V(c + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * r, e); } for (int i = 0; i < n; i++) s.Tri(k, k + 1 + i, k + 2 + i); }
    }
}
