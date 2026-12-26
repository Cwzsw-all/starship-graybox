using UnityEngine;

/// <summary>
/// 独立抽奖界面：显示碎片、卡池概率与最近一次结果，Space/Enter 抽 1 次，T/Esc 关闭。
/// </summary>
[DefaultExecutionOrder(110)]
public class DrawScreen : ScreenPanel
{
    public Progression progress;

    protected override bool IsPanelOpen => progress != null && progress.DrawOpen;

    protected override float DimAlpha => 0.88f;
    protected override float PanelInset => 80f;
    protected override float MaxPanelWidth => 960f;
    protected override float MaxPanelHeight => 660f;

    protected override void DrawPage(int page)
    {
        float w = PanelRect.width;
        float h = PanelRect.height;
        float x = PanelRect.x;
        float y = PanelRect.y;

        GUI.Label(new Rect(x, y + 18f, w, 44f), $"<color={UiTheme.HexAmber}>补 给 抽 奖</color>", TitleStyle);
        GUI.Label(new Rect(x, y + 62f, w, 24f),
            $"<color={UiTheme.HexCyan}>每 {progress.fragmentsPerDraw} 碎片抽取 1 艘战舰 · 可重复获得，可同时编入舰队</color>",
            CenterStyle);

        // 碎片与抽取次数
        float innerX = x + 44f;
        float innerW = w - 88f;
        Fill(new Rect(innerX, y + 100f, innerW, 62f), new Color(0.05f, 0.10f, 0.16f, 0.95f));
        Hollow(new Rect(innerX, y + 100f, innerW, 62f), UiTheme.BorderStrong, 1f);
        Fill(new Rect(innerX, y + 100f, 3f, 62f), UiTheme.Alpha(UiTheme.Cyan, 0.8f));
        GUI.Label(new Rect(innerX, y + 106f, innerW, 30f),
            $"碎片  <color={UiTheme.HexAmber}>{progress.Fragments}</color> / {progress.fragmentsPerDraw}    " +
            $"已抽  <color={UiTheme.HexAmber}>{progress.DrawCount}</color> 次", CenterStyle);
        GUI.Label(new Rect(innerX, y + 136f, innerW, 22f),
            $"<color={UiTheme.HexMuted}>机库 {progress.TotalOwned} 艘 · {progress.DistinctOwned} 种型号</color>", CenterStyle);

        // 卡池
        GUI.Label(new Rect(innerX, y + 174f, innerW, 22f), "卡 池 概 率", SmallStyle);

        int totalWeight = 0;
        foreach (var card in progress.pool) totalWeight += Mathf.Max(1, card.weight);

        float rowY = y + 198f;
        const float rowH = 44f;
        const float rowGap = 6f;

        for (int i = 0; i < progress.pool.Count; i++)
        {
            var def = progress.pool[i];
            var rect = new Rect(innerX, rowY + i * (rowH + rowGap), innerW, rowH);
            DrawRow(rect, false);

            string hex = Hex(UiFeedback.RarityColor(def.rarity));
            float chance = 100f * Mathf.Max(1, def.weight) / Mathf.Max(1, totalWeight);
            GUI.Label(new Rect(rect.x + 16f, rect.y, rect.width - 32f, rect.height),
                $"<color={hex}>{def.displayName}</color>    <color=#7F97A6>{def.rarity} · {chance:F1}%</color>", BodyStyle);
            GUI.Label(new Rect(rect.xMax - 200f, rect.y, 184f, rect.height),
                $"<color=#8FB8C8>拥有 {progress.GetOwned(i)}</color>", SmallStyle);
        }

        // 最近结果
        float resultY = rowY + progress.pool.Count * (rowH + rowGap) + 6f;
        bool fresh = progress.LastCard != null && Time.unscaledTime - progress.LastDrawTime < 4f;
        Fill(new Rect(innerX, resultY, innerW, 66f), new Color(0.06f, 0.11f, 0.17f, 0.95f));
        Hollow(new Rect(innerX, resultY, innerW, 66f),
            fresh ? new Color(1f, 0.83f, 0.47f, 0.95f) : new Color(0.16f, 0.34f, 0.48f, 0.7f), 1f);

        if (progress.LastCard != null && fresh)
        {
            string hex = Hex(UiFeedback.RarityColor(progress.LastCard.rarity));
            GUI.Label(new Rect(innerX, resultY + 8f, innerW, 30f),
                $"<color={hex}>获得  {progress.LastCard.displayName}</color>", BigStyle);
            GUI.Label(new Rect(innerX, resultY + 40f, innerW, 22f),
                $"<color=#BFE8B0>当前拥有 {progress.LastCardOwned} 艘 · 已加入机库</color>", CenterStyle);
        }
        else
        {
            GUI.Label(new Rect(innerX, resultY, innerW, 66f),
                "<color=#7F97A6>尚无抽取结果</color>", CenterStyle);
        }

        bool canDraw = progress.Fragments >= progress.fragmentsPerDraw;
        string drawKey = InputBindings.KeyName(GameAction.OpenDraw);
        string hint = canDraw
            ? $"<color={UiTheme.HexAmber}>Space / Enter 抽 1 次        {drawKey} / Esc 关闭</color>"
            : $"<color={UiTheme.HexSecondary}>碎片不足（{progress.Fragments}/{progress.fragmentsPerDraw}），击毁敌舰可获得碎片</color>";
        DrawPanelFooter(hint);
    }
}
