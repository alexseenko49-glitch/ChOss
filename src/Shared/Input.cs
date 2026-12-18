using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;

namespace ChOss;

public enum Act { Forward, Attack, Skip, Confirm, Back, Fullscreen }

/// Клавиатура на ПК и сенсорные кнопки на телефоне — в одни и те же действия.
public static class Input
{
    public static bool Touch;                       // сенсорное управление (Android)
    public static readonly Dictionary<Act, Rect> Buttons = new();   // экранные кнопки (рисует интерфейс)
    static readonly HashSet<Act> now = new(), prev = new();
    public static readonly HashSet<Act> Hovered = new();
    public static Act? Virtual;                     // для автопроверки

    public static void Update()
    {
        prev.Clear(); foreach (var a in now) prev.Add(a);
        now.Clear(); Hovered.Clear();
        var k = Keyboard.GetState();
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
                bool onButton = false;
                foreach (var (act, r) in Buttons)
                    if (r.Contains(t.Position)) { now.Add(act); Hovered.Add(act); onButton = true; }
                if (!onButton) now.Add(Act.Confirm);
            }
        }
    }

    public static bool Down(Act a) => now.Contains(a);
    public static bool Pressed(Act a) => (now.Contains(a) && !prev.Contains(a)) || Virtual == a;
}

/// То, что отличается на Windows и Android.
public static class Platform
{
    public static Action ToggleFullscreen;
    public static Action Quit;
}
