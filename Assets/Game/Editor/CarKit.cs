using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Parts added to the car model, made from code: rear wing, light bar, side vents, twin exhausts and fins.
/// The flat parts are laid onto the body by measuring it, so they follow its curves.
public static class CarKit
{
    internal class Shape
    {
        public readonly List<Vector3> pos = new(), nor = new(); public readonly List<Vector2> uv = new(); public readonly List<int> idx = new();
        public int V(Vector3 p, Vector3 n, Vector2 t = default) { pos.Add(p); nor.Add(n.normalized); uv.Add(t); return pos.Count - 1; }
        public void Tri(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]), nor[a] + nor[b] + nor[c]) < 0) (b, c) = (c, b);
            idx.Add(a); idx.Add(b); idx.Add(c);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { int i = V(a, n, new(0, 0)), j = V(b, n, new(1, 0)), k = V(c, n, new(1, 1)), l = V(d, n, new(0, 1)); Tri(i, j, k); Tri(i, k, l); }
        public void Box(Vector3 lo, Vector3 hi)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z);
            Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), Vector3.back); Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.forward);
            Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), Vector3.left); Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), Vector3.right);
            Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.up); Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), Vector3.down);
        }
        public Mesh Make(string name)
        {
            var m = new Mesh { name = name }; m.SetVertices(pos); m.SetNormals(nor); m.SetUVs(0, uv); m.SetTriangles(idx, 0); m.RecalculateBounds(); return m;
        }
    }

    const float PipeX = .41f, PipeY = .235f, PipeEnd = -2.0f;

    /// Adds the kit to a car whose body is finished. Returns the new objects.
    public static List<GameObject> Fit(CarView car)
    {
        var body = car.body; Shape black = new(), light = new(), wing = new(), hot = new(), flame = new();
        var cols = body.GetComponentsInChildren<MeshFilter>().Where(f => f.name != "Plate" && f.name != "Number").Select(f => { var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; return c; }).ToList();
        Physics.SyncTransforms();
        try
        {
            foreach (int s in new[] { -1, 1 })
            {
                // Dark band across the back, wider at the lamps.
                Patch(black, .014f, 16, 5, (u, v) => { float x = u * .96f, w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, .6f, x)); return new(s * x, Mathf.Lerp(Mathf.Lerp(.715f, .635f, w), .805f, v)); });
                Line(light, .022f, .020f, new(0, .762f), new(s * .5f, .762f));
                // Lamp outline and a short inner bar.
                var ring = new Vector2[] { new(.5f, .775f), new(.92f, .775f), new(.94f, .735f), new(.88f, .665f), new(.62f, .665f), new(.5f, .745f) };
                for (int i = 0; i < ring.Length; i++) Line(light, .022f, .020f, M(ring[i], s), M(ring[(i + 1) % ring.Length], s));
                Line(light, .022f, .014f, new(s * .64f, .718f), new(s * .86f, .718f));
                // Side vents.
                Patch(black, .014f, 6, 5, (u, v) => new(s * Mathf.Lerp(Mathf.Lerp(.74f, .6f, v), Mathf.Lerp(.9f, .94f, v), u), Mathf.Lerp(.42f, .575f, v)));
                // Exhaust: outer pipe, rim, inside, and the glow within.
                Tube(black, s, .072f, .072f, -1.78f, PipeEnd, true); Tube(black, s, .072f, .056f, PipeEnd, PipeEnd, true); Tube(black, s, .056f, .056f, PipeEnd, PipeEnd + .07f, false); Tube(hot, s, .056f, 0, PipeEnd + .07f, PipeEnd + .07f, true);
                // Wing supports and fins below the bumper.
                black.Box(new(s * .52f - .014f, .86f, -1.83f), new(s * .52f + .014f, 1.08f, -1.70f));
                foreach (float x in new[] { .13f, .27f, .62f }) black.Box(new(s * x - .009f, .135f, -1.95f), new(s * x + .009f, .21f, -1.55f));
                // Flame: two crossed sheets and a round glow facing back. Its origin is the end of the pipe.
                var c = new Vector3(s * PipeX, 0, 0);
                foreach (var side in new[] { Vector3.right, Vector3.up }) foreach (int face in new[] { -1, 1 })
                {
                    var n = Vector3.Cross(side, Vector3.back) * face; int a = flame.V(c - side * .055f, n, new(.5f, 0)), b = flame.V(c + side * .055f, n, new(.5f, 1)), d = flame.V(c + side * .055f + Vector3.back * .5f, n, new(1, 1)), e = flame.V(c - side * .055f + Vector3.back * .5f, n, new(1, 0));
                    flame.Tri(a, b, d); flame.Tri(a, d, e);
                }
                flame.Quad(c + new Vector3(-.13f, -.13f, -.01f), c + new Vector3(.13f, -.13f, -.01f), c + new Vector3(.13f, .13f, -.01f), c + new Vector3(-.13f, .13f, -.01f), Vector3.back);
            }
        }
        finally { foreach (var c in cols) UnityEngine.Object.DestroyImmediate(c); }
        Wing();

        var paint = body.Cast<Transform>().First(t => t.name.StartsWith("Paint 1")).GetComponent<MeshRenderer>().sharedMaterial;
        var dark = DesertBuilder.Lit("Kit Black", new Color(.018f, .018f, .021f), .2f, .55f);
        var on = Glow("Kit Light", new Color(.42f, .008f, .004f)); var braking = Glow("Kit Brake", new Color(1, .07f, .035f)); var ember = Glow("Kit Ember", new Color(1, .42f, .08f));
        var made = new List<GameObject>
        {
            Part("Kit Black", black, dark, false), Part("Kit Light", light, on, false), Part("Kit Ember", hot, ember, false), Part("Paint 1 Wing", wing, paint, true), Part("Flame", flame, FlameMaterial(), false)
        };
        made[4].transform.localPosition = new Vector3(0, PipeY, PipeEnd);
        var glow = car.gameObject.AddComponent<CarGlow>(); glow.view = car; glow.lamps = made[1].GetComponent<Renderer>(); glow.normal = on; glow.braking = braking; glow.flame = made[4].transform;
        return made;

        static Vector2 M(Vector2 p, int s) => new(p.x * s, p.y);
        GameObject Part(string name, Shape s, Material m, bool shadow) => DesertBuilder.Add(body, name, DesertBuilder.Save(s.Make(name), "Car_" + name.Replace(' ', '_') + ".asset"), m, shadow);
        Material Glow(string name, Color c)
        {
            var m = DesertBuilder.Lit(name, c * .3f, 0, .5f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission; return m;
        }
        // The body surface seen from behind at x, y.
        (Vector3 p, Vector3 n) Back(Vector2 q)
        {
            float best = 99; var hit = default(RaycastHit);
            foreach (var c in cols) if (c.Raycast(new Ray(body.TransformPoint(q.x, q.y, -6), body.TransformDirection(Vector3.forward)), out var h, 7) && h.distance < best) { best = h.distance; hit = h; }
            if (best > 98) throw new Exception($"Car kit: no body at {q}");
            return (body.InverseTransformPoint(hit.point), body.InverseTransformDirection(hit.normal));
        }
        void Patch(Shape s, float lift, int nu, int nv, Func<float, float, Vector2> at)
        {
            int first = s.pos.Count;
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { var (p, n) = Back(at((float)i / nu, (float)j / nv)); s.V(p + n * lift, n); }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int a = first + j * (nu + 1) + i, b = a + nu + 1; s.Tri(a, a + 1, b + 1); s.Tri(a, b + 1, b); }
        }
        void Line(Shape s, float lift, float width, Vector2 a, Vector2 b)
        {
            var d = (b - a).normalized; var w = new Vector2(-d.y, d.x) * width / 2; a -= d * width / 2; b += d * width / 2;
            Patch(s, lift, Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / .07f)), 1, (u, v) => Vector2.Lerp(a, b, u) + w * (v * 2 - 1));
        }
        static void Tube(Shape s, int side, float r0, float r1, float z0, float z1, bool outward)
        {
            const int n = 14; var c = new Vector3(side * PipeX, PipeY, 0); bool flat = z0 == z1; int first = s.pos.Count;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var nor = flat ? Vector3.back : outward ? d : -d;
                s.V(c + d * r0 + Vector3.forward * z0, nor); s.V(c + d * r1 + Vector3.forward * z1, nor);
            }
            for (int i = 0; i < n; i++) { int a = first + i * 2; s.Tri(a, a + 1, a + 3); if (r0 > 0) s.Tri(a, a + 3, a + 2); }
        }
        void Wing()
        {
            const int n = 28; var cut = new Vector2[] { new(-1.66f, 0), new(-1.79f, .020f), new(-1.94f, .045f), new(-1.94f, .022f), new(-1.79f, -.014f) }; // z, height
            Vector3 At(int i, int k)
            {
                float x = Mathf.Lerp(-1.01f, 1.01f, (float)i / n), e = Mathf.InverseLerp(.74f, 1.01f, Mathf.Abs(x)); // the ends bend down to the body
                return new Vector3(x, 1.075f - .26f * e * e + cut[k].y, cut[k].x + .1f * e * e);
            }
            for (int k = 0; k < 5; k++) for (int i = 0; i < n; i++)
            {
                Vector3 a = At(i, k), b = At(i + 1, k), c = At(i + 1, (k + 1) % 5), d = At(i, (k + 1) % 5), nor = Vector3.Cross(b - a, d - a), mid = (At(i, 0) + At(i, 2) + At(i, 3)) / 3;
                wing.Quad(a, b, c, d, Vector3.Dot(nor, (a + c) / 2 - mid) < 0 ? -nor : nor);
            }
            foreach (int i in new[] { 0, n }) { int f = wing.pos.Count; for (int k = 0; k < 5; k++) wing.V(At(i, k), i == 0 ? Vector3.left : Vector3.right); for (int k = 2; k < 5; k++) wing.Tri(f, f + k - 1, f + k); }
        }
    }

    static Material FlameMaterial()
    {
        const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Flame", wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float r = new Vector2((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1).magnitude, a = Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f);
            t.SetPixel(x, y, new Color(a, a * Mathf.Lerp(.3f, .8f, a), a * a * .5f, 1));
        }
        t.Apply(); DesertBuilder.Save(t, "Flame.asset");
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { renderQueue = (int)RenderQueue.Transparent };
        m.SetTexture("_BaseMap", t); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); return DesertBuilder.Save(m, "Flame.mat");
    }

    /// Puts the kit on the player's car and the rivals in the open scene, replacing an earlier one.
    [MenuItem("Game/Refit car kit")]
    public static void FitScene()
    {
        var race = UnityEngine.Object.FindAnyObjectByType<Race>(); var me = race.player.view;
        foreach (var v in race.rivals.Select(r => r.view).Append(me))
        {
            foreach (var t in v.body.Cast<Transform>().Where(t => t.name.StartsWith("Kit ") || t.name == "Paint 1 Wing" || t.name == "Flame").ToArray()) UnityEngine.Object.DestroyImmediate(t.gameObject);
            if (v.TryGetComponent<CarGlow>(out var old)) UnityEngine.Object.DestroyImmediate(old);
        }
        var made = Fit(me); var from = me.GetComponent<CarGlow>();
        foreach (var r in race.rivals)
        {
            var paint = r.view.body.Cast<Transform>().First(t => t.name.StartsWith("Paint 1")).GetComponent<MeshRenderer>().sharedMaterial; var glow = r.view.gameObject.AddComponent<CarGlow>(); glow.view = r.view; glow.normal = from.normal; glow.braking = from.braking;
            foreach (var g in made.Where(g => g.name != "Flame" && g.name != "Kit Ember"))
            {
                var c = UnityEngine.Object.Instantiate(g, r.view.body, false); c.name = g.name;
                if (g.name == "Paint 1 Wing") c.GetComponent<Renderer>().sharedMaterial = paint; if (g.name == "Kit Light") glow.lamps = c.GetComponent<Renderer>();
            }
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(race.gameObject.scene);
    }
}
