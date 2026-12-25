using System.Text;
using UnityEngine;

/// Number plates and race numbers. Text is drawn into textures from a letter sheet that
/// DesertBuilder makes, so the player can change it at any time.
public class CarMarks : MonoBehaviour
{
    public const string Letters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-";
    public const int Cell = 128, Columns = 8, PenX = 14, PenY = 28;
    public Texture2D sheet; public float[] widths; public float capHeight;
    public Renderer numberRenderer, plateRenderer;
    public string plate = "RACER 01", number = "1";

    static readonly Color32 Paper = new(241, 240, 234, 255), Ink = new(21, 22, 26, 255);
    Texture2D plateTex, numberTex; byte[] ink;

    public static string CleanPlate(string s) => Clean(s, 8, c => Letters.IndexOf(c) >= 0 || c == ' ');
    public static string CleanNumber(string s) => Clean(s, 2, c => c >= '0' && c <= '9');
    static string Clean(string s, int max, System.Func<char, bool> ok)
    {
        var b = new StringBuilder();
        foreach (char c in s.ToUpperInvariant()) if (b.Length < max && ok(c)) b.Append(c);
        return b.ToString();
    }

    void Start() { if (!plateTex) Set(plate, number); }

    public void Set(string plateText, string numberText)
    {
        plate = CleanPlate(plateText); number = CleanNumber(numberText);
        if (!plateTex)
        {
            ink = sheet.GetRawTextureData();
            plateTex = new Texture2D(256, 56, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; numberTex = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            plateRenderer.material.SetTexture("_BaseMap", plateTex); numberRenderer.material.SetTexture("_BaseMap", numberTex);
        }
        var p = new Color32[256 * 56];
        for (int y = 0; y < 56; y++) for (int x = 0; x < 256; x++) { int e = Mathf.Min(Mathf.Min(x, 255 - x), Mathf.Min(y, 55 - y)); p[y * 256 + x] = e >= 2 && e < 5 ? Ink : Paper; }
        Write(p, 256, 56, plate, 34, 232); plateTex.SetPixels32(p); plateTex.Apply();
        p = new Color32[256 * 256];
        for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
        {
            float r = new Vector2(x - 127.5f, y - 127.5f).magnitude; Color32 c = r > 104 && r < 112 ? Ink : Paper;
            c.a = (byte)(Mathf.Clamp01(123 - r) * 255); p[y * 256 + x] = c;
        }
        numberRenderer.enabled = number != "";
        Write(p, 256, 256, number, 112, 168); numberTex.SetPixels32(p); numberTex.Apply();
    }

    // Centred text of the given capital height, squeezed if it would be too wide.
    void Write(Color32[] px, int w, int h, string text, float cap, float maxWidth)
    {
        float sy = cap / capHeight, total = 0;
        foreach (char c in text) total += Width(c) * sy;
        if (total <= 0) return;
        float sx = sy * Mathf.Min(1, maxWidth / total), pen = (w - total * sx / sy) / 2, foot = (h - cap) / 2;
        foreach (char c in text)
        {
            float adv = Width(c) * sx; int g = Letters.IndexOf(c);
            if (g >= 0)
                for (int y = 0; y < h; y++) for (int x = Mathf.Max(0, (int)pen - 2); x < Mathf.Min(w, pen + adv + 3); x++)
                {
                    float a = 0;
                    for (int k = 0; k < 9; k++) a += Ink01(g, (x + (k % 3 + .5f) / 3 - pen) / sx + PenX, (y + (k / 3 + .5f) / 3 - foot) / sy + PenY);
                    if (a <= 0) continue;
                    int i = y * w + x; byte alpha = px[i].a; px[i] = Color32.Lerp(px[i], Ink, a / 9); px[i].a = alpha;
                }
            pen += adv;
        }
    }
    float Width(char c) { int g = Letters.IndexOf(c); return g < 0 ? capHeight * .4f : widths[g]; }
    float Ink01(int glyph, float x, float y)
    {
        x -= .5f; y -= .5f; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
        return Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), fx), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), fx), fy);
        float At(int u, int v) => u < 0 || v < 0 || u >= Cell || v >= Cell ? 0 : ink[(glyph / Columns * Cell + v) * sheet.width + glyph % Columns * Cell + u] / 255f;
    }
}
