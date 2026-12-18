using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace ChOss;

public enum Act { Forward, Attack, Skip, Confirm, Back, Fullscreen, Up, Down, Item1, Item2, Item3, Item4 }

/// Клавиатура на ПК и сенсорные кнопки на телефоне — в одни и те же действия.
public static class Input
{
    public static bool Touch;                       // сенсорное управление (Android)
    public static readonly Dictionary<Act, Rect> Buttons = new();   // экранные кнопки (рисует интерфейс)
    static readonly HashSet<Act> now = new(), prev = new();
    public static readonly HashSet<Act> Hovered = new();
    public static Act? Virtual;                     // для автопроверки
    public static bool Tapped;                      // касание или щелчок мимо кнопок
    public static Vector2 Pointer = new(-1, -1);    // где мышь или палец
    public static Vector2? Click;                   // куда щёлкнули/коснулись в этом кадре
    static bool mousePrev;

    public static void Update()
    {
        prev.Clear(); foreach (var a in now) prev.Add(a);
        now.Clear(); Hovered.Clear(); Tapped = false; Click = null;
        var k = Keyboard.GetState();
        if (k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up)) now.Add(Act.Up);
        if (k.IsKeyDown(Keys.S) || k.IsKeyDown(Keys.Down)) now.Add(Act.Down);
        if (k.IsKeyDown(Keys.D1) || k.IsKeyDown(Keys.NumPad1)) now.Add(Act.Item1);
        if (k.IsKeyDown(Keys.D2) || k.IsKeyDown(Keys.NumPad2)) now.Add(Act.Item2);
        if (k.IsKeyDown(Keys.D3) || k.IsKeyDown(Keys.NumPad3)) now.Add(Act.Item3);
        if (k.IsKeyDown(Keys.D4) || k.IsKeyDown(Keys.NumPad4)) now.Add(Act.Item4);
        if (!Touch)
        {
            var m = Mouse.GetState();
            Pointer = new Vector2(m.X, m.Y);
            bool down = m.LeftButton == ButtonState.Pressed;
            if (down)
            {
                bool hit = false;
                foreach (var (act, r) in Buttons) if (r.Contains(Pointer)) { now.Add(act); Hovered.Add(act); hit = true; }
                if (!mousePrev) { Click = Pointer; if (!hit) Tapped = true; }
            }
            mousePrev = down;
        }
        if (k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up)) now.Add(Act.Forward);
        if (k.IsKeyDown(Keys.Q)) now.Add(Act.Attack);
        if (k.IsKeyDown(Keys.R)) now.Add(Act.Skip);
        if (k.IsKeyDown(Keys.Enter) || k.IsKeyDown(Keys.Space)) now.Add(Act.Confirm);
        if (k.IsKeyDown(Keys.Escape)) now.Add(Act.Back);
        if (k.IsKeyDown(Keys.F11)) now.Add(Act.Fullscreen);
        try { if (GamePad.GetState(PlayerIndex.One).Buttons.Back == ButtonState.Pressed) now.Add(Act.Back); } catch { }

        if (Touch)
        {
            TouchCollection tc;
            try { tc = TouchPanel.GetState(); } catch { return; }
            foreach (var t in tc)
            {
                if (t.State != TouchLocationState.Pressed && t.State != TouchLocationState.Moved) continue;
                Pointer = t.Position;
                bool onButton = false;
                foreach (var (act, r) in Buttons)
                    if (r.Contains(t.Position)) { now.Add(act); Hovered.Add(act); onButton = true; }
                if (t.State == TouchLocationState.Pressed) { Click = t.Position; if (!onButton) Tapped = true; }
            }
        }
    }

    public static bool Down(Act a) => now.Contains(a);
    public static bool ClickIn(Rect r) => Click.HasValue && r.Contains(Click.Value);
    public static bool HoverIn(Rect r) => Pointer.X >= 0 && r.Contains(Pointer);
    public static bool Pressed(Act a) => (now.Contains(a) && !prev.Contains(a)) || Virtual == a;
}

/// То, что отличается на Windows и Android.
public static class Platform
{
    public static Action ToggleFullscreen;
    public static Action Quit;
}
