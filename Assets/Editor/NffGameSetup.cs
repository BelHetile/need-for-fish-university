using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;

public static class NffGameSetup
{
    static XRGeneralSettings StandaloneXR()
    {
        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
        return perTarget ? perTarget.SettingsForBuildTarget(BuildTargetGroup.Standalone) : null;
    }

    const string IconPath = "Assets/Art/UI/LanBes_Icon.png", LogoPath = "Assets/Art/UI/LanBes_Logo.png";

    [MenuItem("NFF/Setup/Player (icon, splash, DX11)")]
    public static void ApplyPlayerSettings()
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        Import(IconPath, false); Import(LogoPath, true);
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        var logo = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
        if (!icon || !logo) { Debug.LogError("NFF: brand images not found in Assets/Art/UI"); return; }
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.13725491f, 0.12156863f, 0.1254902f);
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
        PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, logo) };
        AssetDatabase.SaveAssets();
        Debug.Log("NFF: player settings applied (icon, splash, DX11)");
    }

    static void Import(string path, bool sprite)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return;
        ti.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (sprite) ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 2048;
        ti.SaveAndReimport();
    }

    [MenuItem("NFF/Build/Windows (stand)")]
    public static void BuildWindows()
    {
        ApplyPlayerSettings();
        var gs = StandaloneXR(); if (gs && !gs.InitManagerOnStart) { gs.InitManagerOnStart = true; EditorUtility.SetDirty(gs); AssetDatabase.SaveAssets(); }
        const string dir = "Builds/Windows";
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = dir + "/NeedForFish.exe", target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None
        });
        Debug.Log($"NFF: Windows build {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime}, {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings");
    }
}
