using Android.App;
using Android.Content.PM;
using RemoteMouse.Platforms.Android;

namespace RemoteMouse
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true,
        ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation |
        ConfigChanges.UiMode | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            MulticastHelper.AcquireLock();
        }

        protected override void OnDestroy()
        {
            MulticastHelper.ReleaseLock();
            base.OnDestroy();
        }
    }
}