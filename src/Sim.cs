namespace ChOss;

/// Прогон без окна для настройки баланса: бот играет много партий на Великой доске.
public static class Sim
{
    public static Enemy Target(World w, int pc, int pr)
    {
        Enemy best = null;
        foreach (int dc in new[] { -1, 1 })
        {
            var e = w.At(pc + dc, pr + 1);
            if (e != null && !e.Dying && (best == null || Names.Value(e.Type) > Names.Value(best.Type))) best = e;
        }
        return best;
    }

    /// 0 — ждать, 1 — вперёд, 2 — атаковать. Бот примерно как осторожный игрок.
    public static int Choose(World w, int pc, int pr)
    {
        var th = w.Threats(pc, pr);
        bool Safe(int c, int r) => !th.Contains(World.Key(c, r));
        var t = Target(w, pc, pr);
        bool fwd = w.Passable(pc, pr + 1) && w.At(pc, pr + 1) == null;
        bool aimed = w.Aiming(pc, pr).Any();
        if (t != null && Safe(t.C, t.R)) return 2;
        if (fwd && Safe(pc, pr + 1)) return 1;
        if (!aimed) return 0;
        if (t != null) return 2;
        if (fwd) return 1;
        return 0;
    }

    public static void Run(int games, int maxTurns)
    {
        var rows = new List<int>();
        var killers = new Dictionary<string, int>();
        var diag = new Dictionary<string, int>();
        for (int g = 0; g < games; g++)
        {
            var w = new World(true, 1000 + g);
            int pc = 5, pr = 9, turn = 0;
            w.SpawnedUpTo = pr + 4;
            w.SpawnAhead(pc, pr);
            string why = "лимит";
            while (turn < maxTurns && pr < w.Rows)
            {
                int act = Choose(w, pc, pr);
                if (act == 1) { w.MarkAmbush(pc, pr + 1, pc, pr); pr++; }
                else if (act == 2)
                {
                    var t = Target(w, pc, pr);
                    w.Kill(t, false); w.Enemies.Remove(t);
                    w.MarkAmbush(t.C, t.R, pc, pr);
                    pc = t.C; pr = t.R;
                }
                turn++;
                w.SpawnAhead(pc, pr);
                var k = w.EnemyTurn(turn, pc, pr, (_, _, _) => { });
                w.Enemies.RemoveAll(e => e.Dying);
                if (k != null)
                {
                    why = k.Type.ToString();
                    bool fwd = w.Passable(pc, pr + 1) && w.At(pc, pr + 1) == null;
                    var th = w.Threats(pc, pr);
                    string st = !fwd ? (w.At(pc, pr + 1) != null ? "впереди:" + w.At(pc, pr + 1).Type : "впереди провал") : (th.Contains(World.Key(pc, pr + 1)) ? "впереди под ударом" : "впереди свободно");
                    diag[st] = diag.GetValueOrDefault(st) + 1;
                    break;
                }
            }
            rows.Add(pr - 9);
            killers[why] = killers.GetValueOrDefault(why) + 1;
        }
        rows.Sort();
        Console.WriteLine($"партий {games}: медиана рядов {rows[rows.Count / 2]}, 25% {rows[rows.Count / 4]}, 75% {rows[rows.Count * 3 / 4]}, макс {rows[^1]}");
        Console.WriteLine(string.Join(", ", diag.Select(p => p.Key + "=" + p.Value)));
        Console.WriteLine(string.Join(", ", killers.Select(p => p.Key + "=" + p.Value)));
    }
}
