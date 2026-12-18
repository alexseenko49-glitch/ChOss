using System.Reflection;
using Raylib_cs;

namespace ChOss;

/// Загрузка встроенных в .exe текстур, шрифтов и шейдера тумана.
public static class Assets
{
    static readonly Dictionary<string, Texture2D> Tex = new();
    public static Font Ui, UiBold, Serif, SerifBig;
    public static Shader Fog;
    public static int FogRes, FogTime, FogColor, FogStrength, FogTex;

    static byte[] Res(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var s = asm.GetManifestResourceStream(name) ?? throw new Exception("Нет ресурса " + name);
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    public static Texture2D T(string name)
    {
        if (Tex.TryGetValue(name, out var t)) return t;
        var img = Raylib.LoadImageFromMemory(".png", Res("tex." + name + ".png"));
        t = Raylib.LoadTextureFromImage(img);
        Raylib.UnloadImage(img);
        Raylib.GenTextureMipmaps(ref t);
        Raylib.SetTextureFilter(t, TextureFilter.Trilinear);
        Tex[name] = t;
        return t;
    }

    static Font LoadFont(string file, int size)
    {
        var cps = new List<int>();
        for (int c = 32; c < 127; c++) cps.Add(c);
        for (int c = 0x400; c <= 0x45F; c++) cps.Add(c);
        cps.AddRange(new[] { 0x2014, 0x2013, 0x2026, 0xAB, 0xBB, 0x2116, 0xD7, 0xB7, 0x2192, 0x2190, 0x2191, 0x2193, 0xB0 });
        var f = Raylib.LoadFontFromMemory(".ttf", Res("font." + file), size, cps.ToArray(), cps.Count);
        Raylib.GenTextureMipmaps(ref f.Texture);
        Raylib.SetTextureFilter(f.Texture, TextureFilter.Trilinear);
        return f;
    }

    const string Vs = @"#version 330
in vec3 vertexPosition;
in vec2 vertexTexCoord;
in vec4 vertexColor;
uniform mat4 mvp;
out vec2 fragTexCoord;
out vec4 fragColor;
void main(){ fragTexCoord = vertexTexCoord; fragColor = vertexColor; gl_Position = mvp*vec4(vertexPosition,1.0); }";

    // Туман: по краям экрана картинка размывается и тонет в дымке.
    const string Fs = @"#version 330
in vec2 fragTexCoord;
in vec4 fragColor;
uniform sampler2D texture0;
uniform sampler2D fogTex;
uniform vec2 resolution;
uniform float time;
uniform vec3 fogColor;
uniform float strength;
out vec4 finalColor;
void main(){
    vec2 uv = fragTexCoord;
    float aspect = resolution.x / resolution.y;
    float ex = min(uv.x, 1.0 - uv.x) * aspect;
    float ey = min(uv.y, 1.0 - uv.y);
    float e = min(ex, ey);
    float k = 1.0 - smoothstep(0.0, 0.24, e);
    float rad = k * 7.0 * strength;
    vec2 px = 1.0 / resolution;
    vec4 acc = vec4(0.0); float w = 0.0;
    for (int i = -3; i <= 3; i++)
      for (int j = -3; j <= 3; j++) {
        vec2 o = vec2(float(i), float(j));
        float ww = exp(-dot(o, o) / 8.0);
        acc += texture(texture0, uv + o * px * rad) * ww; w += ww;
      }
    vec4 c = acc / w;
    float n1 = texture(fogTex, uv * vec2(aspect, 1.0) * 1.1 + vec2(time * 0.012, time * 0.005)).a;
    float n2 = texture(fogTex, uv * vec2(aspect, 1.0) * 2.3 - vec2(time * 0.007, time * 0.011)).a;
    float f = k * (0.35 + 0.4 * n1 + 0.25 * n2) * strength;
    c.rgb = mix(c.rgb, fogColor, clamp(f, 0.0, 0.92));
    finalColor = vec4(c.rgb, 1.0) * fragColor;
}";

    public static void Load()
    {
        Ui = LoadFont("LiberationSans-Regular.ttf", 48);
        UiBold = LoadFont("LiberationSans-Bold.ttf", 48);
        Serif = LoadFont("LiberationSerif-Bold.ttf", 64);
        SerifBig = LoadFont("LiberationSerif-Bold.ttf", 128);
        Fog = Raylib.LoadShaderFromMemory(Vs, Fs);
        FogRes = Raylib.GetShaderLocation(Fog, "resolution");
        FogTime = Raylib.GetShaderLocation(Fog, "time");
        FogColor = Raylib.GetShaderLocation(Fog, "fogColor");
        FogStrength = Raylib.GetShaderLocation(Fog, "strength");
        FogTex = Raylib.GetShaderLocation(Fog, "fogTex");
        foreach (var n in new[] { "abyss", "fog", "board_frame" })
            Raylib.SetTextureWrap(T(n), TextureWrap.Repeat);
        for (int i = 0; i < 8; i++) Raylib.SetTextureWrap(T("water_" + i), TextureWrap.Repeat);
    }
}
