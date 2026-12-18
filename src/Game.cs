using Raylib_cs;

namespace ChOss;

public enum Screen { Menu, Play, Falling, Dead, Won }
public enum WheelPhase { Idle, Grow, Spin, Show, Shrink }

/// Логика игры: экраны, ходы, события Колеса Конца.
public partial class Game
{
    // -------------------------------------------------------------- состояние
    public Screen Scr = Screen.Menu;
    public World W = new(false, 1);
    public int PC = 5, PR = 2;                 // клетка игрока
    public Motion PMo = new();
    public int Turn, Captures;
    public bool SwimPending;
    public float Time;

    public string Msg = "";
    public float MsgT;
    public Color MsgColor = Color.White;

    // смерть / падение / приземление
    public string DeathReason = "";
    public bool PDying;
    public float PDieDelay, PDieT;
    public float DeadT;
    public float FallT;
    public float LandT = 99;
    public float FadeIn = 0;

    // камера
    public float CamX = 5, CamY = 2;
    public float ShakeT, ShakeAmp;

    // Колесо Конца
    public float WheelPeriod = 300f;
    public float WheelTimer;
    public WheelPhase WPhase = WheelPhase.Idle;
    public float WT, WheelRot, WheelFrom, WheelTo;
    public int WheelResult = -1;
    public string LastWheel = "";
    public bool EffectApplied;
    public static readonly int[] Segments = { 0, 1, 2, 0, 1, 2, 0, 3 }; // 0 ничего, 1 землетрясение, 2 затопление, 3 конец света

    // ввод
    public float WHeld;
    public KeyboardKey Virtual = KeyboardKey.Null;
    public bool Quit;

    public Game()
    {
        var env = Environment.GetEnvironmentVariable("CHOSS_WHEEL_SECONDS");
        if (env != null && float.TryParse(env, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 1) WheelPeriod = s;
    }

    bool Pressed(KeyboardKey k) => Raylib.IsKeyPressed(k) || Virtual == k;

    public void Say(string text, Color? c = null, float time = 3.2f)
    {
        Msg = text; MsgT = time; MsgColor = c ?? new Color(240, 230, 210, 255);
    }

    // -------------------------------------------------------------- начало игры
    public void NewGame()
    {
        W = new World(false, Environment.TickCount);
        PC = 5; PR = 2;
        PMo = new Motion { FromX = PC, ToX = PC, FromY = PR, ToY = PR, T = 1 };
        CamX = PC; CamY = PR;
        Turn = 0; Captures = 0; SwimPending = false;
        PDying = false; PDieT = 0; DeadT = 0; LandT = 99; FadeIn = 1;
        WheelTimer = WheelPeriod; WPhase = WheelPhase.Idle; LastWheel = ""; WheelResult = -1;
        Scr = Screen.Play;
        Say("Вы — белая пешка на клетке E2. Выберитесь за край доски!", null, 5);
    }

    void EnterBigBoard()
    {
        W = new World(true, Environment.TickCount ^ 0x5A5A);
        PC = 5; PR = 9;
        PMo = new Motion { FromX = PC, ToX = PC, FromY = PR, ToY = PR, T = 1 };
        CamX = PC; CamY = PR;
        SwimPending = false;
        W.SpawnedUpTo = PR + 4;    // первые ряды без врагов — дать осмотреться
        W.SpawnAhead(PC, PR);
        LandT = 0; FadeIn = 1;
        WheelTimer = WheelPeriod;
        Scr = Screen.Play;
        Say("Великая доска 6000 × 6000. Доберитесь до последнего ряда!", null, 5);
    }

    // -------------------------------------------------------------- ход игрока
    bool Busy()
    {
        if (!PMo.Done || PDying || LandT < 0.7f || WPhase != WheelPhase.Idle) return true;
        foreach (var e in W.Enemies) if (!e.Mo.Done) return true;
        return false;
    }

    void HandleInput(float dt)
    {
        if (Raylib.IsKeyDown(KeyboardKey.W)) WHeld += dt; else WHeld = 0;
        if (Busy()) return;

        bool w = Pressed(KeyboardKey.W) || (WHeld > 0.35f && Raylib.IsKeyDown(KeyboardKey.W));
        if (w) ActForward();
        else if (Pressed(KeyboardKey.Q)) ActAttack();
        else if (Pressed(KeyboardKey.R)) { Say("Вы пропускаете ход."); EndPlayerTurn(0.05f); }
    }

    void WarnAim()
    {
        var aim = W.Aiming(PC, PR).ToList();
        if (aim.Count > 0)
            Say($"Вы под прицелом: {Names.Nom(aim[0].Type)} ударит следующим ходом! Уходите или бейте первым.", new Color(255, 120, 110, 255), 4);
    }

    void ActForward()
    {
        int nr = PR + 1;
        if (!W.Big && nr > 8)
        {
            // шаг в Бездонную пропасть
            PMo.Start(PC, PR, PC, nr, 0.42f);
            PR = nr; Turn++;
            Scr = Screen.Falling; FallT = 0;
            return;
        }
        if (W.IsWater(PC, PR) && !SwimPending)
        {
            SwimPending = true;
            Say("Вы плывёте… В воде шаг занимает два хода.", new Color(170, 210, 255, 255));
            EndPlayerTurn(0.05f);
            return;
        }
        if (!W.OnBoard(PC, nr)) { Say("Дальше пути нет."); return; }
        if (W.IsPit(PC, nr)) { Say("Впереди провал! Подождите, пока его засыплет, или обойдите взятием.", new Color(255, 190, 150, 255)); return; }
        var e = W.At(PC, nr);
        if (e != null)
        {
            Say($"Путь прегражден: {Names.Nom(e.Type)} стоит прямо перед вами. Пешка бьёт только по диагонали.", new Color(255, 190, 150, 255));
            return;
        }
        W.MarkAmbush(PC, nr, PC, PR);
        PMo.Start(PC, PR, PC, nr, 0.34f);
        PR = nr; SwimPending = false;
        if (W.Big && PR >= W.Rows) { Turn++; Win(); return; }
        EndPlayerTurn(0.24f);
    }

    public Enemy AttackTarget()
    {
        Enemy best = null;
        foreach (int dc in new[] { -1, 1 })
        {
            var e = W.At(PC + dc, PR + 1);
            if (e != null && !e.Dying && (best == null || Names.Value(e.Type) > Names.Value(best.Type))) best = e;
        }
        return best;
    }

    void ActAttack()
    {
        var t = AttackTarget();
        if (t == null)
        {
            Say("Некого атаковать: враг должен стоять по диагонали впереди.", new Color(255, 190, 150, 255));
            return;
        }
        W.Kill(t, false);
        t.DieT = -0.12f;
        W.MarkAmbush(t.C, t.R, PC, PR);
        PMo.Start(PC, PR, t.C, t.R, 0.34f);
        PC = t.C; PR = t.R; SwimPending = false;
        Captures++;
        Say($"Вы взяли {Names.Acc(t.Type)}!", new Color(255, 226, 140, 255));
        if (W.Big && PR >= W.Rows) { Turn++; Win(); return; }
        EndPlayerTurn(0.26f);
    }

    void EndPlayerTurn(float delay)
    {
        Turn++;
        if (!W.Big) return;
        W.Expire(Turn);
        if (W.DoomTurns > 0)
        {
            if (W.DoomTurns % 2 == 0) W.VoidRow++;   // пустота съедает ряд каждые два хода
            W.DoomTurns--;
            if (W.DoomTurns == 0) Say("Пустота остановилась. Конец света миновал… пока что.", new Color(255, 200, 160, 255));
        }
        W.SpawnAhead(PC, PR);
        var killer = W.EnemyTurn(Turn, PC, PR, (e, fc, fr) =>
        {
            float dist = MathF.Max(MathF.Abs(e.C - fc), MathF.Abs(e.R - fr));
            e.Mo.Start(fc, fr, e.C, e.R, 0.26f + 0.07f * dist, delay, e.Type == PieceType.Knight);
        });
        // враги, провалившиеся в пустоту
        if (killer != null)
        {
            Die(Names.KilledBy(killer.Type) + " на клетке " + Names.Cell(PC, PR) + ".", killer.Mo.Delay + killer.Mo.Duration);
            return;
        }
        WarnAim();
        if (W.VoidRow >= PR)
        {
            Die("Вас поглотила пустота конца света на клетке " + Names.Cell(PC, PR) + ".", 0.3f);
        }
    }

    /// Простой бот для автопроверки баланса.
    public KeyboardKey BotChoice()
    {
        return Sim.Choose(W, PC, PR) switch { 1 => KeyboardKey.W, 2 => KeyboardKey.Q, _ => KeyboardKey.R };
    }

    void Die(string reason, float after)
    {
        DeathReason = reason;
        PDying = true; PDieDelay = after; PDieT = 0; DeadT = 0;
    }

    void Win()
    {
        Scr = Screen.Won; DeadT = 0;
    }

    // -------------------------------------------------------------- Колесо Конца
    public int ForcedSegment = -1;   // только для автопроверки

    public void StartWheel()
    {
        WheelResult = ForcedSegment >= 0 ? ForcedSegment : Random.Shared.Next(Segments.Length);
        WheelFrom = WheelRot;
        float target = -WheelResult * 45f + (Random.Shared.NextSingle() - 0.5f) * 30f;
        float cur = ((WheelFrom % 360) + 360) % 360;
        float tgt = ((target % 360) + 360) % 360;
        float delta = tgt - cur; if (delta < 0) delta += 360;
        WheelTo = WheelFrom + 360 * 6 + delta;
        WPhase = WheelPhase.Grow; WT = 0; EffectApplied = false;
    }

    public static string SegmentName(int kind) => kind switch
    {
        1 => "ЗЕМЛЕТРЯСЕНИЕ",
        2 => "ЗАТОПЛЕНИЕ",
        3 => "КОНЕЦ СВЕТА",
        _ => "НИЧЕГО",
    };

    public static string SegmentText(int kind) => kind switch
    {
        1 => "Земля раскалывается: клетки вокруг рушатся в провалы на 14 ходов.",
        2 => "Вода заливает клетки: в воде шаг занимает два хода, а враги плывут через ход.",
        3 => "60 ходов пустота пожирает доску позади вас: ряд каждые два хода. Не стойте на месте!",
        _ => "Колесо смилостивилось: ничего не произошло.",
    };

    void UpdateWheel(float dt)
    {
        if (WPhase == WheelPhase.Idle)
        {
            if (Scr == Screen.Play && W.Big && !PDying && LandT > 0.7f)
            {
                WheelTimer -= dt;
                if (WheelTimer <= 0 && !Busy()) StartWheel();
            }
            return;
        }
        WT += dt;
        switch (WPhase)
        {
            case WheelPhase.Grow:
                if (WT >= 0.7f) { WPhase = WheelPhase.Spin; WT = 0; }
                break;
            case WheelPhase.Spin:
            {
                float t = MathF.Min(1, WT / 4.6f);
                float e = 1 - MathF.Pow(1 - t, 3.2f);
                WheelRot = WheelFrom + (WheelTo - WheelFrom) * e;
                if (t >= 1) { WPhase = WheelPhase.Show; WT = 0; }
                break;
            }
            case WheelPhase.Show:
                if (!EffectApplied) { ApplyWheel(Segments[WheelResult]); EffectApplied = true; }
                if (WT >= 2.6f) { WPhase = WheelPhase.Shrink; WT = 0; }
                break;
            case WheelPhase.Shrink:
                if (WT >= 0.7f) { WPhase = WheelPhase.Idle; WT = 0; WheelTimer = WheelPeriod; }
                break;
        }
    }

    void ApplyWheel(int kind)
    {
        LastWheel = SegmentName(kind);
        var rng = W.Rng;
        switch (kind)
        {
            case 1:
                ShakeT = 1.8f; ShakeAmp = 1f;
                for (int c = PC - 7; c <= PC + 7; c++)
                    for (int r = PR - 5; r <= PR + 8; r++)
                    {
                        if (c == PC && r == PR) continue;
                        if (!W.OnBoard(c, r) || rng.NextDouble() > 0.2) continue;
                        W.Pits[World.Key(c, r)] = Turn + 14;
                        var e = W.At(c, r);
                        if (e != null) W.Kill(e, true);
                    }
                Say("Землетрясение! Клетки рушатся.", new Color(255, 200, 140, 255), 4);
                break;
            case 2:
                int blobs = 4 + rng.Next(3);
                for (int b = 0; b < blobs; b++)
                {
                    float bx = PC + (float)(rng.NextDouble() * 14 - 7);
                    float by = PR + (float)(rng.NextDouble() * 11 - 3);
                    float rad = 1.5f + (float)rng.NextDouble() * 2.2f;
                    for (int c = (int)(bx - rad - 1); c <= bx + rad + 1; c++)
                        for (int r = (int)(by - rad - 1); r <= by + rad + 1; r++)
                        {
                            if (!W.OnBoard(c, r) || W.IsPit(c, r)) continue;
                            float d = MathF.Sqrt((c - bx) * (c - bx) + (r - by) * (r - by));
                            if (d > rad + (float)rng.NextDouble() * 0.6f) continue;
                            var k = World.Key(c, r);
                            W.Water[k] = Turn + 30;
                            W.WaterAge[k] = Time + d * 0.15f;
                        }
                }
                Say("Затопление! Клетки покрываются водой.", new Color(170, 210, 255, 255), 4);
                break;
            case 3:
                W.VoidRow = Math.Max(W.VoidRow, PR - 8);
                W.DoomTurns = 60;
                ShakeT = 1.0f; ShakeAmp = 0.5f;
                Say("КОНЕЦ СВЕТА! Пустота пожирает доску позади вас — идите вперёд!", new Color(255, 120, 110, 255), 5);
                break;
            default:
                Say("Колесо смилостивилось: ничего не произошло.", null, 3);
                break;
        }
    }

    // -------------------------------------------------------------- кадр
    public void Update(float dt)
    {
        Time += dt;
        if (MsgT > 0) MsgT -= dt;
        if (ShakeT > 0) ShakeT -= dt;
        if (FadeIn > 0) FadeIn -= dt * 1.2f;

        if (Raylib.IsKeyPressed(KeyboardKey.F11)) Raylib.ToggleBorderlessWindowed();

        switch (Scr)
        {
            case Screen.Menu:
                if (Pressed(KeyboardKey.Enter) || Pressed(KeyboardKey.Space)) NewGame();
                else if (Pressed(KeyboardKey.Escape)) Quit = true;
                break;
            case Screen.Play:
                if (Pressed(KeyboardKey.Escape) && WPhase == WheelPhase.Idle) { Scr = Screen.Menu; break; }
                UpdateWheel(dt);
                if (!PDying) HandleInput(dt);
                break;
            case Screen.Falling:
                FallT += dt;
                if (FallT > 3.2f && (Pressed(KeyboardKey.Enter) || Pressed(KeyboardKey.Space) || Pressed(KeyboardKey.W)))
                    FallT = MathF.Max(FallT, 7.4f);
                if (FallT >= 7.6f) EnterBigBoard();
                break;
            case Screen.Dead:
            case Screen.Won:
                DeadT += dt;
                if (DeadT > 0.8f && Pressed(KeyboardKey.Enter)) NewGame();
                else if (Pressed(KeyboardKey.Escape)) Scr = Screen.Menu;
                break;
        }

        // анимации
        PMo.Update(dt);
        if (LandT < 99) LandT += dt;
        foreach (var e in W.Enemies)
        {
            e.Mo.Update(dt);
            bool vis = World.Visible(e.C, e.R, PC, PR) || e.R <= CamY + 3.6f;
            if (vis && e.R <= PR + 3) e.Appear = MathF.Min(1, e.Appear + dt * 2.2f);
            if (e.Dying) e.DieT += dt;
        }
        W.Enemies.RemoveAll(e => e.Dying && e.DieT > 1.0f);

        if (PDying)
        {
            PDieT += dt;
            if (PDieT > PDieDelay + 1.3f && Scr == Screen.Play) { Scr = Screen.Dead; DeadT = 0; }
        }

        // камера
        float tx = PMo.X, ty = PMo.Y;
        if (Scr == Screen.Falling) { tx = PC; ty = 8.5f; }
        float k = 1 - MathF.Exp(-dt * 7f);
        CamX += (tx - CamX) * k;
        CamY += (ty - CamY) * k;
    }
}
