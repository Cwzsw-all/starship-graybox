using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;

/// <summary>
/// 命令行截图：启动加 `-shots &lt;目录&gt;` 后，在若干时间点把画面存成 png，便于无人值守验证。
/// 加 `-glowtest` 会自己推油门并在中途强制加速，用来比对尾焰随加速的变化。
/// 例：StarshipGraybox_Dev.exe -shots <shots-dir> -glowtest
/// </summary>
public class P2AutoCapture : MonoBehaviour
{
    /// <summary>
    /// 临时验收开关：置 true 时，WebGL 构建（模拟器里拿不到命令行参数）也会自动
    /// 推油门 → 加速 → 切侧视机位，用来在 IDE 模拟器里核对编队与拖尾。
    /// 验收完成后必须改回 false 再出正式包，否则小游戏一进游戏就自己往前飞。
    /// 用 const：IL2CPP 会把 static 字段初值内联成常量、再把静态构造函数裁掉，
    /// 链接时报 undefined symbol: P2AutoCapture__cctor_...，构建直接失败。
    /// </summary>
    const bool DemoInWebGL = false;

    string dir;
    bool glowTest;
    bool openHangar;
    string viewerId;
    string switchShip;
    string planetId;
    bool scanNow;
    bool planetLog;
    bool deployColony;
    bool saveGame;
    bool grantAlloy;
    bool colonyShot;
    bool stationShot;
    bool stationClose;
    bool dockTest;
    bool buildModules;
    bool enemyLineup;
    bool enemyClose;
    bool planetProbe;
    bool beltProbe;
    bool starMap;
    bool starMapZoom;
    bool convoyShot;
    bool planetNight;
    bool planetDay;
    bool bossShot;
    bool storyShot;
    bool choiceShot;
    bool contractShot;
    bool contractSettle;
    bool indexShot;
    bool escortShot;
    bool patrolShot;
    bool breachShot;
    bool endingShot;
    bool continueShot;
    bool histShot;
    StoryEnding endingKind = StoryEnding.Reign;
    int choicePick = 1;
    TargetDrone bossCruiser;
    float[] times = { 4f, 8f, 13f, 20f };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        // 编辑器里默认不跑无人值守脚本；但显式带了验收参数时允许，便于在 PC 端先行核对
        if (Application.isEditor && !HasAutoArg()) return;
        string target = null;
        string viewer = null;
        string swap = null;
        string planet = null;
        bool glow = false;
        bool hangar = false;
        bool boot = false;
        bool scan = false;
        bool logOpen = false;
        bool deploy = false;
        bool save = false;
        bool grant = false;
        bool colShot = false;
        bool stShot = false;
        bool stClose = false;
        bool dock = false;
        bool modules = false;
        bool lineup = false;
        bool enemyNear = false;
        bool probe = false;
        bool belt = false;
        bool star = false;
        bool starZoom = false;
        bool convoyShot = false;
        bool planetNight = false;
        bool planetDay = false;
        bool boss = false;
        bool story = false;
        bool choice = false;
        bool contract = false;
        bool settle = false;
        bool index = false;
        bool escort = false;
        bool patrol = false;
        bool breach = false;
        bool ending = false;
        bool cont = false;
        bool hist = false;
        StoryEnding endKind = StoryEnding.Reign;
        int pickIndex = 1;
        var args = Environment.GetCommandLineArgs();        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-shots") target = args[i + 1];
            if (args[i] == "-viewer") viewer = args[i + 1];
            if (args[i] == "-switch") swap = args[i + 1];
            if (args[i] == "-planet") planet = args[i + 1];
        }
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-glowtest") glow = true;
            if (args[i] == "-hangar") hangar = true;
            if (args[i] == "-boot") boot = true;
            if (args[i] == "-scannow") scan = true;
            if (args[i] == "-planetlog") logOpen = true;
            if (args[i] == "-deploycolony") deploy = true;
            if (args[i] == "-savegame") save = true;
            if (args[i] == "-grantalloy") grant = true;
            if (args[i] == "-colonyshot") colShot = true;
            if (args[i] == "-stationshot") stShot = true;
            if (args[i] == "-stationclose") stClose = true;
            if (args[i] == "-docktest") dock = true;
            if (args[i] == "-buildmodules") modules = true;
            if (args[i] == "-enemylineup") lineup = true;
            if (args[i] == "-enemyclose") enemyNear = true;
            if (args[i] == "-planetprobe") probe = true;
            if (args[i] == "-beltprobe") belt = true;
            if (args[i] == "-starmap") star = true;
            if (args[i] == "-starmapzoom") starZoom = true;
            if (args[i] == "-convoy") convoyShot = true;
            if (args[i] == "-planetnight") planetNight = true;
            if (args[i] == "-planetday") planetDay = true;
            if (args[i] == "-boss") boss = true;
            if (args[i] == "-story") story = true;
            if (args[i] == "-choice") choice = true;
            if (args[i] == "-contract") contract = true;
            if (args[i] == "-settle") settle = true;
            if (args[i] == "-index") index = true;
            if (args[i] == "-escort") escort = true;
            if (args[i] == "-patrol") patrol = true;
            if (args[i] == "-breach") breach = true;
            if (args[i] == "-endreign") { ending = true; endKind = StoryEnding.Reign; }
            if (args[i] == "-endaccord") { ending = true; endKind = StoryEnding.Accord; }
            if (args[i] == "-endark") { ending = true; endKind = StoryEnding.Ark; }
            if (args[i] == "-endcontinue") { ending = true; endKind = StoryEnding.Reign; cont = true; }
            if (args[i] == "-endhist") { hist = true; }
            if (args[i] == "-pick0") pickIndex = 0;
            if (args[i] == "-pick2") pickIndex = 2;
        }
        // WebGL（IDE 模拟器）里没有命令行参数，靠 DemoInWebGL 走同一条自动推演路径
        bool webDemo = !Application.isEditor && !HasAutoArg() && DemoInWebGL;
        if (webDemo) glow = true;
        if (!webDemo && string.IsNullOrEmpty(target) && !hangar && !convoyShot && string.IsNullOrEmpty(viewer) && string.IsNullOrEmpty(swap) && string.IsNullOrEmpty(planet)) return;

        var go = new GameObject("P2AutoCapture");
        DontDestroyOnLoad(go);
        // 无人值守跑截图时窗口常在后台，默认 runInBackground=false 会让游戏暂停、协程不推进
        Application.runInBackground = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        var c = go.AddComponent<P2AutoCapture>();
        c.dir = target;
        c.glowTest = glow;
        c.openHangar = hangar;
        c.viewerId = viewer;
        c.switchShip = swap;
        c.planetId = planet;
        c.scanNow = scan;
        c.planetLog = logOpen;
        c.deployColony = deploy;
        c.saveGame = save;
        c.grantAlloy = grant;
        c.colonyShot = colShot;
        c.stationShot = stShot || stClose || dock || modules || choice || contract || index || ending;
        c.stationClose = stClose;
        c.dockTest = dock || choice || contract || index || ending;
        c.buildModules = modules;
        c.enemyLineup = lineup;
        c.enemyClose = enemyNear;
        c.planetProbe = probe;
        c.beltProbe = belt;
        c.starMap = star || starZoom;
        c.starMapZoom = starZoom;
        c.convoyShot = convoyShot;
        c.planetNight = planetNight;
        c.planetDay = planetDay;
        c.bossShot = boss;
        c.storyShot = story;
        c.choiceShot = choice;
        c.contractShot = contract;
        c.contractSettle = settle;
        c.indexShot = index;
        c.escortShot = escort;
        c.breachShot = breach;
        c.patrolShot = patrol;
        c.endingShot = ending;
        c.endingKind = endKind;
        c.continueShot = cont;
        c.histShot = hist;
        c.choicePick = pickIndex;
        if (convoyShot) c.times = new[] { 7f, 11f, 15f };
        if (boss) c.times = new[] { 9f, 12f, 14.5f };
        if (story) c.times = new[] { 14f, 20f, 26f, 32f };
        if (choice) c.times = new[] { 16f, 22f, 26f };
        if (contract) c.times = new[] { 12f, 17f, 24f };
        if (index) c.times = new[] { 2f, 5.5f, 9f };
        if (escort) c.times = new[] { 9f, 14f, 19f };
        if (patrol) c.times = new[] { 3f, 7f, 11f };
        // 注意：截图时间轴 t0 是本协程末尾才开始计的，终局块自己先耗掉 ~27 秒，
        // 所以这里写的是「开演后几秒」，不是「启动后几秒」
        if (ending) c.times = new[] { 5f, 9f, 14f, 20f };
        if (glow) c.times = new[] { 5f, 9f, 14f, 18f };
        if (boot) c.times = new[] { 0.8f, 2f, 3f };
        if (stShot || stClose) c.times = new[] { 9f, 12f, 15f };
        if (lineup || enemyNear) c.times = new[] { 10f, 12f, 14f };
        if (modules) c.times = new[] { 10f, 13f, 16f };
        if (dock) c.times = new[] { 12f, 14.5f, 17f };
        if (probe) c.times = new[] { 7f, 9f, 11f, 13f };
        if (belt) c.times = new[] { 9f, 13f, 17f, 21f };
        if (star) c.times = new[] { 6f, 9f, 12f };
        if (starZoom) c.times = new[] { 6f, 9f };
        Debug.Log("[P2AutoCapture] 截图目录 " + target + " glowTest=" + glow + " hangar=" + hangar + " viewer=" + viewer + " boot=" + boot);
    }

    /// <summary>是否带无人值守验收参数（编辑器 Play 时用来放行自动脚本）。</summary>
    static bool HasAutoArg()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-shots" || args[i] == "-glowtest" || args[i] == "-fullfleet" ||
                args[i] == "-hangar" || args[i] == "-enemylineup" || args[i] == "-starmap" ||
                args[i] == "-convoy" || args[i] == "-boss" || args[i] == "-story" || args[i] == "-choice" ||
                args[i] == "-contract" || args[i] == "-settle" || args[i] == "-index" || args[i] == "-escort" || args[i] == "-patrol" ||
                args[i] == "-endreign" || args[i] == "-endaccord" || args[i] == "-endark" ||
                args[i] == "-endcontinue" || args[i] == "-endhist") return true;
        }
        return false;
    }

    IEnumerator Start()
    {
        if (storyShot)
        {
            // 剧情取证：清掉播放记录，让序章自检重新出场
            StoryDirector.ResetProgress();
            Debug.Log("[P2AutoCapture] 剧情取证：已清空播放记录，等待序章自检");
        }

        if (contractShot)
        {
            // 合同取证：清掉合同与剧情记录，保证每轮都是从「报价单空档」开始
            ContractSystem.ResetProgress();
            StoryDirector.ResetProgress();
            Debug.Log("[P2AutoCapture] 合同取证：合同与剧情记录已清空");
        }

        if (indexShot)
        {
            // 索引取证：清掉记忆、剧情与合同，第一张图才是「刚恢复两页」的干净状态
            MemoryIndex.ResetProgress();
            ContractSystem.ResetProgress();
            StoryDirector.ResetProgress();
            Debug.Log("[P2AutoCapture] 索引取证：记忆 / 合同 / 剧情记录已清空");
        }

        if (histShot)
        {
            // 多局档案取证：连开三场结局，每场收起后清「这一局」但保留历次档案，
            // 让末页真的排出三张纸，而不是摆拍
            EndingDirector.ResetHistory();
            EndingDirector.ResetProgress();
            StoryDirector.ResetProgress();
            MemoryIndex.ResetProgress();
            ContractSystem.ResetProgress();
            FactionSystem.Set("tower", 10);
            FactionSystem.Set("pact", 10);
            FactionSystem.Set("guild", 10);
            FactionSystem.Set("iron", -10);
            FactionSystem.Set("free", -40);
            Debug.Log("[P2AutoCapture] 多局取证：记录全清，准备连开三场");
        }

        if (endingShot)
        {
            // 终局取证：三份记录全清，保证「第三幕前置未做 → 现已达成」这条门禁真实跑一遍
            EndingDirector.ResetProgress();
            EndingDirector.ResetHistory();
            StoryDirector.ResetProgress();
            MemoryIndex.ResetProgress();
            ContractSystem.ResetProgress();
            // 声望也要压回基准：上一轮取证留下的 65 点白塔会让这一轮直接判成复辟（第一次就踩了）
            FactionSystem.Set("tower", 10);
            FactionSystem.Set("pact", 10);
            FactionSystem.Set("guild", 10);
            FactionSystem.Set("iron", -10);
            FactionSystem.Set("free", -40);
            Debug.Log($"[P2AutoCapture] 终局取证：记录已清空，目标 {endingKind}");
        }

        if (escortShot)
        {            // 护航取证：先把三家声望写死成「铁穹同盟、另外两家中立/冷淡」，
            // 否则上一轮测试留下的数值会让结果不可复现
            FactionSystem.Set("iron", 75);
            FactionSystem.Set("guild", 20);
            FactionSystem.Set("pact", -35);
            StoryDirector.ResetProgress();
            Debug.Log($"[P2AutoCapture] 护航取证：铁穹={FactionSystem.Value("iron")} 商盟={FactionSystem.Value("guild")} 星约={FactionSystem.Value("pact")} 护航={FactionEscort.Best()?.shortName ?? "无"}");

            yield return new WaitForSecondsRealtime(6f);
            PushThrottle(0.55f);
            StoryDirector.DebugPlay("a3_ally");
            LogEscortState("开场");
        }

        if (patrolShot)
        {
            // 巡逻队取证：把铁穹打成敌对（另外两家留中立），等战斗阶段开始后强刷一支在正前方
            FactionSystem.Set("iron", -75);
            FactionSystem.Set("guild", 15);
            FactionSystem.Set("pact", -10);
            StoryDirector.ResetProgress();
            Debug.Log($"[P2AutoCapture] 巡逻取证：铁穹={FactionSystem.Value("iron")} 商盟={FactionSystem.Value("guild")} 星约={FactionSystem.Value("pact")}");

            yield return new WaitForSecondsRealtime(7f);
            PushThrottle(0f);
            string patrolFaction = HostilePatrolSquad.DebugSpawnInFront();
            Debug.Log($"[P2AutoCapture] 巡逻取证：{patrolFaction} 已就位，存活 {HostilePatrolSquad.ActiveCount} 艘 任务击杀={CombatStats.Kills} 存活敌舰={TargetDrone.AliveCount}");

            // 摆到巡逻队近处：不架机位的话，185 m 外两架侦察机在 1600×900 里只有几个像素
            yield return new WaitForSecondsRealtime(0.4f);
            FramePatrol();
            yield return new WaitForSecondsRealtime(0.6f);
            StoryDirector.DebugPlay("a3_patrol");
        }

        if (beltProbe)
        {
            // 小行星带验收：从小行星带内缘正前方向外飞，途中必然触发浮动原点重定位，
            // 用连续截图检查岩石是否跟着一起搬、空间站是否保持原来的相对位置
            yield return new WaitForSecondsRealtime(6f);
            var beltShip = UnityEngine.Object.FindObjectOfType<ShipController>();
            if (beltShip != null)
            {
                beltShip.transform.position = new Vector3(0f, 120f, 2200f);
                beltShip.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                beltShip.SetThrottleTarget(1f);
                Debug.Log("[P2AutoCapture] 小行星带探测：从小行星带内缘沿 +Z 前进");
            }
        }

        if (!string.IsNullOrEmpty(planetId))
        {
            // 行星验收：等启动遮罩关掉后把舰船摆到行星前方，便于截图
            yield return new WaitForSecondsRealtime(6f);
            // 殖民地验收：从轨道面上方斜看，殖民舱与轨道站才不会被行星挡住
            if (colonyShot) TeleportToPlanet(planetId, 3.4f, new Vector3(0.16f, 0.72f, 0.68f));
            else if (planetProbe)
            {
                // 行星表面验收：贴到球面外侧 4% 半径处正对表面，推满油门撞过去，看会不会被弹开
                TeleportToPlanet(planetId, 1.04f);
                var probeShip = UnityEngine.Object.FindObjectOfType<ShipController>();
                if (probeShip != null)
                {
                    probeShip.SetThrottleTarget(1f);
                    Debug.Log("[P2AutoCapture] 行星表面探测：油门到底，直冲球面");
                }
            }
            else if (planetNight)
            {
                // 夜面验收：把舰船摆到行星背向恒星的一侧，整面都该是夜侧城市灯
                Vector3 sunDir = Shader.GetGlobalVector("_StarboxSunDir").normalized;
                Vector3 viewDir = planetDay ? sunDir : -sunDir;
                Debug.Log($"[P2AutoCapture] 行星夜面取景 恒星方向={sunDir.ToString("F2")}");
                TeleportToPlanet(planetId, 2.0f, viewDir);
            }
            else TeleportToPlanet(planetId);
        }

        if (stationShot)
        {
            // 母站验收：把舰船摆到站体前方，近距离看入口平台，远距离看整站轮廓
            yield return new WaitForSecondsRealtime(6f);
            if (buildModules) BuildAllStationModules();
            TeleportToStation(stationClose ? 520f : 820f, stationClose);
            if (dockTest)
            {
                yield return new WaitForSecondsRealtime(0.8f);
                bool ok = TriggerDock();
                Debug.Log("[P2AutoCapture] 触发停靠 = " + ok);
            }

            if (choiceShot)
            {
                // 决策卡取证：等停靠动画走完（机库打开、timeScale=0），再播第一幕的谈判节点，
                // 台词念完应自动在停靠状态弹出决策卡
                yield return new WaitForSecondsRealtime(9f);
                StoryDirector.DebugPlay("a1_hail");
                Debug.Log("[P2AutoCapture] 决策卡取证：播 a1_hail");
            }

            if (contractShot)
            {
                // 合同取证：等机库开好，先播报价单那一段，再把报价单面板掀开
                yield return new WaitForSecondsRealtime(6f);
                StoryDirector.DebugPlay("a2_board");
                yield return new WaitForSecondsRealtime(3f);

                if (breachShot)
                {
                    // 毁约取证：先接护航合同，再当场放弃 → 无籍团应开门（拾荒合同从「不可接」变「可接」）
                    FactionSystem.Set("guild", 15);   // 上一轮毁约扣过商盟，取证要可重复
                    bool taken = ContractSystem.Accept("guild_convoy", out string why);
                    Debug.Log("[P2AutoCapture] 毁约取证：接护航 = " + taken + (taken ? "" : "（" + why + "）"));
                    yield return new WaitForSecondsRealtime(1.2f);
                    ContractSystem.Abandon();
                    yield return new WaitForSecondsRealtime(1.6f);

                    var scrap = ContractSystem.Find("free_scrap");
                    bool open = ContractSystem.CanAccept(scrap, out string reason);
                    Debug.Log("[P2AutoCapture] 毁约取证：无籍=" + FactionSystem.Value("free") +
                              " 毁约记录=" + ContractSystem.Outlaw + " 拾荒可接=" + open + (open ? "" : "（" + reason + "）"));
                }

                ContractBoard.ForceOpen();
                if (breachShot)
                {
                    ContractBoard.DebugSelect(3);
                    yield return new WaitForSecondsRealtime(1.2f);
                    string shot = Path.Combine(dir, "shot_breach.png");
                    ScreenCapture.CaptureScreenshot(shot);
                    Debug.Log("[P2AutoCapture] 截图 " + shot);
                }
                Debug.Log("[P2AutoCapture] 合同取证：报价单已打开 " + ContractSystem.StripText());
            }

            if (indexShot)
            {
                // 索引取证：等机库开好 → 先给白塔 14 点（恢复一段 +6 正好跨过「友好」）→ 播「缺页」那段
                // 念完解锁 K-7 值班记录，白塔 20 点，索引里的缺页应出现「白塔校勘」
                yield return new WaitForSecondsRealtime(9f);
                FactionSystem.Set("tower", 14);
                Debug.Log("[P2AutoCapture] 索引取证：白塔起始 " + FactionSystem.Value("tower"));
                StoryDirector.DebugPlay("a3_index");
                yield return new WaitForSecondsRealtime(8f);
                IndexScreen.ForceOpen();
                Debug.Log("[P2AutoCapture] 索引取证：面板已打开 " + MemoryIndex.UnlockedCount + "/" + MemoryIndex.TotalCount +
                          " 白塔=" + FactionSystem.Value("tower"));
            }

            if (endingShot)
            {
                // 终局取证：不直接调演出，走真实门禁——
                // 补上第三幕前置 → 写死声望/档案 → 靠站 → 由 EndingDirector 自己判定并开演
                yield return new WaitForSecondsRealtime(9f);
                StoryDirector.DebugPlay("a3_index");
                yield return new WaitForSecondsRealtime(9f);

                // 先把「这一局做过什么」攒出来，再写终局条件——
                // 反过来的话，终局在停靠态会立刻开演（演出期间 Time.time 冻住），
                // HostilePatrolSquad 的 2 秒巡检就永远等不到，巡逻那一笔记不上。
                int shotDown = 0;
                foreach (var drone in TargetDrone.Active)
                {
                    if (shotDown >= 2) break;
                    if (drone == null) continue;
                    drone.TakeDamage(9999f, drone.transform.position, true);
                    shotDown++;
                }
                FactionSystem.Set("iron", 30);
                bool took = ContractSystem.Accept("iron_patrol", out string why);
                if (took)
                {
                    for (int i = 0; i < 6; i++) ContractSystem.ReportCull();
                    ContractSystem.Deliver();
                }

                // 重舰那一笔：把一艘现成重巡拉起来打沉（场景里没有就跳过，不硬造）
                TargetDrone heavyTarget = null;
                foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>(true))
                {
                    if (drone == null) continue;
                    var profile = drone.GetComponent<EnemyProfile>();
                    if (profile != null && profile.archetype == "cruiser") { heavyTarget = drone; break; }
                }
                if (heavyTarget != null)
                {
                    if (!heavyTarget.gameObject.activeSelf) heavyTarget.gameObject.SetActive(true);
                    heavyTarget.TakeDamage(9999f, heavyTarget.transform.position, true);
                }

                // 巡逻队那一笔：摆到舰艏前，两艘全打掉，让 HostilePatrolSquad 自己记一次清队
                string patrolFaction = HostilePatrolSquad.DebugSpawnInFront();
                yield return new WaitForSecondsRealtime(0.8f);
                int patrolDown = 0;
                foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>(true))
                {
                    if (drone == null || !drone.IsAlive || drone.name.IndexOf("巡逻") < 0) continue;
                    drone.TakeDamage(9999f, drone.transform.position, true);
                    patrolDown++;
                }
                yield return new WaitForSecondsRealtime(3.2f);

                Debug.Log($"[P2AutoCapture] 终局取证：战果 击毁={CombatStats.Kills} 接单={took}{(took ? "" : "（" + why + "）")} " +
                          $"合同完成={ContractSystem.IsDone("iron_patrol")} 重舰={RunStats.HeavyKills} " +
                          $"巡逻={RunStats.PatrolClears}（{patrolFaction} 打掉 {patrolDown} 艘）");

                switch (endingKind)
                {
                    case StoryEnding.Reign:
                        FactionSystem.Set("tower", 65);
                        FactionSystem.Set("pact", 10);
                        break;
                    case StoryEnding.Accord:
                        FactionSystem.Set("tower", 10);
                        FactionSystem.Set("pact", 70);
                        break;
                    default:
                        MemoryIndex.DebugUnlockAll();
                        break;
                }

                Debug.Log($"[P2AutoCapture] 终局取证：目标={endingKind} 白塔={FactionSystem.Value("tower")} " +
                          $"星约={FactionSystem.Value("pact")} 档案={Civilization.ArchivePercent}% " +
                          $"a3_index={StoryDirector.HasPlayed("a3_index")} 已收场={EndingDirector.Ended}" +
                          $" 重舰={RunStats.HeavyKills} 巡逻={RunStats.PatrolClears}");
            }
        }

        if (enemyLineup || enemyClose)
        {
            // 敌舰验收：两架无人机 + 一艘巡洋舰摆到舰艏前方悬停，拍三型剪影与配色
            yield return new WaitForSecondsRealtime(6f);
            LineupEnemies(enemyClose);
        }

        if (starMap)
        {
            // 星图验收：启动遮罩关掉后打开全屏战术星图，连拍三张（含缩放与图层切换）
            yield return new WaitForSecondsRealtime(5f);
            StarMapScreen.Open();
            if (starMapZoom) StarMapScreen.ForceView(1, 2.2f);
            Debug.Log("[P2AutoCapture] 打开战术星图");
        }

        if (planetLog)
        {
            yield return new WaitForSecondsRealtime(3f);
            PlanetLogScreen.Open();
            Debug.Log("[P2AutoCapture] 打开星球档案");
        }

        if (scanNow)
        {
            // 等 HUD 切到近轨再触发一次扫描，用于截图「已建档」态
            yield return new WaitForSecondsRealtime(3f);
            bool ok = PlanetProximity.Instance != null && PlanetProximity.Instance.ScanNow();
            Debug.Log("[P2AutoCapture] 强制扫描 = " + ok);
        }

        if (deployColony)
        {
            yield return new WaitForSecondsRealtime(3f);
            if (PlanetProximity.Instance != null) PlanetProximity.Instance.ScanNow();
            if (grantAlloy) Economy.AddAlloy(400);
            yield return new WaitForSecondsRealtime(1.5f);
            bool ok = PlanetProximity.Instance != null && PlanetProximity.Instance.DeployNow();
            Debug.Log("[P2AutoCapture] 强制投放殖民舱 = " + ok);
            yield return new WaitForSecondsRealtime(1.5f);
            // 第二次触发：从 Lv1 升级到 Lv2（轨道站）
            bool up = PlanetProximity.Instance != null && PlanetProximity.Instance.DeployNow();
            Debug.Log("[P2AutoCapture] 强制升级轨道站 = " + up + "，合金 " + Economy.Alloy);
        }

        if (saveGame)
        {
            yield return new WaitForSecondsRealtime(3f);
            bool ok = SaveService.Instance != null && SaveService.Instance.SaveGame();
            Debug.Log("[P2AutoCapture] 存档 = " + ok + " / " + (SaveService.Instance != null ? SaveService.Instance.LastMessage : "no service"));
        }

        if (!string.IsNullOrEmpty(switchShip))
        {
            // 换舰回归测试：等启动遮罩关掉后，直接把主舰换成指定型号并确认编成
            yield return new WaitForSecondsRealtime(6f);
            SwitchMainShip(switchShip);
        }

        if (openHangar || !string.IsNullOrEmpty(viewerId))
        {
            // 仅用于验证界面：进场景 3 秒后自动打开编成面板 / 查看器
            yield return new WaitForSecondsRealtime(3f);
            if (openHangar && Progression.Instance != null) Progression.Instance.OpenLoadout();
            if (!string.IsNullOrEmpty(viewerId))
            {
                yield return new WaitForSecondsRealtime(0.6f);
                bool ok = ShipViewerScreen.Show(viewerId);
                Debug.Log("[P2AutoCapture] 打开查看器 " + viewerId + " = " + ok);
            }
            if (string.IsNullOrEmpty(dir)) yield break;
        }
        if (string.IsNullOrEmpty(dir))
        {
            // WebGL 演示：屏幕截图拿不到文件目录，只做时间轴推演，由外部按时间抓模拟器画面。
            // 推油门每秒重试一次——进场景早期 ShipController 可能还没生成，一次性设置会漏掉。
            float dt0 = Time.realtimeSinceStartup;
            float nextPush = 1f, nextFind = 0f;
            ShipController demoShip = null;
            bool demoBoosted = false, demoReleased = false, demoSided = false;
            while (true)
            {
                float el = Time.realtimeSinceStartup - dt0;
                if (demoShip == null && el >= nextFind)
                {
                    demoShip = UnityEngine.Object.FindObjectOfType<ShipController>();
                    nextFind = el + 1f;
                }
                if (el >= nextPush && el < 70f)
                {
                    PushThrottle(el < 9f ? 0.9f : 0.5f);
                    nextPush = el + 1f;
                }
                if (el > 4f && !demoBoosted) { ForceBoost(true); demoBoosted = true; }
                // 12~70 秒做蛇形机动：舰体左右摆着飞，用来看拖尾随转向拉出的弧线
                // 同时按偏航方向的同相压坡（roll），模拟真实舰船进弯倾斜，编队僚舰会一起压过去
                if (demoShip != null && el > 12f && el < 70f)
                {
                    float yawRate = Mathf.Sin((el - 12f) * 0.85f);
                    demoShip.transform.Rotate(
                        0f,
                        yawRate * 38f * Time.deltaTime,
                        -yawRate * 11f * Time.deltaTime,
                        Space.Self);
                }
                if (el > 70f && !demoReleased) { ForceBoost(false); demoReleased = true; }
                yield return null;
            }
        }

        try { Directory.CreateDirectory(dir); } catch (Exception e) { Debug.LogWarning("[P2AutoCapture] " + e.Message); }

        float t0 = Time.realtimeSinceStartup;
        bool boosted = false;
        bool released = false;
        bool sided = false;
        bool restored = false;
        bool bossPlaced = false;
        bool bossHurt1 = false;
        bool bossHurt2 = false;
        bool bossFramed = false;

        for (int i = 0; i < times.Length; i++)
        {
            while (Time.realtimeSinceStartup - t0 < times[i])
            {
                if (glowTest)
                {
                    float el = Time.realtimeSinceStartup - t0;
                    if (el > 1f && el < 1.1f) PushThrottle(0.9f);
                    if (el > 6f && !boosted) { ForceBoost(true); boosted = true; }
                    if (el > 12f && !sided) { SideView(true); sided = true; }
                    if (el > 16f && !released) { SideView(false); ForceBoost(false); released = true; restored = true; }
                }
                if (bossShot)
                {
                    // 重巡取证时间轴：任务开场会把敌舰重新布阵，所有摆位必须等开场之后再动
                    float el = Time.realtimeSinceStartup - t0;
                    if (el > 7.2f && !bossPlaced) { bossPlaced = true; BossPlaceCruiser(); BossKillScout(); }
                    if (el > 7.4f && !bossHurt1) { bossHurt1 = true; BossHurt(0.34f); }
                    if (el > 7.8f && !bossFramed) { bossFramed = true; BossFrame(); }
                    if (el > 10.2f && !bossHurt2) { bossHurt2 = true; BossHurt(0.35f); }
                }
                yield return null;
            }
            string tag = glowTest ? (i + 1) + "_" + (sided && !restored ? "side" : (boosted && !released ? "boost" : "cruise")) : (i + 1).ToString();
            // 商船取证：船队会被 HoldStill 钉住，每张换一个机位，等相机阻尼追上再拍
            if (convoyShot)
            {
                FrameConvoy(0, i);
                yield return new WaitForSecondsRealtime(2.8f);
            }
            if (convoyShot) LogConvoyState();
            if (escortShot) LogEscortState("第" + (i + 1) + "张");
            if (patrolShot) LogPatrolState("第" + (i + 1) + "张");
            if (endingShot) Debug.Log($"[P2AutoCapture] 终局取证 第{i + 1}张：EndingOpen={EndingScreen.IsOpen} 改造={RefitScreen.IsOpen} 建造={StationBuildScreen.IsOpen}");
            string path = Path.Combine(dir, "shot_" + tag + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[P2AutoCapture] 截图 " + path);
            yield return new WaitForEndOfFrame();

            // 合同取证第二步：第一张拍完就按 Enter 接单，收起报价单出击，
            // 后两张验证「合同生效 + 回战区」之后 HUD 上的合同条与护航进度
            if (contractShot && i == 0)
            {
                bool ok = ContractSystem.Accept("guild_convoy", out string reason);
                Debug.Log($"[P2AutoCapture] 接单 guild_convoy = {ok} {reason} / {ContractSystem.StripText()}");
                ContractBoard.CloseScreen();
                yield return new WaitForSecondsRealtime(0.6f);
                var launchMission = FindObjectOfType<MissionDirector>();
                if (launchMission != null) launchMission.LaunchFromHangar();
            }

            // 巡逻取证第二步：第一张拍完就手动打掉这支巡逻队，验证任务击杀数不动
            if (patrolShot && i == 0)
            {
                int before = CombatStats.Kills;
                int killed = 0;
                foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>())
                {
                    if (drone == null || !drone.neutralized || !drone.IsAlive) continue;
                    drone.TakeDamage(drone.maxHealth * 3f, drone.transform.position, true);
                    killed++;
                }
                Debug.Log($"[P2AutoCapture] 巡逻取证：手动击毁 {killed} 艘，任务击杀 {before}→{CombatStats.Kills}（应不变），敌舰表 {TargetDrone.AliveCount}");
            }

            // 索引取证第二步：第一张是默认页（核心日志），第二张翻到 K-7，第三张翻到未恢复的原始编号
            if (indexShot)
            {
                if (i == 0) IndexScreen.DebugSelect(1);
                else if (i == 1) IndexScreen.DebugSelect(MemoryIndex.TotalCount - 1);
            }
        }

        if (continueShot)
        {
            // 续玩取证：结局收起来之后，玩家应当仍在站里、机库回来了、档案末页补上了
            EndingScreen.Close();
            yield return new WaitForSecondsRealtime(1.6f);
            Debug.Log($"[P2AutoCapture] 续玩取证：已收场={EndingDirector.Ended} 结局={EndingDirector.EndingName} " +
                      $"机库={(Progression.Instance != null && Progression.Instance.LoadoutOpen)} " +
                      $"末页={MemoryIndex.IsUnlocked("frag_arc9")} 档案={MemoryIndex.UnlockedCount}/{MemoryIndex.TotalCount}");

            // 索引要占整屏：先把它上面那层机库收走（正式流程里 IndexScreen.Open 自己会收）
            if (Progression.Instance != null && Progression.Instance.LoadoutOpen) Progression.Instance.CloseLoadout();
            yield return new WaitForSecondsRealtime(1.2f);
            Debug.Log($"[P2AutoCapture] 续玩取证：收机库后 LoadoutOpen={(Progression.Instance != null && Progression.Instance.LoadoutOpen)}");
            IndexScreen.ForceOpen();
            IndexScreen.DebugSelect(MemoryIndex.TotalCount - 1);
            yield return new WaitForSecondsRealtime(0.9f);
            // 停靠状态下机库会被系统重新掀开（正式流程里按 O 进索引时它自己会收），
            // 拍之前再收一次，避免机库那行橙字从索引底边漏出来
            if (Progression.Instance != null && Progression.Instance.LoadoutOpen) Progression.Instance.CloseLoadout();
            yield return new WaitForSecondsRealtime(0.3f);
            string contShot = Path.Combine(dir, "shot_continue.png");
            ScreenCapture.CaptureScreenshot(contShot);
            Debug.Log("[P2AutoCapture] 截图 " + contShot);
            yield return new WaitForEndOfFrame();
        }

        if (histShot)
        {
            // 多局档案取证：连开三场结局，每场收起后清「这一局」、保留历次档案
            yield return new WaitForSecondsRealtime(6f);
            StoryDirector.DebugPlay("a3_index");
            yield return new WaitForSecondsRealtime(6f);

            var kinds = new[] { StoryEnding.Reign, StoryEnding.Accord, StoryEnding.Ark };
            for (int round = 0; round < kinds.Length; round++)
            {
                // 结局只在停靠判定。如果已经停在站里就不要再 Dock 一次——停靠态 timeScale 是 0，
                // 再走一遍进站动画会永远卡在 Docking（第 2 场就是这么卡住的）
                var mdBefore = UnityEngine.Object.FindObjectOfType<MissionDirector>();
                bool alreadyDocked = mdBefore != null && mdBefore.Current == MissionDirector.State.Docked;
                bool docked = alreadyDocked || TriggerDock();
                float dw = 0f;
                while (dw < 15f)
                {
                    var md = UnityEngine.Object.FindObjectOfType<MissionDirector>();
                    if (md != null && md.Current == MissionDirector.State.Docked) break;
                    yield return new WaitForSecondsRealtime(0.5f);
                    dw += 0.5f;
                }
                var mdNow = UnityEngine.Object.FindObjectOfType<MissionDirector>();
                Debug.Log($"[P2AutoCapture] 多局取证：第 {round + 1} 场停靠 触发={docked} 本来就在站里={alreadyDocked} " +
                          $"状态={(mdNow != null ? mdNow.Current.ToString() : "无")} 等了 {dw:0.0}s");
                yield return new WaitForSecondsRealtime(1.2f);

                FactionSystem.Set("tower", 10);
                FactionSystem.Set("pact", 10);
                switch (kinds[round])
                {
                    case StoryEnding.Reign: FactionSystem.Set("tower", 65); break;
                    case StoryEnding.Accord: FactionSystem.Set("pact", 70); break;
                    default: MemoryIndex.DebugUnlockAll(); break;
                }

                float waited = 0f;
                while (!EndingScreen.IsOpen && waited < 14f)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    waited += 0.5f;
                }

                Debug.Log($"[P2AutoCapture] 多局取证：第 {round + 1} 场 开演={EndingScreen.IsOpen} " +
                          $"结局={EndingDirector.EndingName} 已排 {EndingDirector.SignatureCount} 张");
                yield return new WaitForSecondsRealtime(1.2f);

                EndingScreen.Close();
                // 同一帧里就把「这一局」清掉、并把条件压平：晚一帧它就按旧数值再开一场，
                // 第 2 场因此又演了一遍复辟（第一次跑就是这么错的）
                if (round < kinds.Length - 1)
                {
                    EndingDirector.ResetProgress();
                    FactionSystem.Set("tower", 10);
                    FactionSystem.Set("pact", 10);
                }
                yield return new WaitForSecondsRealtime(1.6f);
            }

            if (Progression.Instance != null && Progression.Instance.LoadoutOpen) Progression.Instance.CloseLoadout();
            yield return new WaitForSecondsRealtime(1.2f);
            IndexScreen.ForceOpen();
            IndexScreen.DebugSelect(MemoryIndex.TotalCount - 1);
            yield return new WaitForSecondsRealtime(0.9f);
            if (Progression.Instance != null && Progression.Instance.LoadoutOpen) Progression.Instance.CloseLoadout();
            yield return new WaitForSecondsRealtime(0.4f);

            int pages = EndingDirector.SignatureCount;
            for (int p = pages - 1; p >= 0; p--)
            {
                IndexScreen.DebugSigPage(p);
                yield return new WaitForSecondsRealtime(0.5f);
                string histShotPath = Path.Combine(dir, $"shot_hist_{p + 1}.png");
                ScreenCapture.CaptureScreenshot(histShotPath);
                Debug.Log($"[P2AutoCapture] 多局取证：拍第 {p + 1}/{pages} 张 {histShotPath}");
                yield return new WaitForEndOfFrame();
            }
        }

        if (contractShot && contractSettle)
        {
            // 结算取证：把护航进度拉满 → 重新停靠 → FinishDocking 里自动结算（发钱 + 声望 + 剧情）
            ContractSystem.DebugReachTarget();
            yield return new WaitForSecondsRealtime(1.5f);
            bool docked = TriggerDock();
            Debug.Log("[P2AutoCapture] 结算取证：重新停靠 = " + docked);
            yield return new WaitForSecondsRealtime(6f);
            Debug.Log("[P2AutoCapture] 结算后 " + ContractSystem.StripText() + " 合金=" + Economy.Alloy +
                      " 商盟=" + FactionSystem.Value("guild") + " 星约=" + FactionSystem.Value("pact"));
            string settled = Path.Combine(dir, "shot_4.png");
            ScreenCapture.CaptureScreenshot(settled);
            Debug.Log("[P2AutoCapture] 截图 " + settled);
        }

        if (choiceShot)
        {
            // 决策卡取证第二步：模拟玩家按「2」——验证落 flag、Toast、后续台词接力
            yield return new WaitForSecondsRealtime(2f);
            ChoiceCard.DebugPick(choicePick);
            Debug.Log("[P2AutoCapture] 决策卡选第 2 项");
            yield return new WaitForSecondsRealtime(4f);
            string p2 = Path.Combine(dir, "shot_4.png");
            ScreenCapture.CaptureScreenshot(p2);
            Debug.Log("[P2AutoCapture] 截图 " + p2);
        }
    }

    /// <summary>拍照前把船队位置、视口坐标、相机距离打进日志，用来判断"看不见"到底是出框还是没渲染。</summary>
    void LogConvoyState()
    {
        var traffic = NeutralTraffic.Instance;
        var cam = Camera.main;
        if (traffic == null || cam == null) { Debug.Log("[P2AutoCapture] 商船状态：无实例或无相机"); return; }
        if (!traffic.ConvoyFrame(0, out Vector3 p, out Vector3 h, out float sp)) { Debug.Log("[P2AutoCapture] 商船状态：取不到第 0 队"); return; }
        var vp = cam.WorldToViewportPoint(p);
        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        Debug.Log($"[P2AutoCapture] 商船状态 队0 世界={p.ToString("F0")} 视口=({vp.x:F2},{vp.y:F2},{vp.z:F0}) 相机距离={Vector3.Distance(cam.transform.position, p):F0} 舰位={(ship != null ? ship.transform.position.ToString("F0") : "无")} 相机={(cam.transform.position.ToString("F0"))} 航向={h.ToString("F2")} 速度={sp:F0}");
    }

    /// <summary>
    /// 商船取证：先把船队钉住，再对着领队货驳摆机位。
    /// 之前的坑：ConvoyFrame 返回的是航线锚点，货驳带 200 m 级局部偏移，对着锚点拍只会拍到空气。
    /// </summary>
    void FrameConvoy(int index, int view)
    {
        var traffic = NeutralTraffic.Instance;
        if (traffic == null || traffic.ConvoyCount == 0) { Debug.LogWarning("[P2AutoCapture] 没有商船队可供取景"); return; }
        int idx = index % traffic.ConvoyCount;
        traffic.HoldStill(idx);

        if (!traffic.ConvoyFrame(idx, out Vector3 anchor, out Vector3 heading, out float speed)) return;
        heading = heading.sqrMagnitude > 0.01f ? heading.normalized : Vector3.forward;

        // 以领队货驳的真实位置为准；拿不到就退回渲染包围盒中心，最后才用航线锚点
        int visible = 0;
        float radius = 0f;
        Vector3 aim = anchor;
        var lead = traffic.ConvoyLeadHull(idx);
        if (lead != null) aim = lead.position;
        else if (traffic.ConvoyBounds(idx, out Vector3 box, out radius, out visible)) aim = box;
        Debug.Log($"[P2AutoCapture] 商船目标：领队={(lead != null ? lead.position.ToString("F0") : "无")} 锚点={anchor.ToString("F0")} 可见渲染体 {visible} 个 包围盒半径 {radius:F0} m");

        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null) return;

        Vector3 side = Vector3.Cross(Vector3.up, heading);
        Vector3 offset;
        switch (view % 3)
        {
            case 0: offset = side * 82f + Vector3.up * 26f - heading * 20f; break;   // 侧后 3/4，最能读出船体轮廓
            case 1: offset = heading * 76f + side * 42f + Vector3.up * 32f; break;    // 迎头俯视，看船首与尾焰
            default: offset = -side * 92f + Vector3.up * 12f + heading * 14f; break;  // 另一侧低机位
        }
        Vector3 pos = aim + offset;
        ship.ResetFlight(pos, Quaternion.LookRotation(aim - pos, Vector3.up));
        Debug.Log($"[P2AutoCapture] 商船取景：第 {idx} 队 机位 {view % 3}，距离 {Vector3.Distance(pos, aim):F0} m");

        // 相机贴在大舰屁股后面，玩家舰永远挡在商船前面。取证时先把自家舰体藏起来 13 秒，
        // 让相机能拍到无遮挡的商船队；13 秒后自动还原，不影响正常玩。
        StartCoroutine(HideShipBriefly(ship, 13f));
    }

    /// <summary>重巡取证：把难度推到 T3（重型入场），再把重巡摆到玩家舰艏 300 m。</summary>
    void BossPlaceCruiser()
    {
        var wave = UnityEngine.Object.FindObjectOfType<WaveDirector>();
        if (wave != null)
        {
            wave.Restore(4, 2);
            Debug.Log($"[P2AutoCapture] 重巡取证：强制阶段 {wave.StageLabel}，重型 {wave.HeavyCount}");
        }

        bossCruiser = null;
        foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>(true))
        {
            var profile = drone.GetComponent<EnemyProfile>();
            if (profile == null || profile.archetype != "cruiser") continue;

            if (bossCruiser == null)
            {
                bossCruiser = drone;
                if (!drone.gameObject.activeSelf) drone.gameObject.SetActive(true);
            }
            else
            {
                // 只留一艘重巡，避免 HUD 锁到另一艘、也免得两艘一起挡镜头
                drone.gameObject.SetActive(false);
            }
        }

        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (bossCruiser == null || ship == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到重巡或玩家舰，Boss 取证跳过");
            return;
        }

        // 定住：EnemyPilot 会把它拉回编队站位，取景必须在原地
        var pilot = bossCruiser.GetComponent<EnemyPilot>();
        if (pilot != null) pilot.enabled = false;
        var gun = bossCruiser.GetComponent<HeavyWeapon>();
        if (gun != null) gun.enabled = false;

        Vector3 pos = ship.transform.position + ship.transform.forward * 300f + ship.transform.right * 24f;
        bossCruiser.PlaceAt(pos);
        Debug.Log($"[P2AutoCapture] 重巡已钉在舰艏 300 m：{pos.ToString("F0")}，HP {bossCruiser.maxHealth:F0}");
    }

    /// <summary>
    /// 重巡取证：把重巡直接摆到玩家舰艏正前方 240 m（相机本来就朝舰艏看，不用挪机位），
    /// 并隐藏自家舰体，拍 52 m 舰体在 240 m 处的压迫感。
    /// </summary>
    void BossFrame()
    {
        if (bossCruiser == null) return;

        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null) return;

        Transform t = ship.transform;
        Vector3 pos = t.position + t.forward * 240f + t.right * 26f + t.up * 14f;
        bossCruiser.PlaceAt(pos);

        StartCoroutine(HideShipBriefly(ship, 13f));

        Debug.Log($"[P2AutoCapture] 重巡取景：舰艏正前 240 m，重巡位置 {pos.ToString("F0")}，相机距离 {Vector3.Distance(Camera.main.transform.position, pos):F0} m");
    }

    /// <summary>重巡取证：削掉一部分结构，跨过 66% / 33% 阈值触发阶段切换演出。</summary>
    void BossHurt(float fraction)
    {
        if (bossCruiser == null || !bossCruiser.IsAlive) return;
        float amount = bossCruiser.maxHealth * fraction;
        bossCruiser.TakeDamage(amount, bossCruiser.transform.position);
        Debug.Log($"[P2AutoCapture] 重巡削血 {amount:F0}，剩余 {bossCruiser.Health / bossCruiser.maxHealth:P0}");
    }

    /// <summary>重巡取证：真实击毁一架无人机，验证常驻击杀列表。</summary>
    void BossKillScout()
    {
        foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>())
        {
            var profile = drone.GetComponent<EnemyProfile>();
            if (profile == null || profile.archetype != "scout" || !drone.IsAlive) continue;
            drone.TakeDamage(drone.maxHealth * 2f, drone.transform.position, true);
            Debug.Log("[P2AutoCapture] 已击毁一架无人机，用于验证常驻击杀列表");
            return;
        }
    }

    System.Collections.IEnumerator HideShipBriefly(ShipController ship, float seconds)    {
        var renderers = ship.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
        yield return new WaitForSecondsRealtime(seconds);
        for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = true;
    }

    void TeleportToPlanet(string id, float distanceFactor = 2.15f, Vector3? dirOverride = null)
    {
        PlanetVisual target = null;
        // 远处行星根节点会被 WorldStreamer SetActive(false)，FindObjectsOfType 会漏掉，
        // 验收脚本必须能拿到全部资源，含未激活对象
        foreach (var planet in Resources.FindObjectsOfTypeAll<PlanetVisual>())
        {
            if (planet.planetId == id && planet.gameObject.scene.IsValid()) { target = planet; break; }
        }
        if (target == null)
        {
            Debug.LogWarning($"[P2AutoCapture] 找不到行星 {id}");
            return;
        }

        // 先让流式加载把目标行星激活，否则传过去只有空星空
        var root = target.transform.root;
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null) return;

        Vector3 dir = dirOverride.HasValue ? dirOverride.Value.normalized : new Vector3(0.55f, 0.28f, 0.79f).normalized;
        Vector3 planetPos = target.transform.position;
        Vector3 pos = planetPos + dir * (target.Radius * distanceFactor);
        ship.ResetFlight(pos, Quaternion.LookRotation(-dir, Vector3.up));
        Vector3 sunNow = Shader.GetGlobalVector("_StarboxSunDir").normalized;
        Vector3 toPlanet = (planetPos - pos).normalized;
        Debug.Log($"[P2AutoCapture] 已摆到行星 {id} 前方，距离 {target.Radius * distanceFactor:F0} m，视线·太阳={Vector3.Dot(toPlanet, sunNow):F2}");
    }

    /// <summary>无人值守验收：把五类设施全部建到 Lv3，用来检查精细装配件的外观。</summary>
    void BuildAllStationModules()
    {
        var facilities = StationFacilities.Home;
        if (facilities == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到 StationFacilities");
            return;
        }

        foreach (var id in StationFacilities.Order)
        {
            bool built = facilities.Build(id);
            if (!built)
            {
                Debug.LogWarning($"[P2AutoCapture] 建造 {id} 被拒绝（前置条件未满足）");
                continue;
            }

            int level;
            while (facilities.Upgrade(id, out level) && level < StationFacilities.MaxLevel) { }
            Debug.Log($"[P2AutoCapture] 设施 {id} 等级 {facilities.LevelOf(id)}");
        }
    }

    /// <summary>把舰船摆到母站前方：入口朝 -Z，所以机位放在 -Z 侧斜上方才看得到停泊平台。</summary>
    void TeleportToStation(float distance, bool close)
    {
        var stationObject = GameObject.Find("SpaceStation");
        var station = stationObject != null ? stationObject.GetComponent<SpaceStation>() : null;
        if (station == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到母站 SpaceStation");
            return;
        }

        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null) return;

        Vector3 dir = close ? new Vector3(0.30f, 0.42f, -0.86f).normalized
                            : new Vector3(0.40f, 0.55f, -0.72f).normalized;
        Vector3 target = close && station.dockPort != null ? station.dockPort.position : station.transform.position;
        ship.transform.position = target + dir * distance;
        ship.transform.rotation = Quaternion.LookRotation(target - ship.transform.position, Vector3.up);

        // 机位后侧移：offset 的 z 必须是负值才是「舰船后方」，正 z 会把相机顶到舰艏前、舰船直接出画
        var cam = UnityEngine.Object.FindObjectOfType<ChaseCamera>();
        if (cam != null) cam.offset = close ? new Vector3(6f, 3f, -9f) : new Vector3(8f, 4f, -12f);
        Debug.Log($"[P2AutoCapture] 已摆到母站前方 距离 {distance:F0} m close={close} 停泊口 {station.dockPort?.position}");
    }

    /// <summary>敌舰验收：把敌舰摆成一条横列停在舰艏前方，关掉 AI 与武器，保证截图稳定。</summary>
    void LineupEnemies(bool close)
    {
        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        var director = UnityEngine.Object.FindObjectOfType<WaveDirector>();
        if (ship == null || director == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到舰船或 WaveDirector，敌舰验收跳过");
            return;
        }

        var player = ship.transform;
        // 朝 -Z 摆位：母站在 +Z 1600 m，朝 +Z 会把整站挡在敌舰后面，正面朝空天区更干净
        player.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);

        var right = player.right;
        var forward = player.forward;
        var up = player.up;

        int placed = 0;
        placed += PlaceLineup(director.drones, 0, player.position + forward * (close ? 20f : 58f) + right * -22f + up * (close ? 5f : 12f), player, 26f);
        placed += PlaceLineup(director.drones, 1, player.position + forward * (close ? 30f : 82f) + right * 26f + up * (close ? 10f : 20f), player, -22f);
        placed += PlaceLineup(director.corvettes, 0, player.position + forward * (close ? 38f : 100f) + right * -12f + up * (close ? 6f : 16f), player, -26f);
        placed += PlaceLineup(director.heavies, 0, player.position + forward * (close ? 52f : 132f) + right * 4f + up * (close ? 7f : 9f), player, 28f);

        var cam = UnityEngine.Object.FindObjectOfType<ChaseCamera>();
        if (cam != null) cam.offset = close ? new Vector3(3.4f, 2.2f, -6.5f) : new Vector3(6f, 3.2f, -10f);
        Debug.Log($"[P2AutoCapture] 敌舰横列已布置 {placed} 艘");
    }

    int PlaceLineup(System.Collections.Generic.List<TargetDrone> list, int index, Vector3 position, Transform player, float yawOffset)
    {
        if (list == null || index < 0 || index >= list.Count || list[index] == null) return 0;
        var drone = list[index];

        var pilot = drone.GetComponent<EnemyPilot>();
        if (pilot != null) pilot.enabled = false;
        var weapon = drone.GetComponent<EnemyWeapon>();
        if (weapon != null) weapon.enabled = false;
        var heavy = drone.GetComponent<HeavyWeapon>();
        if (heavy != null) heavy.enabled = false;

        if (!drone.gameObject.activeSelf) drone.gameObject.SetActive(true);
        drone.PlaceAt(position);
        // 侧偏一点角度，验收图里能同时看到舰艏与舰体侧面，而不是纯正面的一条线
        drone.transform.rotation = Quaternion.LookRotation(player.position - position, Vector3.up)
                                   * Quaternion.Euler(0f, yawOffset, 0f);
        return 1;
    }

    /// <summary>无人值守停靠回归：直接调用 MissionDirector 的私有 Dock()，绕过按键注入。</summary>
    bool TriggerDock()
    {
        var director = UnityEngine.Object.FindObjectOfType<MissionDirector>();
        if (director == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到 MissionDirector，停靠回归跳过");
            return false;
        }

        var method = typeof(MissionDirector).GetMethod("Dock", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
        {
            Debug.LogWarning("[P2AutoCapture] 反射不到 Dock()");
            return false;
        }

        method.Invoke(director, null);
        Debug.Log("[P2AutoCapture] 停靠状态 = " + director.Current);
        return true;
    }

    void SwitchMainShip(string shipId)
    {
        var progression = Progression.Instance;
        if (progression == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到 Progression，换舰测试跳过");
            return;
        }

        for (int i = 0; i < progression.pool.Count; i++)
        {
            if (progression.pool[i] == null || progression.pool[i].id != shipId) continue;
            if (progression.GetOwned(i) <= 0)
            {
                Debug.LogWarning($"[P2AutoCapture] {shipId} 未拥有，换舰测试跳过");
                return;
            }
            progression.lineup[0] = i;
            progression.ConfirmLineup();
            Debug.Log($"[P2AutoCapture] 主舰已换为 {shipId}（槽位模型 {i}）");
            return;
        }
        Debug.LogWarning($"[P2AutoCapture] 卡池里没有 {shipId}，换舰测试跳过");
    }

    void PushThrottle(float value)
    {
        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到 ShipController");
            return;
        }
        ship.SetThrottleTarget(value);
        Debug.Log("[P2AutoCapture] 油门目标设为 " + value);
    }

    void ForceBoost(bool on)
    {
        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null) return;
        ship.forceBoost = on;
        Debug.Log("[P2AutoCapture] 强制加速 = " + on);
    }

    /// <summary>把护航的实际状态打进日志，判断「看不见」是没上场还是出框。</summary>
    void LogEscortState(string tag)
    {
        var squad = UnityEngine.Object.FindObjectOfType<SquadCommander>();
        if (squad == null) { Debug.Log("[P2AutoCapture] 护航状态：" + tag + " 无编队指挥官"); return; }

        var sb = new System.Text.StringBuilder();
        sb.Append("[P2AutoCapture] 护航状态 ").Append(tag)
          .Append(" 同盟=").Append(FactionEscort.Best() != null ? FactionEscort.Best().shortName : "无")
          .Append(" 上场=").Append(squad.AllyCount).Append('/').Append(squad.allies.Count);

        var cam = Camera.main;
        for (int i = 0; i < squad.allies.Count; i++)
        {
            var wing = squad.allies[i];
            if (wing == null) { sb.Append($" [{i}]空"); continue; }
            string vp = cam != null ? cam.WorldToViewportPoint(wing.transform.position).ToString("F2") : "无相机";
            sb.Append($" [{i}]{wing.name} 有舰={wing.HasShip} 活={wing.IsAlive} 位={wing.transform.position.ToString("F0")} 视口={vp}");
        }
        Debug.Log(sb.ToString());
    }

    /// <summary>巡逻队状态：重点看「任务击杀」和「敌舰表」有没有被它带跑。</summary>
    void LogPatrolState(string tag)
    {
        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        var cam = Camera.main;
        string where = "";
        TargetDrone lead = null;
        foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>())
        {
            if (drone == null || !drone.neutralized || !drone.IsAlive) continue;
            lead = drone;
            break;
        }
        if (lead != null)
        {
            Vector3 viewport = cam != null ? cam.WorldToViewportPoint(lead.transform.position) : Vector3.zero;
            float renderers = 0;
            var bounds = new Bounds(lead.transform.position, Vector3.zero);
            bool hasBounds = false;
            foreach (var r in lead.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                renderers++;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; } else bounds.Encapsulate(r.bounds);
            }
            where = $" 首舰={lead.transform.position.ToString("F0")} 主舰={(ship != null ? ship.transform.position.ToString("F0") : "无")}" +
                    $" 间隔={(ship != null ? Vector3.Distance(ship.transform.position, lead.transform.position) : -1f):F0}" +
                    $" 视口=({viewport.x:F2},{viewport.y:F2},{viewport.z:F0}) 渲染体={renderers}" +
                    $" 包围盒心={bounds.center.ToString("F0")} 尺寸={bounds.size.ToString("F1")} 缩放={lead.transform.localScale.x:F2}";

            var first = lead.GetComponentInChildren<Renderer>();
            if (first != null && cam != null)
            {
                where += $" 相机={cam.transform.position.ToString("F0")} 遮罩={cam.cullingMask} 首层={first.gameObject.layer}" +
                         $" 可见={first.isVisible} 材质={(first.sharedMaterial != null ? first.sharedMaterial.shader.name : "无")}" +
                         $" 激活={first.gameObject.activeInHierarchy}";
            }
        }

        Debug.Log($"[P2AutoCapture] 巡逻状态 {tag} 敌对={HostilePatrolSquad.FactionName} 场上={HostilePatrolSquad.ActiveCount} " +
                  $"任务击杀={CombatStats.Kills} 敌舰表={TargetDrone.AliveCount}{where}");
    }

    /// <summary>巡逻取证机位：把主舰摆到巡逻队正后方 90 m，让两架侦察机占住画面中央。</summary>
    void FramePatrol()
    {
        var ship = UnityEngine.Object.FindObjectOfType<ShipController>();
        if (ship == null) { Debug.LogWarning("[P2AutoCapture] 巡逻取景：找不到主舰"); return; }

        TargetDrone lead = null;
        foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>())
        {
            if (drone == null || !drone.neutralized || !drone.IsAlive) continue;
            if (lead == null || drone.transform.position.z < lead.transform.position.z) lead = drone;
        }
        if (lead == null) { Debug.LogWarning("[P2AutoCapture] 巡逻取景：场上没有巡逻舰"); return; }

        // 巡逻队已按 ±30°、62 m 摆在舰艏两侧，正常追尾机位就能拍到，不再动车位
        var cam = Camera.main;
        foreach (var drone in UnityEngine.Object.FindObjectsOfType<TargetDrone>())
        {
            if (drone == null || !drone.neutralized || !drone.IsAlive) continue;
            Vector3 vp = cam != null ? cam.WorldToViewportPoint(drone.transform.position) : Vector3.zero;
            Debug.Log($"[P2AutoCapture] 巡逻取景：{drone.name} {drone.transform.position.ToString("F0")} " +
                      $"距主舰 {Vector3.Distance(ship.transform.position, drone.transform.position):F0} m 视口=({vp.x:F2},{vp.y:F2},{vp.z:F0})");
        }
    }

    void SideView(bool on)
    {
        var cam = UnityEngine.Object.FindObjectOfType<ChaseCamera>();
        if (cam == null)
        {
            Debug.LogWarning("[P2AutoCapture] 找不到 ChaseCamera");
            return;
        }
        cam.offset = on ? new Vector3(13f, 1.8f, 1.2f) : new Vector3(0f, 1.6f, -10f);
        Debug.Log("[P2AutoCapture] 侧面机位 = " + on);
        if (on) PushThrottle(0.45f);
    }
}











