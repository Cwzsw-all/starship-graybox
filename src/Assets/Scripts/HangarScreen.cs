using UnityEngine;

/// <summary>
/// 停靠整备机库：全屏编队选择界面，同时作为卡池抽奖入口。
/// 右半区为六型战舰的插图卡（图上有识别标签与介绍、右上角放大镜按钮，
/// 点放大镜在游戏内打开该型号的 360° 模型查看器）。
/// 由 Progression.LoadoutOpen 驱动，绘制顺序位于 PerfHud 之上、UiFeedback 提示之下。
/// </summary>
[DefaultExecutionOrder(100)]
public class HangarScreen : ScreenPanel
{
    public Progression progress;
    public MissionDirector mission;

    Texture2D magnifier;
    GUIStyle cardTitleStyle;
    GUIStyle cardTagStyle;
    GUIStyle cardIntroStyle;

    float noticeUntil;
    string notice = "";

    protected override bool IsPanelOpen => progress != null && progress.LoadoutOpen
        && !RefitScreen.IsOpen && !StationBuildScreen.IsOpen && !ShipViewerScreen.IsOpen;

    void EnsureCardStyles()
    {
        if (cardTitleStyle != null) return;

        magnifier = Resources.Load<Texture2D>("Ui/Icon_Magnifier");

        cardTitleStyle = new GUIStyle(BodyStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        cardTagStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 11,
            normal = { textColor = UiTheme.TextSecondary }
        };
        cardIntroStyle = new GUIStyle(SmallStyle)
        {
            fontSize = 11,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft,
            normal = { textColor = new Color(0.62f, 0.71f, 0.79f) }
        };
    }

    protected override void DrawPage(int page)
    {
        float w = PanelRect.width;
        float h = PanelRect.height;
        float x = PanelRect.x;
        float y = PanelRect.y;

        EnsureCardStyles();

        // 标题
        GUI.Label(new Rect(x, y + 20f, w, 44f), $"<color={UiTheme.HexAmber}>机 库 整 备</color>", TitleStyle);
        bool docked = mission != null && mission.Current == MissionDirector.State.Docked;
        string drawKey = InputBindings.KeyName(GameAction.OpenDraw);
        string loadoutKey = InputBindings.KeyName(GameAction.OpenLoadout);
        string launchKey = InputBindings.KeyName(GameAction.ResetOrLaunch);
        string refitKey = InputBindings.KeyName(GameAction.OpenRefit);
        string buildKey = InputBindings.KeyName(GameAction.OpenStationBuild);
        string contractKey = InputBindings.KeyName(GameAction.OpenContracts);
        string indexKey = InputBindings.KeyName(GameAction.OpenIndex);
        GUI.Label(new Rect(x, y + 62f, w, 24f),
            docked
                ? $"<color={UiTheme.HexCyan}>空间站停靠 · 战斗已暂停 · 整备后出击</color>"
                : $"<color={UiTheme.HexCyan}>舰队编成</color>",
            CenterStyle);

        // 统计条
        float innerX = x + 40f;
        float innerW = w - 80f;
        float boxW = (innerW - 24f) / 3f;
        float statsY = y + 92f;
        DrawStatCard(new Rect(innerX, statsY, boxW, 54f),
            $"碎片  <color={UiTheme.HexAmber}>{progress.Fragments}</color> / {progress.fragmentsPerDraw}    合金  <color={UiTheme.HexCyan}>{Economy.Alloy}</color>",
            "击毁敌舰可获得碎片");
        DrawStatCard(new Rect(innerX + boxW + 12f, statsY, boxW, 54f),
            $"已抽  <color={UiTheme.HexAmber}>{progress.DrawCount}</color> 次",
            progress.Fragments >= progress.fragmentsPerDraw ? $"按 {drawKey} 抽奖（10 碎片）" : "碎片不足，继续作战");
        DrawStatCard(new Rect(innerX + (boxW + 12f) * 2f, statsY, boxW, 54f),
            $"机库  <color={UiTheme.HexAmber}>{progress.TotalOwned}</color> 艘",
            $"{progress.DistinctOwned} 种型号");

        Fill(new Rect(innerX, y + 158f, innerW, 1f), UiTheme.Alpha(UiTheme.BorderStrong, 0.65f));

        // 主体：左侧编队，右侧六型插图卡
        float contentY = y + 176f;
        float contentH = (y + h - 48f) - contentY;
        float railW = 292f;
        float cardsX = innerX + railW + 24f;
        float cardsW = innerW - railW - 24f;

        DrawSlots(innerX, contentY, railW, contentH);
        DrawShipCards(cardsX, contentY, cardsW, contentH);

        // 底部操作提示
        string hint = docked
            ? $"<color={UiTheme.HexAmber}>↑/↓ 选择槽位    ←/→ 更换战舰    点击插图编入    点放大镜看 3D    {drawKey} 抽奖    {refitKey} 改造    {buildKey} 建造    {contractKey} 合同    {indexKey} 索引    Enter / {launchKey} 出击</color>"
            : $"<color={UiTheme.HexAmber}>↑/↓ 选择槽位    ←/→ 更换战舰    点击插图编入    点放大镜看 3D    {drawKey} 抽奖    Enter 确认编成    {loadoutKey} 关闭</color>";
        DrawPanelFooter(hint);

        string message = Time.unscaledTime < noticeUntil ? notice : progress.Message;
        GUI.Label(new Rect(x, y + h - 72f, w, 24f),
            string.IsNullOrEmpty(message) ? "" : $"<color={UiTheme.HexSuccess}>{message}</color>", CenterStyle);
    }

    // ---------- 左：出战编队 ----------

    void DrawSlots(float x, float y, float width, float height)
    {
        GUI.Label(new Rect(x, y, width, 22f), $"出 战 编 队   1 主舰 + {Progression.SlotCount - 1} 僚舰（可留空）", SmallStyle);

        float cardY = y + 26f;
        const float cardGap = 6f;
        const float detailMin = 108f;
        int slotCount = Mathf.Max(1, Progression.SlotCount);
        float cardH = Mathf.Clamp((height - 26f - detailMin - cardGap * (slotCount - 1)) / slotCount, 28f, 62f);
        bool compact = cardH < 52f;

        for (int slot = 0; slot < Progression.SlotCount; slot++)
        {
            var rect = new Rect(x, cardY + slot * (cardH + cardGap), width, cardH);
            bool cursor = slot == progress.CursorSlot;
            int model = progress.SlotModel(slot);
            bool filled = model >= 0 && model < progress.pool.Count;

            DrawRow(rect, cursor);

            string slotName = slot == 0 ? "主 舰" : $"僚 舰 {slot}";
            string slotColor = cursor ? UiTheme.HexAmber : UiTheme.HexCyan;

            if (compact)
            {
                // 紧凑模式：一行显示「槽位 · 型号」，11 个槽位也能塞进左栏
                string body = filled
                    ? $"<color={Hex(UiFeedback.RarityColor(progress.pool[model].rarity))}>{progress.pool[model].displayName}</color>"
                    : "<color=#7A8794>空槽</color>";
                GUI.Label(new Rect(rect.x + 12f, rect.y, rect.width - 24f, rect.height),
                    $"<color={slotColor}>{slotName}</color>   {body}", SmallStyle);
                continue;
            }

            GUI.Label(new Rect(rect.x + 14f, rect.y + 4f, rect.width - 28f, 20f),
                $"<color={slotColor}>{slotName}</color>", SmallStyle);

            if (filled)
            {
                var def = progress.pool[model];
                string hex = Hex(UiFeedback.RarityColor(def.rarity));
                GUI.Label(new Rect(rect.x + 14f, rect.y + 22f, rect.width - 28f, 24f),
                    $"<color={hex}>{def.displayName}</color>", BodyStyle);
                GUI.Label(new Rect(rect.x + 14f, rect.y + 42f, rect.width - 28f, 18f),
                    $"<color=#7F97A6>{def.perk}  ·  拥有 {progress.GetOwned(model)}</color>", SmallStyle);
            }
            else
            {
                GUI.Label(new Rect(rect.x + 14f, rect.y + 24f, rect.width - 28f, 24f),
                    "<color=#7A8794>空槽 · ←/→ 编入</color>", BodyStyle);
            }
        }

        // 当前槽位型号的说明与属性
        float detailY = cardY + Progression.SlotCount * (cardH + cardGap) + 10f;
        float detailH = (y + height) - detailY;
        var detail = new Rect(x, detailY, width, Mathf.Max(80f, detailH));
        Fill(detail, UiTheme.PanelFillSoft);
        Hollow(detail, UiTheme.BorderSoft, 1f);

        int cursorModel = progress.SlotModel(progress.CursorSlot);
        if (cursorModel >= 0 && cursorModel < progress.pool.Count)
        {
            var def = progress.pool[cursorModel];
            var entry = ShipCodex.Find(def.id);
            string hex = Hex(UiFeedback.RarityColor(def.rarity));

            GUI.Label(new Rect(detail.x + 14f, detail.y + 6f, detail.width - 28f, 26f),
                $"<color={hex}>{def.displayName}</color>", cardTitleStyle);
            GUI.Label(new Rect(detail.x + 14f, detail.y + 34f, detail.width - 28f, 20f),
                $"<color={UiTheme.HexCyan}>{def.perk} · 体型 {def.visualScale:F2}x</color>", SmallStyle);

            var stats = ModuleCatalog.Evaluate(def, DesignRegistry.ForShip(def.id));
            GUI.Label(new Rect(detail.x + 14f, detail.y + 58f, detail.width - 28f, 20f),
                $"<color=#8FB8C8>速度 {stats.maxSpeed:F0}   护盾 {stats.maxShield:F0}   船体 {stats.maxHull:F0}</color>", SmallStyle);
            GUI.Label(new Rect(detail.x + 14f, detail.y + 78f, detail.width - 28f, 20f),
                $"<color=#6FE3FF>伤害 {stats.damage:F0}   射速 {stats.fireInterval:F2}s</color>", SmallStyle);

            if (entry != null && detail.height > 132f)
            {
                GUI.Label(new Rect(detail.x + 14f, detail.y + 104f, detail.width - 28f, detail.height - 112f),
                    $"<color=#9FB0BE>{entry.intro}</color>", cardIntroStyle);
            }
        }
        else
        {
            GUI.Label(new Rect(detail.x + 14f, detail.y + 20f, detail.width - 28f, 60f),
                "<color=#7A8794>当前为空槽\n点右侧插图即可编入战舰</color>", cardIntroStyle);
        }
    }

    // ---------- 右：六型战舰插图卡 ----------

    void DrawShipCards(float x, float y, float width, float height)
    {
        const int cols = 3;
        const int rows = 2;
        const float gapX = 14f;
        const float gapY = 16f;

        float cardW = (width - gapX * (cols - 1)) / cols;
        float cardH = (height - gapY * (rows - 1)) / rows;

        int cursorModel = progress.SlotModel(progress.CursorSlot);

        for (int i = 0; i < progress.pool.Count && i < cols * rows; i++)
        {
            var def = progress.pool[i];
            int col = i % cols;
            int row = i / cols;
            var card = new Rect(x + col * (cardW + gapX), y + row * (cardH + gapY), cardW, cardH);
            var entry = ShipCodex.Find(def.id);

            bool selected = i == cursorModel;
            bool owned = progress.GetOwned(i) > 0;

            DrawCard(card, def, entry, i, selected, owned);
        }
    }

    void DrawCard(Rect card, ShipDefinition def, ShipCodex.Entry entry, int index, bool selected, bool owned)
    {
        float infoH = 66f;
        var art = new Rect(card.x, card.y, card.width, card.height - infoH);
        var info = new Rect(card.x, art.yMax, card.width, infoH);

        Fill(card, selected ? UiTheme.RowSelected : UiTheme.RowNormal);
        Hollow(card, selected ? UiTheme.BorderActive : UiTheme.BorderSoft, selected ? 2f : 1f);

        // 插图：按卡片比例裁切，保持主体不被压扁
        if (entry != null && entry.Art != null)
        {
            GUI.DrawTexture(art, entry.Art, ScaleMode.ScaleAndCrop, false);
        }
        else
        {
            Fill(art, new Color(0.05f, 0.08f, 0.12f, 1f));
            GUI.Label(art, "<color=#7A8794>暂无插图</color>", CenterStyle);
        }

        if (!owned)
        {
            Fill(art, new Color(0.02f, 0.03f, 0.05f, 0.45f));
        }

        // 图上的识别标签与介绍（底部渐变压暗，保证文字可读）
        var band = new Rect(art.x, art.yMax - 58f, art.width, 58f);
        Fill(new Rect(band.x, band.y, band.width, 20f), new Color(0f, 0f, 0f, 0.20f));
        Fill(new Rect(band.x, band.y + 20f, band.width, 24f), new Color(0f, 0f, 0f, 0.55f));
        Fill(new Rect(band.x, band.y + 44f, band.width, 14f), new Color(0f, 0f, 0f, 0.72f));

        string hex = Hex(UiFeedback.RarityColor(def.rarity));
        GUI.Label(new Rect(band.x + 10f, band.y + 2f, band.width - 60f, 20f),
            $"<color={hex}>{def.shortName}</color>  <color=#93A3B1>{def.rarity}</color>", cardTitleStyle);
        GUI.Label(new Rect(band.x + 10f, band.y + 22f, band.width - 20f, 18f),
            $"<color=#D9E3EC>{(entry != null ? entry.tagline : def.perk)}</color>", cardTagStyle);

        // 放大镜：右上角，点开 360° 查看器
        var zoom = new Rect(art.xMax - 38f, art.y + 8f, 30f, 30f);
        bool hover = zoom.Contains(Event.current.mousePosition);
        bool ready = ShipVisuals.HasModel(def.id);
        Fill(zoom, new Color(0.03f, 0.05f, 0.08f, hover ? 0.92f : 0.72f));
        Hollow(zoom, ready ? UiTheme.BorderActive : UiTheme.Alpha(UiTheme.BorderSoft, 0.5f), 1f);

        var iconColor = GUI.color;
        GUI.color = ready ? (hover ? Color.white : new Color(0.80f, 0.90f, 0.97f)) : new Color(0.42f, 0.48f, 0.54f);
        if (magnifier != null)
        {
            GUI.DrawTexture(new Rect(zoom.x + 7f, zoom.y + 7f, 16f, 16f), magnifier, ScaleMode.ScaleToFit, true);
        }
        GUI.color = iconColor;

        if (GUI.Button(zoom, GUIContent.none, GUIStyle.none))
        {
            if (ShipViewerScreen.Show(def.id))
            {
                UiFeedback.PanelOpened();
            }
            else
            {
                Notice($"{def.displayName} 的 3D 模型制作中，查看器随后接入");
            }
        }

        // 信息区：拥有状况 + 一句介绍
        GUI.Label(new Rect(info.x + 10f, info.y + 2f, info.width - 20f, 18f),
            $"<color=#7F97A6>拥有 {progress.GetOwned(index)}    可编入 {progress.Available(index)}</color>", SmallStyle);
        GUI.Label(new Rect(info.x + 10f, info.y + 20f, info.width - 20f, info.height - 24f),
            $"<color=#93A3B1>{(entry != null ? entry.intro : def.perk)}</color>", cardIntroStyle);

        // 点击插图/卡面即编入当前槽位
        if (GUI.Button(new Rect(card.x, card.y, card.width, info.y - card.y), GUIContent.none, GUIStyle.none))
        {
            progress.AssignModel(progress.CursorSlot, index);
        }
    }

    void Notice(string text)
    {
        notice = text;
        noticeUntil = Time.unscaledTime + 3.5f;
    }
}
