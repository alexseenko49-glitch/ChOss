using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChOss;

/// Интерфейс: Колесо Конца, счётчики, органы пешки, инвентарь, меню и экраны.
public partial class GameState
{
    float U => MathF.Max(0.75f, sh / 900f);   // масштаб интерфейса

    void DrawHud()
    {
        float u = U;
        DrawStats(u);
        DrawOrgans(u);
        DrawInventory(u);

        if (Input.Touch) DrawTouchButtons(u);
        else
        {
            Input.Buttons.Clear();
            RegisterSlots(u);
            DrawKeysHint(u);
        }

        // ---- сообщение
        if (MsgT > 0 && Msg.Length > 0 && Scr == Screen.Play && WPhase == WheelPhase.Idle && !BrainDead)
        {
            float a = Math.Clamp(MsgT / 0.5f, 0, 1);
            float fs = 21 * u;
            var lines = Wrap(Assets.Ui, Msg, fs, MathF.Min(sw * 0.46f, 640 * u));
            float w = lines.Max(l => Measure(Assets.Ui, l, fs)) + 44 * u, h = lines.Count * fs * 1.3f + 22 * u;
            var r = new Rect(sw / 2 - w / 2, sh - 150 * u - h, w, h);
            Panel(r, a * 0.95f, A(MsgColor, 0.45f));
            for (int i = 0; i < lines.Count; i++)
                Text(Assets.Ui, lines[i], sw / 2, r.Y + 11 * u + i * fs * 1.3f, fs, A(MsgColor, a), 1);
        }

        // ---- конец света / вода
        if (W.DoomTurns > 0)
        {
            float fs = 22 * u;
            string s = $"ПУСТОТА НАСТУПАЕТ: ещё {W.DoomTurns} {Names.Plural(W.DoomTurns, "ход", "хода", "ходов")}";
            float w = Measure(Assets.UiBold, s, fs) + 44 * u;
            var r = new Rect(sw / 2 - w / 2, 18 * u, w, 66 * u);
            Panel(r, 1, new Color(255, 80, 90, 200));
            Text(Assets.UiBold, s, sw / 2, r.Y + 10 * u, fs, new Color(255, 200, 200, 255), 1);
            int gap = Math.Max(0, PR - W.VoidRow - 1);
            Text(Assets.Ui, $"между вами и пустотой {gap} {Names.Plural(gap, "ряд", "ряда", "рядов")}", sw / 2, r.Y + 38 * u, 16 * u, new Color(255, 170, 170, 255), 1);
        }
        else if (W.Big && W.IsWater(PC, PR) && Scr == Screen.Play)
        {
            string s = SwimPending ? "В воде: следующий шаг доплывёт до клетки впереди" : "В воде: шаг вперёд займёт два хода";
            float w = Measure(Assets.UiBold, s, 19 * u) + 40 * u;
            Panel(new Rect(sw / 2 - w / 2, 18 * u, w, 40 * u), 1, new Color(120, 190, 255, 200));
            Text(Assets.UiBold, s, sw / 2, 27 * u, 19 * u, new Color(170, 215, 255, 255), 1);
        }

        // ---- найденный предмет
        if (PickT < 1.6f)
        {
            float t = PickT / 1.6f, a = t < 0.8f ? 1 : (1 - t) / 0.2f;
            float y = sh * 0.42f - t * 60 * u, d = 110 * u * (1 + 0.15f * MathF.Sin(MathF.Min(1, t * 3) * MathF.PI));
            Gx.DrawCircleV(new Vector2(sw / 2, y), d * 0.8f, new Color(120, 200, 255, (int)(60 * a)));
            Tex(Assets.T(Items.Tex(PickItem)), sw / 2, y, d, d, A(Color.White, a));
            Text(Assets.Head, Items.Name(PickItem).ToUpperInvariant(), sw / 2, y + d * 0.55f, 26 * u, A(Cream, a), 1);
        }

        DrawWheel(u);
        if (BrainDead && Scr == Screen.Play) DrawWhoWaiting(Math.Clamp(BrainDeadT / 1.2f, 0, 1));
    }

    // -------------------------------------------------------------- счётчики
    void DrawStats(float u)
    {
        float w = 310 * u, h = 196 * u;
        var r = new Rect(sw - w - 18 * u, 18 * u, w, h);
        Panel(r);
        float x = r.X + 22 * u, y = r.Y + 16 * u, half = (w - 44 * u) / 2;
        Text(Assets.Ui, "ХОД", x, y, 14 * u, new Color(150, 180, 210, 255), 0, false);
        Text(Assets.Ui, "КЛЕТКА", x + half + 8 * u, y, 14 * u, new Color(150, 180, 210, 255), 0, false);
        Text(Assets.Head, Turn.ToString(), x, y + 18 * u, 38 * u, Cream);
        Text(Assets.Head, W.Cell(PC, Math.Max(1, Math.Min(PR, W.Big ? W.Rows : 8))), x + half + 8 * u, y + 18 * u, 38 * u, Gold);
        y += 72 * u;
        if (W.Big)
        {
            int left = W.Rows - PR;
            Text(Assets.Ui, "ДО КРАЯ ДОСКИ", x, y, 14 * u, new Color(150, 180, 210, 255), 0, false);
            Text(Assets.UiBold, left + " " + Names.Plural(left, "ряд", "ряда", "рядов"), r.X + w - 22 * u, y - 2 * u, 17 * u, Cream, 2, false);
            Bar(x, y + 22 * u, w - 44 * u, 8 * u, (PR - 9) / (float)(W.Rows - 9), Gold);
        }
        else
        {
            Text(Assets.Ui, "МАЛАЯ ДОСКА 8 × 8", x, y, 14 * u, new Color(150, 180, 210, 255), 0, false);
            Text(Assets.UiBold, "выйдите за край", r.X + w - 22 * u, y - 2 * u, 17 * u, Cream, 2, false);
            Bar(x, y + 22 * u, w - 44 * u, 8 * u, (PR - 2) / 7f, Gold);
        }
        y += 44 * u;
        Text(Assets.Ui, $"Съедено: {Captures}", x, y, 17 * u, Cream, 0, false);
        Text(Assets.Ui, $"Рекорд: {Record.BestRows}", r.X + w - 22 * u, y, 17 * u, new Color(150, 180, 210, 255), 2, false);
        // активные эффекты
        y += 26 * u;
        float ex = x;
        void Effect(string tex, string label, Color c)
        {
            Tex(Assets.T(tex), ex + 10 * u, y + 10 * u, 22 * u, 22 * u, Color.White);
            Text(Assets.UiBold, label, ex + 24 * u, y + 1 * u, 14 * u, c, 0, false);
            ex += 34 * u + Measure(Assets.UiBold, label, 14 * u);
        }
        if (ShieldOn) Effect("item_shield", "щит", new Color(150, 210, 255, 255));
        if (JumpReady) Effect("item_jump", "прыжок", new Color(150, 240, 180, 255));
        if (W.FrozenTurns > 0) Effect("item_time", "время ×" + W.FrozenTurns, new Color(210, 170, 255, 255));
    }

    // -------------------------------------------------------------- органы пешки
    static readonly (float x1, float y1, float x2, float y2)[] Cracks =
    {
        (128, 40, 112, 62), (112, 62, 120, 84), (150, 46, 166, 68), (166, 68, 158, 92), (96, 70, 80, 82),
        (176, 76, 190, 66), (120, 84, 104, 98), (158, 92, 172, 100), (128, 40, 138, 30), (80, 82, 74, 64),
    };

    string Mood()
    {
        if (BrainDead) return "сломалась";
        if (W.Aiming(PC, PR).Any()) return "под прицелом!";
        if (Brain < 30) return "мозг трещит";
        if (W.IsWater(PC, PR)) return Air < 30 ? "задыхается" : "плывёт";
        if (SkipStreak >= 2) return "скучает…";
        if (MouthT < 1.2f) return "жуёт";
        if (Heart > 95) return "тревога";
        return "спокойна";
    }

    void DrawOrgans(float u)
    {
        float w = 330 * u, h = 300 * u;
        var r = new Rect(sw - w - 18 * u, sh - h - 18 * u, w, h);
        Panel(r);
        Text(Assets.Head, "ОРГАНЫ ПЕШКИ", r.X + 18 * u, r.Y + 12 * u, 18 * u, Gold, 0, false);

        float k = 240 * u / 384f;
        float ax = r.X + 12 * u, ay = r.Y + 44 * u;
        Vector2 P(float x, float y) => new(ax + x * k, ay + y * k);
        Tex(Assets.T("anatomy_pawn"), ax + 128 * k, ay + 192 * k, 256 * k, 384 * k, Color.White);

        // лёгкие (дышат; синеют без воздуха)
        float breath = 1 + 0.06f * MathF.Sin(Time * (W.IsWater(PC, PR) ? 5 : 2.4f));
        float airK = Air / 100f;
        var lungCol = new Color((int)(255 * (0.55f + 0.45f * airK)), (int)(255 * (0.6f + 0.4f * airK)), 255, 255);
        var lp = P(86, 238); var rp = P(170, 238);
        Gx.DrawTexturePro(Assets.T("organ_lung"), new Rect(0, 0, 60, 96), new Rect(lp.X, lp.Y, 56 * k * breath, 90 * k * breath), new Vector2(28 * k * breath, 45 * k * breath), 0, lungCol);
        Gx.DrawTexturePro(Assets.T("organ_lung"), new Rect(0, 0, -60, 96), new Rect(rp.X, rp.Y, 56 * k * breath, 90 * k * breath), new Vector2(28 * k * breath, 45 * k * breath), 0, lungCol);

        // сердце (бьётся с частотой пульса)
        float ph = Time * Heart / 60f;
        float beat = MathF.Exp(-(ph % 1) * 7) + 0.5f * MathF.Exp(-((ph + 0.7f) % 1) * 9);
        float hs = 44 * k * (1 + 0.14f * beat);
        var hp = P(128, 226);
        Tex(Assets.T("organ_heart"), hp.X, hp.Y, hs, hs, Color.White);

        // желудок с проглоченными фигурами
        var sp = P(128, 306);
        Tex(Assets.T("organ_stomach"), sp.X, sp.Y, 112 * k, 69 * k, Color.White);
        int n = Math.Min(Stomach.Count, 8);
        for (int i = 0; i < n; i++)
        {
            var t = Stomach[Stomach.Count - 1 - i];
            float px = sp.X + (i % 4 - 1.5f) * 18 * k, py = sp.Y + (i / 4 - 0.5f) * 22 * k + 4 * k;
            Tex(Assets.T("piece_black_" + t.ToString().ToLowerInvariant()), px, py, 16 * k, 24 * k, Color.White);
        }

        // мозг: серее и в трещинах, когда его ломают пропуски
        var bp = P(128, 66);
        float bk = Brain / 100f;
        var brainCol = BrainHitT < 0.35f ? new Color(255, 120, 120, 255) : new Color((int)(160 + 95 * bk), (int)(150 + 105 * bk), (int)(160 + 95 * bk), 255);
        float shake = BrainHitT < 0.35f ? MathF.Sin(Time * 80) * 3 * k : 0;
        Tex(Assets.T("organ_brain"), bp.X + shake, bp.Y, 124 * k, 82 * k, brainCol);
        int cracks = (int)MathF.Round((1 - bk) * Cracks.Length);
        for (int i = 0; i < cracks; i++)
        {
            var (x1, y1, x2, y2) = Cracks[i];
            var p1 = P(x1, y1); var p2 = P(x2, y2);
            float len = Vector2.Distance(p1, p2);
            float ang = MathF.Atan2(p2.Y - p1.Y, p2.X - p1.X) * 180 / MathF.PI;
            Gx.DrawTexturePro(Gx.Pixel, new Rect(0, 0, 1, 1), new Rect(p1.X + shake, p1.Y, len, 2.2f * u), new Vector2(0, 0.5f), ang, new Color(90, 10, 20, 230));
        }

        // глаза следят за ближайшим врагом
        var target = new Vector2(0, -1);
        Enemy near = null; float best = 99;
        foreach (var e in W.Enemies)
        {
            if (e.Dying || e.Appear < 0.5f) continue;
            float dd = MathF.Abs(e.C - PC) + MathF.Abs(e.R - PR);
            if (dd < best) { best = dd; near = e; }
        }
        if (near != null) { target = new Vector2(near.C - PC, -(near.R - PR)); target.Normalize(); }
        bool blink = (Time % 4.1f) < 0.12f;
        foreach (float ex in new[] { 100f, 156f })
        {
            var e = P(ex, 112);
            Gx.DrawCircleV(e, 13 * k, Color.White);
            if (BrainDead)
            {
                Gx.DrawTexturePro(Gx.Pixel, new Rect(0, 0, 1, 1), new Rect(e.X - 8 * k, e.Y, 16 * k, 2.5f * u), new Vector2(0, 0.5f), 45, new Color(30, 30, 40, 255));
                Gx.DrawTexturePro(Gx.Pixel, new Rect(0, 0, 1, 1), new Rect(e.X - 8 * k, e.Y, 16 * k, 2.5f * u), new Vector2(0, 0.5f), -45, new Color(30, 30, 40, 255));
            }
            else if (blink || SkipStreak >= 3)
                Gx.DrawRectangle((int)(e.X - 13 * k), (int)(e.Y - 13 * k), (int)(26 * k), (int)((blink ? 24 : 12) * k), new Color(200, 220, 240, 255));
            else
                Gx.DrawCircleV(e + target * 6 * k, 6 * k, new Color(30, 40, 70, 255));
        }

        // рот: жуёт после взятия, зевает от скуки, кричит под прицелом
        var m = P(128, 146);
        bool aimed = W.Big && W.Aiming(PC, PR).Any();
        if (MouthT < 1.2f)
        {
            float o = MathF.Abs(MathF.Sin(MouthT * 14)) * 10 * k + 3 * k;
            Gx.DrawRectangleRounded(new Rect(m.X - 16 * k, m.Y - o / 2, 32 * k, o), 1f, 6, new Color(120, 20, 40, 255));
        }
        else if (SkipStreak >= 2 || BrainDead)
        {
            float o = (14 + MathF.Sin(Time * 2) * 4) * k;
            Gx.DrawRectangleRounded(new Rect(m.X - o * 0.6f, m.Y - o / 2, o * 1.2f, o), 1f, 6, new Color(110, 20, 40, 255));
        }
        else if (aimed)
            Gx.DrawCircleV(m, 8 * k, new Color(120, 20, 40, 255));
        else
            Gx.DrawRectangleRounded(new Rect(m.X - 16 * k, m.Y - 2 * k, 32 * k, 4 * k), 1f, 6, new Color(120, 40, 60, 255));

        // подписи
        float lx = r.X + 178 * u, ly = r.Y + 50 * u, lw = w - 196 * u;
        void Row(string name, string val, float? bar, Color col)
        {
            Text(Assets.Ui, name, lx, ly, 14 * u, new Color(150, 180, 210, 255), 0, false);
            Text(Assets.UiBold, val, lx + lw, ly - 1 * u, 15 * u, col, 2, false);
            if (bar.HasValue) Bar(lx, ly + 19 * u, lw, 6 * u, bar.Value, col);
            ly += bar.HasValue ? 38 * u : 26 * u;
        }
        var brainC = Brain > 60 ? new Color(120, 230, 160, 255) : Brain > 30 ? new Color(255, 210, 100, 255) : new Color(255, 100, 110, 255);
        Row("Мозг", $"{Brain:0}%", Brain / 100f, brainC);
        Row("Лёгкие", $"{Air:0}%", Air / 100f, new Color(120, 190, 255, 255));
        Row("Сердце", $"{Heart:0} уд/мин", null, Heart > 110 ? new Color(255, 120, 130, 255) : Cream);
        Row("Желудок", $"{Stomach.Count} {Names.Plural(Stomach.Count, "фигура", "фигуры", "фигур")}", null, Cream);
        Row("Состояние", Mood(), null, Gold);
    }

    // -------------------------------------------------------------- инвентарь
    Rect SlotRect(int i, float u)
    {
        float slot = 70 * u, gap = 12 * u;
        float total = slot * 4 + gap * 3;
        return new Rect(sw / 2 - total / 2 + i * (slot + gap), sh - slot - 26 * u, slot, slot);
    }

    void RegisterSlots(float u)
    {
        if (Scr != Screen.Play || PDying) return;
        for (int i = 0; i < 4; i++) Input.Buttons[Act.Item1 + i] = SlotRect(i, u);
    }

    void DrawInventory(float u)
    {
        var r0 = SlotRect(0, u); var r3 = SlotRect(3, u);
        var bg = new Rect(r0.X - 14 * u, r0.Y - 34 * u, r3.X + r3.Width - r0.X + 28 * u, r0.Height + 46 * u);
        Panel(bg);
        Text(Assets.Head, "ИНВЕНТАРЬ", bg.X + 14 * u, bg.Y + 9 * u, 15 * u, Gold, 0, false);
        string hint = Input.Touch ? "коснитесь предмета" : "клавиши 1–4";
        Text(Assets.Ui, hint, bg.X + bg.Width - 14 * u, bg.Y + 10 * u, 13 * u, new Color(150, 180, 210, 255), 2, false);
        for (int i = 0; i < 4; i++)
        {
            var r = SlotRect(i, u);
            bool hov = Input.Hovered.Contains(Act.Item1 + i) || (!Input.Touch && Input.HoverIn(r));
            Gx.DrawRectangleRounded(r, 0.25f, 6, hov ? new Color(60, 90, 130, 230) : new Color(26, 36, 56, 230));
            Gx.DrawRectangleRoundedLines(r, 0.25f, 6, Inv[i] != null ? new Color(130, 200, 255, 200) : new Color(130, 200, 255, 60));
            if (Inv[i] is ItemType it)
                Tex(Assets.T(Items.Tex(it)), r.X + r.Width / 2, r.Y + r.Height / 2, r.Width * 0.78f, r.Height * 0.78f, Color.White);
            Text(Assets.UiBold, (i + 1).ToString(), r.X + 6 * u, r.Y + 3 * u, 13 * u, new Color(150, 180, 210, 220), 0, false);
            if (hov && Inv[i] is ItemType ht)
            {
                string tip = Items.Name(ht) + ": " + Items.Info(ht);
                float tw = Measure(Assets.Ui, tip, 15 * u) + 24 * u;
                var tr = new Rect(MathF.Min(sw - tw - 10, MathF.Max(10, r.X + r.Width / 2 - tw / 2)), bg.Y - 40 * u, tw, 32 * u);
                Panel(tr);
                Text(Assets.Ui, tip, tr.X + 12 * u, tr.Y + 7 * u, 15 * u, Cream, 0, false);
            }
        }
    }

    void DrawKeysHint(float u)
    {
        if (Scr != Screen.Play) return;
        float fs = 15 * u;
        (string k, string l)[] keys = { ("W", "вперёд"), ("Q", "атака"), ("R", "ждать"), ("1–4", "предметы"), ("Esc", "меню") };
        float x = 18 * u, y = sh - 18 * u - keys.Length * 34 * u;
        foreach (var (k, label) in keys)
        {
            float kw = MathF.Max(34 * u, Measure(Assets.UiBold, k, fs) + 14 * u);
            Gx.DrawRectangleRounded(new Rect(x, y, kw, 28 * u), 0.35f, 6, new Color(230, 240, 255, 230));
            Text(Assets.UiBold, k, x + kw / 2, y + 5 * u, fs, new Color(20, 30, 50, 255), 1, false);
            Text(Assets.Ui, label, x + kw + 8 * u, y + 5 * u, fs, Cream);
            y += 34 * u;
        }
    }

    /// Сенсорные кнопки: слева — Атака и Пропуск, справа (над органами) — Вперёд.
    void DrawTouchButtons(float u)
    {
        Input.Buttons.Clear();
        if (Scr != Screen.Play || PDying) return;
        RegisterSlots(u);
        float r1 = MathF.Min(sh * 0.12f, 120), r2 = r1 * 0.8f;
        var fwd = new Vector2(sw - 18 * u - 165 * u, (18 * u + 196 * u + (sh - 318 * u)) / 2);
        var atk = new Vector2(30 + r2 + 10, sh - 40 - r2 - r2 * 2.3f);
        var skp = new Vector2(30 + r2 + 10, sh - 40 - r2);
        var tgt = AttackTarget();
        void Btn(Act act, Vector2 c, float r, string label, Color col, bool active)
        {
            Input.Buttons[act] = new Rect(c.X - r * 1.1f, c.Y - r * 1.1f, r * 2.2f, r * 2.2f);
            bool held = Input.Hovered.Contains(act);
            float a = active ? 1f : 0.5f;
            Gx.DrawCircleV(c + new Vector2(0, 4), r, new Color(0, 0, 0, (int)(90 * a)));
            Gx.DrawCircleV(c, r, new Color(12, 18, 32, (int)(215 * a)));
            Gx.DrawCircleV(c, r * (held ? 0.95f : 0.88f), A(col, held ? 0.85f : 0.5f * a));
            Gx.DrawCircleLinesV(c, r, A(new Color(160, 215, 255, 255), a));
            Text(Assets.Head, label, c.X, c.Y - r * 0.16f, r * 0.3f, A(Cream, a), 1);
        }
        bool free = (W.Passable(PC, PR + 1) && W.At(PC, PR + 1) == null) || !W.Big;
        Btn(Act.Forward, fwd, r1, "ВПЕРЁД", new Color(60, 160, 110, 255), free);
        Btn(Act.Attack, atk, r2, "АТАКА", new Color(200, 60, 70, 255), tgt != null);
        Btn(Act.Skip, skp, r2, "ЖДАТЬ", new Color(90, 100, 130, 255), true);
    }

    void DrawDoomTint()
    {
        if (W.DoomTurns <= 0) return;
        float p = 0.5f + 0.5f * MathF.Sin(Time * 3);
        int a = (int)(60 + 50 * p);
        Gx.DrawRectangleGradientV(0, 0, (int)sw, (int)(sh * 0.25f), new Color(120, 0, 0, a), new Color(120, 0, 0, 0));
        Gx.DrawRectangleGradientV(0, (int)(sh * 0.7f), (int)sw, (int)(sh * 0.3f), new Color(120, 0, 0, 0), new Color(150, 0, 0, a + 30));
    }

    /// «КОГО ЖДЁМ?» — когда мозг сломался от ожидания.
    void DrawWhoWaiting(float a)
    {
        Gx.DrawRectangle(0, 0, (int)sw, (int)sh, new Color(10, 0, 8, (int)(140 * a)));
        float fs = MathF.Min(MathF.Min(sh * 0.17f, 150), sw * 0.085f);
        string t = "КОГО ЖДЁМ?";
        float wob = MathF.Sin(Time * 2) * 2;
        for (int i = 6; i >= 1; i--)
            Text(Assets.Fancy, t, sw / 2 + MathF.Sin(i + Time) * 2, sh * 0.36f + wob, fs + i * 2, new Color(255, 60, 110, (int)(22 * a)), 1, false);
        Text(Assets.Fancy, t, sw / 2 + 4, sh * 0.36f + wob + 6, fs, new Color(40, 0, 20, (int)(200 * a)), 1, false);
        Text(Assets.Fancy, t, sw / 2, sh * 0.36f + wob, fs, new Color(255, 214, 230, (int)(255 * a)), 1, false);
    }

    void DrawWheel(float u)
    {
        float small = 188 * u;
        var corner = new Vector2(24 * u + small / 2, 24 * u + small / 2 + 10 * u);
        float bigD = MathF.Min(sh * 0.66f, 620);
        var center = new Vector2(sw / 2, sh * 0.44f);

        float k = 0;
        switch (WPhase)
        {
            case WheelPhase.Grow: k = Smooth(WT / 0.7f); break;
            case WheelPhase.Spin: case WheelPhase.Show: k = 1; break;
            case WheelPhase.Shrink: k = 1 - Smooth(WT / 0.7f); break;
        }
        if (k > 0) Gx.DrawRectangle(0, 0, (int)sw, (int)sh, new Color(0, 0, 0, (int)(150 * k)));

        // подпись под маленьким колесом
        if (k < 0.5f)
        {
            float a = 1 - k * 2;
            var r = new Rect(14 * u, 14 * u, small + 20 * u, small + 112 * u);
            Panel(r, a);
            float ty = corner.Y + small / 2 + 12 * u;
            Text(Assets.Head, "КОЛЕСО КОНЦА", corner.X, ty, 21 * u, A(Gold, a), 1);
            string sub;
            if (!W.Big) sub = "дремлет на малой доске";
            else if (WPhase != WheelPhase.Idle) sub = "вращается!";
            else
            {
                int t = (int)MathF.Ceiling(MathF.Max(0, WheelTimer));
                sub = $"вращение через {t / 60}:{t % 60:00}";
            }
            Text(Assets.Ui, sub, corner.X, ty + 28 * u, 17 * u, A(Cream, a), 1);
            if (W.Big && WPhase == WheelPhase.Idle)
                Bar(r.X + 18 * u, ty + 54 * u, r.Width - 36 * u, 6 * u, 1 - WheelTimer / WheelPeriod, new Color(255, 120, 130, 255), a);
            if (LastWheel.Length > 0)
                Text(Assets.Ui, "в прошлый раз: " + LastWheel.ToLowerInvariant(), corner.X, ty + 66 * u, 14 * u, A(new Color(170, 190, 215, 255), a), 1);
        }

        var pos = Vector2.Lerp(corner, center, k);
        float d = small + (bigD - small) * k;
        float idleRot = WPhase == WheelPhase.Idle ? MathF.Sin(Time * 0.7f) * 1.5f : 0;
        float dim = W.Big ? 1f : 0.55f;
        Tex(Assets.T("wheel"), pos.X, pos.Y, d, d, new Color((int)(255 * dim), (int)(255 * dim), (int)(255 * dim), 255), WheelRot + idleRot);
        // указатель сверху
        float pw = d * 0.085f, ph = pw * 1.5f;
        Tex(Assets.T("pointer"), pos.X, pos.Y - d / 2 + ph * 0.25f, pw, ph, Color.White, 0, 0.5f, 0.5f);

        if (WPhase == WheelPhase.Show || (WPhase == WheelPhase.Shrink && k > 0.3f))
        {
            int kind = Segments[WheelResult];
            float a = WPhase == WheelPhase.Show ? Smooth(WT / 0.4f) : k;
            Color col = kind switch
            {
                1 => new Color(255, 180, 100, 255),
                2 => new Color(120, 190, 255, 255),
                3 => new Color(255, 90, 110, 255),
                _ => Cream,
            };
            float ty = center.Y + bigD / 2 + 14;
            Text(Assets.SerifBig, SegmentName(kind) + "!", sw / 2, ty, MathF.Min(64, sh * 0.07f), A(col, a), 1);
            Text(Assets.Ui, SegmentText(kind), sw / 2, ty + MathF.Min(64, sh * 0.07f) + 4, MathF.Min(26, sh * 0.03f), A(Cream, a), 1);
        }
        else if (WPhase == WheelPhase.Spin || WPhase == WheelPhase.Grow)
        {
            Text(Assets.SerifBig, "Колесо Конца вращается…", sw / 2, center.Y + bigD / 2 + 14, MathF.Min(48, sh * 0.055f), A(Gold, k), 1);
        }
    }

    static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // -------------------------------------------------------------- падение в пропасть
    void DrawFalling()
    {
        float dark = Math.Clamp((FallT - 1.0f) / 1.0f, 0, 1);
        if (FallT > 6.8f) dark = 1;
        Gx.DrawRectangle(0, 0, (int)sw, (int)sh, A(Color.Black, dark));
        if (FallT > 2.0f)
        {
            float a1 = Smooth((FallT - 2.0f) / 0.8f) * (1 - Smooth((FallT - 6.6f) / 0.6f));
            float a2 = Smooth((FallT - 3.6f) / 0.8f) * (1 - Smooth((FallT - 6.6f) / 0.6f));
            float fs = MathF.Min(52, sh * 0.06f);
            Text(Assets.Head, "Вы шагнули в Бездонную пропасть…", sw / 2, sh * 0.38f, fs, A(Cream, a1), 1);
            Text(Assets.Head, "…и очнулись на клетке E9 Великой доски 6000 × 6000.", sw / 2, sh * 0.38f + fs * 1.5f, fs * 0.72f, A(Gold, a2), 1);
            Text(Assets.Ui, "Союзников здесь нет. Дойдите до последнего ряда.", sw / 2, sh * 0.38f + fs * 2.6f, fs * 0.5f, A(new Color(180, 200, 225, 255), a2), 1);
            if (FallT > 3.2f && FallT < 6.6f)
                Text(Assets.Ui, (Input.Touch ? "Коснитесь экрана, чтобы продолжить" : "Enter — продолжить"), sw / 2, sh * 0.85f, fs * 0.42f, A(new Color(150, 170, 200, 255), a2), 1);
        }
    }

    // -------------------------------------------------------------- смерть и победа
    void DrawEnd(bool won)
    {
        float a = Smooth(DeadT / 0.8f);
        Gx.DrawRectangle(0, 0, (int)sw, (int)sh, new Color(4, 8, 16, (int)(185 * a)));
        float w = MathF.Min(sw * 0.7f, 860), h = MathF.Min(sh * 0.62f, 460);
        var r = new Rect(sw / 2 - w / 2, sh / 2 - h / 2, w, h);
        Panel(r, a, won ? new Color(130, 220, 160, 200) : BrainDead ? new Color(255, 90, 140, 200) : new Color(255, 100, 110, 200));
        float fs = MathF.Min(80, sh * 0.095f);
        if (BrainDead)
            Text(Assets.Fancy, "КОГО ЖДЁМ?", sw / 2, r.Y + h * 0.05f, fs * 0.95f, A(new Color(255, 190, 215, 255), a), 1);
        else
            Text(Assets.Head, won ? "ПОБЕДА!" : "ВЫ ПОГИБЛИ", sw / 2, r.Y + h * 0.07f, fs, A(won ? new Color(140, 235, 170, 255) : new Color(255, 110, 120, 255), a), 1);
        string reason = won ? "Вы дошли до последнего ряда Великой доски. Пешка стала легендой!" : DeathReason;
        var lines = Wrap(Assets.Ui, reason, fs * 0.3f, w - 80);
        float y = r.Y + h * 0.07f + fs * 1.25f;
        foreach (var l in lines) { Text(Assets.Ui, l, sw / 2, y, fs * 0.3f, A(Cream, a), 1); y += fs * 0.4f; }
        y += fs * 0.25f;
        int rows = W.Big ? Math.Max(0, PR - 9) : 0;
        // три плитки со статистикой
        float tw = (w - 100) / 3;
        string[] labels = { "ХОДОВ", "СЪЕДЕНО", "РЯДОВ ПРОЙДЕНО" };
        string[] vals = { Turn.ToString(), Captures.ToString(), rows.ToString() };
        for (int i = 0; i < 3; i++)
        {
            var tr = new Rect(r.X + 40 + i * (tw + 10), y, tw, fs * 1.15f);
            Gx.DrawRectangleRounded(tr, 0.25f, 6, new Color(255, 255, 255, (int)(16 * a)));
            Text(Assets.Ui, labels[i], tr.X + tw / 2, tr.Y + fs * 0.12f, fs * 0.2f, A(new Color(150, 180, 210, 255), a), 1, false);
            Text(Assets.Head, vals[i], tr.X + tw / 2, tr.Y + fs * 0.38f, fs * 0.5f, A(Cream, a), 1, false);
        }
        y += fs * 1.35f;
        string rec = NewRecord ? $"Новый рекорд: {Record.BestRows} {Names.Plural(Record.BestRows, "ряд", "ряда", "рядов")}!" : $"Рекорд: {Record.BestRows} {Names.Plural(Record.BestRows, "ряд", "ряда", "рядов")}";
        Text(Assets.UiBold, rec, sw / 2, y, fs * 0.28f, A(NewRecord ? new Color(255, 220, 120, 255) : Gold, a), 1);
        string hint = Input.Touch ? "Коснитесь экрана — заново     «Назад» — в меню" : "Enter — заново     Esc — в меню";
        Text(Assets.Ui, hint, sw / 2, r.Y + h - fs * 0.55f, fs * 0.25f, A(new Color(170, 190, 215, 255), a), 1);
    }

    // -------------------------------------------------------------- главное меню
    void MenuBackground()
    {
        Gx.Clear(new Color(6, 10, 20));
        // доска уходит вдаль: ряды белых и голубых клеток медленно едут вниз
        float tile = sh * 0.12f;
        float scroll = (Time * 0.35f) % 2;
        for (int j = -2; j < (int)(sh / tile) + 3; j++)
            for (int i = -1; i < (int)(sw / tile) + 2; i++)
            {
                bool light = ((i + j) & 1) == 0;
                float y = (j + scroll - 2) * tile;
                var t = Assets.T((light ? "tile_light_" : "tile_dark_") + ((i * 7 + j * 3) & 3));
                Gx.DrawTexturePro(t, new Rect(0, 0, 128, 128), new Rect(i * tile, y, tile + 1, tile + 1), Vector2.Zero, 0, Color.White);
            }
        // затемнение: сверху почти чёрное, по краям виньетка
        Gx.DrawRectangle(0, 0, (int)sw, (int)sh, new Color(6, 12, 26, 150));
        Gx.DrawRectangleGradientV(0, 0, (int)sw, (int)(sh * 0.6f), new Color(4, 8, 18, 255), new Color(4, 8, 18, 0));
        Gx.DrawRectangleGradientV(0, (int)(sh * 0.75f), (int)sw, (int)(sh * 0.25f), new Color(4, 8, 18, 0), new Color(4, 8, 18, 200));
        // фигуры по бокам
        float s = sh / 900f;
        void Piece(string tex, float x, float y, float sc, float a)
        {
            Tex(Assets.T("shadow"), x, y, 110 * s * sc, 36 * s * sc, A(Color.White, a * 0.8f));
            var t = Assets.T(tex);
            Gx.DrawTexturePro(t, new Rect(0, 0, t.Width, t.Height), new Rect(x, y, 128 * s * 1.6f * sc, 192 * s * 1.6f * sc),
                new Vector2(64 * s * 1.6f * sc, 165 * s * 1.6f * sc), 0, A(Color.White, a));
        }
        float breathe = MathF.Sin(Time * 1.4f) * 4 * s;
        Piece("piece_black_knight", sw * 0.11f, sh * 0.80f, 1.25f, 0.9f);
        Piece("piece_black_queen", sw * 0.21f, sh * 0.86f, 1.45f, 0.95f);
        Piece("piece_black_rook", sw * 0.79f, sh * 0.86f, 1.35f, 0.95f);
        Piece("piece_white_pawn", sw * 0.89f, sh * 0.82f + breathe, 1.55f, 1f);
    }

    void DrawMenu()
    {
        MenuBackground();
        float u = U;
        float logoW = MathF.Min(sw * 0.55f, 720 * u);
        float glow = 0.85f + 0.15f * MathF.Sin(Time * 1.6f);
        Tex(Assets.T("logo"), sw / 2, sh * 0.2f, logoW, logoW / 3f, A(Color.White, glow));

        if (HowTo) { DrawHowTo(u); return; }

        var items = MenuItems;
        float bw = 380 * u, bh = 64 * u, gap = 16 * u;
        float y0 = sh * 0.42f;
        MenuRects.Clear();
        for (int i = 0; i < items.Length; i++)
        {
            var r = new Rect(sw / 2 - bw / 2, y0 + i * (bh + gap), bw, bh);
            MenuRects[i] = r;
            bool sel = i == MenuSel && !Input.Touch;
            float pulse = sel ? 0.5f + 0.5f * MathF.Sin(Time * 4) : 0;
            if (i == 0)
            {
                Gx.DrawRectangleRounded(new Rect(r.X, r.Y + 5, r.Width, r.Height), 0.5f, 8, new Color(0, 0, 0, 110));
                Gx.DrawRectangleRounded(r, 0.5f, 8, new Color((int)(70 + 30 * pulse), (int)(150 + 30 * pulse), 240, 255));
                Gx.DrawRectangleGradientV((int)(r.X + r.Height / 2), (int)r.Y + 3, (int)(r.Width - r.Height), (int)(r.Height * 0.45f), new Color(255, 255, 255, 70), new Color(255, 255, 255, 0));
                Text(Assets.Head, items[i], r.X + r.Width / 2, r.Y + r.Height * 0.2f, r.Height * 0.48f, Color.White, 1);
            }
            else
            {
                Gx.DrawRectangleRounded(r, 0.5f, 8, sel ? new Color(40, 66, 104, 235) : new Color(16, 24, 40, 220));
                Gx.DrawRectangleRoundedLines(r, 0.5f, 8, sel ? new Color(150, 215, 255, 255) : new Color(130, 200, 255, 90));
                Text(Assets.Head, items[i], r.X + r.Width / 2, r.Y + r.Height * 0.24f, r.Height * 0.4f, sel ? Color.White : Cream, 1);
            }
        }
        float y = y0 + items.Length * (bh + gap) + 10 * u;
        if (Record.BestRows > 0)
            Text(Assets.UiBold, $"Рекорд: {Record.BestRows} {Names.Plural(Record.BestRows, "ряд", "ряда", "рядов")} Великой доски · съедено за партию: {Record.BestCaptures}", sw / 2, y, 18 * u, Gold, 1);
        else
            Text(Assets.Ui, "Вы — белая пешка. Выберитесь за край доски и дойдите до конца Великой доски 6000 × 6000.", sw / 2, y, 18 * u, Cream, 1);
        if (!Input.Touch)
            Text(Assets.Ui, "W/S или мышь — выбор     Enter — подтвердить     F11 — полный экран", sw / 2, sh - 44 * u, 15 * u, new Color(140, 165, 195, 255), 1);
        Text(Assets.Ui, "версия 0.2", sw - 16 * u, sh - 30 * u, 14 * u, new Color(120, 140, 170, 255), 2);
    }

    void DrawHowTo(float u)
    {
        float w = MathF.Min(sw * 0.82f, 1040 * u), h = MathF.Min(sh * 0.62f, 560 * u);
        var r = new Rect(sw / 2 - w / 2, sh * 0.33f, w, h);
        Panel(r);
        float x = r.X + 32 * u, y = r.Y + 24 * u, fs = 18 * u, colW = (w - 96 * u) / 2;
        Text(Assets.Head, "КАК ИГРАТЬ", x, y, 26 * u, Gold, 0, false);
        y += 46 * u;
        string[] left =
        {
            "Вы — белая пешка на клетке E2. Союзники стоят на местах, а вам нужно выбраться за край доски.",
            "За E8 — Бездонная пропасть. Шагните в неё и окажетесь на Великой доске 6000 × 6000.",
            "Пешка ходит только вперёд и бьёт по диагонали. Враги ходят только после вас.",
            "Красные клетки бьют враги. Красный «!» над фигурой: она ударит следующим ходом.",
        };
        string[] right =
        {
            "Сундуки дают предметы: щит, прыжок, песочные часы и таблетку для мозга.",
            "Не стойте на месте! Пропуск хода ломает мозг пешки. Сломается совсем — «КОГО ЖДЁМ?».",
            "Еда (взятые фигуры) лечит мозг. В воде кончается воздух в лёгких.",
            "Колесо Конца вращается раз в 5 минут: землетрясение, затопление или конец света.",
        };
        void Col(string[] lines, float cx)
        {
            float yy = y;
            foreach (var l in lines)
            {
                Gx.DrawCircleV(new Vector2(cx + 5 * u, yy + fs * 0.6f), 4 * u, Gold);
                foreach (var wl in Wrap(Assets.Ui, l, fs, colW - 20 * u)) { Text(Assets.Ui, wl, cx + 18 * u, yy, fs, Cream, 0, false); yy += fs * 1.3f; }
                yy += fs * 0.6f;
            }
        }
        Col(left, x); Col(right, x + colW + 32 * u);
        string keys = Input.Touch ? "ВПЕРЁД — шаг   АТАКА — удар   ЖДАТЬ — пропуск   ячейки внизу — предметы"
                                  : "W — шаг   Q — атака   R — пропуск   1–4 — предметы   Esc — меню";
        Text(Assets.UiBold, keys, r.X + w / 2, r.Y + h - 104 * u, 17 * u, Gold, 1, false);
        HowToBack = new Rect(sw / 2 - 130 * u, r.Y + h - 70 * u, 260 * u, 52 * u);
        bool hov = !Input.Touch && Input.HoverIn(HowToBack);
        Gx.DrawRectangleRounded(HowToBack, 0.5f, 8, hov ? new Color(90, 170, 250, 255) : new Color(70, 150, 240, 255));
        Text(Assets.Head, "НАЗАД", HowToBack.X + HowToBack.Width / 2, HowToBack.Y + 12 * u, 24 * u, Color.White, 1);
    }
}
