using UnityEngine;

/// <summary>
/// 舰队编成：把主舰型号应用到玩家舰，把 3 个僚舰槽位应用到僚舰。
/// </summary>
public class FleetLoadout : MonoBehaviour
{
    public static FleetLoadout Instance { get; private set; }

    public PlayerLoadout mainShip;
    public SquadCommander squad;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (Progression.Instance != null) Apply(Progression.Instance);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Apply(Progression progression)
    {
        if (progression == null) return;

        // 验收开关（正式版为 false）：确认在应用编成之前编队已是满编，避免 Awake 顺序导致只上 3 艘
        if (Progression.DemoFill) progression.DevFillLineup();

        int mainModel = progression.SlotModel(0);

        // 开发用：启动参数 -ship <型号id> 可临时把主舰换成指定型号，用于资产验收
        string forced = ForcedShipId();
        if (!string.IsNullOrEmpty(forced))
        {
            for (int i = 0; i < progression.pool.Count; i++)
            {
                if (progression.pool[i] != null && progression.pool[i].id == forced)
                {
                    mainModel = i;
                    break;
                }
            }
        }

        if (mainShip != null && mainModel >= 0)
        {
            mainShip.Apply(progression.pool[mainModel]);
        }

        if (squad == null) return;

        for (int i = 0; i < squad.wingmen.Count; i++)
        {
            var wing = squad.wingmen[i];
            if (wing == null) continue;

            int model = i + 1 < Progression.SlotCount ? progression.SlotModel(i + 1) : -1;
            if (model >= 0 && progression.GetOwned(model) > 0)
            {
                var definition = progression.pool[model];
                wing.SetShip(definition, DesignRegistry.ForShip(definition.id));
            }
            else
            {
                wing.SetShip(null);
            }
        }

        Debug.Log($"[FleetLoadout] 应用编成：僚机槽位 {squad.wingmen.Count} 个，已编入 {squad.ConfiguredCount} 艘");
    }

    /// <summary>开发用：从命令行读 -ship &lt;型号id&gt;，没有则返回 null。</summary>
    static string ForcedShipId()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-ship") return args[i + 1];
        }
        return null;
    }
}
