using System.Numerics;
using Raylib_cs;

namespace ChOss;

/// Отрисовка: мир в текстуру -> туман шейдером -> интерфейс поверх.
public partial class Game
{
    RenderTexture2D rt;
    int rtW, rtH;
    float sw, sh, cs, baseY;

    static readonly Color FogCol = new(96, 102, 116, 255);
    static readonly Color Gold = new(240, 206, 128, 255);
    static readonly Color Cream = new(242, 232, 210, 255);

    float SX(float c) => sw / 2 + (c - CamX) * cs;
    float SY(float r) => baseY - (r - CamY) * cs;

    static Color A(Color c, float a) => new(c.R, c.G, c.B, (byte)Math.Clamp(c.A * a, 0, 255));

    // -------------------------------------------------------------- текст
    public static void Text(Font f, string s, float x, float y, float size, Color c, int align = 0, bool shadow = true)
    {
        var m = Raylib.MeasureTextEx(f, s, size, 0);
        float ox = align == 1 ? m.X / 2 : align == 2 ? m.X : 0;
        if (shadow) Raylib.DrawTextEx(f, s, new Vector2(x - ox + 2, y + 2), size, 0, new Color(0, 0, 0, (int)(c.A * 0.7f)));
        Raylib.DrawTextEx(f, s, new Vector2(x - ox, y), size, 0, c);
    }

    static float Measure(Font f, string s, float size) => Raylib.MeasureTextEx(f, s, size, 0).X;

    /// Перенос по словам в заданную ширину.
    static List<string> Wrap(Font f, string s, float size, float width)
    {
        var lines = new List<string>();
        var cur = "";
        foreach (var w in s.Split(' '))
        {
            var t = cur.Length == 0 ? w : cur + " " + w;
            if (Measure(f, t, size) > width && cur.Length > 0) { lines.Add(cur); cur = w; }
            else cur = t;
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
    }

    static void Panel(Rectangle r, float alpha = 1f)
    {
        var tex = Assets.T("panel");
        var np = new NPatchInfo { Source = new Rectangle(0, 0, 96, 96), Left = 24, Top = 24, Right = 24, Bottom = 24, Layout = NPatchLayout.NinePatch };
        Raylib.DrawTextureNPatch(tex, np, r, Vector2.Zero, 0, A(Color.White, alpha));
    }

    static void Tex(Texture2D t, float x, float y, float w, float h, Color tint, float rot = 0, float ox = 0.5f, float oy = 0.5f)
    {
        Raylib.DrawTexturePro(t, new Rectangle(0, 0, t.Width, t.Height), new Rectangle(x, y, w, h),
            new Vector2(w * ox, h * oy), rot, tint);
    }

    // -------------------------------------------------------------- кадр целиком
    public void Draw()
    {
        sw = Raylib.GetScreenWidth(); sh = Raylib.GetScreenHeight();
        cs = MathF.Floor(sh / 7.0f);
        baseY = sh - 2.3f * cs;
        if (rtW != (int)sw || rtH != (int)sh)
        {
            if (rtW != 0) Raylib.UnloadRenderTexture(rt);
            rt = Raylib.LoadRenderTexture((int)sw, (int)sh);
            Raylib.SetTextureFilter(rt.Texture, TextureFilter.Bilinear);
            rtW = (int)sw; rtH = (int)sh;
        }

        if (Scr == Screen.Menu) { Raylib.BeginDrawing(); DrawMenu(); Shot(); Raylib.EndDrawing(); return; }

        Raylib.BeginTextureMode(rt);
        Raylib.ClearBackground(Color.Black);
        DrawWorld();
        Raylib.EndTextureMode();

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Color.Black);
        float shx = 0, shy = 0;
        if (ShakeT > 0)
        {
            float a = ShakeAmp * MathF.Min(1, ShakeT) * cs * 0.09f;
            shx = MathF.Sin(Time * 61) * a; shy = MathF.Cos(Time * 47) * a;
        }
        Raylib.BeginShaderMode(Assets.Fog);
        Raylib.SetShaderValue(Assets.Fog, Assets.FogRes, new Vector2(sw, sh), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(Assets.Fog, Assets.FogTime, Time, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(Assets.Fog, Assets.FogColor, new Vector3(FogCol.R / 255f, FogCol.G / 255f, FogCol.B / 255f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(Assets.Fog, Assets.FogStrength, 1.0f, ShaderUniformDataType.Float);
        Raylib.SetShaderValueTexture(Assets.Fog, Assets.FogTex, Assets.T("fog"));
        Raylib.DrawTexturePro(rt.Texture, new Rectangle(0, 0, sw, -sh), new Rectangle(shx, shy, sw, sh), Vector2.Zero, 0, Color.White);
        Raylib.EndShaderMode();

        DrawDoomTint();
        DrawHud();
        if (Scr == Screen.Falling) DrawFalling();
        if (Scr == Screen.Dead) DrawEnd(false);
        if (Scr == Screen.Won) DrawEnd(true);
        if (FadeIn > 0) Raylib.DrawRectangle(0, 0, (int)sw, (int)sh, A(Color.Black, Math.Clamp(FadeIn, 0, 1)));
        Shot();
        Raylib.EndDrawing();
    }

    public string PendingShot;

    void Shot()
    {
        if (PendingShot == null) return;
        Rlgl.DrawRenderBatchActive();
        var img = Raylib.LoadImageFromScreen();
        Raylib.ExportImage(img, PendingShot);
        Raylib.UnloadImage(img);
        PendingShot = null;
    }

    // -------------------------------------------------------------- мир
    void DrawAbyss(float alpha = 1f)
    {
        var t = Assets.T("abyss");
        float px = CamX * cs * 0.25f + Time * 6, py = -CamY * cs * 0.25f + Time * 3;
        Raylib.DrawTexturePro(t, new Rectangle(px, py, sw, sh), new Rectangle(0, 0, sw, sh), Vector2.Zero, 0, A(Color.White, alpha));
        float px2 = CamX * cs * 0.5f - Time * 4, py2 = -CamY * cs * 0.5f;
        Raylib.DrawTexturePro(t, new Rectangle(px2 * 0.7f, py2 * 0.7f, sw * 0.7f, sh * 0.7f), new Rectangle(0, 0, sw, sh), Vector2.Zero, 0, A(new Color(255, 255, 255, 90), alpha));
    }

    static int Hash(int c, int r) => (int)(((uint)(c * 73856093) ^ (uint)(r * 19349663)) % 4u);

    float CellAlpha(int r) => Math.Clamp(CamY + 4f - r, 0f, 1f);

    void DrawWorld()
    {
        DrawAbyss();
        int cMin = (int)MathF.Floor(CamX - sw / (2 * cs)) - 1, cMax = (int)MathF.Ceiling(CamX + sw / (2 * cs)) + 1;
        int rMin = (int)MathF.Floor(CamY - 3), rMax = (int)MathF.Ceiling(CamY + 4);

        // клетки
        for (int r = rMin; r <= rMax; r++)
        {
            float a = CellAlpha(r);
            if (a <= 0) continue;
            for (int c = cMin; c <= cMax; c++)
            {
                if (!W.OnBoard(c, r)) continue;
                bool light = (c + r) % 2 == 1;
                var t = Assets.T((light ? "tile_light_" : "tile_dark_") + Hash(c, r));
                float x = SX(c) - cs / 2, y = SY(r) - cs / 2;
                Raylib.DrawTexturePro(t, new Rectangle(0, 0, 128, 128), new Rectangle(x, y, cs + 0.5f, cs + 0.5f), Vector2.Zero, 0, A(Color.White, a));
                long k = World.Key(c, r);
                if (W.Water.TryGetValue(k, out int wend))
                {
                    float age = W.WaterAge.TryGetValue(k, out var wa) ? Time - wa : 9;
                    float wAlpha = Math.Clamp(age / 0.6f, 0, 1) * Math.Clamp((wend - Turn) / 3f, 0.25f, 1);
                    int frame = (int)(Time * 6 + (c * 3 + r * 5)) % 8;
                    Raylib.DrawTexturePro(Assets.T("water_" + frame), new Rectangle(0, 0, 128, 128), new Rectangle(x, y, cs + 0.5f, cs + 0.5f), Vector2.Zero, 0, A(Color.White, a * wAlpha));
                }
                if (W.Pits.TryGetValue(k, out int pend))
                {
                    float fill = Math.Clamp((pend - Turn) / 4f, 0.3f, 1f);
                    Raylib.DrawTexturePro(Assets.T("pit"), new Rectangle(0, 0, 128, 128), new Rectangle(x, y, cs, cs), Vector2.Zero, 0, A(Color.White, a * fill));
                }
            }
        }

        DrawFrame(cMin, cMax, rMin, rMax);
        DrawVoidEdge(cMin, cMax);
        if (Scr == Screen.Play && !PDying && WPhase == WheelPhase.Idle && W.Big) DrawHints();

        // табличка у пропасти / финиш
        if (!W.Big)
            Tex(Assets.T("sign_abyss"), SX(4.5f), SY(9.75f), cs * 4.6f, cs * 4.6f * 150 / 640, Color.White);
        else if (W.Rows - CamY < 6)
            Tex(Assets.T("banner_finish"), SX(PC), SY(W.Rows + 0.95f), cs * 6, cs * 6 * 160 / 768, A(Color.White, CellAlpha(W.Rows)));

        DrawPieces();
        DrawFogBand();
    }

    void DrawFrame(int cMin, int cMax, int rMin, int rMax)
    {
        var t = Assets.T("board_frame");
        float th = cs * 0.26f;
        Color tint = Color.White;
        // нижняя и верхняя кромка
        void HStrip(float row, float c0, float c1, bool top)
        {
            float a = CellAlpha((int)MathF.Round(row));
            if (a <= 0) return;
            float y = top ? SY(row) - cs / 2 - th : SY(row) + cs / 2;
            float x0 = SX(c0) - cs / 2 - th, x1 = SX(c1) + cs / 2 + th;
            Raylib.DrawTexturePro(t, new Rectangle(0, 0, (x1 - x0) / th * 32, top ? -32 : 32), new Rectangle(x0, y, x1 - x0, th), Vector2.Zero, 0, A(tint, a));
        }
        void VStrip(float col, int r0, int r1, bool right)
        {
            for (int r = Math.Max(r0, rMin); r <= Math.Min(r1, rMax); r++)
            {
                float a = CellAlpha(r);
                if (a <= 0) continue;
                float x = right ? SX(col) + cs / 2 : SX(col) - cs / 2 - th;
                Raylib.DrawTexturePro(t, new Rectangle(0, 0, cs / th * 32, 32), new Rectangle(x + th, SY(r) - cs / 2, cs + 0.5f, th), Vector2.Zero, 90, A(tint, a));
            }
        }
        int c0 = Math.Max(1, cMin), c1 = Math.Min(W.Cols, cMax);
        if (c0 <= c1)
        {
            if (rMin <= 1 && W.VoidRow < 1) HStrip(1, c0, c1, false);
            if (rMax >= W.Rows) HStrip(W.Rows, c0, c1, true);
        }
        int r0 = Math.Max(1, W.VoidRow + 1);
        if (cMin <= 1) VStrip(1, r0, W.Rows, false);
        if (cMax >= W.Cols) VStrip(W.Cols, r0, W.Rows, true);

        if (!W.Big)
        {
            // подписи A–H и 1–8 на рамке малой доски
            for (int c = 1; c <= 8; c++)
                if (CellAlpha(1) > 0)
                    Text(Assets.Serif, Names.Column(c), SX(c), SY(1) + cs / 2 + th * 0.05f, th * 0.95f, A(Gold, CellAlpha(1)), 1, false);
            for (int r = Math.Max(1, rMin); r <= Math.Min(8, rMax); r++)
                if (CellAlpha(r) > 0)
                    Text(Assets.Serif, r.ToString(), SX(1) - cs / 2 - th / 2, SY(r) - th * 0.48f, th * 0.95f, A(Gold, CellAlpha(r)), 1, false);
        }
    }

    void DrawVoidEdge(int cMin, int cMax)
    {
        if (W.VoidRow == int.MinValue || !W.Big) return;
        float y = SY(W.VoidRow + 0.5f);
        if (y < 0 || y > sh + cs) return;
        float pulse = 0.6f + 0.4f * MathF.Sin(Time * 5);
        Raylib.DrawRectangleGradientV(0, (int)(y - cs * 0.35f), (int)sw, (int)(cs * 0.35f), new Color(255, 60, 30, 0), new Color(255, 70, 30, (int)(150 * pulse)));
        Raylib.DrawRectangleGradientV(0, (int)y, (int)sw, (int)(cs * 0.6f), new Color(120, 10, 10, (int)(200 * pulse)), new Color(0, 0, 0, 0));
        // осыпающиеся обломки
        for (int i = 0; i < 24; i++)
        {
            float fx = ((i * 97 + (int)(Time * 3) * 31) % 1000) / 1000f * sw;
            float fy = y + ((Time * 60 + i * 37) % 120) / 120f * cs * 1.5f;
            Raylib.DrawRectangle((int)fx, (int)fy, 5, 5, new Color(70, 40, 30, 200));
        }
    }

    void DrawHints()
    {
        var threats = W.Threats(PC, PR);
        foreach (var k in threats)
        {
            int c = (int)(k >> 32), r = (int)(uint)k;
            if (!W.OnBoard(c, r) || r > PR + 3) continue;
            float x = SX(c), y = SY(r);
            float pulse = 0.75f + 0.25f * MathF.Sin(Time * 4 + c);
            Raylib.DrawRectangleRounded(new Rectangle(x - cs * 0.44f, y - cs * 0.44f, cs * 0.88f, cs * 0.88f), 0.18f, 6, new Color(200, 20, 20, (int)(45 * pulse)));
            Raylib.DrawRectangleRoundedLines(new Rectangle(x - cs * 0.44f, y - cs * 0.44f, cs * 0.88f, cs * 0.88f), 0.18f, 6, new Color(230, 40, 40, (int)(150 * pulse)));
        }
        if (W.Aiming(PC, PR).Any())
        {
            float p = 0.5f + 0.5f * MathF.Sin(Time * 8);
            float x = SX(PMo.X), y = SY(PMo.Y);
            Raylib.DrawRectangleRoundedLines(new Rectangle(x - cs * 0.47f, y - cs * 0.47f, cs * 0.94f, cs * 0.94f), 0.2f, 6, new Color(255, 40, 40, (int)(120 + 130 * p)));
        }
        if (!Busy())
        {
            // клетка впереди: зелёная — безопасно, красная — под ударом
            int fc = PC, fr = PR + 1;
            if (W.Passable(fc, fr) && W.At(fc, fr) == null)
            {
                bool danger = threats.Contains(World.Key(fc, fr));
                var col = danger ? new Color(255, 70, 60, 120) : new Color(160, 255, 170, 90);
                float x = SX(fc), y = SY(fr);
                Raylib.DrawRectangleRoundedLines(new Rectangle(x - cs * 0.4f, y - cs * 0.4f, cs * 0.8f, cs * 0.8f), 0.3f, 6, col);
                Text(Assets.UiBold, "W", x, y - cs * 0.16f, cs * 0.3f, A(col, 1.8f), 1, false);
            }
            var tgt = AttackTarget();
            if (tgt != null)
            {
                float x = SX(tgt.C), y = SY(tgt.R) + cs * 0.3f;
                float p = 0.8f + 0.2f * MathF.Sin(Time * 6);
                Raylib.DrawEllipseLines((int)x, (int)y, cs * 0.42f * p, cs * 0.16f * p, Gold);
                Raylib.DrawEllipseLines((int)x, (int)y, cs * 0.40f * p, cs * 0.15f * p, Gold);
                Text(Assets.UiBold, "Q", x, SY(tgt.R) - cs * 0.95f, cs * 0.3f, Gold, 1);
            }
        }
    }

    void DrawFogBand()
    {
        // за третьей клеткой впереди — только туман, из которого выходят враги
        float limit = SY(CamY + 3.5f);
        float grad = cs * 1.0f;
        float top = limit - grad * 0.75f;
        Raylib.DrawRectangle(0, 0, (int)sw, (int)top, FogCol);
        Raylib.DrawRectangleGradientV(0, (int)top, (int)sw, (int)grad, FogCol, A(FogCol, 0));
        var f = Assets.T("fog");
        for (int i = 0; i < 2; i++)
        {
            float sp = i == 0 ? 14 : -9;
            var src = new Rectangle(Time * sp + CamX * cs * 0.4f, -CamY * cs * 0.4f + i * 70, sw * (i == 0 ? 0.6f : 0.9f), (top + grad) * (i == 0 ? 0.6f : 0.9f));
            Raylib.DrawTexturePro(f, src, new Rectangle(0, 0, sw, top + grad * 0.7f), Vector2.Zero, 0, new Color(170, 176, 188, i == 0 ? 150 : 110));
        }
        // клубы тумана, наползающие на последний видимый ряд
        for (int i = 0; i < 9; i++)
        {
            float x = ((i * 0.137f + Time * 0.006f * (1 + i % 3)) % 1.2f - 0.1f) * sw;
            float y = top + grad * 0.25f + MathF.Sin(Time * 0.5f + i) * cs * 0.1f;
            Raylib.DrawTexturePro(f, new Rectangle(i * 37, 0, 128, 64), new Rectangle(x, y, cs * 3.2f, cs * 0.9f), new Vector2(cs * 1.6f, cs * 0.45f), 0, new Color(150, 156, 170, 120));
        }
    }

    // -------------------------------------------------------------- фигуры
    struct Drawable { public float Y; public Action Draw; }

    void DrawPieces()
    {
        var list = new List<Drawable>();
        float limit = CamY + 3.55f;
        foreach (var e in W.Enemies)
        {
            if (e.Appear <= 0 && !e.Dying) continue;
            float ex = e.Mo.X, ey = e.Mo.Y;
            if (ey > limit + 0.3f) continue;
            var en = e;
            list.Add(new Drawable { Y = ey, Draw = () => DrawEnemy(en) });
        }
        if (!(Scr == Screen.Falling && FallT > 2.2f))
            list.Add(new Drawable { Y = PMo.Y - 0.01f, Draw = DrawPlayer });
        foreach (var d in list.OrderByDescending(d => d.Y)) d.Draw();
    }

    void DrawEnemy(Enemy e)
    {
        var tex = Assets.T("piece_black_" + e.Type.ToString().ToLowerInvariant());
        float alpha = e.Appear * Math.Clamp(CamY + 3.9f - e.Mo.Y, 0, 1);
        float x = e.Mo.X, y = e.Mo.Y, scale = 1, rot = 0, lift = 0;
        if (e.Dying)
        {
            float t = Math.Clamp(e.DieT / 0.8f, 0, 1);
            if (e.DieT < 0) t = 0;
            if (e.Fell) { scale = 1 - t; alpha *= 1 - t * 0.6f; lift = -t * cs * 0.4f; }
            else
            {
                // сбитая фигура отлетает в сторону
                float dir = (e.C >= PC ? 1 : -1);
                x += dir * t * 1.6f; y += t * 0.6f;
                lift = MathF.Sin(t * MathF.PI) * cs * 0.9f;
                rot = dir * t * 260; alpha *= 1 - t;
            }
        }
        DrawPiece(tex, x, y, e.Mo, alpha, scale, rot, lift, e.Seed, e.Mo.Jump);
        if (!e.Dying && e.Aim >= 1 && Scr == Screen.Play && !PDying && e.Mo.Done)
        {
            // фигура целится: красный восклицательный знак над ней
            float bx = SX(x), by = SY(y) - cs * 1.05f - MathF.Abs(MathF.Sin(Time * 5)) * cs * 0.08f;
            Raylib.DrawCircleV(new Vector2(bx, by), cs * 0.17f, new Color(170, 20, 20, (int)(230 * alpha)));
            Raylib.DrawCircleLinesV(new Vector2(bx, by), cs * 0.17f, new Color(255, 210, 160, (int)(230 * alpha)));
            Text(Assets.UiBold, "!", bx, by - cs * 0.15f, cs * 0.3f, new Color(255, 240, 220, (int)(255 * alpha)), 1, false);
        }
    }

    void DrawPlayer()
    {
        var tex = Assets.T("piece_white_pawn");
        float x = PMo.X, y = PMo.Y, scale = 1, rot = 0, lift = 0, alpha = 1;
        if (Scr == Screen.Falling)
        {
            float t = Math.Clamp((FallT - 0.42f) / 1.5f, 0, 1);
            scale = 1 - t * 0.85f; rot = t * 220; alpha = 1 - t * 0.7f;
            lift = -t * t * cs * 1.2f;
        }
        if (LandT < 0.7f)
        {
            float t = LandT / 0.55f;
            if (t < 1) lift = (1 - t * t) * cs * 5;
        }
        if (PDying && PDieT > PDieDelay)
        {
            float t = Math.Clamp((PDieT - PDieDelay) / 1.0f, 0, 1);
            x += t * 1.4f; y -= t * 0.4f;
            lift = MathF.Sin(t * MathF.PI) * cs * 1.2f;
            rot = t * 300; alpha = 1 - t * 0.8f;
        }
        bool swim = W.IsWater(PC, PR) && PMo.Done;
        DrawPiece(tex, x, y, PMo, alpha, scale, rot, lift, 0.5f, false, swim, LandT < 0.85f ? LandT : -1);
    }

    /// Фигура на ножках: тень, сапожки (анимация шага), корпус с покачиванием.
    void DrawPiece(Texture2D body, float cx, float cy, Motion mo, float alpha, float scale, float rot, float lift, float seed,
                   bool jump, bool swim = false, float landT = -1)
    {
        if (alpha <= 0.01f) return;
        float s = cs / 128f * 1.02f * scale;
        float gx = SX(cx), gy = SY(cy) + cs * 0.30f;
        float phase = 0, bob = 0, tilt = 0, liftL = 0, liftR = 0, jumpY = 0, squash = 1;
        if (mo.Active)
        {
            if (jump)
            {
                jumpY = MathF.Sin(mo.T * MathF.PI) * cs * 0.75f;
                liftL = liftR = 7 * s;
                squash = 1 + MathF.Sin(mo.T * MathF.PI) * 0.06f;
            }
            else
            {
                phase = mo.T * mo.Steps * MathF.PI;
                float sp = MathF.Sin(phase);
                liftL = MathF.Max(0, sp) * 11 * s;
                liftR = MathF.Max(0, -sp) * 11 * s;
                bob = MathF.Abs(sp) * 6 * s;
                tilt = sp * 5f;
                squash = 1 + MathF.Abs(MathF.Cos(phase)) * 0.025f;
            }
        }
        else
        {
            squash = 1 + MathF.Sin(Time * 2.3f + seed * 7) * 0.012f;
        }
        if (landT >= 0 && landT < 0.85f && landT > 0.55f)
        {
            float t = (landT - 0.55f) / 0.3f;
            squash = 1 - MathF.Sin(t * MathF.PI) * 0.14f;
        }
        if (swim) { bob = (MathF.Sin(Time * 3) + 1) * 3 * s; tilt = MathF.Sin(Time * 2.1f) * 4; }

        var white = A(Color.White, alpha);
        // тень
        float sh0 = 1 - Math.Clamp((jumpY + lift) / (cs * 2), 0, 0.7f);
        Tex(Assets.T("shadow"), gx, gy, cs * 0.86f * sh0 * scale, cs * 0.3f * sh0 * scale, A(Color.White, alpha * 0.9f));

        float lifted = jumpY + lift;
        // сапожки
        if (!swim)
        {
            float fw = 36 * s, fh = 22 * s;
            Tex(Assets.T("foot_left"), gx - 15 * s, gy - liftL - lifted, fw, fh, white, -tilt * 0.5f, 0.5f, 1f);
            Tex(Assets.T("foot_right"), gx + 15 * s, gy - liftR - lifted, fw, fh, white, -tilt * 0.5f, 0.5f, 1f);
        }
        // корпус: точка опоры (64,165) в текстуре 128×192
        float bw = 128 * s, bh = 192 * s * squash;
        float by = gy - (swim ? 2 * s : 13 * s) - bob - lifted;
        Raylib.DrawTexturePro(body, new Rectangle(0, 0, body.Width, body.Height), new Rectangle(gx, by, bw * (2 - squash), bh),
            new Vector2(bw * (2 - squash) * 0.5f, bh * (165f / 192f)), tilt + rot, white);
        if (swim)
        {
            // круги на воде
            float r = (Time * 0.8f) % 1;
            Raylib.DrawEllipseLines((int)gx, (int)(gy - 4 * s), cs * (0.3f + r * 0.25f), cs * (0.1f + r * 0.08f), new Color(220, 240, 255, (int)(160 * (1 - r) * alpha)));
        }
    }
}
