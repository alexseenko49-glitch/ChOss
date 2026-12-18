using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Microsoft.Xna.Framework;

namespace ChOss;

[Activity(
    Label = "@string/app_name",
    MainLauncher = true,
    Icon = "@mipmap/ic_launcher",
    AlwaysRetainTaskState = true,
    LaunchMode = LaunchMode.SingleInstance,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
                           ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode)]
public class Activity1 : AndroidGameActivity
{
    ChOssApp game;
    View view;

    protected override void OnCreate(Bundle bundle)
    {
        base.OnCreate(bundle);
        game = new ChOssApp(true);
        Platform.Quit = () => MoveTaskToBack(true);
        view = (View)game.Services.GetService(typeof(View));
        SetContentView(view);
        HideSystemUi();
        game.Run();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus) HideSystemUi();
    }

    void HideSystemUi()
    {
        // полноэкранный режим без панелей навигации
        var decor = Window?.DecorView;
        if (decor == null) return;
#pragma warning disable CA1422, CA1416, CS0618
        decor.SystemUiVisibility = (StatusBarVisibility)(SystemUiFlags.ImmersiveSticky | SystemUiFlags.Fullscreen |
            SystemUiFlags.HideNavigation | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation | SystemUiFlags.LayoutStable);
#pragma warning restore CA1422, CA1416, CS0618
    }
}
