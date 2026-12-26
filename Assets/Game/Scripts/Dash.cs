using UnityEngine;
using UnityEngine.UI;

/// The instruments in the driver's view: speed, engine speed, gear, kilometres driven and a brake warning. Few and large: read at a glance on a phone.
public class Dash : MonoBehaviour
{
    public CarView view;
    public const float Width = 1400, Height = 360;
    const float Side = 510; // the dial and the gear, left and right of the speed
    static readonly Color Ink = new(.86f, .93f, 1), Dim = new(.68f, .76f, .84f), Red = new(1, .22f, .17f), Edge = new(.12f, .13f, .15f), Back = new(.012f, .015f, .02f), Alert = new(.9f, .03f, .03f), AlertDim = new(.3f, 0, 0);
    const float TopRpm = 8000, From = 225, Sweep = 270; // dials run clockwise from the lower left
    Font font; RectTransform face; PlayerCar car; Race race; Text speed, unit, gear, km; RectTransform rpmNeedle; RawImage warning; int shownSpeed = -1, shownGear = -1, shownKm = -1; int shownAlert = -1;

    void Awake()
    {
        car = FindAnyObjectByType<PlayerCar>(); race = FindAnyObjectByType<Race>(); font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        // A new canvas starts as a screen overlay, which moves and resizes its object. So it is a child, put in place afterwards.
        var g = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas)); g.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; face = (RectTransform)g.transform; face.SetParent(transform, false);
        face.sizeDelta = new Vector2(Width, Height); face.localPosition = Vector3.zero; face.localRotation = Quaternion.identity; face.localScale = Vector3.one;
        Panel(new Vector2(Width, Height), Edge); Panel(new Vector2(Width - 16, Height - 16), Back); 
        warning = Line("Warning", new Vector2(0, 0), new Vector2(640, 320), 5.5f); // around the speed
        Line("Gear ring", new Vector2(Side, 0), new Vector2(320, 320), 2.5f).color = Ink; // like the dial, with the same gap to the speed
        rpmNeedle = Dial(-Side, 8, 1, 7 / 8f, new[] { "0", "2", "4", "6", "8" }, "x1000");
        // The wheel hides the lowest part in the middle.
        speed = Label(new Vector2(0, 28), 240, Ink); unit = Label(new Vector2(0, -100), 50, Dim); unit.text = "km/h";
        gear = Label(new Vector2(Side, 24), 170, Ink); km = Label(new Vector2(Side, -88), 42, Dim);
    }

    RawImage Line(string name, Vector2 at, Vector2 size, float half)
    {
        var i = new GameObject(name).AddComponent<RawImage>(); i.texture = Ring(Mathf.RoundToInt(256 * size.x / size.y), half); i.rectTransform.SetParent(face, false); i.rectTransform.anchoredPosition = at; i.rectTransform.sizeDelta = size; return i;
    }
    Image Panel(Vector2 size, Color c) { var i = new GameObject("Panel").AddComponent<Image>(); i.color = c; i.rectTransform.SetParent(face, false); i.rectTransform.sizeDelta = size; return i; }
    Text Label(Vector2 at, int size, Color c)
    {
        var t = new GameObject("Text").AddComponent<Text>(); t.rectTransform.SetParent(face, false); t.rectTransform.anchoredPosition = at; t.rectTransform.sizeDelta = new Vector2(300, 160);
        t.font = font; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
    }

    // steps: marks on the scale, every few of them longer. red: where the red part starts, as a part of the scale.
    RectTransform Dial(float x, int steps, int big, float red, string[] names, string unit)
    {
        var dial = new GameObject("Dial").AddComponent<RawImage>(); dial.texture = Face(steps, big, red); dial.rectTransform.SetParent(face, false); dial.rectTransform.anchoredPosition = new Vector2(x, 0); dial.rectTransform.sizeDelta = new Vector2(320, 320);
        for (int i = 0; i < names.Length; i++)
        {
            float a = (From - Sweep * i / (names.Length - 1)) * Mathf.Deg2Rad; Label(new Vector2(x + Mathf.Cos(a) * 94, Mathf.Sin(a) * 94), 40, Ink).text = names[i];
        }
        Label(new Vector2(x, -108), 30, Dim).text = unit;
        var n = new GameObject("Needle").AddComponent<Image>(); n.color = Red; var r = n.rectTransform; r.SetParent(face, false); r.anchoredPosition = new Vector2(x, 0); r.pivot = new Vector2(.14f, .5f); r.sizeDelta = new Vector2(155, 9); return r;
    }

    // A circle or an ellipse, drawn as a line; 256 pixels high.
    static Texture2D Ring(int W, float Half)
    {
        const int H = 256; float A = W / 2f - Half - 1.5f, B = H / 2f - Half - 1.5f; var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var c = new Color[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            float dx = x - (W - 1) / 2f, dy = y - (H - 1) / 2f, r = Mathf.Sqrt(dx * dx / (A * A) + dy * dy / (B * B)), slope = Mathf.Sqrt(dx * dx / (A * A * A * A) + dy * dy / (B * B * B * B)) / Mathf.Max(r, .01f);
            c[y * W + x] = new Color(1, 1, 1, Mathf.Clamp01(.5f + Half - Mathf.Abs(r - 1) / Mathf.Max(slope, .0001f)));
        }
        t.SetPixels(c); t.Apply(true, true); return t;
    }

    static Texture2D Face(int steps, int big, float red)
    {
        const int Size = 256; var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; var c = new Color[Size * Size];
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
        {
            float dx = x - (Size - 1) / 2f, dy = y - (Size - 1) / 2f, r = Mathf.Sqrt(dx * dx + dy * dy), at = Mathf.Repeat(From - Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 360) / Sweep; if (at > 1.17f) at -= 360 / Sweep;
            float k = Mathf.Clamp(Mathf.Round(at * steps), 0, steps), off = Mathf.Abs(at - k / steps) * Sweep * Mathf.Deg2Rad * r; bool major = k % big == 0;
            float mark = Mathf.Min((major ? 2.6f : 1.5f) - off, Mathf.Min(123 - r, r - (major ? 100 : 109))), ring = at is > -.01f and < 1.01f ? Mathf.Min(126 - r, r - 121) : -1, hub = 11 - r;
            float ink = Mathf.Clamp01(.5f + Mathf.Max(mark, Mathf.Max(ring, hub))); var col = at >= red && r > 60 ? Red : Ink; c[y * Size + x] = new Color(col.r, col.g, col.b, ink);
        }
        t.SetPixels(c); t.Apply(true, true); return t;
    }

    void LateUpdate()
    {
        var s = view.sim; float kmh = s.Speed * 3.6f; int v = Mathf.RoundToInt(kmh), g = s.backing || s.vx < -.5f ? -1 : v < 2 ? 0 : race.sound.Gear, k = Mathf.FloorToInt(car.Driven / 100);
        rpmNeedle.localRotation = Quaternion.Euler(0, 0, From - Sweep * Mathf.Clamp01(race.sound.Rpm / TopRpm));
        if (v != shownSpeed) { shownSpeed = v; speed.text = v.ToString(); }
        if (g != shownGear) { shownGear = g; gear.text = g < 0 ? "R" : g == 0 ? "N" : g.ToString(); }
        if (k != shownKm) { shownKm = k; km.text = $"{k / 10}.{k % 10} km"; }
        int alert = !car.TooFast || race.State != Race.Phase.Run || race.Me.Down ? 0 : car.Blink ? 2 : 1;
        if (alert != shownAlert) { shownAlert = alert; warning.enabled = alert > 0; warning.color = alert == 2 ? Alert : AlertDim; }
    }
}
