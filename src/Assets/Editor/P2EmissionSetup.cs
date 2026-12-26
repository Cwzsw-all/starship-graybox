using UnityEditor;
using UnityEngine;

/// <summary>
/// 把烘焙好的分层 albedo / emission 接入 M_P2_Swarm：
/// - _MainTex = 分层 albedo，_Color 归一到白（铝色已在贴图里）
/// - _EmissionMap = 腰部+引擎发光，_EmissionColor 用 HDR 放大，开 _EMISSION 关键字
/// </summary>
public static class P2EmissionSetup
{
    const string Dir = "Assets/Art/Ships/_p2_probe/";
    const string MatPath = "Assets/Materials/M_P2_Swarm.mat";

    [MenuItem("Starship/P2/接入发光贴图")]
    public static void Setup()
    {
        var albedoPath = Dir + "T_P2_Swarm_AlbedoLayered.png";
        var emitPath = Dir + "T_P2_Swarm_Emission.png";

        ConfigureTexture(albedoPath, false);
        ConfigureTexture(emitPath, false);

        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        var emit = AssetDatabase.LoadAssetAtPath<Texture2D>(emitPath);
        if (albedo == null || emit == null)
        {
            Debug.LogError("[P2Emission] 贴图加载失败 albedo=" + albedo + " emit=" + emit);
            return;
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            Debug.LogError("[P2Emission] 材质缺失 " + MatPath);
            return;
        }

        mat.SetTexture("_MainTex", albedo);
        mat.SetColor("_Color", Color.white);
        mat.SetTexture("_EmissionMap", emit);
        // HDR：贴图里只有 0..1 的色相，强度靠这个颜色放大
        mat.SetColor("_EmissionColor", new Color(0.55f, 2.05f, 2.55f, 1f));
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetFloat("_Metallic", 0.25f);
        mat.SetFloat("_Glossiness", 0.45f);
        mat.SetFloat("_OcclusionStrength", 0.6f);

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[P2Emission] 已接入：albedo=" + albedoPath + " emission=" + emitPath
                  + " keyword=" + mat.IsKeywordEnabled("_EMISSION"));
    }

    static void ConfigureTexture(string path, bool normalMap)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            imp = AssetImporter.GetAtPath(path) as TextureImporter;
        }
        if (imp == null) return;
        imp.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !normalMap;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.maxTextureSize = 2048;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
    }
}
