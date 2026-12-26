using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 单槽位存档：把运行时关键状态写成 JSON 保存到 Application.persistentDataPath。
/// 与现有 PlayerPrefs 进度兼容：读取时同步回 PlayerPrefs，绝不清理旧键。
/// 保存内容：玩家位置/朝向、护盾/船体、任务与波次阶段、碎片/抽卡/编队、画面设置。
/// </summary>
[Serializable]
public class SaveData
{
    public int version = 3;
    public string savedAt = "";

    // 玩家世界坐标（保存时额外叠加浮动原点偏移，读取时换算回当前局部坐标）
    public float px;
    public float py;
    public float pz;
    public float rx;
    public float ry;
    public float rz;
    public float rw = 1f;

    public float shield = 100f;
    public float hull = 100f;

    public int missionState;
    public int missionKills;
    public float missionElapsed;
    public int waveStage;
    public int totalKills;

    public int fragments;
    public int drawCount;
    public int[] owned;
    public int[] lineup;

    // v2：双资源、舰船设计与殖民地/空间站建设进度
    public int alloy;
    public ShipDesign[] designs;
    public string activeDesignId = "";
    public ColonyRecord[] colonies;
    public StationModuleState[] stationModules;

    public int quality;
    public int vsync;
    public int fpsCap;
    public int fullscreen;
    public int width;
    public int height;
}

public class SaveService : MonoBehaviour
{
    public const string FileName = "savegame.json";

    /// <summary>PlayerPrefs 后备键：WebGL 下文件系统（IndexedDB 同步）不可靠时用它兜底。</summary>
    const string PrefsKey = "savegame.json.v2";

    public static SaveService Instance { get; private set; }

    public Transform ship;
    public ShipController controller;
    public PlayerDefense defense;
    public MissionDirector mission;
    public WaveDirector wave;
    public Progression progress;
    public GameDisplay display;
    public StationFacilities stationFacilities;

    public string LastMessage { get; private set; } = "";

    // v2 建设进度：殖民地在 ColonyService，空间站设施在 StationFacilities，
    // 存档只做读写搬运，不再在这里另存一份，避免两边不同步
    StationModuleState[] stationModuleState = new StationModuleState[0];

    public string SavePath => Path.Combine(Application.persistentDataPath, FileName);
    public bool HasSave => File.Exists(SavePath) || PlayerPrefs.HasKey(PrefsKey);

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        // 殖民地建筑与空间站设施按真实时间产出合金（停靠时 timeScale 为 0，仍继续结算）
        var modules = stationFacilities != null ? stationFacilities.States : stationModuleState;
        // 殖民地与空间站各自计时，避免每帧为了产出快照而克隆记录
        ColonyService.TickProduction(Time.unscaledDeltaTime);
        Economy.TickProduction(Time.unscaledDeltaTime, null, modules);
    }

    /// <summary>把当前状态写入存档文件。</summary>
    public bool SaveGame()
    {
        if (ship == null)
        {
            LastMessage = "存档失败：玩家舰船未接入";
            return false;
        }

        Economy.EnsureLoaded();
        DesignRegistry.EnsureLoaded();

        var data = new SaveData
        {
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            shield = defense != null ? defense.Shield : 0f,
            hull = defense != null ? defense.Hull : 0f,
            missionState = mission != null ? (int)mission.Current : 0,
            missionKills = mission != null ? mission.KillsThisMission : 0,
            missionElapsed = mission != null ? mission.Elapsed : 0f,
            waveStage = wave != null ? wave.StageIndex : -1,
            totalKills = CombatStats.Kills,
            fragments = progress != null ? progress.Fragments : 0,
            drawCount = progress != null ? progress.DrawCount : 0,
            owned = progress != null ? progress.OwnedState() : new int[0],
            lineup = progress != null ? progress.LineupState() : new int[0],
            alloy = Economy.Alloy,
            designs = DesignRegistry.Snapshot(),
            activeDesignId = DesignRegistry.ActiveDesignId,
            colonies = ColonyService.Snapshot(),
            stationModules = stationFacilities != null ? stationFacilities.States : stationModuleState
        };

        Vector3 worldPosition = ship.position;
        if (FloatingOrigin.Instance != null) worldPosition += FloatingOrigin.Instance.Offset;

        data.px = worldPosition.x;
        data.py = worldPosition.y;
        data.pz = worldPosition.z;
        data.rx = ship.rotation.x;
        data.ry = ship.rotation.y;
        data.rz = ship.rotation.z;
        data.rw = ship.rotation.w;

        if (display != null)
        {
            data.quality = display.QualityIndex;
            data.vsync = display.VSyncEnabled ? 1 : 0;
            data.fpsCap = display.FpsCap;
            data.fullscreen = display.IsFullscreen ? 1 : 0;
            data.width = display.windowWidth;
            data.height = display.windowHeight;
        }

        string json = JsonUtility.ToJson(data, true);
        bool fileOk = false;
        bool prefsOk = false;

        try
        {
            File.WriteAllText(SavePath, json);
            fileOk = true;
        }
        catch (Exception exception)
        {
            // WebGL / 受限沙箱下文件可能写不进去，交给 PlayerPrefs 兜底
            Debug.LogWarning($"[SaveService] 写文件失败，改用 PlayerPrefs 后备：{exception.Message}");
        }

        // 双写：PlayerPrefs 在 WebGL 下由 IndexedDB 持久化；桌面端多写一份不影响 savegame.json 内容
        try
        {
            PlayerPrefs.SetString(PrefsKey, json);
            PlayerPrefs.Save();
            prefsOk = true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[SaveService] 写 PlayerPrefs 失败：{exception.Message}");
        }

        if (!fileOk && !prefsOk)
        {
            LastMessage = "存档失败：文件与 PlayerPrefs 均不可写";
            Debug.LogError("[SaveService] 存档失败：文件与 PlayerPrefs 均不可写");
            return false;
        }

        LastMessage = $"已保存：{data.savedAt}";
        Debug.Log($"[SaveService] 已保存（文件={fileOk}，PlayerPrefs={prefsOk}）");
        UiFeedback.Confirm("进度已保存");
        return true;
    }

    /// <summary>读取存档并应用到当前场景；没有存档时给出提示，不改变游戏状态。</summary>
    public bool LoadGame()
    {
        // 优先读文件；文件缺失或读失败时回落到 PlayerPrefs（WebGL 主要路径）
        string json = null;
        if (File.Exists(SavePath))
        {
            try
            {
                json = File.ReadAllText(SavePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveService] 读文件失败，尝试 PlayerPrefs 后备：{exception.Message}");
            }
        }

        if (string.IsNullOrEmpty(json) && PlayerPrefs.HasKey(PrefsKey))
        {
            json = PlayerPrefs.GetString(PrefsKey);
        }

        if (string.IsNullOrEmpty(json))
        {
            LastMessage = "暂无存档（先保存一次）";
            UiFeedback.Error("暂无存档");
            return false;
        }

        SaveData data;
        try
        {
            data = JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception exception)
        {
            LastMessage = $"读档失败：{exception.Message}";
            Debug.LogError($"[SaveService] 读档失败：{exception}");
            return false;
        }

        if (data == null || data.version <= 0)
        {
            LastMessage = "读档失败：存档格式不正确";
            return false;
        }

        Migrate(data);

        // v2：先恢复双资源与舰船设计，再按设计刷新出战属性
        Economy.Restore(data.alloy);
        DesignRegistry.Restore(data.designs, data.activeDesignId);
        ColonyService.Restore(data.colonies);
        stationModuleState = data.stationModules;
        if (stationFacilities != null) stationFacilities.Restore(data.stationModules);

        // 进度（碎片/抽卡/编队）与出战属性：此时设计已就绪，改造属性会一起生效
        if (progress != null)
        {
            progress.RestoreState(data.fragments, data.drawCount, data.owned, data.lineup);
            if (FleetLoadout.Instance != null) FleetLoadout.Instance.Apply(progress);
        }

        CombatStats.Kills = Mathf.Max(0, data.totalKills);
        if (wave != null) wave.Restore(data.missionKills, data.waveStage);

        // 存档记录的是含浮动原点偏移的世界坐标，换算到当前会话的局部坐标
        Vector3 localPosition = new Vector3(data.px, data.py, data.pz);
        if (FloatingOrigin.Instance != null) localPosition -= FloatingOrigin.Instance.Offset;

        if (mission != null)
        {
            mission.RestoreFromSave(data.missionState, data.missionKills, data.missionElapsed,
                localPosition, new Quaternion(data.rx, data.ry, data.rz, data.rw));
        }

        if (defense != null) defense.Restore(data.shield, data.hull);
        if (display != null) display.ApplySavedSettings(data.quality, data.vsync != 0, data.fpsCap, data.fullscreen != 0, data.width, data.height);

        LastMessage = $"已读取存档：{data.savedAt}";
        Debug.Log($"[SaveService] 已读取存档 {data.savedAt}");
        UiFeedback.Toast($"已读取存档（{data.savedAt}）", new Color(0.55f, 0.86f, 1f), 3f);
        return true;
    }

    /// <summary>
    /// 旧版存档幂等迁移到 v3：v3 把殖民地写进 ColonyService（可投放、可产出），
    /// 只补齐缺失字段，不重置任何已有进度。
    /// </summary>
    static void Migrate(SaveData data)
    {
        bool legacy = data.version < 3;

        data.version = 3;
        if (data.designs == null) data.designs = new ShipDesign[0];
        if (data.colonies == null) data.colonies = new ColonyRecord[0];
        if (data.stationModules == null) data.stationModules = new StationModuleState[0];
        if (data.activeDesignId == null) data.activeDesignId = "";
        if (data.alloy < 0) data.alloy = 0;

        if (legacy)
        {
            Debug.Log("[SaveService] 存档已迁移到 v3（殖民地转为可运行的 ColonyService 状态）");
        }
    }
}
