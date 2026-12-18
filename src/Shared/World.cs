namespace ChOss;

/// Состояние доски: клетки (провалы, вода, пустота), враги и их ходы.
/// Доска 6000×6000 нигде не хранится целиком: клетки «обычные» по умолчанию,
/// а враги и изменения существуют только рядом с игроком.
public static class Tune
{
    public static float D0 = 0.022f, D1 = 0.03f;
    public static double Move = 0.35, Aggro = 0.2;
    public static int Sight = 4;
}

public class World
{
    public const int BigSize = 6000;

    public readonly bool Big;
    public readonly int Cols, Rows;
    public readonly Dictionary<long, int> Pits = new();    // клетка -> ход, когда провал засыплется
    public readonly Dictionary<long, int> Water = new();   // клетка -> ход, когда вода уйдёт
    public readonly Dictionary<long, float> WaterAge = new();
    public readonly List<Enemy> Enemies = new();
    public readonly Dictionary<long, Enemy> Occ = new();
    public int VoidRow = int.MinValue;                     // всё, что ниже или равно, поглощено пустотой
    public int DoomTurns;                                  // сколько ходов ещё наступает пустота
    public int SpawnedUpTo;                                // до какого ряда уже рождены враги
    public readonly HashSet<long> Chests = new();          // сундуки с предметами
    public int FrozenTurns;                                // враги заморожены песочными часами
    public const int BigStartCol = 3000;                   // на Великой доске E — это её середина
    public readonly Random Rng;

    public World(bool big, int seed)
    {
        Big = big;
        Cols = Rows = big ? BigSize : 8;
        Rng = new Random(seed);
    }

    public static long Key(int c, int r) => ((long)c << 32) | (uint)r;

    /// Имя столбца. На Великой доске столбец E — середина; левее A идут A', B', C'…
    public string ColName(int c)
    {
        if (!Big) return Names.Column(c);
        int rel = c - BigStartCol + 5;
        return rel >= 1 ? Names.Column(rel) : Names.Column(1 - rel) + "'";
    }

    public string Cell(int c, int r) => ColName(c) + r;

    public bool OnBoard(int c, int r) => c >= 1 && c <= Cols && r >= 1 && r <= Rows && r > VoidRow;
    public bool IsPit(int c, int r) => Pits.ContainsKey(Key(c, r));
    public bool IsWater(int c, int r) => Water.ContainsKey(Key(c, r));
    public bool Passable(int c, int r) => OnBoard(c, r) && !IsPit(c, r);
    public Enemy At(int c, int r) => Occ.TryGetValue(Key(c, r), out var e) ? e : null;

    public void Place(Enemy e) { Enemies.Add(e); Occ[Key(e.C, e.R)] = e; }

    public void MoveEnemy(Enemy e, int c, int r)
    {
        Occ.Remove(Key(e.C, e.R));
        e.C = c; e.R = r;
        Occ[Key(c, r)] = e;
    }

    public void Kill(Enemy e, bool fell)
    {
        Occ.Remove(Key(e.C, e.R));
        e.Dying = true; e.Fell = fell; e.DieT = 0;
    }

    // ------------------------------------------------------------------ атака
    static readonly (int, int)[] KnightD = { (1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2) };
    static readonly (int, int)[] Diag = { (1, 1), (1, -1), (-1, 1), (-1, -1) };
    static readonly (int, int)[] Ortho = { (1, 0), (-1, 0), (0, 1), (0, -1) };
    static readonly (int, int)[] All8 = { (1, 1), (1, -1), (-1, 1), (-1, -1), (1, 0), (-1, 0), (0, 1), (0, -1) };
    public static int SlideRange = 2;   // дальнобойные фигуры бьют не дальше 2 клеток (иначе нечестно из тумана)

    static (int, int)[] Dirs(PieceType t) => t switch
    {
        PieceType.Bishop => Diag,
        PieceType.Rook => Ortho,
        _ => All8,
    };

    /// Бьёт ли фигура e клетку (tc, tr) при текущей расстановке.
    public bool Attacks(Enemy e, int tc, int tr)
    {
        int dc = tc - e.C, dr = tr - e.R;
        switch (e.Type)
        {
            case PieceType.Pawn:
                return dr == -1 && Math.Abs(dc) == 1;   // чёрные идут вниз и бьют по диагонали вниз
            case PieceType.Knight:
                return (Math.Abs(dc) == 1 && Math.Abs(dr) == 2) || (Math.Abs(dc) == 2 && Math.Abs(dr) == 1);
            case PieceType.King:
                return Math.Max(Math.Abs(dc), Math.Abs(dr)) == 1;
            default:
                if (dc == 0 && dr == 0) return false;
                bool diag = Math.Abs(dc) == Math.Abs(dr);
                bool ortho = dc == 0 || dr == 0;
                if (e.Type == PieceType.Bishop && !diag) return false;
                if (e.Type == PieceType.Rook && !ortho) return false;
                if (e.Type == PieceType.Queen && !diag && !ortho) return false;
                int n = Math.Max(Math.Abs(dc), Math.Abs(dr));
                if (n > SlideRange) return false;
                int sx = Math.Sign(dc), sy = Math.Sign(dr);
                for (int i = 1; i < n; i++)
                    if (At(e.C + sx * i, e.R + sy * i) != null) return false;
                return true;
        }
    }

    /// Куда фигура может пойти (без взятия), не наступая на игрока.
    public List<(int c, int r)> Moves(Enemy e, int pc, int pr)
    {
        var list = new List<(int, int)>();
        bool Free(int c, int r) => Passable(c, r) && At(c, r) == null && !(c == pc && r == pr);
        switch (e.Type)
        {
            case PieceType.Pawn:
                if (Free(e.C, e.R - 1)) list.Add((e.C, e.R - 1));
                break;
            case PieceType.Knight:
                foreach (var (dx, dy) in KnightD) if (Free(e.C + dx, e.R + dy)) list.Add((e.C + dx, e.R + dy));
                break;
            case PieceType.King:
                foreach (var (dx, dy) in All8) if (Free(e.C + dx, e.R + dy)) list.Add((e.C + dx, e.R + dy));
                break;
            default:
                foreach (var (dx, dy) in Dirs(e.Type))
                    for (int i = 1; i <= SlideRange; i++)
                    {
                        int c = e.C + dx * i, r = e.R + dy * i;
                        if (!OnBoard(c, r) || At(c, r) != null || (c == pc && r == pr)) break;
                        if (IsPit(c, r)) continue;   // через провал можно «перелететь», но не встать
                        list.Add((c, r));
                    }
                break;
        }
        return list;
    }

    /// Враг виден игроку (и только тогда может его взять).
    public static bool Visible(int ec, int er, int pc, int pr) =>
        er - pr <= 3 && er - pr >= -3 && Math.Abs(ec - pc) <= 7;

    // ------------------------------------------------------------------ появление врагов
    public float Density(int row)
    {
        float p = Math.Clamp(row / (float)Rows, 0, 1);
        return Tune.D0 + Tune.D1 * p;   // вероятность фигуры на клетку в новом ряду
    }

    PieceType RandomType(int row)
    {
        float p = Math.Clamp(row / (float)Rows, 0, 1);
        double x = Rng.NextDouble();
        double pawn = 0.84 - 0.34 * p, knight = 0.07 + 0.08 * p, bishop = 0.03 + 0.07 * p,
               rook = 0.025 + 0.07 * p, queen = 0.01 + 0.06 * p;
        if ((x -= pawn) < 0) return PieceType.Pawn;
        if ((x -= knight) < 0) return PieceType.Knight;
        if ((x -= bishop) < 0) return PieceType.Bishop;
        if ((x -= rook) < 0) return PieceType.Rook;
        if ((x -= queen) < 0) return PieceType.Queen;
        return PieceType.King;
    }

    public void SpawnAhead(int pc, int pr)
    {
        if (!Big) return;
        int target = Math.Min(Rows, pr + 12);
        int from = Math.Max(SpawnedUpTo + 1, pr + 5);
        for (int r = from; r <= target; r++)
        {
            for (int c = pc - 9; c <= pc + 9; c++)
            {
                if (!Passable(c, r) || At(c, r) != null) continue;
                if (Rng.NextDouble() < Density(r))
                    Place(new Enemy(RandomType(r), c, r));
                else if (Math.Abs(c - pc) <= 4 && Rng.NextDouble() < 0.011)
                    Chests.Add(Key(c, r));
            }
        }
        SpawnedUpTo = Math.Max(SpawnedUpTo, target);
    }

    // ------------------------------------------------------------------ ход врагов
    /// Возвращает фигуру, взявшую игрока, или null.
    public Enemy EnemyTurn(int turn, int pc, int pr, Action<Enemy, int, int> onMove)
    {
        // убираем далеко отставших
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (e.Dying) continue;
            if (e.R < pr - 6 || Math.Abs(e.C - pc) > 16 || e.R <= VoidRow)
            {
                if (e.R <= VoidRow && Math.Abs(e.R - pr) < 8) { Kill(e, true); continue; }
                Occ.Remove(Key(e.C, e.R));
                Enemies.RemoveAt(i);
            }
        }

        Enemy killer = null;
        if (FrozenTurns > 0) { FrozenTurns--; return null; }
        var order = Enemies.Where(e => !e.Dying)
            .OrderBy(e => Math.Abs(e.C - pc) + Math.Abs(e.R - pr)).ToList();

        foreach (var e in order)
        {
            if (e.Dying) continue;
            bool near = Math.Abs(e.R - pr) <= 14 && Math.Abs(e.C - pc) <= 12;
            if (!near) continue;
            if (IsWater(e.C, e.R) && turn % 2 == 1) continue;   // в воде — через ход

            if (Visible(e.C, e.R, pc, pr) && Attacks(e, pc, pr))
            {
                // Фигура, которая только что вышла на линию удара, сперва целится (ход),
                // и бьёт на следующем. Если же игрок сам шагнул под удар — бьёт сразу.
                if (!e.Ambush && e.Aim < 1) { e.Aim++; continue; }
                int fc = e.C, fr = e.R;
                Occ.Remove(Key(e.C, e.R));
                e.C = pc; e.R = pr;
                onMove(e, fc, fr);
                killer = e;
                break;
            }

            e.Aim = 0;
            int oc = e.C, or = e.R;
            if (e.Type == PieceType.Pawn)
            {
                var mv = Moves(e, pc, pr);
                if (mv.Count > 0) { MoveEnemy(e, mv[0].c, mv[0].r); e.Blocked = 0; }
                else if (++e.Blocked >= 2)
                {
                    // заблокированная пешка отходит в сторону, чтобы игрок не застрял навсегда
                    int side = Rng.Next(2) == 0 ? -1 : 1;
                    foreach (int s in new[] { side, -side })
                    {
                        int c = e.C + s;
                        if (Passable(c, e.R) && At(c, e.R) == null && !(c == pc && e.R == pr))
                        { MoveEnemy(e, c, e.R); e.Blocked = 0; break; }
                    }
                }
            }
            else
            {
                double chance = e.Type switch
                {
                    PieceType.Knight => Tune.Move + 0.1, PieceType.King => Tune.Move - 0.1, _ => Tune.Move,
                };
                // фигура прямо перед игроком уходит с пути, чтобы не было вечного тупика
                bool blocking = e.C == pc && e.R == pr + 1;
                if (blocking) chance = 1.0;
                if (Rng.NextDouble() < chance)
                {
                    var mv = Moves(e, pc, pr);
                    if (blocking) mv = mv.Where(m => !(m.c == pc && m.r == pr + 1)).ToList();
                    if (mv.Count > 0)
                    {
                        (int c, int r) pick;
                        int dist = Math.Max(Math.Abs(e.C - pc), Math.Abs(e.R - pr));
                        bool slider = e.Type is PieceType.Bishop or PieceType.Rook or PieceType.Queen;
                        double aggro = slider ? Tune.Aggro * 0.4 : Tune.Aggro;
                        if (dist <= Tune.Sight && Rng.NextDouble() < aggro)
                        {
                            // подбираемся к игроку, но не встаём под его удар
                            pick = mv.OrderBy(m =>
                                    Math.Abs(m.c - pc) + Math.Abs(m.r - (pr + 1)) * 1.2
                                    + ((m.r == pr + 1 && Math.Abs(m.c - pc) == 1) ? 4 : 0)
                                    + Rng.NextDouble() * 1.5)
                                .First();
                        }
                        else pick = mv[Rng.Next(mv.Count)];
                        MoveEnemy(e, pick.c, pick.r);
                    }
                }
            }
            if (e.C != oc || e.R != or) onMove(e, oc, or);
        }
        foreach (var e in Enemies) e.Ambush = false;
        if (killer == null)
            foreach (var e in Enemies)   // кто теперь держит игрока на прицеле
                if (!e.Dying && !(Visible(e.C, e.R, pc, pr) && Attacks(e, pc, pr))) e.Aim = 0;
        return killer;
    }

    /// Игрок собирается встать на (c, r): все, кто бьёт эту клетку, ударят сразу.
    public void MarkAmbush(int c, int r, int pc, int pr)
    {
        foreach (var e in Enemies)
            if (!e.Dying && Visible(e.C, e.R, c, r) && Attacks(e, c, r)) e.Ambush = true;
    }

    /// Фигуры, которые уже целятся в игрока (ударят следующим ходом).
    public IEnumerable<Enemy> Aiming(int pc, int pr) =>
        Enemies.Where(e => !e.Dying && e.Aim >= 1 && Visible(e.C, e.R, pc, pr) && Attacks(e, pc, pr));

    /// Клетки, которые бьют видимые враги (для красных подсказок).
    public HashSet<long> Threats(int pc, int pr)
    {
        var set = new HashSet<long>();
        foreach (var e in Enemies)
        {
            if (e.Dying || !Visible(e.C, e.R, pc, pr)) continue;
            for (int c = pc - 3; c <= pc + 3; c++)
                for (int r = pr - 1; r <= pr + 3; r++)
                    if (!(c == e.C && r == e.R) && Attacks(e, c, r)) set.Add(Key(c, r));
        }
        return set;
    }

    public void Expire(int turn)
    {
        foreach (var k in Pits.Where(p => p.Value <= turn).Select(p => p.Key).ToList()) Pits.Remove(k);
        foreach (var k in Water.Where(p => p.Value <= turn).Select(p => p.Key).ToList()) { Water.Remove(k); WaterAge.Remove(k); }
        if (Chests.Count > 200) Chests.Clear();
    }
}
