using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Shape = CarKit.Shape;

/// The inside of the Dune Ranger for the driver's view, modelled from code like its outside: upright, flat and simple.
public static class InsideRanger
{
    /// look: 1 black, 2 panels in the body colour, 3 sand-coloured padding. name: the new object's name.
    public static void Fit(CarView v, int look, string name = "Inside")
    {
        Shape black = new(), dark = new(), face = new(), metal = new(), rim = new(), mark = new(), wheelMetal = new();
        float eye = 1.5f, deck = eye - .30f; var root = new GameObject(name).transform; root.SetParent(v.body, false);
        var top = look == 3 ? face : black;

        // Dashboard: a padded top and an upright face.
        OffRoader.Box(top, -.82f, .82f, deck - .05f, deck, .69f, .79f, .015f); OffRoader.Box(black, -.81f, .81f, deck - .30f, deck - .04f, .72f, .79f, .01f);
        foreach (int s in new[] { -1, 1 })
        {
            OffRoader.Box(look == 1 ? black : face, s * .35f, s * .80f, deck - .20f, deck - .055f, .702f, .74f, .012f);
            foreach (float x in new[] { .47f, .68f })
            {
                if (look == 2) { OffRoader.Tube(metal, new(s * x, deck - .125f, .71f), new(s * x, deck - .125f, .688f), .052f); OffRoader.Tube(dark, new(s * x, deck - .125f, .71f), new(s * x, deck - .125f, .684f), .042f); for (int k = -1; k < 2; k++) OffRoader.Box(black, s * x - .036f, s * x + .036f, deck - .128f + k * .022f, deck - .122f + k * .022f, .678f, .69f, .002f); }
                else { OffRoader.Box(dark, s * x - .075f, s * x + .075f, deck - .165f, deck - .085f, .694f, .71f, .006f); for (int k = 0; k < 3; k++) OffRoader.Box(look == 1 ? metal : black, s * x - .068f, s * x + .068f, deck - .152f + k * .024f, deck - .146f + k * .024f, .688f, .70f, .002f); }
            }
            // Bolts at the corners of the panel.
            foreach (float x in new[] { .37f, .78f }) foreach (float y in new[] { .185f, .07f }) OffRoader.Tube(metal, new(s * x, deck - y, .71f), new(s * x, deck - y, .695f), .008f);
            if (look != 1)
            {
                // Grab rail on the top.
                var m = look == 2 ? metal : black; OffRoader.Tube(m, new(s * .42f, deck + .035f, .74f), new(s * .76f, deck + .035f, .74f), .013f); foreach (float x in new[] { .44f, .74f }) OffRoader.Tube(m, new(s * x, deck - .01f, .74f), new(s * x, deck + .035f, .74f), .011f);
            }
            // Top of the doors: covers the thick outer panels.
            OffRoader.Box(black, s * .585f, s * .85f, 1.08f, 1.145f, -.9f, .83f, .02f); OffRoader.Box(top, s * .79f, s * .90f, 1.10f, 1.18f, -.9f, .70f, .015f);
        }

        // The instruments, in a frame in front of the dashboard.
        v.eye = new(0, eye, -.05f); var d = new GameObject("Instruments").AddComponent<Dash>().transform; d.SetParent(root, false); d.localPosition = new(0, eye - .24f, .62f); d.localRotation = Quaternion.LookRotation(d.localPosition - v.eye, Vector3.up); d.localScale = Vector3.one * (.63f / Dash.Width); d.GetComponent<Dash>().view = v;
        var frame = new Shape(); OffRoader.Box(frame, -.33f, .33f, -.094f, .094f, .004f, .05f, .012f);

        // The steering wheel turns about z; positive is to the left, as the driver sees it.
        var wheel = new GameObject("Wheel").transform; wheel.SetParent(root, false); wheel.localPosition = new(0, eye - .415f, .34f); wheel.localRotation = Quaternion.LookRotation(new Vector3(0, -Mathf.Sin(25 * Mathf.Deg2Rad), Mathf.Cos(25 * Mathf.Deg2Rad)), Vector3.up);
        var turn = new GameObject("Turn").transform; turn.SetParent(wheel, false); const float R = .19f; const int N = 32;
        for (int i = 0; i < N; i++)
        {
            Vector3 At(int k) { float a = k * Mathf.PI * 2 / N; return new(Mathf.Sin(a) * R, Mathf.Cos(a) * R, 0); }
            OffRoader.Tube(i == 0 || i == N - 1 ? mark : rim, At(i), At(i + 1), i == 0 || i == N - 1 ? .0185f : .0175f); // the mark at the top shows how far it is turned
        }
        OffRoader.Box(wheelMetal, -R, -.04f, -.018f, .018f, -.006f, .006f, .004f); OffRoader.Box(wheelMetal, .04f, R, -.018f, .018f, -.006f, .006f, .004f); OffRoader.Box(wheelMetal, -.018f, .018f, -R, -.04f, -.006f, .006f, .004f);
        OffRoader.Box(rim, -.06f, .06f, -.05f, .05f, -.03f, .02f, .015f);
        var col = wheel.localPosition; OffRoader.Tube(black, col, new(0, col.y - .1f, .68f), .035f);

        Material soft = Mat("Black", new(.04f, .041f, .044f), 0, .25f), steel = Mat("Steel", new(.42f, .43f, .45f), .3f, .5f), deep = Mat("Dark", new(.008f, .008f, .009f), 0, .1f);
        var skin = look == 2 ? v.body.Find("Paint 1").GetComponent<Renderer>().sharedMaterial : look == 3 ? Mat("Sand", new(.62f, .46f, .29f), 0, .2f) : soft;
        Put(root, "Black", black, soft); Put(root, "Dark", dark, deep); if (face.pos.Count > 0) Put(root, "Face", face, skin); Put(root, "Metal", metal, steel);
        Put(turn, "Rim", rim, soft); Put(turn, "Spokes", wheelMetal, steel); Put(turn, "Mark", mark, Mat("Mark", new(.75f, .33f, .05f), 0, .4f));
        var f = Put(root, "Frame", frame, soft).transform; f.localPosition = d.localPosition; f.localRotation = d.localRotation;
        v.inside = root.gameObject; v.insideWheel = turn; v.notInside = new[] { v.body.Find("Glass").GetComponent<Renderer>() }; root.gameObject.SetActive(false); EditorUtility.SetDirty(v);
        int tris = 0; foreach (var q in root.GetComponentsInChildren<MeshFilter>(true)) tris += (int)q.sharedMesh.GetIndexCount(0) / 3; Debug.Log($"Inside view of the Dune Ranger, look {look}: {tris} triangles");

        Material Mat(string n, Color c, float metallic, float smooth) => DesertBuilder.Lit($"InsideRanger{(name == "Inside" ? "" : look.ToString())} {n}", c, metallic, smooth);
        GameObject Put(Transform parent, string n, Shape s, Material m) => DesertBuilder.Add(parent, n, DesertBuilder.Save(s.Make("Inside Ranger " + n), $"InsideRanger{(name == "Inside" ? "" : look.ToString())}_{n}.asset"), m, false);
    }
}
