using System.Collections.Generic;
using UnityEngine;

/// <summary>可由设置菜单重绑定的游戏动作。</summary>
public enum GameAction
{
    ThrottleUp,
    ThrottleDown,
    YawLeft,
    YawRight,
    RollLeft,
    RollRight,
    Boost,
    Brake,
    ResetOrLaunch,
    FireOrDock,
    FormationWedge,
    FormationLineAbreast,
    FormationLineAstern,
    Attack,
    Follow,
    CycleTarget,
    OpenLoadout,
    OpenDraw,
    OpenRefit,
    OpenStationBuild,
    ScanPlanet,
    OpenPlanetLog,
    DeployColony,
    OpenStarMap,
    OpenContracts,
    OpenIndex
}

/// <summary>
/// 键盘绑定：统一默认键、运行时查询、中文键名与 PlayerPrefs 持久化。
/// 鼠标左键开火、Esc、F11、Enter 和界面方向键保持固定。
/// </summary>
public static class InputBindings
{
    static readonly GameAction[] actions =
    {
        GameAction.ThrottleUp, GameAction.ThrottleDown,
        GameAction.YawLeft, GameAction.YawRight,
        GameAction.RollLeft, GameAction.RollRight,
        GameAction.Boost, GameAction.Brake, GameAction.ResetOrLaunch,
        GameAction.FireOrDock,
        GameAction.FormationWedge, GameAction.FormationLineAbreast, GameAction.FormationLineAstern,
        GameAction.Attack, GameAction.Follow, GameAction.CycleTarget,
        GameAction.OpenLoadout, GameAction.OpenDraw, GameAction.OpenRefit, GameAction.OpenStationBuild,
        GameAction.ScanPlanet, GameAction.OpenPlanetLog, GameAction.DeployColony,
        GameAction.OpenStarMap, GameAction.OpenContracts, GameAction.OpenIndex
    };

    static readonly KeyCode[] defaults =
    {
        KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.Q, KeyCode.E,
        KeyCode.LeftShift, KeyCode.Space, KeyCode.R, KeyCode.F,
        KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3,
        KeyCode.G, KeyCode.H, KeyCode.Tab, KeyCode.C, KeyCode.T, KeyCode.B, KeyCode.N,
        KeyCode.K, KeyCode.J, KeyCode.L, KeyCode.M, KeyCode.Y, KeyCode.O
    };

    static readonly Dictionary<GameAction, KeyCode> bindings = new Dictionary<GameAction, KeyCode>();

    public static int Count => actions.Length;
    public static GameAction ActionAt(int index) => actions[index];

    static InputBindings()
    {
        Load();
    }

    public static bool Get(GameAction action)
    {
        return Input.GetKey(GetKey(action));
    }

    public static bool GetDown(GameAction action)
    {
        return Input.GetKeyDown(GetKey(action));
    }

    public static KeyCode GetKey(GameAction action)
    {
        return bindings.TryGetValue(action, out KeyCode key) ? key : KeyCode.None;
    }

    public static string ActionName(GameAction action)
    {
        switch (action)
        {
            case GameAction.ThrottleUp: return "油门增加";
            case GameAction.ThrottleDown: return "油门降低";
            case GameAction.YawLeft: return "向左偏航";
            case GameAction.YawRight: return "向右偏航";
            case GameAction.RollLeft: return "向左滚转";
            case GameAction.RollRight: return "向右滚转";
            case GameAction.Boost: return "加速";
            case GameAction.Brake: return "刹车";
            case GameAction.ResetOrLaunch: return "复位 / 出击";
            case GameAction.FireOrDock: return "开火 / 停靠";
            case GameAction.FormationWedge: return "楔形队";
            case GameAction.FormationLineAbreast: return "横队";
            case GameAction.FormationLineAstern: return "纵队";
            case GameAction.Attack: return "僚机攻击";
            case GameAction.Follow: return "僚机跟随";
            case GameAction.CycleTarget: return "切换优先目标";
            case GameAction.OpenLoadout: return "舰队编成";
            case GameAction.OpenDraw: return "抽奖界面";
            case GameAction.OpenRefit: return "舰船改造";
            case GameAction.OpenStationBuild: return "空间站建造";
            case GameAction.ScanPlanet: return "行星扫描";
            case GameAction.OpenPlanetLog: return "星球档案";
            case GameAction.DeployColony: return "投放殖民舱";
            case GameAction.OpenStarMap: return "战术星图";
            case GameAction.OpenContracts: return "合同报价单";
            case GameAction.OpenIndex: return "记忆索引";
            default: return action.ToString();
        }
    }

    public static string KeyName(GameAction action)
    {
        return KeyName(GetKey(action));
    }

    public static string KeyName(KeyCode key)
    {
        if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
            return ((int)(key - KeyCode.Alpha0)).ToString();
        if (key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9)
            return "小键盘 " + (int)(key - KeyCode.Keypad0);

        switch (key)
        {
            case KeyCode.LeftShift: return "左 Shift";
            case KeyCode.RightShift: return "右 Shift";
            case KeyCode.LeftControl: return "左 Ctrl";
            case KeyCode.RightControl: return "右 Ctrl";
            case KeyCode.LeftAlt: return "左 Alt";
            case KeyCode.RightAlt: return "右 Alt";
            case KeyCode.Space: return "空格";
            case KeyCode.Return: return "Enter";
            case KeyCode.KeypadEnter: return "小键盘 Enter";
            case KeyCode.Escape: return "Esc";
            case KeyCode.UpArrow: return "↑";
            case KeyCode.DownArrow: return "↓";
            case KeyCode.LeftArrow: return "←";
            case KeyCode.RightArrow: return "→";
            case KeyCode.None: return "未设置";
            default: return key.ToString();
        }
    }

    /// <summary>尝试改键；失败时保留原绑定并返回可显示的原因。</summary>
    public static bool TryRebind(GameAction action, KeyCode key, out string error)
    {
        if (!IsBindable(key))
        {
            error = key == KeyCode.Escape
                ? "Esc 用于菜单与取消设置"
                : "该键保留给界面操作或不支持绑定";
            return false;
        }

        for (int i = 0; i < actions.Length; i++)
        {
            GameAction other = actions[i];
            if (other != action && GetKey(other) == key)
            {
                error = $"该键已用于：{ActionName(other)}";
                return false;
            }
        }

        bindings[action] = key;
        PlayerPrefs.SetInt(PrefKey(action), (int)key);
        PlayerPrefs.Save();
        error = "";
        return true;
    }

    public static void ResetBindings()
    {
        for (int i = 0; i < actions.Length; i++)
        {
            bindings[actions[i]] = defaults[i];
            PlayerPrefs.SetInt(PrefKey(actions[i]), (int)defaults[i]);
        }
        PlayerPrefs.Save();
    }

    static bool IsBindable(KeyCode key)
    {
        int code = (int)key;
        if (key == KeyCode.None || code >= (int)KeyCode.Mouse0) return false;

        switch (key)
        {
            case KeyCode.Escape:
            case KeyCode.F11:
            case KeyCode.Return:
            case KeyCode.KeypadEnter:
            case KeyCode.UpArrow:
            case KeyCode.DownArrow:
            case KeyCode.LeftArrow:
            case KeyCode.RightArrow:
                return false;
            default:
                return true;
        }
    }

    static string PrefKey(GameAction action)
    {
        return "input.bindings." + action;
    }

    static void Load()
    {
        var loaded = new Dictionary<GameAction, KeyCode>();
        var used = new HashSet<KeyCode>();
        bool valid = true;

        for (int i = 0; i < actions.Length; i++)
        {
            GameAction action = actions[i];
            KeyCode key = defaults[i];
            string prefKey = PrefKey(action);
            if (PlayerPrefs.HasKey(prefKey)) key = (KeyCode)PlayerPrefs.GetInt(prefKey, (int)defaults[i]);

            if (!IsBindable(key) || used.Contains(key))
            {
                valid = false;
                break;
            }

            loaded[action] = key;
            used.Add(key);
        }

        if (!valid)
        {
            Debug.LogWarning("[InputBindings] 键位存档无效，已恢复默认键位");
            loaded.Clear();
            for (int i = 0; i < actions.Length; i++) loaded[actions[i]] = defaults[i];
        }

        bindings.Clear();
        foreach (var pair in loaded) bindings[pair.Key] = pair.Value;
    }
}
