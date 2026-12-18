using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChOss;

public enum Screen { Menu, Play, Falling, Dead, Won }
public enum WheelPhase { Idle, Grow, Spin, Show, Shrink }

/// Логика игры: экраны, ходы, события Колеса Конца.
public partial class GameState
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
    public bool Quit;

    // органы пешки
    public float Brain = 100, Air = 100, Heart = 70;
    public int SkipStreak;
    public readonly List<PieceType> Stomach = new();
    public float MouthT = 99, BrainHitT = 99;
    public bool BrainDead;
    public float BrainDeadT;

    // инвентарь
    public readonly ItemType?[] Inv = new ItemType?[4];
    public bool ShieldOn, JumpReady;
    public float PickT = 99; public ItemType PickItem;
    public bool NewRecord;

    // главное меню
    public int MenuSel;
    public bool HowTo;
    public float MenuT;

    public GameState()
    {
        Record.Load();
        var env = Environment.GetEnvironmentVariable("CHOSS_WHEEL_SECONDS");
        if (env != null && float.TryParse(env, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 1) WheelPeriod = s;
    }

    static bool Pressed(Act a) => Input.Pressed(a);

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
        Brain = 100; Air = 100; Heart = 70; SkipStreak = 0; Stomach.Clear(); BrainDead = false; BrainDeadT = 0;
        for (int i = 0; i < 4; i++) Inv[i] = null;
        ShieldOn = false; JumpReady = false; NewRecord = false;
        WheelTimer = WheelPeriod; WPhase = WheelPhase.Idle; LastWheel = ""; WheelResult = -1;
        Scr = Screen.Play;
        Say("Вы — белая пешка на клетке E2. Выберитесь за край доски!", null, 5);
    }

    void EnterBigBoard()
    {
        W = new World(true, Environment.TickCount ^ 0x5A5A);
        PC = World.BigStartCol; PR = 9;
        PMo = new Motion { FromX = PC, ToX = PC, FromY = PR, ToY = PR, T = 1 };
        CamX = PC; CamY = PR;
        SwimPending = false;
        W.SpawnedUpTo = PR + 4;    // первые ряды без врагов — дать осмотреться
        W.SpawnAhead(PC, PR);
        LandT = 0; FadeIn = 1;
        WheelTimer = WheelPeriod;
        Scr = Screen.Play;
        W.Chests.Add(World.Key(PC, PR + 3));   // первый сундук — сразу впереди, чтобы познакомиться с предметами
        Say("Великая доска 6000 × 6000. Доберитесь до последнего ряда! Впереди сундук.", null, 5);
    }

    // -------------------------------------------------------------- ход игрока
    public bool Busy()
    {
        if (!PMo.Done || PDying || LandT < 0.7f || WPhase != WheelPhase.Idle) return true;
        foreach (var e in W.Enemies) if (!e.Mo.Done) return true;
        return false;
    }

    void HandleInput(float dt)
    {
        if (Input.Down(Act.Forward)) WHeld += dt; else WHeld = 0;
        if (Busy()) return;

        bool w = Pressed(Act.Forward) || (WHeld > 0.35f && Input.Down(Act.Forward));
        if (w) ActForward();
        else if (Pressed(Act.Attack)) ActAttack();
        else if (Pressed(Act.Skip)) ActSkip();
        else if (Pressed(Act.Item1)) UseItem(0);
        else if (Pressed(Act.Item2)) UseItem(1);
        else if (Pressed(Act.Item3)) UseItem(2);
        else if (Pressed(Act.Item4)) UseItem(3);
    }

    // -------------------------------------------------------------- мозг и пропуски
    void ActSkip()
    {
        SkipStreak++;
        float dmg = 5 + 5 * (SkipStreak - 1);
        Brain = MathF.Max(0, Brain - dmg);
        BrainHitT = 0;
        if (Brain <= 0)
        {
            BrainDead = true; BrainDeadT = 0; PDying = true; PDieDelay = 99; PDieT = 0;
            DeathReason = "Мозг пешки сломался от бесконечного ожидания. Пешка застыла на клетке " + W.Cell(PC, PR) + ".";
            return;
        }
        if (SkipStreak >= 3) Say($"Мозг трещит от ожидания: −{dmg:0}%. Сделайте ход!", new Color(255, 150, 160, 255));
        else Say("Вы пропускаете ход. Мозгу это не нравится.");
        EndPlayerTurn(0.05f);
    }

    void Acted(bool ate)
    {
        SkipStreak = 0;
        Brain = MathF.Min(100, Brain + (ate ? 12 : 3));
    }

    // -------------------------------------------------------------- предметы
    void UseItem(int slot)
    {
        if (Inv[slot] is not ItemType it) { Say("Ячейка пуста. Предметы лежат в сундуках на Великой доске."); return; }
        switch (it)
        {
            case ItemType.Shield:
                if (ShieldOn) { Say("Щит уже поднят."); return; }
                ShieldOn = true; Say("Щит поднят: он отразит следующий удар.", new Color(150, 210, 255, 255));
                break;
            case ItemType.Jump:
                if (JumpReady) { Say("Прыжок уже готов."); return; }
                JumpReady = true; Say("Следующий шаг вперёд — прыжок на 2 клетки.", new Color(150, 240, 180, 255));
                break;
            case ItemType.Time:
                W.FrozenTurns = 3; Say("Время застыло: враги не двигаются 3 хода.", new Color(210, 170, 255, 255));
                break;
            case ItemType.Pill:
                Brain = MathF.Min(100, Brain + 40); BrainHitT = 99; Say("Мозгу полегчало: +40%.", new Color(255, 170, 200, 255));
                break;
        }
        Inv[slot] = null;
    }

    void PickChest()
    {
        long k = World.Key(PC, PR);
        if (!W.Chests.Contains(k)) return;
        int slot = Array.FindIndex(Inv, x => x == null);
        if (slot < 0) { Say("Здесь сундук, но инвентарь полон. Используйте предмет (клавиши 1–4)."); return; }
        W.Chests.Remove(k);
        var it = (ItemType)W.Rng.Next(4);
        Inv[slot] = it;
        PickItem = it; PickT = 0;
        Say($"Сундук! Вы нашли: {Items.Name(it)} — {Items.Info(it)}. Ячейка {slot + 1}.", new Color(170, 225, 255, 255), 5);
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
            SwimPending = true; SkipStreak = 0;
            Say("Вы плывёте… В воде шаг занимает два хода.", new Color(170, 210, 255, 255));
            EndPlayerTurn(0.05f);
            return;
        }
        if (JumpReady && W.Big)
        {
            int jr = PR + 2;
            if (W.Passable(PC, jr) && W.At(PC, jr) == null && jr <= W.Rows)
            {
                JumpReady = false;
                W.MarkAmbush(PC, jr, PC, PR);
                PMo.Start(PC, PR, PC, jr, 0.5f, 0, true);
                PR = jr; SwimPending = false; Acted(false);
                PickChest();
                if (PR >= W.Rows) { Turn++; Win(); return; }
                EndPlayerTurn(0.4f);
                return;
            }
            Say("Прыгать некуда: клетка через одну занята или это провал. Прыжок подождёт.");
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
        PR = nr; SwimPending = false; Acted(false);
        PickChest();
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
        Captures++; Stomach.Add(t.Type); MouthT = 0; Acted(true);
        Say($"Вы съели {Names.Acc(t.Type)}! Мозгу это нравится.", new Color(255, 226, 140, 255));
        PickChest();
        if (W.Big && PR >= W.Rows) { Turn++; Win(); return; }
        EndPlayerTurn(0.26f);
    }

    void EndPlayerTurn(float delay)
    {
        Turn++;
        if (!W.Big) return;
        // лёгкие: в воде воздух кончается, и тогда страдает мозг
        if (W.IsWater(PC, PR))
        {
            Air = MathF.Max(0, Air - 25);
            if (Air <= 0)
            {
                Brain = MathF.Max(1, Brain - 15); BrainHitT = 0;
                Say("Воздух кончился! Мозг задыхается — выбирайтесь из воды.", new Color(140, 190, 255, 255));
            }
        }
        else Air = MathF.Min(100, Air + 34);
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
        if (killer != null && ShieldOn)
        {
            ShieldOn = false;
            killer.Dying = true; killer.Fell = false; killer.DieT = -(killer.Mo.Delay + killer.Mo.Duration);
            Say($"Щит отразил удар! {Names.Cap(Names.Nom(killer.Type))} {(killer.Type is PieceType.Pawn or PieceType.Rook ? "разбилась" : "разбился")} о него.", new Color(150, 210, 255, 255), 4);
            killer = null;
        }
        if (killer != null)
        {
            Die(Names.KilledBy(killer.Type) + " на клетке " + W.Cell(PC, PR) + ".", killer.Mo.Delay + killer.Mo.Duration);
            return;
        }
        WarnAim();
        if (W.VoidRow >= PR)
        {
            Die("Вас поглотила пустота конца света на клетке " + W.Cell(PC, PR) + ".", 0.3f);
        }
    }

    /// Простой бот для автопроверки баланса.
    public Act BotChoice()
    {
        return Sim.Choose(W, PC, PR) switch { 1 => Act.Forward, 2 => Act.Attack, _ => Act.Skip };
    }

    void Die(string reason, float after)
    {
        DeathReason = reason;
        PDying = true; PDieDelay = after; PDieT = 0; DeadT = 0;
    }

    void Win()
    {
        Scr = Screen.Won; DeadT = 0;
        NewRecord = Record.Submit(PR - 9, Captures);
    }

    void Finish()
    {
        Scr = Screen.Dead; DeadT = 0;
        NewRecord = Record.Submit(W.Big ? PR - 9 : 0, Captures);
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

    // -------------------------------------------------------------- главное меню
    public readonly Dictionary<int, Rect> MenuRects = new();
    public Rect HowToBack;

    public string[] MenuItems => Input.Touch ? new[] { "ИГРАТЬ", "КАК ИГРАТЬ" } : new[] { "ИГРАТЬ", "КАК ИГРАТЬ", "ВЫХОД" };

    void UpdateMenu(float dt)
    {
        MenuT += dt;
        if (HowTo)
        {
            if (Pressed(Act.Back) || Pressed(Act.Confirm) || Input.ClickIn(HowToBack)) HowTo = false;
            return;
        }
        var items = MenuItems;
        if (Pressed(Act.Up)) MenuSel = (MenuSel + items.Length - 1) % items.Length;
        if (Pressed(Act.Down)) MenuSel = (MenuSel + 1) % items.Length;
        int chosen = -1;
        foreach (var (i, r) in MenuRects)
        {
            if (i >= items.Length) continue;
            if (Input.HoverIn(r) && !Input.Touch) MenuSel = i;
            if (Input.ClickIn(r)) chosen = i;
        }
        if (Pressed(Act.Confirm)) chosen = MenuSel;
        if (Pressed(Act.Back) && !Input.Touch) chosen = 2;
        switch (chosen)
        {
            case 0: NewGame(); break;
            case 1: HowTo = true; break;
            case 2: Platform.Quit?.Invoke(); break;
        }
    }

    // -------------------------------------------------------------- кадр
    public void Update(float dt)
    {
        Time += dt;
        if (MsgT > 0) MsgT -= dt;
        if (ShakeT > 0) ShakeT -= dt;
        if (FadeIn > 0) FadeIn -= dt * 1.2f;

        if (Pressed(Act.Fullscreen)) Platform.ToggleFullscreen?.Invoke();

        switch (Scr)
        {
            case Screen.Menu:
                UpdateMenu(dt);
                break;
            case Screen.Play:
                if (Pressed(Act.Back) && WPhase == WheelPhase.Idle) { Scr = Screen.Menu; MenuSel = 0; HowTo = false; break; }
                UpdateWheel(dt);
                if (!PDying) HandleInput(dt);
                break;
            case Screen.Falling:
                FallT += dt;
                if (FallT > 3.2f && (Pressed(Act.Confirm) || Pressed(Act.Forward) || Input.Tapped))
                    FallT = MathF.Max(FallT, 7.4f);
                if (FallT >= 7.6f) EnterBigBoard();
                break;
            case Screen.Dead:
            case Screen.Won:
                DeadT += dt;
                if (DeadT > 0.8f && (Pressed(Act.Confirm) || Input.Tapped)) NewGame();
                else if (Pressed(Act.Back)) { Scr = Screen.Menu; MenuSel = 0; }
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
            if (BrainDead) { BrainDeadT += dt; if (BrainDeadT > 3.2f && Scr == Screen.Play) Finish(); }
            else if (PDieT > PDieDelay + 1.3f && Scr == Screen.Play) Finish();
        }
        MouthT += dt; BrainHitT += dt; PickT += dt;
        // сердце: чем ближе опасность, тем чаще пульс
        float target = 68;
        if (W.Big && Scr == Screen.Play)
        {
            if (W.Aiming(PC, PR).Any()) target = 150;
            else if (W.Threats(PC, PR).Contains(World.Key(PC, PR + 1))) target = 105;
            else if (W.Enemies.Any(e => !e.Dying && Math.Abs(e.C - PC) <= 2 && e.R - PR is >= -1 and <= 3)) target = 88;
        }
        if (BrainDead) target = 30;
        Heart += (target - Heart) * (1 - MathF.Exp(-dt * 1.5f));

        // камера
        float tx = PMo.X, ty = PMo.Y;
        if (Scr == Screen.Falling) { tx = PC; ty = 8.5f; }
        float k = 1 - MathF.Exp(-dt * 7f);
        CamX += (tx - CamX) * k;
        CamY += (ty - CamY) * k;
    }
}
