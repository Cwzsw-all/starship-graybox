using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 生成推进尾焰用的材质资源：Shader.Find 用的着色器不会自动进包，
/// 必须有材质资源引用它，运行时才能 Resources.Load 到。
/// </summary>
public static class P2GlowAssets
{
    const string Dir = "Assets/Resources/P2Glow";

    [MenuItem("Starship/P2/生成尾焰材质")]
    public static void Build()
    {
        var shader = Shader.Find("Hidden/P2Thruster");
        if (shader == null)
        {
            Debug.LogError("[P2GlowAssets] 找不到 Hidden/P2Thruster");
            return;
        }

        if (!Directory.Exists(Dir)) Directory.CreateDirectory(Dir);

        Make(shader, Dir + "/Plume.mat", new Color(0.30f, 1.15f, 1.75f, 1f), 0f, 2.6f, 1.9f);
        Make(shader, Dir + "/Core.mat", new Color(0.75f, 1.75f, 2.10f, 1f), 0f, 2.4f, 2.0f);
        Make(shader, Dir + "/Halo.mat", new Color(0.65f, 1.55f, 2.00f, 1f), 1f, 2.2f, 1.0f);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        // 资源被构建场景引用，重建后才会进包
        Debug.Log("[P2GlowAssets] 材质已生成 " + Dir);
    }

    static void Make(Shader shader, string path, Color tint, float halo, float radial, float tail)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetColor("_Color", tint);
        mat.SetFloat("_Halo", halo);
        mat.SetFloat("_RadialPow", radial);
        mat.SetFloat("_TailPow", tail);
        mat.SetFloat("_Intensity", 1f);
        EditorUtility.SetDirty(mat);
    }
}
