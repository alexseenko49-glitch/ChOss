using Raylib_cs;

namespace ChOss;

public static class Program
{
    public static void Main(string[] args)
    {
        int si = Array.IndexOf(args, "--sim");
        if (si >= 0 && args.Length > si + 3)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Tune.D0 = float.Parse(args[si + 3], inv); Tune.D1 = float.Parse(args[si + 4], inv);
            Tune.Move = double.Parse(args[si + 5], inv); Tune.Aggro = double.Parse(args[si + 6], inv); Tune.Sight = int.Parse(args[si + 7]); if (args.Length > si + 8) World.SlideRange = int.Parse(args[si + 8]);
        }
        if (si >= 0) { Sim.Run(int.Parse(args[si + 1]), int.Parse(args[si + 2])); return; }
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.Msaa4xHint | ConfigFlags.VSyncHint);
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        Raylib.InitWindow(1280, 720, "ChOss — шахматы, в которых вы пешка");
        Raylib.SetWindowMinSize(960, 600);
        Raylib.SetExitKey(KeyboardKey.Null);
        Raylib.SetTargetFPS(60);
        Assets.Load();
        var icon = Raylib.LoadImageFromTexture(Assets.T("piece_white_pawn"));
        Raylib.ImageResize(ref icon, 64, 96);
        Raylib.SetWindowIcon(icon);

        var game = new Game();
        AutoTest test = null;
        int ai = Array.IndexOf(args, "--autotest");
        if (ai >= 0 && ai + 1 < args.Length) test = new AutoTest(game, args[ai + 1]);

        while (!Raylib.WindowShouldClose() && !game.Quit)
        {
            float dt = MathF.Min(Raylib.GetFrameTime(), 0.05f);
            if (test != null) { dt = 1f / 60f; test.Step(); if (test.Finished) break; }
            game.Update(dt);
            game.Virtual = KeyboardKey.Null;
            game.Draw();
        }
        Raylib.CloseWindow();
    }
}

/// Автоматический прогон для проверки сборки: нажимает клавиши и делает снимки экрана.
public class AutoTest
{
    readonly Game g;
    readonly string dir;
    readonly Queue<string> cmds = new();
    float wait;
    public bool Finished;

    public AutoTest(Game game, string outDir)
    {
        g = game; dir = outDir;
        Directory.CreateDirectory(dir);
        var script = Environment.GetEnvironmentVariable("CHOSS_SCRIPT") ??
            "wait 1.0;shot menu;key Enter;wait 1.5;shot start;W 3;wait 0.17;shot walk;wait 1;W 3;wait 1;shot edge;W 1;wait 1.2;shot fall;wait 2.5;shot text;wait 5;shot land;wait 1.5;W 6;wait 1;shot big;quit";
        foreach (var c in script.Split(';')) cmds.Enqueue(c.Trim());
    }

    bool Busy() => (bool)typeof(Game).GetMethod("Busy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(g, null)!;

    public void Step()
    {
        if (wait > 0) { wait -= 1f / 60f; return; }
        if (cmds.Count == 0) { Finished = true; return; }
        var parts = cmds.Peek().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (parts[0])
        {
            case "wait": wait = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture); cmds.Dequeue(); break;
            case "shot": g.PendingShot = Path.Combine(dir, parts[1] + ".png"); cmds.Dequeue(); break;
            case "key": g.Virtual = Enum.Parse<KeyboardKey>(parts[1]); cmds.Dequeue(); break;
            case "spin": g.StartWheel(); cmds.Dequeue(); break;
            case "seg":   // принудительный результат колеса (для проверки)
                g.ForcedSegment = int.Parse(parts[1]); cmds.Dequeue(); break;
            case "quit": Finished = true; break;
            case "dump":
                Console.WriteLine($"P {g.PC},{g.PR} cam {g.CamX:F2},{g.CamY:F2}");
                foreach (var e in g.W.Enemies) if (Math.Abs(e.R - g.PR) <= 4) Console.WriteLine($"  {e.Type} {e.C},{e.R} vis {e.Mo.X:F2},{e.Mo.Y:F2} app {e.Appear:F2} dying {e.Dying}");
                foreach (var k in g.W.Threats(g.PC, g.PR)) Console.WriteLine($"  T {(int)(k >> 32)},{(int)(uint)k}");
                cmds.Dequeue(); break;
            case "W": case "Q": case "R":
            {
                if (g.Scr != Screen.Play) { cmds.Dequeue(); break; }
                if (Busy()) break;
                int n = int.Parse(parts[1]);
                g.Virtual = Enum.Parse<KeyboardKey>(parts[0]);
                cmds.Dequeue();
                if (n > 1) { var rest = cmds.ToList(); cmds.Clear(); cmds.Enqueue(parts[0] + " " + (n - 1)); foreach (var c in rest) cmds.Enqueue(c); }
                break;
            }
            case "play":   // простой бот: бьёт, если можно; иначе шагает, если безопасно; иначе ждёт
            {
                if (g.Scr != Screen.Play) { cmds.Dequeue(); break; }
                if (Busy()) break;
                int n = int.Parse(parts[1]);
                g.Virtual = g.BotChoice();
                cmds.Dequeue();
                if (n > 1) { var rest = cmds.ToList(); cmds.Clear(); cmds.Enqueue("play " + (n - 1)); foreach (var c in rest) cmds.Enqueue(c); }
                break;
            }
            default: cmds.Dequeue(); break;
        }
    }
}
