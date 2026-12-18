using System.Reflection;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChOss;

/// Загрузка встроенных текстур и шрифтов (одинаково на Windows и Android).
public static class Assets
{
    static readonly Dictionary<string, Texture2D> Tex = new();
    public static FontSystem Ui, UiBold, Serif, SerifBig, Head, Fancy;
    public static bool Mipmaps = true;

    static Stream Res(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        return asm.GetManifestResourceStream(name) ?? throw new Exception("Нет ресурса " + name);
    }

    static byte[] Bytes(string name)
    {
        using var s = Res(name);
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public static Texture2D T(string name)
    {
        if (Tex.TryGetValue(name, out var t)) return t;
        Texture2D raw;
        using (var s = Res("tex." + name + ".png")) raw = Texture2D.FromStream(Gx.Dev, s);
        int w = raw.Width, h = raw.Height;
        var data = new Color[w * h];
        raw.GetData(data);
        raw.Dispose();
        // предумножение альфы: края спрайтов без тёмной каймы
        for (int i = 0; i < data.Length; i++)
        {
            var c = data[i];
            data[i] = new Color(c.R * c.A / 255, c.G * c.A / 255, c.B * c.A / 255, (int)c.A);
        }
        bool mips = Mipmaps;
        t = new Texture2D(Gx.Dev, w, h, mips, SurfaceFormat.Color);
        t.SetData(0, null, data, 0, data.Length);
        if (mips)
        {
            int level = 1;
            while ((w > 1 || h > 1) && level < t.LevelCount)
            {
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                var nd = new Color[nw * nh];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int r = 0, g = 0, b = 0, a = 0;
                        for (int dy = 0; dy < 2; dy++)
                            for (int dx = 0; dx < 2; dx++)
                            {
                                int sx = Math.Min(w - 1, x * 2 + dx), sy = Math.Min(h - 1, y * 2 + dy);
                                var c = data[sy * w + sx];
                                r += c.R; g += c.G; b += c.B; a += c.A;
                            }
                        nd[y * nw + x] = new Color(r / 4, g / 4, b / 4, a / 4);
                    }
                t.SetData(level, null, nd, 0, nd.Length);
                data = nd; w = nw; h = nh; level++;
            }
        }
        Tex[name] = t;
        return t;
    }

    static FontSystem LoadFont(string file)
    {
        var fs = new FontSystem(new FontSystemSettings { FontResolutionFactor = 1.5f, KernelWidth = 1, KernelHeight = 1 });
        fs.AddFont(Bytes("font." + file));
        return fs;
    }

    public static void Load()
    {
        Ui = LoadFont("Rubik-Medium.ttf");
        UiBold = LoadFont("Rubik-Bold.ttf");
        Head = LoadFont("RussoOne-Regular.ttf");
        Fancy = LoadFont("RuslanDisplay-Regular.ttf");
        Serif = Head; SerifBig = Head;
        foreach (var n in new[] { "abyss", "fog", "board_frame", "table" }) Gx.Tiled.Add(T(n));
        for (int i = 0; i < 8; i++) Gx.Tiled.Add(T("water_" + i));
    }
}
