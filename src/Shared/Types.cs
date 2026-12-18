namespace ChOss;

public enum PieceType { Pawn, Knight, Bishop, Rook, Queen, King }

public enum ItemType { Shield, Jump, Time, Pill }

public static class Items
{
    public static string Name(ItemType t) => t switch
    {
        ItemType.Shield => "Щит",
        ItemType.Jump => "Прыжок",
        ItemType.Time => "Песочные часы",
        _ => "Таблетка для мозга",
    };

    public static string Info(ItemType t) => t switch
    {
        ItemType.Shield => "отразит один удар врага",
        ItemType.Jump => "следующий шаг — сразу на 2 клетки, через любое препятствие",
        ItemType.Time => "враги замирают на 3 хода",
        _ => "восстанавливает мозг на 40%",
    };

    public static string Tex(ItemType t) => t switch
    {
        ItemType.Shield => "item_shield",
        ItemType.Jump => "item_jump",
        ItemType.Time => "item_time",
        _ => "item_pill",
    };
}

/// Лучший результат, хранится на устройстве.
public static class Record
{
    public static int BestRows, BestCaptures;
    static string PathFile => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChOss", "record.txt");

    public static void Load()
    {
        try
        {
            var p = PathFile;
            if (!File.Exists(p)) return;
            var parts = File.ReadAllText(p).Split(';');
            BestRows = int.Parse(parts[0]); BestCaptures = int.Parse(parts[1]);
        }
        catch { }
    }

    /// true — если это новый рекорд.
    public static bool Submit(int rows, int captures)
    {
        bool better = rows > BestRows;
        if (better) BestRows = rows;
        if (captures > BestCaptures) { BestCaptures = captures; better |= rows > 0; }
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PathFile));
            File.WriteAllText(PathFile, BestRows + ";" + BestCaptures);
        }
        catch { }
        return better;
    }
}

public static class Names
{
    public static string Nom(PieceType t) => t switch
    {
        PieceType.Pawn => "чёрная пешка",
        PieceType.Knight => "чёрный конь",
        PieceType.Bishop => "чёрный слон",
        PieceType.Rook => "чёрная ладья",
        PieceType.Queen => "чёрный ферзь",
        _ => "чёрный король",
    };

    public static string Acc(PieceType t) => t switch
    {
        PieceType.Pawn => "чёрную пешку",
        PieceType.Knight => "чёрного коня",
        PieceType.Bishop => "чёрного слона",
        PieceType.Rook => "чёрную ладью",
        PieceType.Queen => "чёрного ферзя",
        _ => "чёрного короля",
    };

    /// "Вас взяла чёрная ладья" / "Вас взял чёрный конь"
    public static string KilledBy(PieceType t) =>
        (t == PieceType.Pawn || t == PieceType.Rook ? "Вас взяла " : "Вас взял ") + Nom(t);

    public static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    public static int Value(PieceType t) => t switch
    {
        PieceType.Pawn => 1,
        PieceType.Knight => 3,
        PieceType.Bishop => 3,
        PieceType.Rook => 5,
        PieceType.Queen => 9,
        _ => 4,
    };

    /// Имя столбца как в таблицах: A..Z, AA..AZ, ... (для 8×8 это обычные a–h).
    public static string Column(int c)
    {
        var s = "";
        while (c > 0)
        {
            int m = (c - 1) % 26;
            s = (char)('A' + m) + s;
            c = (c - 1) / 26;
        }
        return s;
    }

    public static string Cell(int c, int r) => Column(c) + r;

    /// Склонение: 1 ход, 2 хода, 5 ходов.
    public static string Plural(int n, string one, string few, string many)
    {
        int a = Math.Abs(n) % 100, b = a % 10;
        if (a is >= 11 and <= 14) return many;
        if (b == 1) return one;
        if (b is >= 2 and <= 4) return few;
        return many;
    }
}

/// Плавное перемещение фигуры от клетки к клетке (только визуально; логика мгновенная).
public class Motion
{
    public float FromX, FromY, ToX, ToY;
    public float Delay, Duration = 0.0001f, T = 1f;
    public bool Jump;      // конь прыгает дугой
    public int Steps = 2;  // шагов за перемещение (для анимации ног)

    public bool Done => T >= 1f;

    public void Start(float fx, float fy, float tx, float ty, float dur, float delay = 0, bool jump = false)
    {
        FromX = fx; FromY = fy; ToX = tx; ToY = ty;
        Duration = Math.Max(dur, 0.0001f); Delay = delay; T = 0; Jump = jump;
        float dist = MathF.Max(MathF.Abs(tx - fx), MathF.Abs(ty - fy));
        Steps = Math.Max(2, (int)MathF.Round(dist * 2));
    }

    public void Update(float dt)
    {
        if (T >= 1) return;
        if (Delay > 0) { Delay -= dt; return; }
        T = MathF.Min(1, T + dt / Duration);
    }

    public bool Active => T < 1 && Delay <= 0;

    static float Ease(float t) => t < 0.5f ? 2 * t * t : 1 - MathF.Pow(-2 * t + 2, 2) / 2;

    public float X => FromX + (ToX - FromX) * Ease(T);
    public float Y => FromY + (ToY - FromY) * Ease(T);
}

public class Enemy
{
    public PieceType Type;
    public int C, R;
    public Motion Mo = new();
    public float Appear;            // 0..1 — проявление из тумана
    public bool Dying;              // взят или упал
    public float DieT;
    public bool Fell;               // упал в провал/пустоту
    public int Blocked;             // сколько ходов пешка стоит заблокированной
    public int Aim;                 // сколько ходов фигура уже целится в игрока
    public bool Ambush;             // игрок сам шагнул под удар этой фигуры
    public float Seed;

    public Enemy(PieceType t, int c, int r)
    {
        Type = t; C = c; R = r;
        Mo.FromX = Mo.ToX = c; Mo.FromY = Mo.ToY = r; Mo.T = 1;
        Seed = Random.Shared.NextSingle() * 100f;
    }
}
