using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// Dark tyre marks where a car brakes hard on the road. It only reads the simulation and never changes it.
/// One mesh for all cars, a ring of quads: the oldest marks are replaced once it is full.
public class TyreMarks : MonoBehaviour
{
    public Material material;

    [StructLayout(LayoutKind.Sequential)] struct Vert { public Vector3 pos; public Vector2 uv; } // uv: across the mark (-1 to 1), darkness (0 to 1)
    class Wheel { public Vector3 left, right; public float dark; public bool on; }

    const int Max = 1600; const float Half = .13f, Step = .5f, Up = .045f; // quads; metres
    Mesh mesh; int next; readonly Vert[] quad = new Vert[4]; readonly System.Collections.Generic.Dictionary<CarSim, Wheel[]> cars = new();

    void Setup()
    {
        mesh = new Mesh { name = "TyreMarks" }; mesh.MarkDynamic();
        mesh.SetVertexBufferParams(Max * 4, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        var ix = new ushort[Max * 6];
        for (int q = 0; q < Max; q++) { int a = q * 4, i = q * 6; ix[i] = (ushort)a; ix[i + 1] = (ushort)(a + 2); ix[i + 2] = (ushort)(a + 1); ix[i + 3] = (ushort)(a + 1); ix[i + 4] = (ushort)(a + 2); ix[i + 5] = (ushort)(a + 3); }
        mesh.SetIndices(ix, MeshTopology.Triangles, 0, false); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3000);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
    }

    public void Clear()
    {
        if (!mesh) Setup();
        mesh.SetVertexBufferData(new Vert[Max * 4], 0, 0, Max * 4); next = 0; cars.Clear();
    }

    /// Call once a frame for each car, after it has moved.
    public void Tick(CarSim s)
    {
        if (!mesh) Setup();
        if (!cars.TryGetValue(s, out var wheels)) cars[s] = wheels = new[] { new Wheel(), new Wheel() };
        float want = s.vx > 4 && !s.hold ? Mathf.InverseLerp(.45f, .8f, s.brake) : 0;
        if (want <= 0 && !wheels[0].on && !wheels[1].on) return;
        float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h);
        for (int k = 0; k < 2; k++)
        {
            // Under the rear wheels, which run over the front wheels' marks.
            var w = wheels[k]; float side = k == 0 ? .98f : -.98f, x = s.x - sn * CarSim.LR + cs * side, z = s.z - cs * CarSim.LR - sn * side;
            var o = Track.Locate(x, z);
            if (o.d > Track.Half - Half) { w.on = false; continue; } // only on the road, not on sand
            Vector3 at = Track.ToUnity(x, o.y + Up, z), across = Track.ToUnity(cs, 0, -sn) * Half, l = at + across, r = at - across;
            if (!w.on) { if (want > 0) { w.on = true; w.left = l; w.right = r; w.dark = 0; } continue; }
            float moved = (at - (w.left + w.right) / 2).magnitude;
            if (moved > 5) { w.on = false; continue; } // the car was put somewhere else
            if (moved < Step) continue;
            float dark = Mathf.MoveTowards(w.dark, want, moved / 3); // fades in and out over 3 m
            quad[0] = new Vert { pos = w.left, uv = new(-1, w.dark) }; quad[1] = new Vert { pos = w.right, uv = new(1, w.dark) };
            quad[2] = new Vert { pos = l, uv = new(-1, dark) }; quad[3] = new Vert { pos = r, uv = new(1, dark) };
            mesh.SetVertexBufferData(quad, 0, next * 4, 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); next = (next + 1) % Max;
            w.left = l; w.right = r; w.dark = dark; if (dark <= 0) w.on = false;
        }
    }
}
