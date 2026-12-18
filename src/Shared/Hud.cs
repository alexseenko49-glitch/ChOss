using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChOss;

/// Интерфейс: Колесо Конца, счётчики, инвентарь, экраны меню, падения, смерти и победы.
public partial class GameState
{
    void DrawHud()
    {
        float u = MathF.Max(0.75f, sh / 900f);   // масштаб интерфейса

        // ---- верхний правый угол: ходы и координаты
        {
            float w = 330 * u, h = 172 * u;
            var r = new Rect(sw - w - 18 * u, 18 * u, w, h);
            Panel(r);
            float x = r.X + 26 * u, y = r.Y + 22 * u, fs = 27 * u;
            Text(Assets.UiBold, "Ход:", x, y, fs, Gold);
            Text(Assets.UiBold, Turn.ToString(), r.X + w - 26 * u, y, fs, Cream, 2);
            y += 34 * u;
            Text(Assets.UiBold, "Клетка:", x, y, fs, Gold);
            Text(Assets.UiBold, Names.Cell(PC, Math.Max(1, PR)), r.X + w - 26 * u, y, fs, Cream, 2);
            y += 34 * u;
            if (W.Big)
            {
                Text(Assets.Ui, "До края доски:", x, y, fs * 0.82f, Gold);
                int left = W.Rows - PR;
                Text(Assets.Ui, left + " " + Names.Plural(left, "ряд", "ряда", "рядов"), r.X + w - 26 * u, y, fs * 0.82f, Cream, 2);
                y += 31 * u;
            }
            else
            {
                Text(Assets.Ui, "Малая доска 8 × 8", x, y, fs * 0.82f, Gold);
                y += 31 * u;
            }
            Text(Assets.Ui, "Взято фигур:", x, y, fs * 0.82f, Gold);
            Text(Assets.Ui, Captures.ToString(), r.X + w - 26 * u, y, fs * 0.82f, Cream, 2);
        }

        // ---- нижний правый угол: инвентарь (4 ячейки, в 0.1 не используется)
        {
            float slot = 66 * u, gap = 10 * u, pad = 20 * u;
            float w = slot * 4 + gap * 3 + pad * 2, h = slot + 74 * u;
            var r = new Rect(sw - w - 18 * u, sh - h - 18 * u, w, h);
            Panel(r);
            Text(Assets.Serif, "Инвентарь", r.X + pad, r.Y + 14 * u, 25 * u, Gold);
            Text(Assets.Ui, "в версии 0.1 недоступен", r.X + w - pad, r.Y + 20 * u, 15 * u, new Color(190, 170, 140, 255), 2);
            for (int i = 0; i < 4; i++)
            {
                float sx = r.X + pad + i * (slot + gap), sy = r.Y + 50 * u;
                Gx.DrawTexturePro(Assets.T("slot"), new Rect(0, 0, 96, 96), new Rect(sx, sy, slot, slot), Vector2.Zero, 0, Color.White);
                Text(Assets.UiBold, (i + 1).ToString(), sx + 6 * u, sy + 4 * u, 14 * u, new Color(200, 170, 120, 200), 0, false);
            }
        }

        // ---- нижний левый угол: управление (на телефоне — сенсорные кнопки)
        if (Input.Touch) DrawTouchButtons(u);
        else
        {
            Input.Buttons.Clear();
            string s = "W — шаг вперёд     Q — атака по диагонали     R — пропуск хода     Esc — меню";
            float fs = 20 * u;
            float w = Measure(Assets.Ui, s, fs) + 36 * u;
            var r = new Rect(18 * u, sh - 52 * u, w, 36 * u);
            Gx.DrawRectangleRounded(r, 0.4f, 8, new Color(20, 12, 8, 170));
            Text(Assets.Ui, s, r.X + 18 * u, r.Y + 7 * u, fs, Cream);
        }

        // ---- сообщение
        if (MsgT > 0 && Msg.Length > 0 && Scr == Screen.Play && WPhase == WheelPhase.Idle)
        {
            float a = Math.Clamp(MsgT / 0.5f, 0, 1);
            float fs = 24 * u;
            var lines = Wrap(Assets.UiBold, Msg, fs, sw * 0.5f);
            float w = lines.Max(l => Measure(Assets.UiBold, l, fs)) + 44 * u, h = lines.Count * fs * 1.25f + 24 * u;
            var r = new Rect(sw / 2 - w / 2, sh - 2.3f * cs + cs * 0.95f, w, h);
            if (r.Y + h > sh - 60 * u) r.Y = sh - 60 * u - h;
            Gx.DrawRectangleRounded(r, 0.25f, 8, new Color(18, 12, 10, (int)(200 * a)));
            Gx.DrawRectangleRoundedLines(r, 0.25f, 8, A(Gold, a * 0.6f));
            for (int i = 0; i < lines.Count; i++)
                Text(Assets.UiBold, lines[i], sw / 2, r.Y + 12 * u + i * fs * 1.25f, fs, A(MsgColor, a), 1);
        }

        // ---- конец света: счётчик
        if (W.DoomTurns > 0)
        {
            float fs = 26 * u;
            string s = $"Пустота наступает ещё {W.DoomTurns} {Names.Plural(W.DoomTurns, "ход", "хода", "ходов")}";
            float w = Measure(Assets.UiBold, s, fs) + 40 * u;
            var r = new Rect(sw / 2 - w / 2, 18 * u, w, 46 * u);
            Gx.DrawRectangleRounded(r, 0.4f, 8, new Color(90, 8, 8, 210));
            Text(Assets.UiBold, s, sw / 2, r.Y + 9 * u, fs, new Color(255, 214, 190, 255), 1);
            int gap = Math.Max(0, PR - W.VoidRow - 1);
            Text(Assets.Ui, $"между вами и пустотой {gap} {Names.Plural(gap, "ряд", "ряда", "рядов")}", sw / 2, r.Y + 52 * u, 19 * u, new Color(255, 190, 170, 255), 1);
        }
        else if (W.Big && W.IsWater(PC, PR) && Scr == Screen.Play)
        {
            float fs = 21 * u;
            string s = SwimPending ? (Input.Touch ? "Вы в воде: следующее нажатие «Вперёд» доплывёт до клетки" : "Вы в воде: следующее нажатие W доплывёт до клетки впереди") : "Вы в воде: шаг вперёд займёт два хода";
            Text(Assets.UiBold, s, sw / 2, 24 * u, fs, new Color(170, 215, 255, 255), 1);
        }

        DrawWheel(u);
    }

    /// Сенсорные кнопки: слева — Атака и Пропуск, справа над инвентарём — Вперёд.
    void DrawTouchButtons(float u)
    {
        Input.Buttons.Clear();
        if (Scr != Screen.Play || PDying) return;
        float r1 = MathF.Min(sh * 0.12f, 120), r2 = r1 * 0.78f;
        var fwd = new Vector2(sw - 30 * u - r1 - 40, sh - 190 * u - r1 - 24);
        var atk = new Vector2(30 + r2 + 10, sh - 30 - r2 - r2 * 2.3f);
        var skp = new Vector2(30 + r2 + 10, sh - 30 - r2);
        var tgt = AttackTarget();
        void Btn(Act act, Vector2 c, float r, string label, string sub, Color col, bool active)
        {
            Input.Buttons[act] = new Rect(c.X - r * 1.15f, c.Y - r * 1.15f, r * 2.3f, r * 2.3f);
            bool held = Input.Hovered.Contains(act);
            float a = active ? 1f : 0.55f;
            Gx.DrawCircleV(c, r, new Color(18, 12, 10, (int)(190 * a)));
            Gx.DrawCircleV(c, r * (held ? 0.98f : 0.92f), A(col, held ? 0.75f : 0.45f * a));
            Gx.DrawCircleLinesV(c, r, A(Gold, a));
            Text(Assets.UiBold, label, c.X, c.Y - r * 0.32f, r * 0.42f, A(Cream, a), 1);
            Text(Assets.Ui, sub, c.X, c.Y + r * 0.18f, r * 0.24f, A(new Color(230, 215, 190, 255), a), 1);
        }
        bool free = W.Passable(PC, PR + 1) && W.At(PC, PR + 1) == null;
        Btn(Act.Forward, fwd, r1, "↑", "ВПЕРЁД", new Color(90, 150, 90, 255), free || !W.Big);
        Btn(Act.Attack, atk, r2, "×", "АТАКА", new Color(170, 60, 50, 255), tgt != null);
        Btn(Act.Skip, skp, r2, "…", "ПРОПУСК", new Color(110, 100, 90, 255), true);
    }

    void DrawDoomTint()
    {
        if (W.DoomTurns <= 0) return;
        float p = 0.5f + 0.5f * MathF.Sin(Time * 3);
        int a = (int)(60 + 50 * p);
        Gx.DrawRectangleGradientV(0, 0, (int)sw, (int)(sh * 0.25f), new Color(120, 0, 0, a), new Color(120, 0, 0, 0));
        Gx.DrawRectangleGradientV(0, (int)(sh * 0.7f), (int)sw, (int)(sh * 0.3f), new Color(120, 0, 0, 0), new Color(150, 0, 0, a + 30));
    }

    // -------------------------------------------------------------- Колесо Конца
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
            var r = new Rect(14 * u, 14 * u, small + 20 * u, small + 108 * u);
            Panel(r, a);
            float ty = corner.Y + small / 2 + 12 * u;
            Text(Assets.Serif, "Колесо Конца", corner.X, ty, 23 * u, A(Gold, a), 1);
            string sub;
            if (!W.Big) sub = "дремлет на малой доске";
            else if (WPhase != WheelPhase.Idle) sub = "вращается!";
            else
            {
                int t = (int)MathF.Ceiling(MathF.Max(0, WheelTimer));
                sub = $"вращение через {t / 60}:{t % 60:00}";
            }
            Text(Assets.Ui, sub, corner.X, ty + 28 * u, 18 * u, A(Cream, a), 1);
            if (LastWheel.Length > 0)
                Text(Assets.Ui, "в прошлый раз: " + LastWheel.ToLowerInvariant(), corner.X, ty + 50 * u, 15 * u, A(new Color(200, 180, 150, 255), a), 1);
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
                1 => new Color(255, 196, 130, 255),
                2 => new Color(160, 210, 255, 255),
                3 => new Color(255, 110, 100, 255),
                _ => Cream,
            };
            float ty = center.Y + bigD / 2 + 14;
            Text(Assets.SerifBig, SegmentName(kind) + "!", sw / 2, ty, MathF.Min(64, sh * 0.07f), A(col, a), 1);
            Text(Assets.UiBold, SegmentText(kind), sw / 2, ty + MathF.Min(64, sh * 0.07f) + 4, MathF.Min(26, sh * 0.03f), A(Cream, a), 1);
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
            Text(Assets.Serif, "Вы шагнули в Бездонную пропасть…", sw / 2, sh * 0.38f, fs, A(Cream, a1), 1);
            Text(Assets.Serif, "…и очнулись на клетке E9 Великой доски 6000 × 6000.", sw / 2, sh * 0.38f + fs * 1.5f, fs * 0.72f, A(Gold, a2), 1);
            Text(Assets.Ui, "Союзников здесь нет. Дойдите до последнего ряда.", sw / 2, sh * 0.38f + fs * 2.6f, fs * 0.5f, A(new Color(200, 190, 170, 255), a2), 1);
            if (FallT > 3.2f && FallT < 6.6f)
                Text(Assets.Ui, (Input.Touch ? "Коснитесь экрана, чтобы продолжить" : "Enter — продолжить"), sw / 2, sh * 0.85f, fs * 0.42f, A(new Color(160, 150, 140, 255), a2), 1);
        }
    }

    // -------------------------------------------------------------- смерть и победа
    void DrawEnd(bool won)
    {
        float a = Smooth(DeadT / 0.8f);
        Gx.DrawRectangle(0, 0, (int)sw, (int)sh, new Color(0, 0, 0, (int)(170 * a)));
        float w = MathF.Min(sw * 0.7f, 820), h = MathF.Min(sh * 0.56f, 420);
        var r = new Rect(sw / 2 - w / 2, sh / 2 - h / 2, w, h);
        Panel(r, a);
        float fs = MathF.Min(84, sh * 0.1f);
        Text(Assets.SerifBig, won ? "ПОБЕДА!" : "ВЫ ПОГИБЛИ", sw / 2, r.Y + h * 0.08f, fs, A(won ? Gold : new Color(240, 110, 100, 255), a), 1);
        string reason = won ? "Вы дошли до последнего ряда Великой доски. Пешка стала легендой!" : DeathReason;
        var lines = Wrap(Assets.UiBold, reason, fs * 0.32f, w - 80);
        float y = r.Y + h * 0.08f + fs * 1.15f;
        foreach (var l in lines) { Text(Assets.UiBold, l, sw / 2, y, fs * 0.32f, A(Cream, a), 1); y += fs * 0.42f; }
        y += fs * 0.25f;
        int rows = W.Big ? PR - 9 : 0;
        Text(Assets.Ui, $"Ходов: {Turn}     Взято фигур: {Captures}     Пройдено рядов Великой доски: {Math.Max(0, rows)}", sw / 2, y, fs * 0.27f, A(Gold, a), 1);
        Text(Assets.Ui, (Input.Touch ? "Коснитесь — начать заново     «Назад» — в меню" : "Enter — начать заново     Esc — в меню"), sw / 2, r.Y + h - fs * 0.62f, fs * 0.28f, A(new Color(210, 196, 170, 255), a), 1);
    }

    // -------------------------------------------------------------- главное меню
    void DrawMenu()
    {
        cs = MathF.Floor(sh / 7.0f);
        float px = Time * 12, py = Time * 5;
        var t = Assets.T("abyss");
        Gx.DrawTexturePro(t, new Rect(px, py, sw, sh), new Rect(0, 0, sw, sh), Vector2.Zero, 0, Color.White);

        // кусочек доски, по которому шагает пешка
        float tile = sh * 0.11f;
        float bx = sw / 2, by = sh * 0.66f;
        for (int i = -3; i <= 2; i++)
            for (int j = -1; j <= 1; j++)
            {
                bool light = (i + j) % 2 == 0;
                float scroll = (Time * 0.9f) % 2;
                float ty0 = by - (i - scroll) * tile * 0.55f;
                var tt = Assets.T((light ? "tile_light_" : "tile_dark_") + ((i + 4) % 4));
                float alpha = 1 - MathF.Abs(i - scroll + 0.5f) / 3.5f;
                Gx.DrawTexturePro(tt, new Rect(0, 0, 128, 128), new Rect(bx + j * tile - tile / 2, ty0 - tile * 0.275f, tile, tile * 0.55f), Vector2.Zero, 0, A(Color.White, Math.Clamp(alpha, 0, 1)));
            }
        float logoW = MathF.Min(sw * 0.62f, 760);
        Tex(Assets.T("logo"), sw / 2, sh * 0.2f, logoW, logoW / 3f, Color.White);

        // шагающая пешка (на месте)
        var mo = new Motion();
        mo.Start(0, 0, 0, 1, 1); mo.T = (Time * 0.9f) % 1; mo.Delay = 0;
        float s = tile / 128f * 1.4f;
        float phase = mo.T * 2 * MathF.PI;
        float sp = MathF.Sin(phase);
        float gx = bx, gy = by + tile * 0.1f;
        Tex(Assets.T("shadow"), gx, gy, 110 * s, 36 * s, Color.White);
        Tex(Assets.T("foot_left"), gx - 15 * s, gy - MathF.Max(0, sp) * 11 * s, 36 * s, 22 * s, Color.White, 0, 0.5f, 1);
        Tex(Assets.T("foot_right"), gx + 15 * s, gy - MathF.Max(0, -sp) * 11 * s, 36 * s, 22 * s, Color.White, 0, 0.5f, 1);
        var pawn = Assets.T("piece_white_pawn");
        Gx.DrawTexturePro(pawn, new Rect(0, 0, pawn.Width, pawn.Height),
            new Rect(gx, gy - 13 * s - MathF.Abs(sp) * 6 * s, 128 * s, 192 * s), new Vector2(64 * s, 165 * s), sp * 5, Color.White);

        float fs = MathF.Min(30, sh * 0.034f);
        float blink = 0.6f + 0.4f * MathF.Sin(Time * 3);
        Text(Assets.UiBold, (Input.Touch ? "Коснитесь экрана, чтобы начать" : "Нажмите ENTER или ПРОБЕЛ, чтобы начать"), sw / 2, sh * 0.385f, fs, A(Gold, blink), 1);
        Text(Assets.Ui, "Вы — белая пешка. Выберитесь за край доски и дойдите до конца Великой доски 6000 × 6000.", sw / 2, sh * 0.385f + fs * 1.5f, fs * 0.68f, Cream, 1);
        Text(Assets.Ui, "Враги ходят только после вашего хода. Красные клетки — под ударом.", sw / 2, sh * 0.385f + fs * 2.4f, fs * 0.68f, Cream, 1);

        float y = sh * 0.83f;
        if (Input.Touch)
        {
            Text(Assets.UiBold, "Кнопки на экране: ВПЕРЁД — шаг,  АТАКА — удар по диагонали,  ПРОПУСК — пропустить ход", sw / 2, y, fs * 0.72f, Cream, 1);
            Text(Assets.Ui, "Системная кнопка «Назад» — в меню", sw / 2, y + fs * 1.2f, fs * 0.62f, new Color(190, 180, 160, 255), 1);
        }
        else
        {
            Text(Assets.UiBold, "W — шаг вперёд     Q — атака по диагонали     R — пропуск хода", sw / 2, y, fs * 0.8f, Cream, 1);
            Text(Assets.Ui, "F11 — полный экран     Esc — выход", sw / 2, y + fs * 1.2f, fs * 0.62f, new Color(190, 180, 160, 255), 1);
        }
        Text(Assets.Ui, "версия 0.1", sw - 16, sh - fs * 0.8f, fs * 0.55f, new Color(150, 140, 130, 255), 2);
    }
}
