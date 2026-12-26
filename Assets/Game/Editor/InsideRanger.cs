using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Shape = CarKit.Shape;

/// The inside of the Dune Ranger for the driver's view, modelled from code like its outside: upright, flat and simple.
public static class InsideRanger
{
    public static void Fit(CarView v)
    {
        if (v.inside) Object.DestroyImmediate(v.inside);
        Shape black = new(), dark = new(), face = new(), metal = new(), rim = new(), mark = new(), wheelMetal = new();
        float eye = 1.5f, deck = eye - .30f; var root = new GameObject("Inside").transform; root.SetParent(v.body, false);

        // Dashboard: a padded top, as wide as the windscreen pillars, and an upright face.
        OffRoader.Box(black, -.89f, .89f, deck - .05f, deck, .69f, .79f, .015f); OffRoader.Box(black, -.81f, .81f, deck - .30f, deck - .04f, .72f, .79f, .01f);
        foreach (int s in new[] { -1, 1 })
        {
            OffRoader.Box(face, s * .35f, s * .80f, deck - .20f, deck - .04f, .702f, .74f, .012f);
            foreach (float x in new[] { .47f, .68f })
            {
                // A round vent with three slats.
                OffRoader.Tube(metal, new(s * x, deck - .125f, .71f), new(s * x, deck - .125f, .688f), .052f, 28); OffRoader.Tube(dark, new(s * x, deck - .125f, .71f), new(s * x, deck - .125f, .684f), .042f, 28);
                for (int k = -1; k < 2; k++) OffRoader.Box(black, s * x - .036f, s * x + .036f, deck - .128f + k * .022f, deck - .122f + k * .022f, .678f, .69f, .002f);
            }
            // Bolts at the corners of the panel.
            foreach (float x in new[] { .37f, .78f }) foreach (float y in new[] { .185f, .07f }) OffRoader.Tube(metal, new(s * x, deck - y, .71f), new(s * x, deck - y, .695f), .008f);
            // Grab rail on the top.
            OffRoader.Tube(metal, new(s * .42f, deck + .035f, .74f), new(s * .76f, deck + .035f, .74f), .013f, 14); foreach (float x in new[] { .44f, .74f }) OffRoader.Tube(metal, new(s * x, deck - .01f, .74f), new(s * x, deck + .035f, .74f), .011f);
            // Top of the doors: covers the thick outer panels.
            OffRoader.Box(black, s * .585f, s * .85f, 1.08f, 1.145f, -.9f, .83f, .02f); OffRoader.Box(black, s * .79f, s * .90f, 1.10f, 1.18f, -.9f, .75f, .015f);
        }

        // The instruments, in a frame in front of the dashboard.
        v.eye = new(0, eye, -.05f); var d = new GameObject("Instruments").AddComponent<Dash>().transform; d.SetParent(root, false); d.localPosition = new(0, eye - .24f, .62f); d.localRotation = Quaternion.LookRotation(d.localPosition - v.eye, Vector3.up); d.localScale = Vector3.one * (.63f / Dash.Width); d.GetComponent<Dash>().view = v;
        var frame = new Shape(); OffRoader.Box(frame, -.33f, .33f, -.094f, .094f, .004f, .05f, .012f);

        // The steering wheel turns about z; positive is to the left, as the driver sees it.
        var wheel = new GameObject("Wheel").transform; wheel.SetParent(root, false); wheel.localPosition = new(0, eye - .415f, .34f); wheel.localRotation = Quaternion.LookRotation(new Vector3(0, -Mathf.Sin(25 * Mathf.Deg2Rad), Mathf.Cos(25 * Mathf.Deg2Rad)), Vector3.up);
        var turn = new GameObject("Turn").transform; turn.SetParent(wheel, false); const float R = .19f; const int N = 48, Round = 12;
        Bend(rim, 1, N - 1, .0175f); Bend(mark, -1, 1, .0185f); // the mark at the top shows how far it is turned
        OffRoader.Box(wheelMetal, -R, -.04f, -.018f, .018f, -.006f, .006f, .004f); OffRoader.Box(wheelMetal, .04f, R, -.018f, .018f, -.006f, .006f, .004f); OffRoader.Box(wheelMetal, -.018f, .018f, -R, -.04f, -.006f, .006f, .004f);
        OffRoader.Box(rim, -.06f, .06f, -.05f, .05f, -.03f, .02f, .015f);
        var col = wheel.localPosition; OffRoader.Tube(black, col, new(0, col.y - .1f, .68f), .035f);

        Material soft = Mat("Black", new(.04f, .041f, .044f), 0, .25f), steel = Mat("Steel", new(.42f, .43f, .45f), .3f, .5f), deep = Mat("Dark", new(.008f, .008f, .009f), 0, .1f);
        var skin = v.body.Find("Paint 1").GetComponent<Renderer>().sharedMaterial;
        Put(root, "Black", black, soft); Put(root, "Dark", dark, deep); Put(root, "Face", face, skin); Put(root, "Metal", metal, steel);
        Put(turn, "Rim", rim, soft); Put(turn, "Spokes", wheelMetal, steel); Put(turn, "Mark", mark, Mat("Mark", new(.75f, .33f, .05f), 0, .4f));
        var f = Put(root, "Frame", frame, soft).transform; f.localPosition = d.localPosition; f.localRotation = d.localRotation;
        v.inside = root.gameObject; v.insideWheel = turn; v.notInside = new[] { v.body.Find("Glass").GetComponent<Renderer>() }; root.gameObject.SetActive(false); EditorUtility.SetDirty(v);
        int tris = 0; foreach (var q in root.GetComponentsInChildren<MeshFilter>(true)) tris += (int)q.sharedMesh.GetIndexCount(0) / 3; Debug.Log($"Inside view of the Dune Ranger: {tris} triangles");

        // A part of the wheel's ring, in one smooth piece, from one step of the circle to another.
        void Bend(Shape s, int from, int to, float r)
        {
            int first = s.pos.Count;
            for (int i = from; i <= to; i++)
            {
                float a = i * Mathf.PI * 2 / N; Vector3 away = new(Mathf.Sin(a), Mathf.Cos(a), 0);
                for (int k = 0; k <= Round; k++) { float t = k * Mathf.PI * 2 / Round; var o = away * Mathf.Cos(t) + Vector3.forward * Mathf.Sin(t); s.V(away * R + o * r, o); }
            }
            for (int i = 0; i < to - from; i++) for (int k = 0; k < Round; k++) { int q = first + i * (Round + 1) + k, p = q + Round + 1; s.Tri(q, p, p + 1); s.Tri(q, p + 1, q + 1); }
        }
        Material Mat(string n, Color c, float metallic, float smooth) => DesertBuilder.Lit("InsideRanger " + n, c, metallic, smooth);
        GameObject Put(Transform parent, string n, Shape s, Material m) => DesertBuilder.Add(parent, n, DesertBuilder.Save(s.Make("Inside Ranger " + n), $"InsideRanger_{n}.asset"), m, false);
    }
}
