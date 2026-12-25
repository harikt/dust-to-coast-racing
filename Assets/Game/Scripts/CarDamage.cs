using System.Collections.Generic;
using UnityEngine;

/// Dents: pushes body vertices inwards around an impact and crumples the shading.
/// Works on copies of the meshes, made at load so that a crash does not stall the game.
public class CarDamage : MonoBehaviour
{
    class Part { public Mesh mesh; public Vector3[] pos, nor, pos0, nor0; public float[] moved; public Bounds bounds; public bool dented; }
    readonly List<Part> parts = new();
    float cool;
    const float Cap = .3f;

    void Awake()
    {
        foreach (var f in GetComponent<CarView>().body.GetComponentsInChildren<MeshFilter>())
        {
            var m = f.mesh; m.MarkDynamic(); // f.mesh makes this car's own copy
            var p = new Part { mesh = m, pos = m.vertices, nor = m.normals, pos0 = m.vertices, nor0 = m.normals, bounds = m.bounds };
            p.moved = new float[p.pos.Length]; parts.Add(p);
        }
    }

    void Update() => cool -= Time.deltaTime;

    static float Noise(float x, float y, float z) => Mathf.Sin(x * 9.1f + y * 4.3f + 1.3f) * Mathf.Sin(y * 11.7f - z * 5.1f) * .6f + Mathf.Sin(z * 13.3f + x * 6.1f + .7f) * .4f;

    /// Point and direction (into the car) are in world space.
    public void Hit(Vector3 point, Vector3 into, float speed)
    {
        if (speed < 3 || cool > 0) return;
        cool = .12f;
        var body = GetComponent<CarView>().body;
        float amount = Mathf.Min(.24f, (speed - 2) * .017f), radius = .5f + Mathf.Min(.55f, speed * .03f);
        var P = body.InverseTransformPoint(point); P.y = Mathf.Clamp(P.y, .4f, .7f);
        var D = body.InverseTransformDirection(into); D.y = 0; D.Normalize();
        foreach (var p in parts)
        {
            if (p.bounds.SqrDistance(P) > radius * radius * 1.6f) continue;
            bool any = false;
            for (int i = 0; i < p.pos.Length; i++)
            {
                var v = p.pos0[i]; float dx = v.x - P.x, dy = (v.y - P.y) * .8f, dz = v.z - P.z, d = dx * dx + dy * dy + dz * dz;
                if (d > radius * radius) continue;
                float w = Noise(v.x, v.y, v.z), add = Mathf.Min(Cap - p.moved[i], amount * Mathf.Pow(1 - Mathf.Sqrt(d) / radius, 1.3f) * (1 + .55f * w));
                if (add <= 1e-4f) continue;
                any = true; p.moved[i] += add; p.pos[i] += D * add; p.pos[i].y += add * .25f * w;
                float m = p.moved[i] * 3.4f;
                p.nor[i] = (p.nor0[i] + new Vector3(Noise(v.y + 2, v.z, v.x), Noise(v.z, v.x + 5, v.y), Noise(v.x + 3, v.y, v.z + 1)) * m).normalized;
            }
            if (!any) continue;
            p.dented = true; p.mesh.SetVertices(p.pos); p.mesh.SetNormals(p.nor);
        }
    }

    public void Repair()
    {
        foreach (var p in parts)
        {
            if (!p.dented) continue;
            p.dented = false; System.Array.Clear(p.moved, 0, p.moved.Length);
            p.pos0.CopyTo(p.pos, 0); p.nor0.CopyTo(p.nor, 0); p.mesh.SetVertices(p.pos); p.mesh.SetNormals(p.nor);
        }
    }
}
