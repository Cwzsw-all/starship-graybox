using UnityEngine;

/// <summary>
/// 出战战舰：把卡池中编入的战舰属性应用到玩家主舰。
/// 僚舰编成由 FleetLoadout 统一下发。
/// </summary>
public class PlayerLoadout : MonoBehaviour
{
    public static PlayerLoadout Instance { get; private set; }

    public Transform visualRoot;

    public ShipDefinition Current { get; private set; }

    ShipController controller;
    PlayerDefense defense;
    WeaponSystem weapon;

    void Awake()
    {
        Instance = this;
        controller = GetComponent<ShipController>();
        defense = GetComponent<PlayerDefense>();
        weapon = GetComponent<WeaponSystem>();
        if (visualRoot == null) visualRoot = transform.Find("Visual");
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Apply(ShipDefinition ship)
    {
        if (ship == null) return;
        Apply(ship, DesignRegistry.ForShip(ship.id));
    }

    /// <summary>按型号属性 + 该型号的改造设计刷新主舰（航速/护盾/船体/武器）。</summary>
    public void Apply(ShipDefinition ship, ShipDesign design)
    {
        if (ship == null) return;
        Current = ship;

        var stats = ModuleCatalog.Evaluate(ship, design);

        if (controller != null) controller.maxSpeed = stats.maxSpeed;
        if (defense != null) defense.ApplyStats(stats.maxShield, stats.maxHull);
        if (weapon != null) weapon.Apply(stats);

        if (visualRoot != null)
        {
            visualRoot.localScale = Vector3.one * Mathf.Max(0.5f, ship.visualScale);

            // M4 模型优先，缺少模型时保留灰盒外观
            if (!ShipVisuals.Mount(ship.id, visualRoot)) ShipVisuals.Unmount(visualRoot);

            // 模型挂好后再按包围盒生成推进尾焰（换舰会自动重建）
            P2EngineGlow.Ensure(visualRoot, controller);

            // 主舰拖尾：与僚舰同款，按包围盒自动贴合舰尾与舰宽
            ShipTrail.Refresh(transform, visualRoot);

            // 定向护盾：模型挂好之后再量包围盒，球壳才会贴住舰体而不是灰盒
            ShieldArc.Ensure(transform, visualRoot);
        }
    }
}
