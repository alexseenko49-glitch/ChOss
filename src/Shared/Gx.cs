using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChOss;

/// Прямоугольник с дробными координатами.
public struct Rect
{
    public float X, Y, Width, Height;
    public Rect(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
    public bool Contains(Vector2 p) => p.X >= X && p.X <= X + Width && p.Y >= Y && p.Y <= Y + Height;
}

public struct NPatchInfo
{
    public Rect Source;
    public int Left, Top, Right, Bottom;
}

/// Небольшой слой рисования поверх SpriteBatch: те же простые операции на Windows и Android.
public static class Gx
{
    public static GraphicsDevice Dev;
    public static SpriteBatch SB;
    public static Texture2D Pixel, Circle, Ring, RoundFill, RoundLine, GradDown;
    public static readonly HashSet<Texture2D> Tiled = new();
    static bool begun;
    static SamplerState cur = SamplerState.LinearClamp;
    public static int ScreenW, ScreenH;

    /// Цвет в предумноженной альфе (так смешивает SpriteBatch).
    public static Color P(Color c) => new(c.R * c.A / 255, c.G * c.A / 255, c.B * c.A / 255, (int)c.A);

    public static void Init(GraphicsDevice dev)
    {
        Dev = dev;
        SB = new SpriteBatch(dev);
        Pixel = new Texture2D(dev, 1, 1);
        Pixel.SetData(new[] { Color.White });
        Circle = MakeShape(128, (x, y) => Coverage(Dist(x, y, 128) - 62));
        Ring = MakeShape(256, (x, y) => { float d = Dist(x, y, 256); return Coverage(MathF.Abs(d - 124) - 2.2f); });
        RoundFill = MakeShape(64, (x, y) => Coverage(RoundDist(x, y, 64, 31) ));
        RoundLine = MakeShape(64, (x, y) => Coverage(MathF.Abs(RoundDist(x, y, 64, 31) + 1.5f) - 1.2f));
        GradDown = new Texture2D(dev, 1, 64);
        var g = new Color[64];
        for (int i = 0; i < 64; i++) { float a = 1 - i / 63f; g[i] = new Color(a, a, a, a); }
        GradDown.SetData(g);
    }

    static float Dist(int x, int y, int s) => MathF.Sqrt((x + 0.5f - s / 2f) * (x + 0.5f - s / 2f) + (y + 0.5f - s / 2f) * (y + 0.5f - s / 2f));
    static float Coverage(float sd) => Math.Clamp(0.5f - sd, 0, 1);

    static float RoundDist(int x, int y, int s, float r)
    {
        float px = MathF.Abs(x + 0.5f - s / 2f) - (s / 2f - r - 1), py = MathF.Abs(y + 0.5f - s / 2f) - (s / 2f - r - 1);
        float ox = MathF.Max(px, 0), oy = MathF.Max(py, 0);
        return MathF.Sqrt(ox * ox + oy * oy) + MathF.Min(MathF.Max(px, py), 0) - r;
    }

    static Texture2D MakeShape(int s, Func<int, int, float> cov)
    {
        var t = new Texture2D(Dev, s, s);
        var d = new Color[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++) { float a = cov(x, y); d[y * s + x] = new Color(a, a, a, a); }
        t.SetData(d);
        return t;
    }

    // -------------------------------------------------------------- пакет
    public static void Begin(SamplerState s = null)
    {
        cur = s ?? SamplerState.LinearClamp;
        SB.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, cur, DepthStencilState.None, RasterizerState.CullNone);
        begun = true;
    }

    public static void End() { if (begun) SB.End(); begun = false; }

    static void Use(SamplerState s)
    {
        if (cur == s && begun) return;
        End(); Begin(s);
    }

    public static void Target(RenderTarget2D rt)
    {
        End();
        Dev.SetRenderTarget(rt);
        Begin();
    }

    public static void Clear(Color c) => Dev.Clear(c);

    // -------------------------------------------------------------- текстуры
    public static void DrawTexturePro(Texture2D t, Rect src, Rect dst, Vector2 origin, float rotDeg, Color tint)
    {
        if (dst.Width == 0 || dst.Height == 0 || src.Width == 0 || src.Height == 0 || tint.A == 0) return;
        Use(Tiled.Contains(t) ? SamplerState.LinearWrap : SamplerState.LinearClamp);
        var fx = SpriteEffects.None;
        float sw = src.Width, sh = src.Height;
        if (sh < 0) { fx |= SpriteEffects.FlipVertically; sh = -sh; }
        if (sw < 0) { fx |= SpriteEffects.FlipHorizontally; sw = -sw; }
        var srcR = new Rectangle((int)MathF.Floor(src.X), (int)MathF.Floor(src.Y), Math.Max(1, (int)MathF.Round(sw)), Math.Max(1, (int)MathF.Round(sh)));
        var scale = new Vector2(dst.Width / srcR.Width, dst.Height / srcR.Height);
        var org = new Vector2(origin.X / scale.X, origin.Y / scale.Y);
        SB.Draw(t, new Vector2(dst.X, dst.Y), srcR, P(tint), MathHelper.ToRadians(rotDeg), org, scale, fx, 0);
    }

    public static void DrawTextureNPatch(Texture2D t, NPatchInfo n, Rect d, Vector2 origin, float rot, Color tint)
    {
        float l = n.Left, r = n.Right, tp = n.Top, b = n.Bottom;
        float sx = n.Source.X, sy = n.Source.Y, sw = n.Source.Width, sh = n.Source.Height;
        float k = Math.Min(1f, Math.Min(d.Width / (l + r), d.Height / (tp + b)));
        float dl = l * k, dr = r * k, dt = tp * k, db = b * k;
        float[] xs = { d.X, d.X + dl, d.X + d.Width - dr, d.X + d.Width };
        float[] ys = { d.Y, d.Y + dt, d.Y + d.Height - db, d.Y + d.Height };
        float[] us = { sx, sx + l, sx + sw - r, sx + sw };
        float[] vs = { sy, sy + tp, sy + sh - b, sy + sh };
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                DrawTexturePro(t, new Rect(us[i], vs[j], us[i + 1] - us[i], vs[j + 1] - vs[j]),
                    new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]), Vector2.Zero, 0, tint);
    }

    // -------------------------------------------------------------- фигуры
    public static void DrawRectangle(int x, int y, int w, int h, Color c) =>
        DrawTexturePro(Pixel, new Rect(0, 0, 1, 1), new Rect(x, y, w, h), Vector2.Zero, 0, c);

    public static void DrawRectangleGradientV(int x, int y, int w, int h, Color top, Color bottom)
    {
        if (h <= 0) return;
        DrawTexturePro(GradDown, new Rect(0, 0, 1, 64), new Rect(x, y, w, h), Vector2.Zero, 0, top);
        DrawTexturePro(GradDown, new Rect(0, 0, 1, -64), new Rect(x, y, w, h), Vector2.Zero, 0, bottom);
    }

    static void Rounded(Texture2D tex, Rect r, float roundness, Color c)
    {
        float rad = Math.Max(2, roundness * Math.Min(r.Width, r.Height) / 2);
        var n = new NPatchInfo { Source = new Rect(0, 0, 64, 64), Left = 32, Right = 32, Top = 32, Bottom = 32 };
        // угол текстуры 32 px соответствует радиусу rad
        float k = rad / 32f;
        float l = 32 * k;
        float[] xs = { r.X, r.X + l, r.X + r.Width - l, r.X + r.Width };
        float[] ys = { r.Y, r.Y + l, r.Y + r.Height - l, r.Y + r.Height };
        float[] us = { 0, 31, 33, 64 };
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                if (xs[i + 1] > xs[i] && ys[j + 1] > ys[j])
                    DrawTexturePro(tex, new Rect(us[i], us[j], us[i + 1] - us[i], us[j + 1] - us[j]),
                        new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]), Vector2.Zero, 0, c);
        _ = n;
    }

    public static void DrawRectangleRounded(Rect r, float roundness, int seg, Color c) => Rounded(RoundFill, r, roundness, c);
    public static void DrawRectangleRoundedLines(Rect r, float roundness, int seg, Color c) => Rounded(RoundLine, r, roundness, c);

    public static void DrawEllipseLines(int cx, int cy, float rx, float ry, Color c) =>
        DrawTexturePro(Ring, new Rect(0, 0, 256, 256), new Rect(cx - rx * 1.03f, cy - ry * 1.03f, rx * 2.06f, ry * 2.06f), Vector2.Zero, 0, c);

    public static void DrawCircleV(Vector2 p, float r, Color c) =>
        DrawTexturePro(Circle, new Rect(0, 0, 128, 128), new Rect(p.X - r * 1.03f, p.Y - r * 1.03f, r * 2.06f, r * 2.06f), Vector2.Zero, 0, c);

    public static void DrawCircleLinesV(Vector2 p, float r, Color c) => DrawEllipseLines((int)p.X, (int)p.Y, r, r, c);

    // -------------------------------------------------------------- текст
    public static void DrawTextEx(FontSystem f, string s, Vector2 pos, float size, float spacing, Color c)
    {
        if (c.A == 0 || string.IsNullOrEmpty(s)) return;
        Use(SamplerState.LinearClamp);
        f.GetFont(Math.Max(6, (int)MathF.Round(size))).DrawText(SB, s, pos, P(c));
    }

    public static Vector2 MeasureTextEx(FontSystem f, string s, float size, float spacing)
    {
        var v = f.GetFont(Math.Max(6, (int)MathF.Round(size))).MeasureString(s);
        return new Vector2(v.X, v.Y);
    }
}
