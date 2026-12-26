using UnityEditor;
using UnityEngine;

/// <summary>
/// 应用图标：把 Assets/Branding/AppIcon 下的 1024 图设为 Standalone 平台图标，
/// 打包后 exe 与任务栏、Alt-Tab 都会用它。批处理：Unity -batchmode -executeMethod IconSetup.Apply
/// </summary>
public static class IconSetup
{
    const string IconPath = "Assets/Branding/AppIcon/AppIcon_1024.png";

    [MenuItem("Starship Graybox/品牌/应用图标应用到构建")]
    public static void ApplyMenu()
    {
        Apply();
        Debug.Log("[Icon] 已把应用图标写入 Player Settings");
    }

    public static void Apply()
    {
        var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[Icon] 找不到图标：{IconPath}");
            return;
        }

        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (tex == null)
        {
            Debug.LogError("[Icon] 图标加载失败");
            return;
        }

        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, new[] { tex }, IconKind.Application);
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { tex }, IconKind.Application);
        AssetDatabase.SaveAssets();
        EditorApplication.ExecuteMenuItem("File/Save Project");

        int count = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Standalone, IconKind.Application).Length;
        Debug.Log($"[Icon] 图标尺寸 {tex.width}×{tex.height} → Standalone / Application，已写入 {count} 张");
    }
}
