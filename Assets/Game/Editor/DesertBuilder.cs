using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Generates the desert scene from code: Game > Build desert scene. Everything under
/// Assets/Game/Generated is overwritten each time, so do not hand-edit files there.
public static class DesertBuilder
{
    const string Art = "Assets/Game/Art/", Gen = "Assets/Game/Generated/", ScenePath = "Assets/Game/Desert.unity";
    static int meshCount;
    static string prefix = ""; // put before the file names of every circuit after the first
    static readonly Dictionary<string, (Mesh, Material)> singles = new();

    [MenuItem("Game/Build desert scene")]
    public static void Build()
    {
        Directory.CreateDirectory(Gen); AssetDatabase.Refresh();
        meshCount = 0; shell.Clear();
        ImportSettings(); QualityForPhone(); PlayerSetup();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Track.Use(0); prefix = ""; singles.Clear(); var world = new GameObject("World " + Track.Name(0)).transform;
        Lighting();
        World(world);
        Scenery(world);
        var model = Car(); model.gameObject.AddComponent<CarDamage>(); Marks(model); CarKit.Fit(model); var rivals = Rivals(model); Inside.Fit(model); Signs(world); Coast(world);
        var car = new GameObject("Player").AddComponent<PlayerCar>(); car.view = model; car.vehicles = new[] { model, OffRoader.Vehicle(model) }; InsideRanger.Fit(car.vehicles[1]);
        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
        cam.nearClipPlane = .3f; cam.farClipPlane = 1200; cam.allowHDR = false;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        car.cam = cam;
        foreach (var q in model.GetComponentsInChildren<MeshRenderer>()) q.meshLodSelectionBias = 1; // half the triangles; no visible change from the chase camera
        // Frame the car in the saved scene too, so the editor view is useful before pressing Play.
        int s = Track.StartIndex - 6;
        foreach (var v in car.vehicles) v.transform.SetPositionAndRotation(Track.ToUnity(Track.X[s], Track.Y[s] + .015f, Track.Z[s]), Quaternion.LookRotation(Track.ToUnity(Track.TX[s], 0, Track.TZ[s])));
        cam.transform.position = model.transform.TransformPoint(0, 1.5f, -5.5f); cam.transform.LookAt(model.transform.TransformPoint(0, .92f, 4));
        var race = new GameObject("Race").AddComponent<Race>(); car.vehicles[1].gameObject.SetActive(false); race.player = car; race.rivals = rivals;
        var hud = new GameObject("Hud").AddComponent<Hud>(); hud.car = car; hud.race = race; hud.creditsText = Load<TextAsset>("Assets/Game/CREDITS.txt"); var maps = new List<Texture2D> { CircuitMap() }; var lengths = new List<float> { Track.Length }; hud.dot = Dot();
        race.sound = Sound(); race.effects = Effects();
        race.marks = new GameObject("TyreMarks").AddComponent<TyreMarks>(); race.marks.material = Save(new Material(Load<Shader>(Art + "TyreMarks.shader")), "TyreMarks.mat");
        var bench = new GameObject("Bench").AddComponent<Bench>(); bench.car = car; bench.race = race;
        var events = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        // The other circuits: the same steps, with their own files. They are saved switched off.
        var worlds = new List<GameObject> { world.gameObject };
        for (int c = 1; c < Track.Count; c++)
        {
            Track.Use(c); prefix = $"Track{c}_"; var w = new GameObject("World " + Track.Name(c)).transform; worlds.Add(w.gameObject);
            World(w); Scenery(w); Signs(w); if (Track.HasCoast) Coast(w); if (Track.Green) { River(w); Plants(w); } maps.Add(CircuitMap()); lengths.Add(Track.Length);
        }
        Track.Use(0); prefix = ""; race.worlds = worlds.ToArray(); hud.mapTextures = maps.ToArray(); hud.lengths = lengths.ToArray(); hud.pictures = Enumerable.Range(0, Track.Count).Select(c => Load<Texture2D>($"{Art}track_{c}.jpg")).ToArray();
        Check(car); Debug.Log("All circuits: " + Stats()); foreach (var w in worlds.Skip(1)) w.SetActive(false);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Desert scene built: " + Stats());
    }

    // Stops the build on empty meshes, ground facing down, or a car that is not lying flat.
    static void Check(PlayerCar car)
    {
        foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>())
        {
            var m = f.sharedMesh;
            if (!m || m.vertexCount == 0 || m.GetIndexCount(0) == 0) throw new Exception("Empty mesh on " + f.name);
            if (!Regex.IsMatch(f.name, "^(Road|Verge|Terrain|Edge|Dashes)")) continue;
            var v = m.vertices; var t = m.triangles; float up = 0;
            for (int i = 0; i < t.Length; i += 3) up += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y;
            if (up <= 0) throw new Exception(f.name + " faces down");
        }
        var b = new Bounds();
        foreach (var f in car.view.GetComponentsInChildren<MeshFilter>())
        {
            if (f.name == "Blob") continue;
            var q = f.sharedMesh.bounds; q.center += car.view.transform.InverseTransformPoint(f.transform.position); b.Encapsulate(q);
        }
        Debug.Log($"Car size {b.size}, centre {b.center}");
        if (b.size.z < 4 || b.size.y > 1.6f || b.min.y < -.1f) throw new Exception("Car is not lying flat: " + b);
    }

    static string Stats()
    {
        long tris = 0; int n = 0;
        foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>()) { n++; for (int i = 0; i < f.sharedMesh.subMeshCount; i++) tris += f.sharedMesh.GetIndexCount(i, 0) / 3; }
        return $"{n} renderers, {tris} triangles";
    }

    // ---- project settings

    static void ImportSettings()
    {
        Tex("sky_8k.jpg", 4096, false, false); Tex("asphalt_04_diff.jpg", 1024, false, true); Tex("dry_ground_rocks_diff.jpg", 1024, false, true);
        Tex("signs.png", 1024, false, true); Tex("asphalt_04_nor.jpg", 1024, true, true); Tex("dry_ground_rocks_nor.jpg", 1024, true, true);
        for (int c = 0; c < Track.Count; c++) // for the menu; made by TrackPictures
        {
            var i = AssetImporter.GetAtPath($"{Art}track_{c}.jpg") as TextureImporter; if (i == null || i.npotScale == TextureImporterNPOTScale.None) continue;
            i.npotScale = TextureImporterNPOTScale.None; i.mipmapEnabled = false; i.wrapMode = TextureWrapMode.Clamp;
            i.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 }); i.SaveAndReimport();
        }
        Tex("grass_diff.jpg", 1024, false, true); Tex("plants.png", 2048, false, true); Tex("plants_shape.png", 1024, false, true);
        var plants = (TextureImporter)AssetImporter.GetAtPath(Art + "plants.png"); var shape = (TextureImporter)AssetImporter.GetAtPath(Art + "plants_shape.png");
        if (!plants.mipMapsPreserveCoverage || shape.sRGBTexture)
        {
            plants.mipMapsPreserveCoverage = true; plants.alphaTestReferenceValue = .3f; plants.wrapMode = shape.wrapMode = TextureWrapMode.Clamp; shape.sRGBTexture = false;
            plants.SaveAndReimport(); shape.SaveAndReimport();
        }
        void Tex(string f, int size, bool normal, bool mips)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(Art + f);
            if (f.StartsWith("plants") && t.maxTextureSize == size && t.GetPlatformTextureSettings("Android").overridden) return; // set up below, once
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = !normal; t.mipmapEnabled = mips; t.maxTextureSize = size; t.anisoLevel = normal ? 2 : 4;
            t.wrapMode = TextureWrapMode.Repeat;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = size, format = TextureImporterFormat.ASTC_6x6 });
            if (EditorUtility.IsDirty(t)) t.SaveAndReimport();
        }
    }

    static void QualityForPhone()
    {
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        rp.renderScale = .7f; rp.msaaSampleCount = 2; rp.supportsHDR = false; rp.shadowDistance = 45; rp.shadowCascadeCount = 1;
        var so = new SerializedObject(rp);
        so.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
        so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(rp);
    }

    static void PlayerSetup()
    {
        PlayerSettings.companyName = "Tanvish Technologies"; PlayerSettings.productName = "Dust to Coast"; AppIcon.Apply(); NoAnalytics();
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.tanvish.carracing");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
    }

    static CrashEffects Effects()
    {
        const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Puff", wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float r = new Vector2(x + .5f - n / 2, y + .5f - n / 2).magnitude / (n / 2), k = 1 - Track.SStep(0, 1, r);
            t.SetPixel(x, y, new Color(1, 1, 1, k * k));
        }
        t.Apply(); Save(t, "Puff.asset");
        var e = new GameObject("Effects").AddComponent<CrashEffects>();
        e.smokeMaterial = Particle("Smoke", BlendMode.OneMinusSrcAlpha); e.sparkMaterial = Particle("Spark", BlendMode.One);
        return e;
        Material Particle(string name, BlendMode dst)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { renderQueue = (int)RenderQueue.Transparent };
            m.SetTexture("_BaseMap", t); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", dst == BlendMode.One ? 2 : 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)dst); m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); return Save(m, name + ".mat");
        }
    }

    static CarAudio Sound()
    {
        var a = new GameObject("Sound").AddComponent<CarAudio>();
        a.engine = new[] { Clip("engine_idle"), Clip("engine_low"), Clip("engine_mid"), Clip("engine_high") };
        a.wind = Clip("wind"); a.gravel = Clip("gravel"); a.scrape = Clip("scrape"); a.squeal = Clip("squeal");
        a.crashBig = Clip("crash_big"); a.crashSmall = Clip("crash_small"); a.thud = Clip("thud"); a.beep = Clip("beep"); a.go = Clip("go");
        return a;
        // Short clips kept uncompressed: loops stay seamless and playing them costs almost nothing.
        AudioClip Clip(string n)
        {
            var path = Art + "Audio/" + n + ".wav"; var i = (AudioImporter)AssetImporter.GetAtPath(path); var s = i.defaultSampleSettings;
            if (s.compressionFormat != AudioCompressionFormat.PCM || s.loadType != AudioClipLoadType.DecompressOnLoad)
            { s.compressionFormat = AudioCompressionFormat.PCM; s.loadType = AudioClipLoadType.DecompressOnLoad; i.defaultSampleSettings = s; i.SaveAndReimport(); }
            return Load<AudioClip>(path);
        }
    }

    // ---- light, sky and materials

    static Transform Lighting()
    {
        // Sun direction measured from sky_2k.hdr, at the demo's 11 degree height.
        float el = 11 * Mathf.Deg2Rad;
        var dir = Track.ToUnity(.8078f * Mathf.Cos(el), Mathf.Sin(el), .5895f * Mathf.Cos(el));
        var l = new GameObject("Sun").AddComponent<Light>();
        l.type = LightType.Directional; l.color = new Color(1, .8f, .57f); l.intensity = 2.2f; l.shadows = LightShadows.Soft; l.shadowStrength = .9f;
        l.transform.rotation = Quaternion.LookRotation(-dir);
        var sky = new Material(Shader.Find("Skybox/Panoramic"));
        sky.SetTexture("_MainTex", Load<Texture2D>(Art + "sky_8k.jpg")); sky.SetFloat("_Rotation", 180);
        RenderSettings.skybox = Save(sky, "Sky.mat"); RenderSettings.sun = l;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.42f, .47f, .55f); RenderSettings.ambientEquatorColor = new Color(.45f, .4f, .33f); RenderSettings.ambientGroundColor = new Color(.24f, .19f, .13f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = new Color(.62f, .55f, .42f); RenderSettings.fogDensity = .0009f;
        return l.transform;
    }

    static T Load<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception("Missing asset " + path);

    internal static T Save<T>(T o, string name) where T : UnityEngine.Object
    {
        AssetDatabase.CreateAsset(o, Gen + prefix + name); // replaces an existing file
        return o;
    }

    internal static Material Lit(string name, Color c, float metallic, float smooth, Texture map = null, Texture normal = null)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
        if (map) m.SetTexture("_BaseMap", map);
        if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
        return Save(m, Regex.Replace(name, @"[^\w]+", "_") + ".mat");
    }

    // Ground and road: no normal map or reflections. Saves 3-6 ms a frame on a Galaxy M21 (see Bench).
    static Material Simple(string name, Color c, Texture map)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { enableInstancing = true };
        m.SetColor("_BaseColor", c); m.SetTexture("_BaseMap", map); m.SetColor("_SpecColor", Color.black); m.SetFloat("_SpecularHighlights", 0); m.DisableKeyword("_SPECULAR_COLOR");
        return Save(m, name + ".mat");
    }

    internal static GameObject Add(Transform parent, string name, Mesh mesh, Material mat, bool shadow)
    {
        var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false); g.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return g;
    }

    static Mesh MakeMesh(string name, List<Vector3> pos, List<Vector2> uv, List<int> idx, Func<Vector3, Vector3> normal = null)
    {
        var m = new Mesh { name = name, indexFormat = pos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        // Index lists are written in the demo's right-handed order; mirroring x reverses the facing.
        for (int i = 0; i < idx.Count; i += 3) (idx[i + 1], idx[i + 2]) = (idx[i + 2], idx[i + 1]);
        m.SetVertices(pos); m.SetUVs(0, uv); m.SetTriangles(idx, 0);
        if (normal != null) m.SetNormals(pos.Select(normal).ToList()); else m.RecalculateNormals();
        m.RecalculateTangents(); m.RecalculateBounds();
        return Save(m, $"{name}_{meshCount++}.asset");
    }

    // ---- terrain, road, rails

    static void World(Transform root)
    {
        Material ground;
        if (Track.Green)
        {
            ground = new Material(Load<Shader>(Art + "Meadow.shader")); ground.SetTexture("_BaseMap", Load<Texture2D>(Art + "grass_diff.jpg")); ground.SetTexture("_Earth", Load<Texture2D>(Art + "dry_ground_rocks_diff.jpg")); Save(ground, "Ground.mat");
        }
        else ground = Simple("Ground", new Color(.8f, .92f, 1f), Load<Texture2D>(Art + "dry_ground_rocks_diff.jpg"));
        var road = Simple("Road", new Color(.66f, .72f, .8f), Load<Texture2D>(Art + "asphalt_04_diff.jpg"));
        var white = Lit("PaintWhite", new Color(.62f, .6f, .55f), 0, .2f); var yellow = Lit("PaintYellow", new Color(.68f, .42f, .07f), 0, .2f);
        var steel = Lit("Steel", new Color(.6f, .6f, .56f), .7f, .5f); steel.SetFloat("_Cull", 0);
        var wood = Lit("Post", new Color(.42f, .35f, .27f), 0, .1f);

        // Terrain in tiles, so tiles behind the camera are not drawn.
        const int step = 5, tile = 28; int S = Track.Current == 0 ? 700 : 840;
        int cells = S * 2 / step;
        for (int tj = 0; tj < cells; tj += tile) for (int ti = 0; ti < cells; ti += tile)
        {
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int j = 0; j <= tile; j++) for (int i = 0; i <= tile; i++)
            {
                float x = (ti + i) * step - S, z = (tj + j) * step - S;
                p.Add(Track.ToUnity(x, TerrainY(x, z), z)); uv.Add(new Vector2(x, z) * .27f);
                if (i < tile && j < tile) { int a = j * (tile + 1) + i, m = tile + 1; ix.AddRange(new[] { a, a + m, a + 1, a + 1, a + m, a + m + 1 }); }
            }
            if (p.All(q => q.y < Track.Sea - 2)) { meshCount++; continue; } // under the sea
            Add(root, "Terrain", Meadow(MakeMesh("Terrain", p, uv, ix, TerrainNormal)), ground, false);
        }

        // Road, verges and paint, in pieces of about 100 m.
        const int piece = 50;
        float[] verge = { 21, 20, 17.5f, 15, 12.5f, 10.2f, 8.2f, 6.9f, 5.9f };
        for (int from = 0; from < Track.N; from += piece)
        {
            int n = Mathf.Min(piece, Track.N - from);
            Ribbon("Road", new[] { -6f, -3, 0, 3, 6 }, (x, z, i, j) => Track.Y[i] + .015f, (x, z, o, s) => new Vector2(o / 3, s / 3), road, from, n);
            Ribbon("VergeR", verge.Select(o => -o).ToArray(), (x, z, i, j) => Track.Height(x, z) - (j == 0 ? .7f : j == 8 ? .03f : 0), (x, z, o, s) => new Vector2(x, z) * .27f, ground, from, n);
            Ribbon("VergeL", verge.Reverse().ToArray(), (x, z, i, j) => Track.Height(x, z) - (j == 8 ? .7f : j == 0 ? .03f : 0), (x, z, o, s) => new Vector2(x, z) * .27f, ground, from, n);
            foreach (float o in new[] { -5.5f, 5.5f }) Ribbon("Edge", new[] { o - .07f, o + .07f }, (x, z, i, j) => Track.Y[i] + .035f, (x, z, q, s) => new Vector2(q, s), white, from, n);
            Dashes(from, n);
        }

        for (int i = 0; i < Track.N; i++)
        {
            int side = Track.RailSide[i];
            if (side == 0 || Track.RailSide[Track.Mod(i - 1)] == side) continue;
            int c = 0; while (c < Track.N && Track.RailSide[Track.Mod(i + c)] == side) c++;
            float[] outw = { 0, .05f, .05f, 0, .05f, .05f, 0 }, up = { .42f, .47f, .53f, .58f, .63f, .69f, .74f };
            for (int k = 0; k < c - 1; k += piece)
            {
                int n = Mathf.Min(piece, c - 1 - k);
                Ribbon("Rail", outw.Select(q => side * (Track.Rail - q)).ToArray(), (x, z, q, j) => Track.Y[q] + up[j] - .05f, (x, z, o, s) => new Vector2(s, o), steel, i + k, n, true);
                var boxes = new List<(Vector3, Quaternion, Vector3)>();
                for (int m = 0; m < n; m += 2)
                {
                    int q = Track.Mod(i + k + m); float o = side * (Track.Rail + .09f);
                    boxes.Add((Track.ToUnity(Track.X[q] + Track.TZ[q] * o, Track.Y[q] + .2f, Track.Z[q] - Track.TX[q] * o), Quaternion.LookRotation(Track.ToUnity(Track.TX[q], 0, Track.TZ[q])), new Vector3(.1f, 1.05f, .14f)));
                }
                Boxes("Posts", root, boxes, wood);
            }
        }

        // Start line gantry.
        {
            int q = Track.StartIndex; var g = new GameObject("Gantry").transform; g.SetParent(root, false);
            g.SetPositionAndRotation(Track.ToUnity(Track.X[q], Track.Y[q], Track.Z[q]), Quaternion.LookRotation(Track.ToUnity(Track.TX[q], 0, Track.TZ[q])));
            var id = Quaternion.identity;
            Boxes("Frame", g, new() { (new(8.4f, 3, 0), id, new(.3f, 6.4f, .3f)), (new(-8.4f, 3, 0), id, new(.3f, 6.4f, .3f)) }, Lit("Frame", new Color(.17f, .17f, .18f), .6f, .5f));
            Boxes("Banner", g, new() { (new(0, 5.7f, 0), id, new(17, 1.25f, .35f)) }, Lit("Banner", new Color(.7f, .08f, .12f), 0, .4f));
            var chk = new List<(Vector3, Quaternion, Vector3)>();
            for (int a = 0; a < 12; a++) for (int b = 0; b < 2; b++) if ((a + b) % 2 == 0) chk.Add((new((a - 5.5f) * .9f, .03f, b * .9f), id, new(.9f, .01f, .9f)));
            Boxes("StartLine", g, chk, white);
        }

        void Ribbon(string name, float[] offs, Func<float, float, int, int, float> y, Func<float, float, float, float, Vector2> uvf, Material mat, int from, int n, bool shadow = false)
        {
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>(); int m = offs.Length;
            for (int k = 0; k <= n; k++)
            {
                int i = Track.Mod(from + k);
                for (int j = 0; j < m; j++)
                {
                    float x = Track.X[i] + Track.TZ[i] * offs[j], z = Track.Z[i] - Track.TX[i] * offs[j];
                    p.Add(Track.ToUnity(x, y(x, z, i, j), z)); uv.Add(uvf(x, z, offs[j], (from + k) * Track.Ds));
                    if (k < n && j < m - 1) { int a = k * m + j; ix.AddRange(new[] { a, a + m, a + 1, a + 1, a + m, a + m + 1 }); }
                }
            }
            bool isGround = mat == ground;
            var made = MakeMesh(name, p, uv, ix, isGround ? TerrainNormal : null); Add(root, name, isGround ? Meadow(made) : made, mat, shadow);
        }

        void Dashes(int from, int n)
        {
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>();
            for (int k = 0; k < n; k++)
            {
                if ((from + k) % 6 > 1) continue; // 4 m painted, 8 m gap
                int a = p.Count;
                for (int e = 0; e < 2; e++) for (int j = -1; j <= 1; j += 2)
                {
                    int i = Track.Mod(from + k + e); float o = j * .07f;
                    p.Add(Track.ToUnity(Track.X[i] + Track.TZ[i] * o, Track.Y[i] + .035f, Track.Z[i] - Track.TX[i] * o)); uv.Add(new Vector2(o, e));
                }
                ix.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            if (p.Count > 0) Add(root, "Dashes", MakeMesh("Dashes", p, uv, ix), yellow, false);
        }
    }

    // What the green ground needs to know at each point: earth beside the road, shade in the woods, wet river banks.
    static Mesh Meadow(Mesh m)
    {
        if (!Track.Green) return m;
        m.SetColors(m.vertices.Select(p =>
        {
            float x = -p.x, z = p.z, d = Track.Locate(x, z).d, r = Track.RiverAt(x, z, out _), edge = 1.6f * Mathf.PerlinNoise(x * .13f + 50, z * .13f + 50);
            return new Color(1 - Track.SStep(6.6f, 8.2f + edge, d), Woods(x, z) * Track.SStep(24, 45, d), 1 - Track.SStep(Track.RiverHalf, Track.RiverHalf + 2.5f + 2 * edge, r), 1);
        }).ToList()); EditorUtility.SetDirty(m); return m;
    }

    // Where the woods are: 0 open meadow, 1 thick.
    static float Woods(float x, float z) => Track.SStep(.43f, .62f, .72f * Mathf.PerlinNoise(x / 120 + 40.3f, z / 120 + 71.7f) + .28f * Mathf.PerlinNoise(x / 38 + 12.1f, z / 38 + 33.9f));

    static void River(Transform root)
    {
        var mat = Save(new Material(Load<Shader>(Art + "River.shader")), "River.mat"); var c = Track.River; int n = c.GetLength(0); const int piece = 30, w = 9;
        for (int from = 0; from < n - 1; from += piece)
        {
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>(); int rows = Mathf.Min(piece, n - 1 - from);
            for (int k = 0; k <= rows; k++)
            {
                int i = from + k, a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, n - 1); var t = new Vector2(c[b, 0] - c[a, 0], c[b, 1] - c[a, 1]).normalized;
                for (int j = 0; j < w; j++)
                {
                    float o = (j - (w - 1) / 2f) * 3.4f, x = c[i, 0] + t.y * o, z = c[i, 1] - t.x * o; p.Add(Track.ToUnity(x, c[i, 2], z)); uv.Add(new Vector2(c[i, 2] - Track.Height(x, z), 0));
                    if (k < rows && j < w - 1) { int q = k * w + j; ix.AddRange(new[] { q, q + w, q + 1, q + 1, q + w, q + w + 1 }); }
                }
            }
            Add(root, "TerrainRiver", MakeMesh("TerrainRiver", p, uv, ix, _ => Vector3.up), mat, false);
        }
    }

    // Trees, bushes and grass, as flat cards in one mesh for each part of the valley. The pictures were made from
    // detailed Poly Haven plants; plants.txt says where each one is on the sheet and its size when it is 1 m high.
    static void Plants(Transform root)
    {
        var mat = new Material(Load<Shader>(Art + "Plants.shader")); mat.SetTexture("_BaseMap", Load<Texture2D>(Art + "plants.png")); mat.SetTexture("_Shape", Load<Texture2D>(Art + "plants_shape.png")); Save(mat, "Plants.mat");
        var kinds = File.ReadAllLines(Art + "plants.txt").Select(l => l.Split(' ')).GroupBy(l => l[0]).ToDictionary(g => g.Key, g => g.Select(l => l.Skip(1).Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray());
        var rnd = new System.Random(29); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        var cells = new Dictionary<(string, int, int), List<(Vector3 p, float h, float[] card, Color tint)>>(); var solid = new List<Solids.Item>(); var count = new Dictionary<string, int>();
        // Trees everywhere: thick in the woods, a few in the meadows, more along the river.
        const float gap = 9.5f; int reach = (int)(740 / gap);
        for (int j = -reach; j <= reach; j++) for (int i = -reach; i <= reach; i++)
        {
            float x = (i + R(-.45f, .45f)) * gap, z = (j + R(-.45f, .45f)) * gap, d = Track.Locate(x, z).d, r = Track.RiverAt(x, z, out _), chance = R(0, 1), pick = R(0, 1);
            if (d < 15.5f || r < 14 || x * x + z * z > 740 * 740) continue;
            float woods = Woods(x, z), much = Mathf.Max(.04f + .62f * woods, r < 26 ? .3f : 0) * Mathf.Lerp(.42f, 1, Track.SStep(20, 60, d)); if (chance > much) continue;
            string kind = pick < .42f ? "tree_small_02" : pick < .72f ? "jacaranda_tree" : "island_tree_01"; float h = kind == "tree_small_02" ? R(8, 12.5f) : kind == "jacaranda_tree" ? R(10, 15.5f) : R(6.5f, 10);
            Put(kind, d < 75 ? "TreesNear" : "TreesFar", x, z, h, .25f); if (d < 32) solid.Add(new Solids.Item { x = x, z = z, yaw = 0, a = .32f, b = .32f, kind = Solids.Kind.Tree });
        }
        // Bushes and grass only where they can be seen from the road.
        for (int n = 0; n < 2600; n++) Beside("bush", "Bushes", 11.5f, 75, 1.2f, 3, 1.5f);
        for (int n = 0; n < 7000; n++) Beside("grass", "Grass", 7.6f, 30, .45f, 1, 1.7f);
        foreach (var ((name, _, _), list) in cells)
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var off = new List<Vector2>(); var col = new List<Color>(); var ix = new List<int>(); var b = new Bounds(list[0].p, Vector3.zero); float big = 0;
            foreach (var (p, h, k, tint) in list)
            {
                int a = pos.Count; for (int c = 0; c < 4; c++) { pos.Add(p); uv.Add(new Vector2(k[(c & 1) * 2], k[1 + (c >> 1) * 2])); off.Add(new Vector2(k[4 + (c & 1) * 2], k[5 + (c >> 1) * 2]) * h); col.Add(tint); }
                ix.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); b.Encapsulate(p); big = Mathf.Max(big, h);
            }
            var m = new Mesh { name = name }; m.SetVertices(pos); m.SetUVs(0, uv); m.SetUVs(1, off); m.SetColors(col); m.SetTriangles(ix, 0); b.Expand(big * 2.2f); m.bounds = b; // the cards reach beyond their feet
            var g = Add(root, name, Save(m, $"{name}_{meshCount++}.asset"), mat, name == "TreesNear"); if (name == "Grass") g.layer = PlayerCar.RockLayer; else if (name == "Bushes") g.layer = PlayerCar.TreeLayer;
        }
        var solids = root.GetComponentInChildren<Solids>(); solids.items = solids.items.Concat(solid).ToArray();
        Debug.Log("CHECK plants: " + string.Join(", ", count.Select(q => q.Key + " " + q.Value)) + $", {cells.Count} meshes, {solid.Count} trunks a car can reach");

        void Beside(string kind, string name, float min, float max, float small, float tall, float power)
        {
            int i = rnd.Next(Track.N); float o = (rnd.Next(2) * 2 - 1) * Mathf.Lerp(min, max, Mathf.Pow(R(0, 1), power)), x = Track.X[i] + Track.TZ[i] * o, z = Track.Z[i] - Track.TX[i] * o;
            if (Track.Locate(x, z).d < min - .2f || Track.RiverAt(x, z, out _) < Track.RiverHalf + 2.5f || R(0, 1) > .25f + Mathf.PerlinNoise(x / 17 + 9, z / 17 + 9)) return;
            Put(kind, name, x, z, R(small, tall), kind == "grass" ? 5 : 1);
        }
        void Put(string kind, string name, float x, float z, float h, float wind)
        {
            const float size = 150; var key = (name, Mathf.FloorToInt(x / size), Mathf.FloorToInt(z / size)); if (!cells.TryGetValue(key, out var l)) cells[key] = l = new();
            float light = R(.85f, 1.3f), warm = R(-.12f, .12f); var c = kind == "jacaranda_tree" ? new Color(.84f, 1.42f, .85f) : kind == "grass" ? new Color(.36f, .62f, .29f) : kind == "bush" ? new Color(.52f, .82f, .46f) : new Color(.78f, 1.05f, .74f); var cards = kinds[kind]; count[kind] = count.GetValueOrDefault(kind) + 1;
            l.Add((Track.ToUnity(x, Track.Height(x, z) - .04f * h, z), h, cards[rnd.Next(cards.Length)], new Color(c.r * light * (1 + warm), c.g * light, c.b * light, Mathf.Min(wind / 5, 1))));
        }
    }

    // Sand over the ground near the shore, and the sea. Both start past the point where cars are stopped.
    static void Coast(Transform root)
    {
        var sand = new Material(Load<Shader>(Art + "Sand.shader")); sand.SetTexture("_BaseMap", Load<Texture2D>(Art + "dry_ground_rocks_diff.jpg")); Save(sand, "Sand.mat");
        var sea = Save(new Material(Load<Shader>(Art + "Sea.shader")), "Sea.mat");
        const int step = 5, from = 230, to = 460, tile = 140;
        // Up to the road and a little past it, with an uneven edge, and not on the hills.
        float Amount(float x, float z) => Track.SStep(-92, -52, Track.Offshore(x, z) + 9 * Mathf.Sin(z / 19) + 5 * Mathf.Sin(x / 7 + z / 11)) * (1 - Track.SStep(13, 18, Track.Height(x, z) - Track.Sea));
        Vector2 Much(float x, float z) => new Vector2(Amount(x, z), Track.Height(x, z) - Track.Sea);
        for (int z0 = -700; z0 < 700; z0 += tile)
        {
            // The same triangles as the terrain, so that the sand lies exactly on it.
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var much = new List<Vector2>(); var ix = new List<int>();
            for (int z = z0; z < z0 + tile; z += step) for (int x = from; x < to; x += step)
            {
                if (Track.Height(x, z) < Track.Sea - 1.5f || Amount(x, z) + Amount(x + step, z) + Amount(x, z + step) + Amount(x + step, z + step) <= 0) continue;
                int a = p.Count;
                for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
                {
                    float u = x + i * step, v = z + j * step;
                    p.Add(Track.ToUnity(u, TerrainY(u, v), v)); uv.Add(new Vector2(u, v) * .27f); much.Add(Much(u, v));
                }
                ix.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            if (p.Count == 0) continue;
            var m = MakeMesh("TerrainSand", p, uv, ix, TerrainNormal); m.SetUVs(1, much); EditorUtility.SetDirty(m);
            Add(root, "TerrainSand", m, sand, false);
        }
        // The strips beside the road have their own shape, the same as in World.
        const int piece = 50; float[] verge = { 5.9f, 6.9f, 8.2f, 10.2f, 12.5f, 15, 17.5f, 20, 21 };
        for (int first = 0; first < Track.N; first += piece) foreach (int side in new[] { -1, 1 })
        {
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var much = new List<Vector2>(); var ix = new List<int>(); int n = Mathf.Min(piece, Track.N - first), w = verge.Length;
            for (int k = 0; k <= n; k++) for (int j = 0; j < w; j++)
            {
                int i = Track.Mod(first + k), v = side > 0 ? j : w - 1 - j; float o = side * verge[v], x = Track.X[i] + Track.TZ[i] * o, z = Track.Z[i] - Track.TX[i] * o;
                p.Add(Track.ToUnity(x, Track.Height(x, z) - (v == w - 1 ? .7f : v == 0 ? .03f : 0), z)); uv.Add(new Vector2(x, z) * .27f); much.Add(Much(x, z));
                if (k < n && j < w - 1) { int a = k * w + j; ix.AddRange(new[] { a, a + w, a + 1, a + 1, a + w, a + w + 1 }); }
            }
            if (much.All(q => q.x <= 0)) continue;
            var m = MakeMesh("VergeSand", p, uv, ix, TerrainNormal); m.SetUVs(1, much); EditorUtility.SetDirty(m);
            Add(root, "VergeSand", m, sand, false);
        }
        // Fine columns at the shore, then wide ones out to the horizon.
        var cols = new List<float>(); for (int o = -40; o <= 40; o += 4) cols.Add(o); cols.AddRange(new float[] { 70, 150, 400, 900, 1700 });
        for (int z0 = -1500; z0 < 1500; z0 += 300)
        {
            var p = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>(); int w = cols.Count, rows = Mathf.Abs(z0 + 150) < 750 ? 60 : 10;
            for (int j = 0; j <= rows; j++) for (int i = 0; i < w; i++)
            {
                float z = z0 + 300f * j / rows, x = z >= -700 && z <= 700 ? cols[i] - Track.Offshore(0, z) : cols[i] + 370;
                p.Add(Track.ToUnity(x, Track.Sea, z)); uv.Add(new Vector2(Mathf.Abs(z) >= 695 || i >= w - 5 ? 9 : Mathf.Clamp(Track.Sea - Track.Height(x, z), -1, 9), 0));
                if (j < rows && i < w - 1) { int a = j * w + i; ix.AddRange(new[] { a, a + w, a + 1, a + 1, a + w, a + w + 1 }); }
            }
            Add(root, "TerrainSea", MakeMesh("TerrainSea", p, uv, ix, _ => Vector3.up), sea, false);
        }
    }

    // The coarse grid is sunk near the road, where the finer verge strips cover it.
    static float TerrainY(float x, float z) => Track.Height(x, z) - 1.6f * (1 - Track.SStep(12, 20, Track.Locate(x, z).d));
    static Vector3 TerrainNormal(Vector3 u)
    {
        const float e = 1.5f; float x = -u.x, z = u.z;
        return new Vector3(Track.Height(x + e, z) - Track.Height(x - e, z), 2 * e, Track.Height(x, z - e) - Track.Height(x, z + e)).normalized;
    }

    static void Boxes(string name, Transform parent, List<(Vector3 p, Quaternion r, Vector3 s)> list, Material mat)
    {
        if (list.Count == 0) return;
        var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var m = new Mesh { name = name };
        m.CombineMeshes(list.Select(b => new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(b.p, b.r, b.s) }).ToArray(), true, true);
        Add(parent, name, Save(m, $"{name}_{meshCount++}.asset"), mat, true);
    }

    // ---- road signs: a speed board and a bend sign before each bend, and arrows around the outside of the tight ones

    static void Signs(Transform root)
    {
        // The picture sheet (Tools/make_signs.py) is 4 x 4: speeds 60 to 150, bend left, bend right, arrow left, arrow right.
        const int BendLeft = 10, ArrowLeft = 12; const float Side = 9.3f, Before = 75, Gap = 24;
        var pos = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>(); var boxes = new List<(Vector3, Quaternion, Vector3)>(); var solid = new List<Solids.Item>();

        // Bends: stretches of the same direction that need less than about 155 km/h, joined over short gaps. Same grip as the BRAKE warning.
        float Speed(int i) => Mathf.Sqrt(10.8f / Mathf.Max(Mathf.Abs(Track.K[i]), Mathf.Abs(Track.LineK[i]), .0004f)) * 3.6f;
        bool Bend(int i) => Speed(i) < 155 && Mathf.Abs(Track.K[i]) > .003f;
        int start = 0; while (Bend(start)) start++;
        var bends = new List<(int from, int to, int turn, float speed)>();
        for (int n = 0; n < Track.N; n++)
        {
            int i = Track.Mod(start + n); if (!Bend(i)) continue;
            int turn = Track.K[i] > 0 ? 1 : -1; var last = bends.Count > 0 ? bends[^1] : default;
            if (bends.Count > 0 && last.turn == turn && start + n - last.to < 12) bends[^1] = (last.from, start + n, turn, Mathf.Min(last.speed, Speed(i)));
            else bends.Add((start + n, start + n, turn, Speed(i)));
        }
        bends.RemoveAll(b => b.to - b.from < 5);
        for (int k = 0; k < bends.Count; k++)
        {
            var b = bends[k]; int previous = k > 0 ? bends[k - 1].to : bends[^1].to - Track.N;
            int at = Mathf.Min(Mathf.Max(b.from - Mathf.RoundToInt(Before / Track.Ds), previous + 3), b.from - 3);
            int board = Mathf.Clamp(Mathf.FloorToInt(b.speed / 10), 6, 15);
            Post(at, -Side, 4); Board(at, -Side, 3.35f, 1.7f, board - 6); Board(at, -Side, 1.6f, 1.7f, b.turn > 0 ? BendLeft : BendLeft + 1);
            if (b.speed < 125)
                for (int q = b.from + 4; q <= b.to; q += Mathf.RoundToInt(Gap / Track.Ds)) { Post(q, -b.turn * Side, 2); Board(q, -b.turn * Side, 1.45f, 1.2f, b.turn > 0 ? ArrowLeft : ArrowLeft + 1); }
            Debug.Log($"SIGNS bend {(b.turn > 0 ? "left" : "right")} s={Track.Mod(b.from) * Track.Ds:F0}-{Track.Mod(b.to) * Track.Ds:F0}, safe {b.speed:F0} km/h, board {board * 10}, {(b.from - at) * Track.Ds:F0} m before");
        }
        var m = new Mesh { name = "Signs" }; m.SetVertices(pos); m.SetUVs(0, uv); m.SetTriangles(ix, 0); m.RecalculateNormals(); m.RecalculateBounds(); Save(m, "Signs.asset");
        // Unlit, because the low sun is often behind them.
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mat.SetTexture("_BaseMap", Load<Texture2D>(Art + "signs.png")); mat.SetColor("_BaseColor", new Color(.8f, .78f, .74f));
        Add(root, "Signs", m, Save(mat, "Signs.mat"), false);
        Boxes("SignPosts", root, boxes, Lit("SignPost", new Color(.4f, .4f, .4f), .3f, .3f));
        var solids = root.GetComponentInChildren<Solids>(); solids.items = solids.items.Concat(solid).ToArray();

        (Vector3 p, Quaternion r) Place(int i, float lat)
        {
            i = Track.Mod(i); float x = Track.X[i] + Track.TZ[i] * lat, z = Track.Z[i] - Track.TX[i] * lat;
            return (Track.ToUnity(x, Track.Height(x, z), z), Quaternion.LookRotation(Track.ToUnity(Track.TX[i], 0, Track.TZ[i])));
        }
        void Post(int i, float lat, float height)
        {
            var (p, r) = Place(i, lat); boxes.Add((p + Vector3.up * (height / 2 - .2f) + r * new Vector3(0, 0, .07f), r, new Vector3(.1f, height + .4f, .08f)));
            solid.Add(new Solids.Item { x = -p.x, z = p.z, yaw = 0, a = .12f, b = .12f, kind = Solids.Kind.Tree });
        }
        void Board(int i, float lat, float up, float size, int picture)
        {
            var (p, r) = Place(i, lat); p += Vector3.up * up; boxes.Add((p + r * new Vector3(0, 0, .02f), r, new Vector3(size, size, .03f)));
            int a = pos.Count; float h = size / 2, u = picture % 4 / 4f, v = 1 - (picture / 4 + 1) / 4f; const float e = .004f, w = .25f;
            pos.Add(p + r * new Vector3(-h, -h, 0)); pos.Add(p + r * new Vector3(-h, h, 0)); pos.Add(p + r * new Vector3(h, h, 0)); pos.Add(p + r * new Vector3(h, -h, 0));
            uv.Add(new Vector2(u + e, v + e)); uv.Add(new Vector2(u + e, v + w - e)); uv.Add(new Vector2(u + w - e, v + w - e)); uv.Add(new Vector2(u + w - e, v + e));
            ix.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 });
        }
    }

    // ---- rocks and trees, with a list of the ones a car can reach for Solids

    static void Scenery(Transform root)
    {
        var solids = new GameObject("Solids").AddComponent<Solids>(); solids.transform.SetParent(root, false); var items = new List<Solids.Item>();
        var rnd = new System.Random(11); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        if (Track.Green)
        {
            // Only a few stones: the plants come later, in Plants.
            Scatter("namaqualand_boulder_03", 60, 10.5f, 60, .4f, 2.2f, false); Scatter("namaqualand_boulder_05", 60, 10.5f, 60, .4f, 2.2f, false);
            Scatter("namaqualand_boulder_03", 10, 27, 75, 3, 6, false); Scatter("namaqualand_boulder_05", 10, 27, 75, 3, 6, false);
            solids.items = items.ToArray(); return;
        }
        Scatter("namaqualand_boulder_03", 90, 10.5f, 60, .4f, 2.6f, false);
        Scatter("namaqualand_boulder_05", 90, 10.5f, 60, .4f, 2.6f, false);
        Scatter("quiver_tree_02", 30, 13, 70, 3.2f, 6, true);

        solids.items = items.ToArray(); Debug.Log($"Solids: {items.Count(i => i.kind == Solids.Kind.Rock)} rocks, {items.Count(i => i.kind == Solids.Kind.Bump)} low stones, {items.Count(i => i.kind == Solids.Kind.Tree)} trees");

        void Scatter(string file, int count, float min, float max, float small, float big, bool tree)
        {
            var (mesh, mat) = Single(file, tree);
            float size = tree ? mesh.bounds.size.y : Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
            for (int n = 0; n < count; n++)
            {
                int i = rnd.Next(Track.N); float o = (rnd.Next(2) * 2 - 1) * Mathf.Lerp(min, max, Mathf.Pow(R(0, 1), 1.5f));
                float x = Track.X[i] + Track.TZ[i] * o, z = Track.Z[i] - Track.TX[i] * o;
                if (Track.Locate(x, z).d < min - .3f) continue;
                float s = tree ? R(small, big) : small + (big - small) * Mathf.Pow(R(0, 1), 3), k = s / size;
                var g = Add(root, file, mesh, mat, true).transform; g.gameObject.layer = tree || small >= 3 ? PlayerCar.TreeLayer : PlayerCar.RockLayer;
                g.GetComponent<MeshRenderer>().meshLodSelectionBias = 1;
                g.localScale = Vector3.one * k; float yaw = R(0, 360); g.rotation = Quaternion.Euler(tree ? 0 : R(-11, 11), yaw, tree ? 0 : R(-11, 11));
                bool wet = Track.Height(x, z) < Track.Sea + .4f; // nothing stands in the sea
                if (!wet && Track.Locate(x, z).d < 32)
                {
                    var e = mesh.bounds.size * k; var kind = tree ? Solids.Kind.Tree : e.y * .82f < .32f ? Solids.Kind.Bump : Solids.Kind.Rock;
                    items.Add(new Solids.Item { x = x, z = z, yaw = -yaw * Mathf.Deg2Rad, a = tree ? .26f : e.x * .42f, b = tree ? .26f : e.z * .42f, kind = kind });
                }
                g.position = Track.ToUnity(x, Track.Height(x, z) - (tree ? .08f : s * .16f) - mesh.bounds.min.y * k, z);
                if (wet) UnityEngine.Object.DestroyImmediate(g.gameObject);
            }
        }

        (Mesh, Material) Single(string file, bool twoSided)
        {
            if (singles.TryGetValue(file, out var made)) return made; // shared by all circuits
            var src = Load<GameObject>(Art + file + ".glb"); var parts = src.GetComponentsInChildren<MeshFilter>();
            var m = new Mesh { name = file, indexFormat = IndexFormat.UInt32 };
            m.CombineMeshes(parts.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix }).ToArray(), true, true);
            MeshUtility.Optimize(m); MeshLodUtility.GenerateMeshLods(m, -1);
            var mat = Convert(parts[0].GetComponent<MeshRenderer>().sharedMaterial, file);
            if (twoSided) mat.SetFloat("_Cull", 0);
            return singles[file] = (Save(m, file + ".asset"), mat);
        }
    }

    // ---- car

    static Material Convert(Material src, string name)
    {
        Color c = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : Color.white;
        float met = src.HasProperty("metallicFactor") ? src.GetFloat("metallicFactor") : 0, rough = src.HasProperty("roughnessFactor") ? src.GetFloat("roughnessFactor") : 1;
        Texture map = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : null, nor = src.HasProperty("normalTexture") ? src.GetTexture("normalTexture") : null;
        // Rough or metal maps are not carried over, so textured parts are treated as plain rough surfaces.
        if (map) { met = Mathf.Min(met, .2f); rough = Mathf.Max(rough, .8f); }
        return Lit(name, c, met, 1 - rough, map, nor);
    }

    // Soft dark patch under the car; the real-time shadow alone leaves it looking afloat.
    static void Blob(Transform root)
    {
        const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Blob", wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float u = Mathf.Abs((x + .5f) / n * 2 - 1), v = Mathf.Abs((y + .5f) / n * 2 - 1);
            t.SetPixel(x, y, new Color(0, 0, 0, .85f * (1 - Track.SStep(.45f, 1, u)) * (1 - Track.SStep(.6f, 1, v))));
        }
        t.Apply(); Save(t, "Blob.asset");
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { renderQueue = (int)RenderQueue.Transparent };
        m.SetTexture("_BaseMap", t); m.SetFloat("_Surface", 1); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); Save(m, "Blob.mat");
        var q = Add(root, "Blob", Resources.GetBuiltinResource<Mesh>("Quad.fbx"), m, false).transform;
        q.localPosition = new Vector3(0, .05f, .2f); q.localRotation = Quaternion.Euler(90, 0, 0); q.localScale = new Vector3(2.75f, 5.2f, 1);
    }

    // Name, paint, pace, nerve, slip: same rivals as the demo.
    static Race.Rival[] Rivals(CarView model)
    {
        var list = new (string name, string color, float pace, float nerve, float slip, string plate, string number)[]
        {
            ("Kestrel", "#e0a800", 1, .7f, .04f, "KSTRL 7", "7"), ("Nomad", "#1c62c4", .985f, .45f, .03f, "NMD 21", "21"), ("Sable", "#e4e2dc", .97f, .9f, .08f, "SBL 33", "33"),
            ("Ember", "#e0561a", .955f, .6f, .06f, "EMBR 54", "54"), ("Dune", "#1d7f49", .94f, .3f, .04f, "DUNE 88", "88")
        };
        return list.Select((r, i) =>
        {
            var v = UnityEngine.Object.Instantiate(model); v.name = r.name; var marks = v.GetComponent<CarMarks>(); marks.plate = r.plate; marks.number = r.number;
            ColorUtility.TryParseHtmlString(r.color, out var c); var paint = Lit("Rival " + r.name, c, .35f, .7f);
            foreach (var q in v.GetComponentsInChildren<MeshRenderer>())
            {
                // Parts nobody can make out on another car at speed.
                if (Regex.IsMatch(q.name, "^(Mechanical|Disc|Brake|Mirror|Flame|Kit Ember)$")) { UnityEngine.Object.DestroyImmediate(q.gameObject); continue; }
                if (q.name.StartsWith("Paint 1")) q.sharedMaterial = paint;
                else if (!q.name.StartsWith("Paint")) q.shadowCastingMode = ShadowCastingMode.Off;
                q.meshLodSelectionBias = RivalLodBias;
            }
            int s = Track.StartIndex + 6 + i * 5; float side = i % 2 == 0 ? 2.7f : -2.7f; // only for the editor view; Race sets the grid
            v.transform.SetPositionAndRotation(Track.ToUnity(Track.X[s] + Track.TZ[s] * side, Track.Y[s] + .015f, Track.Z[s] - Track.TX[s] * side), Quaternion.LookRotation(Track.ToUnity(Track.TX[s], 0, Track.TZ[s])));
            return new Race.Rival { name = r.name, view = v, color = c, pace = r.pace, nerve = r.nerve, slip = r.slip };
        }).ToArray();
    }
    const float RivalLodBias = 2;

    static CarView Car()
    {
        var src = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Art + "car.glb"));
        PrefabUtility.UnpackPrefabInstance(src, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var root = new GameObject("PlayerCar").transform; var body = new GameObject("Body").transform; body.SetParent(root, false);
        var car = root.gameObject.AddComponent<CarView>(); car.body = body; car.steerPivots = new Transform[4]; car.spinPivots = new Transform[4];
        var all = src.GetComponentsInChildren<Transform>(true); var mats = new Dictionary<string, Material>();
        string[] names = { "WheelFrontL", "WheelFrontR", "WheelRearL", "WheelRearR" }; var wheels = names.Select(n => all.First(t => t.name == n)).ToArray();
        var skip = new Regex("Interior|Wiper|^Engine|^License");
        Merge(src.GetComponentsInChildren<MeshFilter>().Where(f => !skip.IsMatch(f.name) && !wheels.Any(w => f.transform.IsChildOf(w))), body, "Body");
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i]; var steer = new GameObject(names[i]).transform; steer.SetParent(root, false); steer.position = w.position;
            var spin = new GameObject("Spin").transform; spin.SetParent(steer, false);
            // The model ships with its front wheels turned; straighten them so they spin about the axle.
            var ax = w.rotation * Vector3.right; w.rotation = Quaternion.AngleAxis(-Mathf.Atan2(-ax.z, ax.x) * Mathf.Rad2Deg, Vector3.up) * w.rotation;
            var parts = w.GetComponentsInChildren<MeshFilter>();
            Merge(parts.Where(f => !f.name.Contains("BrakePad")), spin, names[i]); Merge(parts.Where(f => f.name.Contains("BrakePad")), steer, names[i] + "Pad");
            car.steerPivots[i] = steer; car.spinPivots[i] = spin;
        }
        UnityEngine.Object.DestroyImmediate(src);
        Blob(root);
        return car;

        void Merge(IEnumerable<MeshFilter> filters, Transform parent, string label)
        {
            var by = new Dictionary<string, (Material mat, List<CombineInstance> list)>();
            foreach (var f in filters)
            {
                var ms = f.GetComponent<MeshRenderer>().sharedMaterials;
                for (int i = 0; i < f.sharedMesh.subMeshCount; i++)
                {
                    var key = ms[i].name;
                    if (!by.TryGetValue(key, out var e)) by[key] = e = (ms[i], new());
                    e.list.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = parent.worldToLocalMatrix * f.transform.localToWorldMatrix });
                }
            }
            foreach (var (key, e) in by)
            {
                var m = new Mesh { name = label + " " + key, indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(e.list.ToArray(), true, true);
                if (label == "Body" && !key.StartsWith("Mechanical")) shell.Add((key.StartsWith("Paint"), m.vertices, m.normals, m.triangles));
                MeshUtility.Optimize(m);
                MeshLodUtility.GenerateMeshLods(m, -1);
                Add(parent, key, Save(m, $"Car_{meshCount++}.asset"), Mat(key, e.mat), !Regex.IsMatch(key, "light|Glass|Mechanical"));
            }
        }

        Material Mat(string key, Material from)
        {
            if (mats.TryGetValue(key, out var m)) return m;
            if (key == "Glass") m = Lit("Car Glass", new Color(.02f, .024f, .028f), 0, .97f); // opaque: the cabin is left out
            else m = Convert(from, "Car " + key);
            // The paint's normal map is a metal-flake pattern meant for heavy tiling; without it the paint is clean.
            if (key.StartsWith("Paint")) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); m.SetFloat("_Metallic", .35f); }
            // Dull rubber: with reflections the tread mirrored the bright sky and looked like ash from behind.
            if (key is "Tireside" or "Tiretread")
            {
                m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", new Color(.05f, .05f, .05f)); m.SetFloat("_Smoothness", .1f);
                m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            // The inner metal around the wheels and under the bumper mirrored the sky too: pale patches beside the exhausts.
            if (key == "Mechanical")
            {
                m.SetColor("_BaseColor", new Color(.02f, .02f, .02f)); m.SetFloat("_Metallic", 0); m.SetFloat("_Smoothness", .1f);
                m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (key == "Brakelight") Glow(new Color(.7f, 0, 0)); if (key == "Headlight") Glow(new Color(.54f, .74f, 1));
            return mats[key] = m;
            void Glow(Color c) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission; }
        }
    }

    // ---- plates, race numbers and map

    // Body surfaces before simplification, in car space: (painted, positions, normals, triangles).
    static readonly List<(bool paint, Vector3[] pos, Vector3[] nor, int[] tri)> shell = new();

    static void Marks(CarView car)
    {
        var k = car.gameObject.AddComponent<CarMarks>(); LetterSheet(k);
        var pos = new List<Vector3>(); var nor = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
        Decal(new Vector3(3, .62f, .12f), Vector3.left, Vector3.up, .56f, .35f); Decal(new Vector3(-3, .62f, .12f), Vector3.right, Vector3.up, .56f, .35f); Decal(new Vector3(0, 4, 1.93f), Vector3.down, Vector3.back, .5f, .5f);
        var num = Simple("Race_Number", Color.white, null); num.SetFloat("_AlphaClip", 1); num.SetFloat("_Cutoff", .5f); num.EnableKeyword("_ALPHATEST_ON"); num.renderQueue = (int)RenderQueue.AlphaTest;
        k.numberRenderer = Finish("Number", num);
        float front = Mathf.Max(Hit(-.2f, .36f, -1), Mathf.Max(Hit(0, .36f, -1), Hit(.2f, .36f, -1))), rear = Mathf.Min(Hit(-.2f, .335f, 1), Mathf.Min(Hit(0, .335f, 1), Hit(.2f, .335f, 1)));
        Plate(new Vector3(0, .36f, front + .02f), Vector3.left); Plate(new Vector3(0, .335f, rear - .02f), Vector3.right);
        k.plateRenderer = Finish("Plate", Simple("Number_Plate", Color.white, null));
        Debug.Log($"Plates at front {front:F2}, rear {rear:F2}");

        float Hit(float x, float y, float dir) { Ray(new Vector3(x, y, -5 * dir), new Vector3(0, 0, dir), false, out var p); return p.z; }
        bool Ray(Vector3 o, Vector3 d, bool paintOnly, out Vector3 at)
        {
            float best = 1e9f;
            foreach (var s in shell) for (int i = 0; i < s.tri.Length; i += 3)
            {
                if (paintOnly && !s.paint) break;
                Vector3 a = s.pos[s.tri[i]], e1 = s.pos[s.tri[i + 1]] - a, e2 = s.pos[s.tri[i + 2]] - a, p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-12f) continue;
                var t = o - a; float u = Vector3.Dot(t, p) / det; var q = Vector3.Cross(t, e1); float v = Vector3.Dot(d, q) / det, w = Vector3.Dot(e2, q) / det;
                if (u >= -.002f && v >= -.002f && u + v <= 1.002f && w > 0 && w < best) best = w;
            }
            at = o + d * best; if (best > 1e8f) throw new Exception($"No car body at {o}"); return true;
        }
        // Cuts the paint inside a box out of the body, so the number follows its curves.
        void Decal(Vector3 from, Vector3 look, Vector3 up, float size, float depth)
        {
            Ray(from, look, true, out var c); var right = Vector3.Cross(up, look); int before = pos.Count;
            foreach (var s in shell.Where(q => q.paint)) for (int i = 0; i < s.tri.Length; i += 3)
            {
                Vector3 a = s.pos[s.tri[i]], b = s.pos[s.tri[i + 1]], d = s.pos[s.tri[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, d - a).normalized, look) > -.2f) continue;
                var poly = new List<(Vector3 p, Vector3 n)>(); for (int j = 0; j < 3; j++) { var q = s.pos[s.tri[i + j]] - c; poly.Add((new Vector3(Vector3.Dot(q, right), Vector3.Dot(q, up), Vector3.Dot(q, look)), s.nor[s.tri[i + j]])); }
                for (int side = 0; side < 6 && poly.Count > 0; side++)
                {
                    int ax = side / 2; float sg = side % 2 == 0 ? 1 : -1, lim = (ax == 2 ? depth : size) / 2; var cut = new List<(Vector3 p, Vector3 n)>();
                    for (int j = 0; j < poly.Count; j++)
                    {
                        var p = poly[j]; var n = poly[(j + 1) % poly.Count]; float f = lim - sg * p.p[ax], g = lim - sg * n.p[ax];
                        if (f >= 0) cut.Add(p);
                        if (f >= 0 != g >= 0) cut.Add((Vector3.Lerp(p.p, n.p, f / (f - g)), Vector3.Lerp(p.n, n.n, f / (f - g)).normalized));
                    }
                    poly = cut;
                }
                int first = pos.Count;
                foreach (var p in poly) { pos.Add(c + right * p.p.x + up * p.p.y + look * p.p.z + p.n * .008f); nor.Add(p.n); uv.Add(new Vector2(p.p.x / size + .5f, p.p.y / size + .5f)); }
                for (int j = 2; j < poly.Count; j++) { idx.Add(first); idx.Add(first + j - 1); idx.Add(first + j); }
            }
            if (pos.Count == before) throw new Exception("Race number found no paint");
        }
        void Plate(Vector3 c, Vector3 right)
        {
            int first = pos.Count; const int nx = 10, ny = 3;
            for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) { pos.Add(c + right * ((float)x / nx - .5f) * .52f + Vector3.up * ((float)y / ny - .5f) * .115f); nor.Add(Vector3.Cross(Vector3.up, right)); uv.Add(new Vector2((float)x / nx, (float)y / ny)); }
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int a = first + y * (nx + 1) + x, b = a + nx + 1; idx.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); }
        }
        Renderer Finish(string name, Material mat)
        {
            var m = new Mesh { name = name }; m.SetVertices(pos); m.SetNormals(nor); m.SetUVs(0, uv); m.SetTriangles(idx, 0); m.RecalculateBounds();
            pos.Clear(); nor.Clear(); uv.Clear(); idx.Clear();
            return Add(car.body, name, Save(m, "Car_" + name + ".asset"), mat, false).GetComponent<MeshRenderer>();
        }
    }

    // One cell per letter, drawn from Unity's built-in font.
    static void LetterSheet(CarMarks k)
    {
        const int size = 124; int n = CarMarks.Letters.Length, w = CarMarks.Columns * CarMarks.Cell, h = Mathf.CeilToInt(n / (float)CarMarks.Columns) * CarMarks.Cell;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); font.RequestCharactersInTexture(CarMarks.Letters, size, FontStyle.Bold);
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); var old = RenderTexture.active; RenderTexture.active = rt;
        GL.Clear(false, true, Color.black); GL.PushMatrix(); GL.LoadPixelMatrix(0, w, 0, h);
        var mat = new Material(Shader.Find("GUI/Text Shader")) { mainTexture = font.material.mainTexture, color = Color.white }; mat.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white);
        k.widths = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (!font.GetCharacterInfo(CarMarks.Letters[i], out var c, size, FontStyle.Bold)) throw new Exception("No letter " + CarMarks.Letters[i]);
            float x = i % CarMarks.Columns * CarMarks.Cell + CarMarks.PenX, y = i / CarMarks.Columns * CarMarks.Cell + CarMarks.PenY; k.widths[i] = c.advance; if (CarMarks.Letters[i] == 'H') k.capHeight = c.maxY;
            GL.TexCoord(c.uvBottomLeft); GL.Vertex3(x + c.minX, y + c.minY, 0); GL.TexCoord(c.uvTopLeft); GL.Vertex3(x + c.minX, y + c.maxY, 0);
            GL.TexCoord(c.uvTopRight); GL.Vertex3(x + c.maxX, y + c.maxY, 0); GL.TexCoord(c.uvBottomRight); GL.Vertex3(x + c.maxX, y + c.minY, 0);
        }
        GL.End(); GL.PopMatrix();
        var read = new Texture2D(w, h, TextureFormat.RGBA32, false, true); read.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
        var px = read.GetPixels32(); if (px.Count(p => p.r > 128) < 5000) throw new Exception("Letter sheet is empty");
        var t = new Texture2D(w, h, TextureFormat.Alpha8, false) { name = "Letters" }; t.SetPixelData(px.Select(p => p.r).ToArray(), 0); t.Apply(); k.sheet = Save(t, "Letters.asset");
    }

    static Texture2D CircuitMap()
    {
        const int n = 256; var near = new float[n * n]; for (int i = 0; i < near.Length; i++) near[i] = 99;
        for (int i = 0; i < Track.N; i++)
        {
            var p = Hud.MapPoint(Track.X[i], Track.Z[i]) * n; if (p.x < 8 || p.y < 8 || p.x > n - 8 || p.y > n - 8) throw new Exception("Circuit does not fit the map");
            for (int y = (int)p.y - 7; y <= p.y + 7; y++) for (int x = (int)p.x - 7; x <= p.x + 7; x++) { int q = y * n + x; near[q] = Mathf.Min(near[q], Vector2.Distance(p, new Vector2(x + .5f, y + .5f))); }
        }
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Circuit", wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(near.Select(d => { float line = Mathf.Clamp01(3 - d), rim = Mathf.Clamp01(6 - d) * .6f; return new Color(line, line, line, Mathf.Max(line, rim)); }).ToArray()); t.Apply(); return Save(t, "Circuit.asset");
    }

    static Sprite Dot()
    {
        const int n = 32; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Dot" };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(15.5f - new Vector2(x - 15.5f, y - 15.5f).magnitude)));
        t.Apply(); Save(t, "Dot.asset"); return Save(Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f)), "DotSprite.asset");
    }

    // The privacy policy says that the game sends nothing, so keep Unity's hardware statistics off.
    [MenuItem("Game/Turn off Unity statistics")]
    public static void NoAnalytics()
    {
        var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        so.FindProperty("submitAnalytics").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
    }

    // ---- Android build

    [MenuItem("Game/Build Android APK")]
    public static void BuildApk()
    {
        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, locationPathName = "Builds/CarRacing.apk", options = BuildOptions.None });
        Debug.Log($"APK build: {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB, {report.summary.totalTime}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("APK build failed");
    }

    /// The file for Google Play. It comes out with Unity's test signature; sign it with the upload key before uploading.
    [MenuItem("Game/Build Play Store bundle")]
    public static void BuildBundle()
    {
        Directory.CreateDirectory("Builds"); EditorUserBuildSettings.buildAppBundle = true;
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, locationPathName = "Builds/DustToCoast.aab", options = BuildOptions.None });
            Debug.Log($"Bundle build: {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalTime}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new Exception("Bundle build failed");
        }
        finally { EditorUserBuildSettings.buildAppBundle = false; }
    }
}
