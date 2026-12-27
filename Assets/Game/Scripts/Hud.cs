using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// Start menu, race display, circuit map, on-screen controls and a frame-rate readout, built in
/// code. (Unity's older OnGUI cost 5 ms a frame on a Galaxy M21.) Logs a PERF line every 5
/// seconds, readable with: adb logcat -s Unity | grep PERF
public class Hud : MonoBehaviour
{
    public PlayerCar car;
    public Race race;
    public int targetFps = 30;
    public TextAsset creditsText;
    public Texture2D[] mapTextures, pictures; public float[] lengths; // one for each circuit; lengths in metres
    public Sprite dot;

    /// Position on the map, 0-1 from the bottom left. North (+z) is up.
    public static Vector2 MapPoint(float simX, float simZ) => new(.5f - simX * Track.MapScale, .5f + simZ * Track.MapScale);

    const float Window = 5;
    static readonly Color Dark = new(0, 0, 0, .45f), Picked = new(.77f, .13f, .17f, .95f), Go = new(.1f, .52f, .26f, 1);
    readonly float[] frames = new float[2048];
    readonly StringBuilder sb = new();
    readonly List<Action> refresh = new();
    readonly List<(Race.Entry entry, RectTransform at)> dots = new();
    int count; float elapsed, quickUntil, nextText, nextMap, nextDrive;
    Font font; Transform play, map;
    Text place, speed, perf, big, list, auto, sound, message, health, brakePad, brakeHalf, hint; Texture2D loud, quiet; RawImage speaker; GameObject viewButton; GameObject buttonPads, tiltPads, tune, gear; bool tuning; RectTransform wheel; Image bar, strip, gasPad, gasHalf, bendLeft, bendRight, wayBack; RawImage wayIcon; Texture2D turnIcon, uturnIcon; Outline speedEdge;
    RectTransform preview; RawImage photo, photoMap; Text title; GameObject menu, finish, credits, resume, leave; UnityEngine.InputSystem.InputAction backKey;

    void Awake()
    {
        Application.targetFrameRate = targetFps;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        gameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1560, 720); scaler.matchWidthOrHeight = 1;
        gameObject.AddComponent<GraphicRaycaster>();
        play = Group("Play");
        place = Label(play, new Rect(.174f, .87f, .176f, .11f), 42); place.alignment = TextAnchor.MiddleLeft; speed = Label(play, new Rect(.35f, .87f, .3f, .11f), 42); speedEdge = speed.gameObject.AddComponent<Outline>(); speedEdge.effectDistance = new Vector2(2, -2); speedEdge.enabled = false;
        perf = Label(play, new Rect(.174f, .8f, .176f, .07f), 24); perf.alignment = TextAnchor.MiddleLeft; big = Label(play, new Rect(.3f, .52f, .4f, .25f), 140);
        Button(play, new Rect(.7f, .88f, .09f, .1f), race.OpenMenu).text = "Menu"; Button(play, new Rect(.8f, .88f, .09f, .1f), race.ResetPlayer).text = "Reset";
        loud = Icon((x, y) => Speaker(x, y, true)); quiet = Icon((x, y) => Speaker(x, y, false));
        speaker = IconButton(play, new Rect(.112f, .88f, .042f, .1f), "Speaker", () => { race.sound.Muted = !race.sound.Muted; nextText = 0; });
        // Between the view from behind and the driver's view.
        var eye = IconButton(play, new Rect(.045f, .88f, .042f, .1f), "Camera", () => car.Inside = !car.Inside); eye.texture = Icon(Camera); viewButton = eye.transform.parent.gameObject;
        auto = Button(play, new Rect(.9f, .88f, .09f, .1f), car.ToggleAuto);
        buttonPads = Group("Buttons").gameObject; buttonPads.transform.SetParent(play, false); tiltPads = Group("Tilt").gameObject; tiltPads.transform.SetParent(play, false);
        Pad(buttonPads, DriveInput.Left, "<"); Pad(buttonPads, DriveInput.Right, ">"); brakePad = Pad(buttonPads, DriveInput.Brake, "Brake"); gasPad = Pad(buttonPads, DriveInput.Gas, "Gas").transform.parent.GetComponent<Image>();
        // With tilt each pedal is half the screen; the boxes only show which is which.
        brakeHalf = Pad(tiltPads, new Rect(0, 0, .2f, .6f), "Brake"); gasHalf = Pad(tiltPads, new Rect(.8f, 0, .2f, .6f), "Gas").transform.parent.GetComponent<Image>(); MakeWheel();
        hint = Label(play, new Rect(.2f, .4f, .6f, .1f), 32); hint.text = "Hold the phone straight, then turn it like a steering wheel\nLeft side: brake     Right side: gas"; hint.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
        message = Label(play, new Rect(.3f, .66f, .4f, .12f), 52);
        // Which way the next bend goes, on that side of the road. Far bends are hard to see on a phone.
        bendLeft = Bend("Bend left", .32f, 1); bendRight = Bend("Bend right", .62f, -1);
        Image Bend(string name, float x, int side)
        {
            var b = Box(play, new Rect(x, .555f, .06f, .11f), new Color(0, 0, 0, .5f)); b.name = name; b.raycastTarget = false; var i = new GameObject("Arrow").AddComponent<RawImage>(); i.texture = Icon(Arrow); i.raycastTarget = false;
            Fit(i.rectTransform, b.transform, new Rect(.5f, .5f, 0, 0)); i.rectTransform.sizeDelta = new Vector2(68, 68); i.rectTransform.localScale = new Vector3(side, 1, 1); return b;
        }
        // Facing away from the road: which way to turn to get back to it.
        wayBack = Box(play, new Rect(0, 0, .08f, .16f), Orange); wayBack.name = "Way back"; wayBack.raycastTarget = false; turnIcon = Icon(TurnSign); uturnIcon = Icon(UTurnSign);
        wayIcon = new GameObject("Sign").AddComponent<RawImage>(); wayIcon.color = Color.black; wayIcon.raycastTarget = false; Fit(wayIcon.rectTransform, wayBack.transform, new Rect(.5f, .5f, 0, 0)); wayIcon.rectTransform.sizeDelta = new Vector2(100, 100); wayBack.gameObject.SetActive(false);
        var back = Box(play, new Rect(.35f, .845f, .3f, .025f), Dark); back.raycastTarget = false;
        bar = Box(back.transform, new Rect(0, 0, 1, 1), Color.green); bar.raycastTarget = false;
        health = Label(play, new Rect(.35f, .8f, .3f, .04f), 20);
        MakeFinish(); MakeMenu(); ShowCircuit();
        credits = Box(transform, new Rect(.1f, .08f, .8f, .84f), new Color(0, 0, 0, .95f)).gameObject;
        var c = Label(credits.transform, new Rect(.04f, .18f, .92f, .8f), 22); c.horizontalOverflow = HorizontalWrapMode.Wrap; c.text = creditsText ? creditsText.text : "";
        Button(credits.transform, new Rect(.4f, .04f, .2f, .12f), () => credits.SetActive(false)).text = "Close";
        credits.SetActive(false);
        // Covers the whole screen, so that nothing behind the question can be pressed.
        leave = Box(transform, new Rect(0, 0, 1, 1), new Color(0, 0, 0, .7f)).gameObject; var ask = Box(leave.transform, new Rect(.32f, .3f, .36f, .4f), new Color(.08f, .08f, .09f, 1)).transform;
        Label(ask, new Rect(.05f, .5f, .9f, .42f), 38).text = "Exit the game?";
        var yes = Button(ask, new Rect(.06f, .1f, .42f, .3f), Exit); yes.text = "Exit"; yes.fontSize = 30; yes.transform.parent.GetComponent<Image>().color = Picked;
        var no = Button(ask, new Rect(.52f, .1f, .42f, .3f), () => leave.SetActive(false)); no.text = "Stay"; no.fontSize = 30; no.transform.parent.GetComponent<Image>().color = Go;
        leave.SetActive(false);
        // An action, because asking for the key once a frame misses a quick press.
        backKey = new UnityEngine.InputSystem.InputAction("Back", binding: "<Keyboard>/escape"); backKey.performed += _ => Back(); backKey.Enable();

        Text Pad(GameObject on, Rect r, string text)
        {
            var b = Box(on.transform, new Rect(r.x + .01f, .04f, r.width - .02f, .26f), new Color(0, 0, 0, .3f)); b.raycastTarget = false;
            var t = Label(b.transform, new Rect(0, 0, 1, 1), 34); t.text = text; return t;
        }
    }

    // How far the player steers with tilt. On its own canvas, like the map, because it moves all the time.
    void MakeWheel()
    {
        var g = new GameObject("Steering", typeof(RectTransform), typeof(Canvas)); Fit((RectTransform)g.transform, tiltPads.transform, new Rect(.38f, .05f, .24f, .022f));
        Box(g.transform, new Rect(0, 0, 1, 1), Dark).raycastTarget = false; Box(g.transform, new Rect(.497f, -.4f, .006f, 1.8f), new Color(1, 1, 1, .5f)).raycastTarget = false;
        var k = Box(g.transform, new Rect(.5f, .5f, 0, 0), Color.white); k.raycastTarget = false; wheel = k.rectTransform; wheel.sizeDelta = new Vector2(12, 26);
    }

    // The map and the lettering over the start line belong to one circuit.
    int shown = -1; readonly List<GameObject> banner = new();
    void ShowCircuit()
    {
        if (shown == Track.Current) return;
        shown = Track.Current;
        if (map) { map.gameObject.SetActive(false); Destroy(map.gameObject); }
        foreach (var b in banner) Destroy(b);
        banner.Clear(); dots.Clear(); MakeMap(); map.SetSiblingIndex(finish.transform.GetSiblingIndex()); MakeBanner();
    }

    // The map has its own canvas, so moving dots do not rebuild the rest of the display.
    void MakeMap()
    {
        var g = new GameObject("Map", typeof(RectTransform), typeof(Canvas)); map = g.transform;
        var t = (RectTransform)map; t.SetParent(play, false); t.anchorMin = t.anchorMax = new Vector2(1, 1); t.pivot = new Vector2(1, 1); t.anchoredPosition = new Vector2(-14, -96); t.sizeDelta = new Vector2(205, 205);
        var i = new GameObject("Circuit").AddComponent<RawImage>(); i.texture = mapTextures[Track.Current]; i.raycastTarget = false; Fit(i.rectTransform, map, new Rect(0, 0, 1, 1));
        // Start and finish: a chequered bar across the circuit, with its name inside the loop.
        int q = Track.StartIndex; var at = MapPoint(Track.X[q], Track.Z[q]); var along = new Vector2(-Track.TX[q], Track.TZ[q]).normalized;
        var bar = new GameObject("StartFinish").AddComponent<Image>(); bar.color = Color.black; bar.raycastTarget = false; var b = bar.rectTransform; b.SetParent(map, false);
        b.anchorMin = b.anchorMax = at; b.sizeDelta = new Vector2(26, 10); b.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, along));
        for (int k = 0; k < 6; k++) for (int j = 0; j < 2; j++) if ((k + j) % 2 == 0)
        {
            var c = new GameObject("Check").AddComponent<Image>(); c.raycastTarget = false; c.rectTransform.SetParent(b, false);
            c.rectTransform.sizeDelta = new Vector2(4, 4); c.rectTransform.anchoredPosition = new Vector2((k - 2.5f) * 4, (j - .5f) * 4);
        }
        var across = new Vector2(along.y, -along.x); if (Vector2.Dot(across, new Vector2(.5f, .5f) - at) < 0) across = -across;
        var name = Label(map, new Rect(0, 0, 1, 1), 15); name.text = "Start / Finish"; name.rectTransform.anchorMin = name.rectTransform.anchorMax = at;
        name.rectTransform.sizeDelta = new Vector2(100, 20); name.rectTransform.anchoredPosition = across * 20 + new Vector2(Mathf.Sign(across.x) * 46 * Mathf.Abs(across.x), 0);
        name.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .8f);
    }

    // Lettering on both faces of the banner over the start line.
    void MakeBanner()
    {
        int q = Track.StartIndex; var at = Track.ToUnity(Track.X[q], Track.Y[q] + 5.7f, Track.Z[q]); var ahead = Track.ToUnity(Track.TX[q], 0, Track.TZ[q]).normalized;
        foreach (var look in new[] { ahead, -ahead })
        {
            var g = new GameObject("Banner text", typeof(RectTransform), typeof(Canvas)); banner.Add(g); g.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var t = (RectTransform)g.transform; t.sizeDelta = new Vector2(1600, 120); t.localScale = Vector3.one * .01f;
            t.SetPositionAndRotation(at - look * .2f, Quaternion.LookRotation(look)); // text reads correctly from behind its forward axis
            var text = Label(t, new Rect(0, 0, 1, 1), 90); text.text = "START  /  FINISH"; text.fontStyle = FontStyle.Bold;
        }
    }

    void MakeDots()
    {
        foreach (var e in race.All)
        {
            float size = e.Me ? 20 : 14; var rim = Dot(map, size, e.Me ? Color.white : Color.black); Dot(rim, size - 5, e.color); dots.Add((e, rim));
        }
        RectTransform Dot(Transform parent, float size, Color c)
        {
            var i = new GameObject("Dot").AddComponent<Image>(); i.sprite = dot; i.color = c; i.raycastTarget = false;
            i.rectTransform.SetParent(parent, false); i.rectTransform.sizeDelta = new Vector2(size, size); return i.rectTransform;
        }
    }

    void MakeFinish()
    {
        finish = Box(play, new Rect(.3f, .2f, .4f, .6f), new Color(0, 0, 0, .75f)).gameObject;
        list = Label(finish.transform, new Rect(.05f, .24f, .9f, .74f), 34);
        Button(finish.transform, new Rect(.06f, .04f, .42f, .16f), race.Begin).text = "Race again"; Button(finish.transform, new Rect(.52f, .04f, .42f, .16f), race.OpenMenu).text = "Menu";
        finish.SetActive(false);
    }

    // The circuit picked in the menu, above the car: a picture, its map, name and length. The race itself changes only when it starts.
    void MakePreview()
    {
        preview = new GameObject("Preview").AddComponent<RectTransform>(); Fit(preview, transform, new Rect(.62f, .64f, .365f, .33f));
        Box(preview, new Rect(0, 0, 1, 1), new Color(1, 1, 1, .85f)).raycastTarget = false;
        var frame = new GameObject("Frame").AddComponent<RectTransform>(); Fit(frame, preview, new Rect(0, 0, 1, 1)); frame.offsetMin = new Vector2(3, 3); frame.offsetMax = new Vector2(-3, -3);
        photo = new GameObject("Photo").AddComponent<RawImage>(); photo.raycastTarget = false; Fit(photo.rectTransform, frame, new Rect(0, 0, 1, 1));
        Box(frame, new Rect(0, 0, 1, .2f), new Color(0, 0, 0, .7f)).raycastTarget = false;
        title = Label(frame, new Rect(.03f, 0, .94f, .2f), 24); title.alignment = TextAnchor.MiddleLeft; title.supportRichText = true;
        var shade = Box(frame, new Rect(0, 0, 1, 1), new Color(0, 0, 0, .4f)); shade.raycastTarget = false; var k = shade.rectTransform; k.anchorMin = k.anchorMax = k.pivot = Vector2.one; k.anchoredPosition = new Vector2(-6, -6); k.sizeDelta = new Vector2(120, 120);
        photoMap = new GameObject("Shape").AddComponent<RawImage>(); photoMap.raycastTarget = false; var s = photoMap.rectTransform; s.SetParent(frame, false);
        s.anchorMin = s.anchorMax = s.pivot = Vector2.one; s.anchoredPosition = new Vector2(-6, -6); s.sizeDelta = new Vector2(120, 120);
        refresh.Add(() =>
        {
            int c = race.Circuit; photo.texture = pictures[c]; photoMap.texture = mapTextures[c];
            title.text = $"<b>{Track.Name(c)}</b>   {lengths[c] / 1000:0.0} km   {Track.About(c)}";
        });
    }

    // Fill the frame without stretching, on any shape of screen. Its size is not known yet when the menu is made.
    void CropPhoto()
    {
        var r = photo.rectTransform.rect; if (!photo.texture || r.height < 1) return;
        float shape = r.width / r.height * photo.texture.height / photo.texture.width, w = Mathf.Min(1, shape), h = Mathf.Min(1, 1 / shape); var uv = new Rect((1 - w) / 2, (1 - h) / 2, w, h);
        if (photo.uvRect != uv) photo.uvRect = uv;
    }

    // Tilt settings, beside the menu while tilt is picked. A gear opens and closes them.
    void MakeTune()
    {
        tune = Box(transform, new Rect(.62f, .125f, .365f, .495f), new Color(0, 0, 0, .82f)).gameObject; var m = tune.transform;
        var head = Label(m, new Rect(.04f, .8f, .5f, .18f), 28); head.alignment = TextAnchor.MiddleLeft; head.text = "Tilt settings";
        Button(m, new Rect(.52f, .81f, .28f, .16f), () => { DriveInput.Normal(); Refresh(); }).text = "Normal";
        Line(.55f, "Turn for full steering", 2, () => DriveInput.Full, v => DriveInput.Full = v, "°");
        Line(.3f, "Calm in the middle", 1, () => DriveInput.Middle, v => DriveInput.Middle = v, "");
        Line(.05f, "Calm at high speed", 1, () => DriveInput.Fast, v => DriveInput.Fast = v, "");
        var icon = IconButton(transform, new Rect(.93f, .525f, .042f, .085f), "Tilt gear", () => tuning = !tuning); icon.texture = Icon(Gear); gear = icon.transform.parent.gameObject;
        void Line(float y, string name, int step, Func<int> get, Action<int> set, string unit)
        {
            var t = Label(m, new Rect(.04f, y, .46f, .2f), 24); t.alignment = TextAnchor.MiddleLeft; t.text = name;
            Knob(.52f, "-", -step); Knob(.82f, "+", step); var now = Label(m, new Rect(.66f, y, .16f, .2f), 30); refresh.Add(() => now.text = get() + unit);
            void Knob(float x, string sign, int by) { var b = Button(m, new Rect(x, y, .14f, .2f), () => { set(get() + by); Refresh(); }); b.text = sign; b.fontSize = 36; b.transform.parent.GetComponent<Image>().color = new Color(1, 1, 1, .2f); }
        }
    }

    // White icons, drawn here because fonts differ from phone to phone. ink: how far a point is inside the drawing, in pixels from the middle.
    static Texture2D Icon(Func<float, float, float> ink)
    {
        const int Size = 96; var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var c = new Color32[Size * Size];
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) c[y * Size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(.5f + ink(x - (Size - 1) / 2f, y - (Size - 1) / 2f))));
        t.SetPixels32(c); t.Apply(true, true); return t;
    }
    static float Gear(float x, float y)
    {
        float r = Mathf.Sqrt(x * x + y * y), tooth = Mathf.Clamp01(.5f + 2.2f * Mathf.Cos(8 * Mathf.Atan2(y, x)));
        return Mathf.Min(Mathf.Lerp(33, 45, tooth) - r, r - 14);
    }
    static float Speaker(float x, float y, bool on)
    {
        float ay = Mathf.Abs(y), box = Mathf.Min(x + 42, Mathf.Min(2 - x, Mathf.Max(12, 12 + (x + 24) * .85f) - ay)); if (x < 6 && box > -1) return box;
        if (!on) return Mathf.Min(3.5f - Mathf.Abs(Mathf.Abs(x - 26) - ay) * .7f, 15 - ay);
        float r = Mathf.Sqrt(x * x + y * y); return Mathf.Min(3.2f - Mathf.Min(Mathf.Abs(r - 19), Mathf.Abs(r - 36)), (x - ay) * .7f);
    }
    static void PlaceArrow(Image box, float x, float y, float w = .06f, float h = .11f)
    {
        var r = box.rectTransform; var at = new Vector2(x, y); if (r.anchorMin == at) return; r.anchorMin = at; r.anchorMax = at + new Vector2(w, h);
    }
    // Points to the left.
    static float Arrow(float x, float y) { float ay = Mathf.Abs(y); return Mathf.Max(Mathf.Min((x + 42 - ay) * .7f, 2 - x), Mathf.Min(11 - ay, Mathf.Min(x + 5, 40 - x))); }
    // Up, and in a curve to the left.
    static float TurnSign(float x, float y)
    {
        float r = Mathf.Sqrt(x * x + (y + 14) * (y + 14)), up = Mathf.Min(8 - Mathf.Abs(x - 24), Mathf.Min(-13 - y, y + 40)), curve = Mathf.Min(8 - Mathf.Abs(r - 24), Mathf.Min(x + 1, y + 15));
        float across = Mathf.Min(8 - Mathf.Abs(y - 10), Mathf.Min(1 - x, x + 16)), head = Mathf.Min((x + 40 - Mathf.Abs(y - 10)) * .7f, -14 - x);
        return Mathf.Max(Mathf.Max(up, curve), Mathf.Max(across, head));
    }
    // Up, round to the left and back down.
    static float UTurnSign(float x, float y)
    {
        float r = Mathf.Sqrt(x * x + (y - 8) * (y - 8)), curve = Mathf.Min(8 - Mathf.Abs(r - 21), y - 7), up = Mathf.Min(8 - Mathf.Abs(x - 21), Mathf.Min(9 - y, y + 38));
        float down = Mathf.Min(8 - Mathf.Abs(x + 21), Mathf.Min(9 - y, y + 14)), head = Mathf.Min((y + 38 - Mathf.Abs(x + 21)) * .7f, -13 - y);
        return Mathf.Max(Mathf.Max(curve, up), Mathf.Max(down, head));
    }
    static float Camera(float x, float y)
    {
        float ax = Mathf.Abs(x), r = Mathf.Sqrt(x * x + y * y), body = Mathf.Max(Mathf.Min(40 - ax, Mathf.Min(22 - y, y + 28)), Mathf.Min(16 - ax, Mathf.Min(32 - y, y))), glass = Mathf.Min(17 - r, r - 10);
        return Mathf.Max(Mathf.Min(body, r - 17), Mathf.Max(glass - 0, 6 - r));
    }
    RawImage IconButton(Transform parent, Rect r, string name, UnityAction click)
    {
        var b = Box(parent, r, Dark); b.gameObject.AddComponent<Button>().onClick.AddListener(click); var i = new GameObject(name).AddComponent<RawImage>(); i.raycastTarget = false;
        Fit(i.rectTransform, b.transform, new Rect(.5f, .5f, 0, 0)); i.rectTransform.sizeDelta = new Vector2(44, 44); return i;
    }

    void MakeMenu()
    {
        MakeTune();
        MakePreview();
        strip = Box(transform, new Rect(.62f, .03f, .365f, .075f), new Color(0, 0, 0, .7f)); strip.raycastTarget = false;
        var about = Label(strip.transform, new Rect(.03f, 0, .94f, 1), 22); about.supportRichText = true; refresh.Add(() => { var v = car.vehicles[race.Vehicle]; about.text = $"<b>{v.title}</b>   {v.about}"; });
        menu = Box(transform, new Rect(.02f, .03f, .58f, .94f), new Color(0, 0, 0, .82f)).gameObject; var m = menu.transform;
        const float High = .072f; static float Y(int row) => .825f - row * .0804f; Label(m, new Rect(.04f, .9f, .92f, .1f), 42).text = "Dust to Coast Racing";
        Row(Y(0), "Track", Enumerable.Range(0, Track.Count).Select(Track.Name).ToArray(), () => race.Circuit, v => race.Circuit = v);
        Row(Y(1), "Vehicle", car.vehicles.Select(v => v.title).ToArray(), () => race.Vehicle, v => race.Vehicle = v);
        Row(Y(2), "Rivals", Race.LevelNames, () => race.Level, v => race.Level = v);
        Row(Y(3), "Laps", new[] { "1", "3", "5" }, () => race.Laps / 2, v => race.Laps = v * 2 + 1);
        Row(Y(4), "Damage", new[] { "Off", "Respawn", "Knockout" }, () => (int)race.Damage, v => race.Damage = (Race.DamageMode)v);
        Row(Y(5), "Steering", DriveInput.SteeringNames, () => DriveInput.Steering, v => DriveInput.Steering = v);
        Name(Y(6), "Driving help"); // two switches; each press goes to the next choice
        Switch(.32f, "Steering", new[] { "off", "on" }, () => car.HelpOn ? 1 : 0, v => car.HelpOn = v == 1); Switch(.64f, "Braking", new[] { "off", "light", "full" }, () => car.BrakeLevel, v => car.BrakeLevel = v);
        Name(Y(7), "Number plate"); Field(new Rect(.32f, Y(7), .3f, High), 8, race.PlayerPlate, s => { race.PlayerPlate = CarMarks.CleanPlate(s); return race.PlayerPlate; });
        var n = Label(m, new Rect(.63f, Y(7), .2f, High), 24); n.text = "Race no."; Field(new Rect(.83f, Y(7), .13f, High), 2, race.PlayerNumber, s => { race.PlayerNumber = CarMarks.CleanNumber(s); return race.PlayerNumber; });
        var go = Button(m, new Rect(.04f, .125f, .6f, .125f), race.Begin); go.text = "Start race"; go.fontSize = 36; go.transform.parent.GetComponent<Image>().color = Go;
        resume = Button(m, new Rect(.66f, .125f, .3f, .125f), race.CloseMenu).transform.parent.gameObject; var res = resume.GetComponentInChildren<Text>(); res.supportRichText = true; refresh.Add(() => res.text = race.Changed ? "Resume\n<size=17>Changes: from the next race</size>" : "Resume");
        sound = Button(m, new Rect(.04f, .025f, .3f, .09f), () => race.sound.Muted = !race.sound.Muted);
        Button(m, new Rect(.36f, .025f, .28f, .09f), () => credits.SetActive(true)).text = "Credits";
        Button(m, new Rect(.66f, .025f, .3f, .09f), () => leave.SetActive(true)).text = "Exit";

        void Name(float y, string text) { var t = Label(m, new Rect(.04f, y, .27f, High), 26); t.alignment = TextAnchor.MiddleLeft; t.text = text; }
        void Switch(float x, string name, string[] items, Func<int> get, Action<int> set)
        {
            var t = Button(m, new Rect(x, Y(6), .31f, High), () => { set((get() + 1) % items.Length); Refresh(); }); var box = t.transform.parent.GetComponent<Image>();
            refresh.Add(() => { int at = get(); t.text = name + ": " + items[at]; box.color = at > 0 ? Picked : new Color(1, 1, 1, .14f); });
        }
        void Row(float y, string name, string[] items, Func<int> get, Action<int> set)
        {
            Name(y, name); float w = .64f / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                int k = i; var t = Button(m, new Rect(.32f + i * w, y, w - .01f, High), () => { set(k); Refresh(); }); t.text = items[i];
                var box = t.transform.parent.GetComponent<Image>(); refresh.Add(() => box.color = get() == k ? Picked : new Color(1, 1, 1, .14f));
            }
        }
        void Field(Rect r, int max, string text, Func<string, string> set)
        {
            var b = Box(m, r, new Color(.95f, .94f, .92f)); var t = Label(b.transform, new Rect(.04f, 0, .92f, 1), 28); t.color = Color.black; t.supportRichText = false;
            var f = b.gameObject.AddComponent<InputField>(); f.textComponent = t; f.characterLimit = max; f.text = text;
            f.onValueChanged.AddListener(s => { var clean = set(s); if (clean != s) f.SetTextWithoutNotify(clean); });
        }
    }

    void Start() => Refresh();
    void Refresh() { foreach (var r in refresh) r(); }

    Transform Group(string name) { var t = new GameObject(name).AddComponent<RectTransform>(); Fit(t, transform, new Rect(0, 0, 1, 1)); return t; }

    // Rects are fractions of the parent, from the bottom left.
    static void Fit(RectTransform t, Transform parent, Rect r)
    {
        t.SetParent(parent, false); t.anchorMin = r.min; t.anchorMax = r.max; t.offsetMin = t.offsetMax = Vector2.zero;
    }
    static Image Box(Transform parent, Rect r, Color c)
    {
        var i = new GameObject("Box").AddComponent<Image>(); i.color = c; Fit(i.rectTransform, parent, r); return i;
    }
    Text Label(Transform parent, Rect r, int size)
    {
        var t = new GameObject("Text").AddComponent<Text>(); Fit(t.rectTransform, parent, r);
        t.font = font; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
    Text Button(Transform parent, Rect r, UnityAction click)
    {
        var i = Box(parent, r, Dark); i.gameObject.AddComponent<Button>().onClick.AddListener(click);
        return Label(i.transform, new Rect(0, 0, 1, 1), 24);
    }

    static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

    static void Exit()
    {
        PlayerPrefs.Save();
#if UNITY_ANDROID && !UNITY_EDITOR
        // Take the game out of the recent apps too. Its picture there would show the question about leaving, as if the game were stuck.
        try
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var manager = activity.Call<AndroidJavaObject>("getSystemService", "activity"); using var tasks = manager.Call<AndroidJavaObject>("getAppTasks");
            for (int i = tasks.Call<int>("size") - 1; i >= 0; i--) { using var task = tasks.Call<AndroidJavaObject>("get", i); task.Call("finishAndRemoveTask"); }
        }
        catch (Exception e) { Debug.LogWarning("Recent apps: " + e.Message); }
#endif
        Application.Quit();
    }

    void OnDestroy() { backKey?.Dispose(); UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = 1; }

    /// The phone's Back button (Escape on a keyboard): from a race to the menu, which pauses it; in the menu it asks whether to exit.
    void Back()
    {
        if (leave.activeSelf) leave.SetActive(false);
        else if (credits.activeSelf) credits.SetActive(false);
        else if (!race.MenuOpen) race.OpenMenu();
        else leave.SetActive(true);
    }

    static readonly Color Warn = new Color(1, .25f, .2f), Orange = new Color(1, .62f, .05f, .9f);

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime; ShowCircuit();
        // The menu stands still: draw it less often, so that the phone stays cooler. A touch brings back the full rate for a moment.
        if (!race.MenuOpen || UnityEngine.InputSystem.Pointer.current is { press: { isPressed: true } } || UnityEngine.InputSystem.Keyboard.current is { anyKey: { isPressed: true } }) quickUntil = Time.unscaledTime + 1;
        int every = Time.unscaledTime < quickUntil ? 1 : 3; if (UnityEngine.Rendering.OnDemandRendering.renderFrameInterval != every) UnityEngine.Rendering.OnDemandRendering.renderFrameInterval = every;
        if (Time.unscaledTime >= nextDrive && !race.MenuOpen && race.State == Race.Phase.Run)
        {
            // Once a second: what the player is doing and where. lat = metres from the middle of the road, + is left.
            nextDrive = Time.unscaledTime + 1; var c = car.Sim; var b = DriveInput.Read();
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "DRIVE t={0:F0} s={1:F0} lat={2:F1} kmh={3:F0} gas={4:F1} brake={5:F1} steer={6:F1} sand={7} hp={8:F0} turned={9:F1} set={10}/{11}/{12} aid={13}/{14}/{15} inside={16} road={17:F0} way={18}", race.Clock, c.loc.s, c.loc.lat, c.vx * 3.6f, b.gas, b.brake, b.steer, c.dirt ? 1 : 0, c.hp, DriveInput.Turned, DriveInput.Full, DriveInput.Middle, DriveInput.Fast, car.HelpOn ? 1 : 0, car.BrakeLevel, car.Braked ? 1 : 0, car.Inside ? 1 : 0, PlayerCar.RoadAt(c), car.WayBack); // road = degrees to the road, + is left
        }
        if (count < frames.Length) frames[count++] = dt;
        elapsed += dt;
        if (race.MenuOpen && !menu.activeSelf) Refresh();
        Show(menu, race.MenuOpen); Show(preview.gameObject, race.MenuOpen); Show(strip.gameObject, race.MenuOpen); if (race.MenuOpen) CropPhoto(); Show(play.gameObject, !race.MenuOpen); Show(resume, race.CanResume);
        bool counting = race.State == Race.Phase.Count, over = race.State == Race.Phase.Finished;
        big.text = counting ? race.Countdown > 3 ? "Ready" : Mathf.CeilToInt(race.Countdown).ToString() : race.Clock < 1 ? "GO" : "";
        bool tilt = DriveInput.Tilting; if (!race.MenuOpen) tuning = false; Show(gear, tilt && race.MenuOpen); Show(tune, tilt && race.MenuOpen && tuning); Show(buttonPads, !tilt); Show(tiltPads, tilt); bool seat = car.Inside; Show(viewButton, car.view.inside); Show(hint.gameObject, tilt && counting && PlayerPrefs.GetInt("tiltRaces", 0) <= 3); // only in the first races
        Show(speed.gameObject, !seat); Show(wheel.parent.gameObject, !seat); // the car has its own instruments and wheel
        if (tilt && !race.MenuOpen) wheel.anchorMin = wheel.anchorMax = new Vector2(.5f - .5f * (counting || car.Auto ? 0 : DriveInput.Read().steer), .5f);
        int way = race.State == Race.Phase.Run && !race.Me.Down ? car.WayBack : 0;
        // The brake box lights up while the game brakes for the player, and when reversing leads back to the road.
        var light = !race.MenuOpen && race.State == Race.Phase.Run && car.Braked ? new Color(.85f, .3f, .1f, .75f) : way != 0 && car.RoadBehind && car.Sim.WillReverse ? Orange : new Color(0, 0, 0, seat ? .12f : .3f); gasPad.color = gasHalf.color = new Color(0, 0, 0, seat ? .12f : .3f); brakePad.transform.parent.GetComponent<Image>().color = brakeHalf.transform.parent.GetComponent<Image>().color = light;
        brakePad.text = brakeHalf.text = race.State == Race.Phase.Run && !race.Me.Down && car.Sim.WillReverse ? "Reverse" : "Brake";
        string back = race.ReturnText; message.text = over ? "" : back != "" ? back : race.Message; Show(finish, over);
        // Too fast for the bend ahead: the speed is larger, bold and blinks red and white until it is safe, always at full brightness. From the seat Dash shows it.
        bool fast = car.TooFast && race.State == Race.Phase.Run && !race.Me.Down;
        // The arrow comes about 3 seconds before the bend, and changes to the next one shortly before the end of a bend.
        float v = car.Sim.vx, from = car.Sim.loc.s + Mathf.Max(v, 0) * .4f; int bend = way == 0 && race.State == Race.Phase.Run && !race.Me.Down && (seat || message.text == "" && big.text == "") ? Track.BendAhead(from, fast ? 220 : Mathf.Max(45, v * 2.6f)) : 0;
        // From the seat on the side of the bend; from behind in the middle, under the health bar, where messages appear too.
        PlaceArrow(bendLeft, seat ? .32f : .47f, seat ? .555f : .675f); PlaceArrow(bendRight, seat ? .62f : .47f, seat ? .555f : .675f);
        // Never together with the bend arrow. From behind it stands over the car, below the messages.
        Show(wayBack.gameObject, way != 0);
        if (way != 0) { PlaceArrow(wayBack, !seat ? .46f : way > 0 ? .3f : .62f, seat ? .53f : .49f, .08f, .16f); wayIcon.texture = Mathf.Abs(way) == 2 ? uturnIcon : turnIcon; wayIcon.rectTransform.localScale = new Vector3(way > 0 ? 1 : -1, 1, 1); }
        Show(bendLeft.gameObject, bend > 0); Show(bendRight.gameObject, bend < 0);
        if (fast != speedEdge.enabled) nextText = 0; speedEdge.enabled = fast; speed.color = fast && car.Blink ? Warn : Color.white;
        if (!race.MenuOpen && Time.unscaledTime >= nextMap)
        {
            nextMap = Time.unscaledTime + .1f; if (dots.Count == 0) MakeDots();
            foreach (var (e, at) in dots) { Show(at.gameObject, !e.gone); at.anchorMin = at.anchorMax = MapPoint(e.sim.x, e.sim.z); }
        }
        if (Time.unscaledTime >= nextText)
        {
            nextText = Time.unscaledTime + .2f;
            int kmh = Mathf.RoundToInt(car.Sim.Speed * 3.6f); speed.text = speedEdge.enabled ? $"<b><size=72>{kmh}</size></b> km/h" : $"{kmh} km/h";
            place.text = $"P{race.Position}/{race.order.Count}   Lap {Mathf.Clamp(race.Me.lap, 1, race.RaceLaps)}/{race.RaceLaps}";
            sound.text = race.sound.Muted ? "Sound off" : "Sound on"; speaker.texture = race.sound.Muted ? quiet : loud;
            auto.text = car.Auto ? "Autopilot\non" : "Autopilot\noff";
            bool on = race.RaceDamage != Race.DamageMode.Off; Show(bar.transform.parent.gameObject, on); float hp = car.Sim.hp;
            health.text = !on ? "" : race.Me.wreck > 0 && !race.Me.Out ? "Repairing " + Mathf.CeilToInt(race.Me.wreck) : "Health " + Mathf.CeilToInt(hp) + "%";
            bar.rectTransform.anchorMax = new Vector2(hp / 100, 1); bar.color = hp < 25 ? new Color(1, .29f, .23f) : hp < 50 ? new Color(1, .69f, .24f) : new Color(.27f, .82f, .48f);
            if (over) list.text = Results();
        }
        if (elapsed < Window) return;
        Array.Sort(frames, 0, count);
        float avg = count / elapsed, p95 = frames[(int)((count - 1) * .95f)] * 1000, worst = frames[count - 1] * 1000;
        if (Debug.isDebugBuild && !Application.isEditor) perf.text = $"{avg:F0} fps"; // the log below has it in every build
        Debug.Log($"PERF fps={avg:F1} p95ms={p95:F1} worstms={worst:F1} kmh={car.Sim.Speed * 3.6f:F0} s={car.Sim.loc.s:F0} lap={race.Me.lap} pos={race.Position} auto={car.Auto} hp={car.Sim.hp:F0} menu={race.MenuOpen}");
        count = 0; elapsed = 0;
    }

    string Results()
    {
        sb.Clear();
        int at = race.Position; sb.Append(race.Me.Out ? "Knocked out" : $"Finished {at}{(at == 1 ? "st" : at == 2 ? "nd" : at == 3 ? "rd" : "th")}").Append("\n");
        for (int i = 0; i < race.order.Count; i++)
        {
            var e = race.order[i];
            sb.Append(i + 1).Append("   ").Append(e.name).Append("   ").Append(e.Out ? "out" : e.Done ? $"{(int)(e.end / 60)}:{e.end % 60:00.00}" : "racing").Append('\n');
        }
        return sb.ToString();
    }
}
