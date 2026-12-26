using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 游戏内 360° 舰船查看器：在后台搭一套独立相机 / 灯光 / 停泊圈，
/// 渲染到 RenderTexture 后贴在 IMGUI 面板里，拖拽旋转、滚轮缩放，不跳转浏览器。
/// 打开时把 Layer 31 从主相机和场景灯光里摘掉，保证查看器画面只受自己的灯光影响。
/// </summary>
[DefaultExecutionOrder(120)]
public class ShipViewerScreen : ScreenPanel
{
    const int ViewerLayer = 31;
    const float ViewLength = 6.2f;

    static ShipViewerScreen instance;
    static bool open;

    public static bool IsOpen => open && instance != null;

    RenderTexture rt;
    Camera cam;
    GameObject rig;
    Transform modelHolder;
    GameObject model;
    string currentId = "";
    ShipDefinition currentDef;
    ShipCodex.Entry currentEntry;
    int verts;
    Texture2D gridTex;
    Texture2D ringTex;

    float yaw = 34f;
    float pitch = 17f;
    float dist = 10.4f;
    float spin;
    bool autoRotate = true;

    // 打开期间被摘掉 Layer 31 的相机 / 灯光，关闭时还原
    readonly List<Light> mutedLights = new List<Light>();
    readonly List<int> mutedMasks = new List<int>();
    Camera mutedCamera;
    int mutedCameraMask;

    GUIStyle nameStyle;
    GUIStyle tagStyle;
    GUIStyle introStyle;

    protected override bool IsPanelOpen => IsOpen;
    protected override float DimAlpha => 0.97f;
    protected override float PanelInset => 26f;
    protected override float MaxPanelWidth => 1240f;
    protected override float MaxPanelHeight => 740f;
    protected override Color PanelColor => new Color(0.028f, 0.043f, 0.060f, 1f);

    void Awake()
    {
        instance = this;
    }

    void OnDisable()
    {
        if (open) CloseViewer();
    }

    // ---------- 开关 ----------

    public static bool Show(string shipId)
    {
        if (instance == null) return false;
        if (!ShipVisuals.HasModel(shipId)) return false;
        instance.OpenViewer(shipId);
        return true;
    }

    public static void Close()
    {
        if (instance != null) instance.CloseViewer();
    }

    void OpenViewer(string shipId)
    {
        var def = FindDef(shipId);
        if (def == null) return;

        currentDef = def;
        currentEntry = ShipCodex.Find(shipId);
        EnsureRig();
        BuildModel(shipId);
        MuteScene();
        open = true;
        rig.SetActive(true);
        if (cam != null) cam.enabled = true;
        Diag();
        yaw = 34f;
        pitch = 17f;
        dist = 10.4f;
        spin = 0f;
        autoRotate = true;
        ApplyCamera();
    }

    void CloseViewer()
    {
        open = false;
        if (cam != null) cam.enabled = false;
        if (rig != null) rig.SetActive(false);
        RestoreScene();
    }

    void OnDestroy()
    {
        if (rt != null) rt.Release();
    }

    // ---------- 场景搭建 ----------

    void EnsureRig()
    {
        if (rig != null) return;

        rt = new RenderTexture(1280, 960, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        rt.filterMode = FilterMode.Bilinear;
        rt.Create();

        rig = new GameObject("ShipViewerRig");
        rig.transform.position = new Vector3(4200f, -4200f, 4200f);
        rig.SetActive(false);

        var camObject = new GameObject("ViewerCamera");
        camObject.transform.SetParent(rig.transform, false);
        cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.030f, 0.045f, 0.064f, 1f);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 400f;
        cam.cullingMask = 1 << ViewerLayer;
        cam.targetTexture = rt;
        cam.enabled = false;

        modelHolder = new GameObject("ModelHolder").transform;
        modelHolder.SetParent(rig.transform, false);
        modelHolder.gameObject.layer = ViewerLayer;

        AddLight("Key", new Vector3(38f, -30f, 0f), new Color(1f, 0.96f, 0.90f), 1.32f);
        AddLight("Fill", new Vector3(62f, 46f, 0f), new Color(0.55f, 0.70f, 0.90f), 0.52f);
        AddLight("Rim", new Vector3(12f, 150f, 0f), new Color(0.70f, 0.86f, 1f), 0.70f);

        // 跟随相机的补光：转到哪一面都能看清细节
        var frontObject = new GameObject("FrontLight");
        frontObject.transform.SetParent(cam.transform, false);
        frontObject.transform.localRotation = Quaternion.identity;
        var front = frontObject.AddComponent<Light>();
        front.type = LightType.Directional;
        front.color = new Color(0.78f, 0.86f, 1f);
        front.intensity = 0.55f;
        front.shadows = LightShadows.None;
        front.cullingMask = 1 << ViewerLayer;

        BuildStage();
    }

    void AddLight(string name, Vector3 euler, Color color, float intensity)
    {
        var go = new GameObject(name + "Light");
        go.transform.SetParent(rig.transform, false);
        go.transform.rotation = Quaternion.Euler(euler);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        light.cullingMask = 1 << ViewerLayer;
    }

    void BuildStage()
    {
        gridTex = MakeGridTexture();
        ringTex = MakeRingTexture();

        var floor = FxMesh.Create("StageFloor", FxMesh.Quad());
        floor.transform.SetParent(rig.transform, false);
        floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        floor.transform.localScale = new Vector3(20f, 20f, 1f);
        floor.layer = ViewerLayer;
        var floorMat = UnlitMaterial(gridTex, new Color(1f, 1f, 1f, 1f));
        floorMat.mainTextureScale = new Vector2(5f, 5f);
        floor.GetComponent<MeshRenderer>().material = floorMat;
        floor.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var ring = FxMesh.Create("BerthRing", FxMesh.Quad());
        ring.transform.SetParent(rig.transform, false);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.transform.localScale = new Vector3(8.2f, 8.2f, 1f);
        ring.layer = ViewerLayer;
        var ringMat = UnlitMaterial(ringTex, new Color(1f, 1f, 1f, 1f));
        ring.GetComponent<MeshRenderer>().material = ringMat;
        ring.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Material UnlitMaterial(Texture2D tex, Color color)
    {
        Shader shader = Shader.Find("Unlit/Transparent");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        mat.mainTexture = tex;
        mat.color = color;
        return mat;
    }

    static Texture2D MakeGridTexture()
    {
        const int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool line = (x % 64 == 0) || (y % 64 == 0);
                bool mid = (x % 64 == 32) || (y % 64 == 32);
                px[y * size + x] = line
                    ? new Color32(70, 130, 165, 150)
                    : mid
                        ? new Color32(40, 70, 95, 70)
                        : new Color32(0, 0, 0, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    static Texture2D MakeRingTexture()
    {
        const int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.84f) / 0.035f);
                float inner = Mathf.Clamp01(1f - Mathf.Abs(r - 0.68f) / 0.02f) * 0.45f;
                float fade = Mathf.Clamp01((1f - r) / 0.25f);
                float a = Mathf.Max(ring, inner) * fade;
                px[y * size + x] = new Color32(120, 215, 255, (byte)(a * 235f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    void BuildModel(string shipId)
    {
        if (model != null && currentId == shipId) return;

        if (model != null) Destroy(model);
        currentId = shipId;

        var prefab = ShipVisuals.Catalog != null ? ShipVisuals.Catalog.Find(shipId) : null;
        if (prefab == null)
        {
            verts = 0;
            return;
        }

        model = Instantiate(prefab);
        model.name = "ViewerModel_" + shipId;
        model.transform.SetParent(modelHolder, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
        {
            Destroy(behaviour);
        }
        foreach (var collider in model.GetComponentsInChildren<Collider>(true))
        {
            Destroy(collider);
        }
        foreach (var light in model.GetComponentsInChildren<Light>(true))
        {
            Destroy(light);
        }
        SetLayerRecursive(model, ViewerLayer);

        // 量尺寸、归一化、居中，长轴对齐 Z
        Bounds bounds = default;
        bool first = true;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (first)
            {
                bounds = renderer.bounds;
                first = false;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        verts = 0;
        var coarser = new HashSet<Renderer>();
        foreach (var group in model.GetComponentsInChildren<LODGroup>(true))
        {
            var lods = group.GetLODs();
            for (int i = 1; i < lods.Length; i++)
            {
                foreach (var r in lods[i].renderers) coarser.Add(r);
            }
        }
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh = filter.sharedMesh;
            var owner = filter.GetComponent<Renderer>();
            if (mesh == null || (owner != null && coarser.Contains(owner))) continue;
            verts += mesh.vertexCount;
        }

        if (first) return;

        Vector3 size = bounds.size;
        float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        float scale = longest > 0.001f ? ViewLength / longest : 1f;
        model.transform.localScale = Vector3.one * scale;

        if (size.x >= size.y && size.x >= size.z)
        {
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }
        else if (size.y > size.x && size.y > size.z)
        {
            model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        Vector3 center = bounds.center;
        model.transform.localPosition = -center * scale;

        // 模型网格可能带世界偏移，按实际包围盒把几何挪到转台中心
        for (int pass = 0; pass < 2; pass++)
        {
            Bounds worldBounds = default;
            bool got = false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                worldBounds = got ? Encapsulate(worldBounds, renderer.bounds) : renderer.bounds;
                got = true;
            }
            if (!got) break;

            Vector3 delta = modelHolder.position - worldBounds.center;
            model.transform.position += delta;
        }

        // 地面高度按模型底部世界坐标换算到转台本地坐标
        float minY = float.MaxValue;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled) continue;
            minY = Mathf.Min(minY, renderer.bounds.min.y);
        }
        if (minY == float.MaxValue) return;
        float floorY = minY - rig.transform.position.y - 0.05f;
        if (rig != null)
        {
            var floor = rig.transform.Find("StageFloor");
            var berth = rig.transform.Find("BerthRing");
            if (floor != null) floor.localPosition = new Vector3(0f, floorY, 0f);
            if (berth != null) berth.localPosition = new Vector3(0f, floorY + 0.012f, 0f);
        }
    }

    static Bounds Encapsulate(Bounds a, Bounds b)
    {
        a.Encapsulate(b);
        return a;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    void Diag()
    {
        int renderers = 0;
        Bounds b = default;
        if (model != null)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                renderers++;
                b = renderers == 1 ? r.bounds : b;
                if (renderers > 1) b.Encapsulate(r.bounds);
            }
        }
        Debug.Log($"[ShipViewer] rtCreated={rt != null && rt.IsCreated()} camOn={cam != null && cam.enabled} mask={cam.cullingMask} " +
                  $"camPos={cam.transform.position} rigOn={rig.activeSelf} renderers={renderers} bounds={b.center}/{b.size} verts={verts}");
    }

    // ---------- 相机 ----------

    void ApplyCamera()
    {
        if (cam == null) return;

        Vector3 target = new Vector3(0f, 0.2f, 0f);
        Quaternion rotation = Quaternion.Euler(pitch, yaw + spin, 0f);
        cam.transform.position = cam.transform.parent.TransformPoint(target - rotation * Vector3.forward * dist);
        cam.transform.LookAt(cam.transform.parent.TransformPoint(target));
    }

    void MuteScene()
    {
        RestoreScene();

        mutedLights.Clear();
        mutedMasks.Clear();
        foreach (var light in FindObjectsOfType<Light>())
        {
            if (light.transform.IsChildOf(rig.transform)) continue;
            int mask = light.cullingMask;
            if ((mask & (1 << ViewerLayer)) == 0) continue;
            mutedLights.Add(light);
            mutedMasks.Add(mask);
            light.cullingMask = mask & ~(1 << ViewerLayer);
        }

        mutedCamera = Camera.main;
        if (mutedCamera != null)
        {
            mutedCameraMask = mutedCamera.cullingMask;
            mutedCamera.cullingMask = mutedCameraMask & ~(1 << ViewerLayer);
        }
    }

    void RestoreScene()
    {
        for (int i = 0; i < mutedLights.Count; i++)
        {
            if (mutedLights[i] != null) mutedLights[i].cullingMask = mutedMasks[i];
        }
        mutedLights.Clear();
        mutedMasks.Clear();

        if (mutedCamera != null) mutedCamera.cullingMask = mutedCameraMask;
        mutedCamera = null;
    }

    // ---------- 交互 ----------

    void Update()
    {
        if (!IsOpen) return;

        if (autoRotate) spin += Time.unscaledDeltaTime * 24f;
        ApplyCamera();

        if (GameInput.UiDown(KeyCode.Alpha1)) SetView(34f, 17f);
        if (GameInput.UiDown(KeyCode.Alpha2)) SetView(90f, 4f);
        if (GameInput.UiDown(KeyCode.Alpha3)) SetView(0f, 82f);
        if (GameInput.UiDown(KeyCode.Alpha4)) SetView(-142f, 12f);
        if (GameInput.UiDown(KeyCode.R)) autoRotate = !autoRotate;
    }

    void SetView(float newYaw, float newPitch)
    {
        yaw = newYaw;
        pitch = newPitch;
        spin = 0f;
        UiFeedback.Blip();
    }

    // ---------- 绘制 ----------

    void EnsureViewerStyles()
    {
        if (nameStyle != null) return;
        nameStyle = new GUIStyle(BodyStyle)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft
        };
        tagStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 12,
            normal = { textColor = new Color(0.62f, 0.76f, 0.86f) }
        };
        introStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 12,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            normal = { textColor = new Color(0.66f, 0.74f, 0.82f) }
        };
    }

    protected override void DrawPage(int page)
    {
        EnsureViewerStyles();

        float w = PanelRect.width;
        float h = PanelRect.height;
        float x = PanelRect.x;
        float y = PanelRect.y;

        GUI.Label(new Rect(x + 36f, y + 16f, w - 72f, 30f),
            $"<color={UiTheme.HexAmber}>舰 船 档 案</color>   <color=#7F97A6>360° 模型查看</color>", SmallStyle);

        float contentY = y + 56f;
        float contentH = h - 56f - 74f;
        DrawInfoRail(new Rect(x + 36f, contentY, 320f, contentH));
        DrawViewport(new Rect(x + 36f + 320f + 26f, contentY, w - 36f * 2f - 320f - 26f, contentH));

        DrawPanelFooter($"<color={UiTheme.HexAmber}>拖拽旋转    滚轮缩放    1 三分之四    2 正侧    3 俯视    4 舰尾    R 自转    Esc / C 关闭</color>");
    }

    void DrawInfoRail(Rect rail)
    {
        Fill(rail, UiTheme.PanelFillSoft);
        Hollow(rail, UiTheme.BorderSoft, 1f);

        if (currentDef == null) return;

        float cx = rail.x + 18f;
        float cw = rail.width - 36f;
        float cy = rail.y + 16f;

        string nameHex = Hex(UiFeedback.RarityColor(currentDef.rarity));
        GUI.Label(new Rect(cx, cy, cw, 34f),
            $"<color={nameHex}>{currentDef.displayName}</color>", nameStyle);
        cy += 36f;

        GUI.Label(new Rect(cx, cy, cw, 18f),
            $"<color={UiTheme.HexAmber}>{currentDef.rarity}</color>  <color=#8FA6B6>{currentDef.perk}</color>", tagStyle);
        cy += 22f;

        if (currentEntry != null)
        {
            GUI.Label(new Rect(cx, cy, cw, 18f),
                $"<color=#9FD8EC>{currentEntry.tagline}</color>", tagStyle);
            cy += 22f;

            if (!currentEntry.hasModel)
            {
                GUI.Label(new Rect(cx, cy, cw, 18f),
                    "<color=#C9A063>灰盒占位模型 · 正式模型制作中</color>", tagStyle);
                cy += 20f;
            }
        }

        var def = currentDef;
        var stats = ModuleCatalog.Evaluate(def, DesignRegistry.ForShip(def.id));

        DrawInfoLine(new Rect(cx, cy, cw, 20f), "速度", stats.maxSpeed.ToString("F0"), "护盾", stats.maxShield.ToString("F0"));
        cy += 22f;
        DrawInfoLine(new Rect(cx, cy, cw, 20f), "船体", stats.maxHull.ToString("F0"), "伤害", stats.damage.ToString("F0"));
        cy += 22f;
        DrawInfoLine(new Rect(cx, cy, cw, 20f), "射速", stats.fireInterval.ToString("F2") + "s", "体型", def.visualScale.ToString("F2") + "x");
        cy += 26f;

        float hull = ShipVisuals.TargetLength * def.visualScale;
        Fill(new Rect(cx, cy, cw, 1f), UiTheme.Alpha(UiTheme.BorderSoft, 0.7f));
        cy += 8f;
        GUI.Label(new Rect(cx, cy, cw, 18f),
            $"<color=#7F97A6>舰长 {hull:F1} m    {verts:N0} VERTS</color>", tagStyle);
        cy += 28f;

        if (currentEntry != null)
        {
            float introH = Mathf.Clamp(rail.yMax - 160f - cy, 60f, 150f);
            GUI.Label(new Rect(cx, cy, cw, introH),
                $"<color=#A7B6C4>{currentEntry.intro}</color>", introStyle);
            cy += introH + 10f;
        }

        // 视角按钮
        float btnY = Mathf.Max(cy, rail.yMax - 118f);
        DrawViewButton(new Rect(cx, btnY, (cw - 8f) / 2f, 28f), "三分之四", 34f, 17f);
        DrawViewButton(new Rect(cx + (cw + 8f) / 2f, btnY, (cw - 8f) / 2f, 28f), "正侧", 90f, 4f);
        DrawViewButton(new Rect(cx, btnY + 34f, (cw - 8f) / 2f, 28f), "俯视", 0f, 82f);
        DrawViewButton(new Rect(cx + (cw + 8f) / 2f, btnY + 34f, (cw - 8f) / 2f, 28f), "舰尾", -142f, 12f);

        var autoRect = new Rect(cx, btnY + 68f, 130f, 28f);
        bool hoverAuto = autoRect.Contains(Event.current.mousePosition);
        Fill(autoRect, autoRotate ? new Color(0.10f, 0.20f, 0.26f, 0.95f) : UiTheme.RowNormal);
        Hollow(autoRect, autoRotate ? UiTheme.BorderActive : UiTheme.BorderSoft, 1f);
        GUI.Label(autoRect, $"<color={(autoRotate ? UiTheme.HexAmber : "#8FA6B6")}>自转 {(autoRotate ? "开" : "关")}</color>", CenterStyle);
        if (GUI.Button(autoRect, GUIContent.none, GUIStyle.none))
        {
            autoRotate = !autoRotate;
            UiFeedback.Blip();
        }

        var closeRect = new Rect(cx + 142f, btnY + 68f, cw - 142f, 28f);
        Fill(closeRect, hoverAuto ? UiTheme.RowSelected : UiTheme.RowNormal);
        Hollow(closeRect, UiTheme.BorderSoft, 1f);
        GUI.Label(closeRect, "<color=#A7B6C4>关闭查看器  Esc</color>", CenterStyle);
        if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
        {
            CloseViewer();
            UiFeedback.Switch();
        }
    }

    void DrawInfoLine(Rect rect, string k1, string v1, string k2, string v2)
    {
        GUI.Label(rect, $"<color=#7F97A6>{k1}</color> <color=#D9E6F0>{v1}</color>     <color=#7F97A6>{k2}</color> <color=#D9E6F0>{v2}</color>", SmallStyle);
    }

    void DrawViewButton(Rect rect, string label, float newYaw, float newPitch)
    {
        bool active = Mathf.Abs(Mathf.DeltaAngle(yaw, newYaw)) < 1f && Mathf.Abs(Mathf.DeltaAngle(pitch, newPitch)) < 1f;
        bool hover = rect.Contains(Event.current.mousePosition);
        Fill(rect, active ? UiTheme.RowSelected : hover ? new Color(0.070f, 0.110f, 0.160f, 0.95f) : UiTheme.RowNormal);
        Hollow(rect, active ? UiTheme.BorderActive : UiTheme.BorderSoft, 1f);
        GUI.Label(rect, $"<color={(active ? UiTheme.HexAmber : "#9FB0BE")}>{label}</color>", CenterStyle);
        if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) SetView(newYaw, newPitch);
    }

    void DrawViewport(Rect area)
    {
        Fill(area, new Color(0.020f, 0.030f, 0.044f, 1f));
        Hollow(area, UiTheme.Alpha(UiTheme.Cyan, 0.55f), 1f);

        float aspect = rt != null ? rt.width / (float)rt.height : 4f / 3f;
        float vw = area.width - 12f;
        float vh = vw / aspect;
        if (vh > area.height - 12f)
        {
            vh = area.height - 12f;
            vw = vh * aspect;
        }
        var view = new Rect(area.x + (area.width - vw) * 0.5f, area.y + (area.height - vh) * 0.5f, vw, vh);

        if (rt != null)
        {
            GUI.DrawTexture(view, rt, ScaleMode.StretchToFill, false);
        }
        Hollow(view, UiTheme.Alpha(UiTheme.BorderStrong, 0.8f), 1f);

        GUI.Label(new Rect(view.x + 12f, view.y + 8f, view.width - 24f, 18f),
            $"<color=#6FA6BF>● 在线渲染    {Screen.width}×{Screen.height}</color>", tagStyle);

        // 角标：三角面数
        var badge = new Rect(view.xMax - 152f, view.y + 8f, 140f, 22f);
        Fill(badge, new Color(0f, 0f, 0f, 0.35f));
        GUI.Label(badge, $"<color=#9FD8EC>{verts:N0} VERTS</color>", CenterStyle);

        GUI.Label(new Rect(view.x + 12f, view.yMax - 26f, view.width - 24f, 18f),
            "<color=#6FA6BF>拖拽旋转  ·  滚轮缩放</color>", tagStyle);

        HandleViewportInput(view);
    }

    void HandleViewportInput(Rect view)
    {
        var ev = Event.current;
        if (ev == null) return;

        Vector2 mouse = ev.mousePosition;

        if (ev.type == EventType.MouseDrag && ev.button == 0 && view.Contains(mouse))
        {
            yaw += ev.delta.x * 0.45f;
            pitch = Mathf.Clamp(pitch + ev.delta.y * 0.35f, -80f, 82f);
            spin = 0f;
            autoRotate = false;
            ev.Use();
        }
        else if (ev.type == EventType.ScrollWheel && view.Contains(mouse))
        {
            dist = Mathf.Clamp(dist + ev.delta.y * 0.55f, 6.4f, 24f);
            ev.Use();
        }
    }

    static ShipDefinition FindDef(string shipId)
    {
        var progression = Progression.Instance;
        if (progression == null) return null;
        foreach (var def in progression.pool)
        {
            if (def != null && def.id == shipId) return def;
        }
        return null;
    }
}



