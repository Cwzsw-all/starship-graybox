using UnityEngine;

/// <summary>
/// 星云球壳：外部观察时只渲染外表面（单面加色），进入星云内部后切换为内表面材质。
/// 相比双面渲染把加色 overdraw 降低一半，同时避免飞入星云后画面消失。
/// </summary>
public class NebulaVolume : MonoBehaviour
{
    public Renderer[] shells;
    public Material[] outsideMaterials;
    public Material[] insideMaterials;
    public float radius = 2150f;
    public float hysteresis = 250f;

    bool inside;
    float checkTimer;
    Camera cam;

    void Update()
    {
        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer > 0f) return;
        checkTimer = 0.25f;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float distance = Vector3.Distance(cam.transform.position, transform.position);
        bool shouldBeInside = inside ? distance < radius + hysteresis : distance < radius;
        if (shouldBeInside == inside) return;

        inside = shouldBeInside;
        var materials = inside ? insideMaterials : outsideMaterials;
        if (materials == null) return;

        for (int i = 0; i < shells.Length; i++)
        {
            if (shells[i] == null || i >= materials.Length || materials[i] == null) continue;
            shells[i].sharedMaterial = materials[i];
        }
    }
}
