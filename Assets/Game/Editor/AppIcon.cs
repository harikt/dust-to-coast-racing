using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

/// Puts the app icon in the Android player settings. The picture is one layer; the front layer is empty; the third is for one-colour themed icons.
public static class AppIcon
{
    const string Dir = "Assets/Game/Art/Icon/";

    [MenuItem("Game/Set app icon")]
    public static void Apply()
    {
        Set(AndroidPlatformIconKind.Adaptive, Load("icon_background"), Load("icon_foreground"), Load("icon_mono"));
        AssetDatabase.SaveAssets();
    }

    static void Set(PlatformIconKind kind, params Texture2D[] layers)
    {
        var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
        foreach (var i in icons) i.SetTextures(layers);
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
    }

    static Texture2D Load(string name)
    {
        var im = (TextureImporter)AssetImporter.GetAtPath(Dir + name + ".png");
        im.mipmapEnabled = false; im.textureCompression = TextureImporterCompression.Uncompressed; im.alphaIsTransparency = true; im.npotScale = TextureImporterNPOTScale.None; im.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + ".png");
    }
}
