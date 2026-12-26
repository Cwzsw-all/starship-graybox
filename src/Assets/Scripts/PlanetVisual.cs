using UnityEngine;

/// <summary>
/// 行星外观与 LOD：按相机距离切三档球体网格，并按距离开关云层/大气壳，避免远景堆积开销。
/// 自转由 CelestialMotion 负责；云层在此叠一点相对自转，做出"云走得比地面快"的观感。
/// </summary>
public class PlanetVisual : MonoBehaviour
{
    public string planetId = "";
    public float planetRadius = 1500f;

    [Header("LOD 网格（半径 1 单位球）")]
    public Mesh lod0;
    public Mesh lod1;
    public Mesh lod2;

    [Header("切档距离（相对半径）")]
    public float lod1Factor = 3.0f;
    public float lod2Factor = 12f;
    public float cloudOffFactor = 18f;
    public float atmosphereOffFactor = 26f;

    public Transform body;
    public Transform cloud;
    public Transform atmosphere;
    public Transform ring;

    /// <summary>云层相对自转倍率。</summary>
    public float cloudSpinFactor = 1.18f;

    MeshFilter bodyFilter;
    MeshRenderer bodyRenderer;
    Camera cam;
    int currentLod = -1;
    bool cloudOn = true;
    bool atmoOn = true;

    public float Radius => planetRadius;

    void Awake()
    {
        if (body == null) body = transform.Find("Body");
        if (body != null)
        {
            bodyFilter = body.GetComponent<MeshFilter>();
            bodyRenderer = body.GetComponent<MeshRenderer>();
        }
        if (cloud == null) cloud = transform.Find("Clouds");
        if (atmosphere == null) atmosphere = transform.Find("Atmosphere");
        if (ring == null) ring = transform.Find("Ring");
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector3 delta = cam.transform.position - transform.position;
        float distance = delta.magnitude;
        float r = Mathf.Max(1f, planetRadius);

        float lod1Distance = r * lod1Factor;
        float lod2Distance = r * lod2Factor;

        int lod = distance <= lod1Distance ? 0 : (distance <= lod2Distance ? 1 : 2);
        if (lod != currentLod && bodyFilter != null)
        {
            currentLod = lod;
            var mesh = lod == 0 ? lod0 : (lod == 1 ? lod1 : lod2);
            if (mesh != null) bodyFilter.sharedMesh = mesh;
        }

        bool wantCloud = distance <= r * cloudOffFactor;
        if (wantCloud != cloudOn && cloud != null)
        {
            cloudOn = wantCloud;
            cloud.gameObject.SetActive(wantCloud);
        }

        bool wantAtmo = distance <= r * atmosphereOffFactor;
        if (wantAtmo != atmoOn && atmosphere != null)
        {
            atmoOn = wantAtmo;
            atmosphere.gameObject.SetActive(wantAtmo);
        }

        if (cloudOn && cloud != null)
        {
            cloud.Rotate(0f, Time.deltaTime * 0.9f * (cloudSpinFactor - 1f) * 4f, 0f, Space.Self);
        }
    }
}
