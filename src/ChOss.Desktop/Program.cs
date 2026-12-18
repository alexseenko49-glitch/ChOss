namespace ChOss;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        int si = Array.IndexOf(args, "--sim");
        if (si >= 0) { Sim.Run(int.Parse(args[si + 1]), int.Parse(args[si + 2])); return; }
        using var app = new ChOssApp(false, args);
        app.Run();
    }
}
