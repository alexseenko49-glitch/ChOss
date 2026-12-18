using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChOss;

/// Окно игры (MonoGame): одно и то же на Windows и Android.
public class ChOssApp : Game
{
    readonly GraphicsDeviceManager gfx;
    readonly bool touch;
    readonly string[] args;
    GameState state;
    AutoTest test;

    public ChOssApp(bool touch, string[] args = null)
    {
        this.touch = touch;
        this.args = args ?? Array.Empty<string>();
        gfx = new GraphicsDeviceManager(this) { SynchronizeWithVerticalRetrace = true };
        IsFixedTimeStep = false;
        if (touch)
        {
            gfx.IsFullScreen = true;
            gfx.SupportedOrientations = DisplayOrientation.LandscapeLeft | DisplayOrientation.LandscapeRight;
        }
        else
        {
            gfx.PreferredBackBufferWidth = 1280;
            gfx.PreferredBackBufferHeight = 720;
            gfx.HardwareModeSwitch = false;
            Window.AllowUserResizing = true;
            Window.Title = "ChOss — шахматы, в которых вы пешка";
            IsMouseVisible = true;
            Window.ClientSizeChanged += (_, _) =>
            {
                var b = Window.ClientBounds;
                if (b.Width < 320 || b.Height < 240) return;
                if (gfx.PreferredBackBufferWidth == b.Width && gfx.PreferredBackBufferHeight == b.Height) return;
                gfx.PreferredBackBufferWidth = b.Width;
                gfx.PreferredBackBufferHeight = b.Height;
                gfx.ApplyChanges();
            };
            Platform.ToggleFullscreen = () => gfx.ToggleFullScreen();
            Platform.Quit = Exit;
        }
    }

    protected override void Initialize()
    {
        Input.Touch = touch;
        base.Initialize();
    }

    protected override void LoadContent()
    {
        Gx.Init(GraphicsDevice);
        Assets.Mipmaps = !touch;
        Assets.Load();
        state = new GameState();
        int ai = Array.IndexOf(args, "--autotest");
        if (ai >= 0 && ai + 1 < args.Length) test = new AutoTest(state, args[ai + 1]);
    }

    protected override void Update(GameTime gameTime)
    {
        float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
        Input.Update();
        if (test != null)
        {
            dt = 1f / 60f;
            test.Step();
            if (test.Finished) { Exit(); return; }
        }
        state.Update(dt);
        Input.Virtual = null;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        var pp = GraphicsDevice.PresentationParameters;
        Gx.ScreenW = pp.BackBufferWidth;
        Gx.ScreenH = pp.BackBufferHeight;
        var frame = state.Draw();
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        Gx.Begin(SamplerState.PointClamp);
        Gx.SB.Draw(frame, Vector2.Zero, Color.White);
        Gx.End();
        base.Draw(gameTime);
    }
}

/// Автоматический прогон для проверки: нажимает «клавиши» и делает снимки экрана.
public class AutoTest
{
    readonly GameState g;
    readonly string dir;
    readonly Queue<string> cmds = new();
    float wait;
    public bool Finished;

    public AutoTest(GameState game, string outDir)
    {
        g = game; dir = outDir;
        Directory.CreateDirectory(dir);
        var script = Environment.GetEnvironmentVariable("CHOSS_SCRIPT") ??
            "wait 1.0;shot menu;key Confirm;wait 1.5;shot start;quit";
        foreach (var c in script.Split(';')) cmds.Enqueue(c.Trim());
    }

    bool Busy() => g.Busy();

    void Repeat(string head, int n)
    {
        if (n <= 1) return;
        var rest = cmds.ToList(); cmds.Clear(); cmds.Enqueue(head + " " + (n - 1)); foreach (var c in rest) cmds.Enqueue(c);
    }

    public void Step()
    {
        if (wait > 0) { wait -= 1f / 60f; return; }
        if (cmds.Count == 0) { Finished = true; return; }
        var parts = cmds.Peek().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        switch (parts[0])
        {
            case "wait": wait = float.Parse(parts[1], inv); cmds.Dequeue(); break;
            case "shot": g.PendingShot = Path.Combine(dir, parts[1] + ".png"); cmds.Dequeue(); break;
            case "key": Input.Virtual = Enum.Parse<Act>(parts[1]); cmds.Dequeue(); break;
            case "spin": g.StartWheel(); cmds.Dequeue(); break;
            case "seg": g.ForcedSegment = int.Parse(parts[1]); cmds.Dequeue(); break;
            case "touch": Input.Touch = parts[1] == "1"; cmds.Dequeue(); break;
            case "quit": Finished = true; break;
            case "W": case "Q": case "R":
            {
                if (g.Scr != Screen.Play) { cmds.Dequeue(); break; }
                if (Busy()) break;
                int n = int.Parse(parts[1]);
                Input.Virtual = parts[0] == "W" ? Act.Forward : parts[0] == "Q" ? Act.Attack : Act.Skip;
                cmds.Dequeue(); Repeat(parts[0], n);
                break;
            }
            case "play":
            {
                if (g.Scr != Screen.Play) { cmds.Dequeue(); break; }
                if (Busy()) break;
                int n = int.Parse(parts[1]);
                Input.Virtual = g.BotChoice();
                cmds.Dequeue(); Repeat("play", n);
                break;
            }
            default: cmds.Dequeue(); break;
        }
    }
}
