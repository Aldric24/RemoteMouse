using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Activity;
using RemoteMouse.Platforms.Android;

namespace RemoteMouse.Platforms.Android
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true,
        ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation |
        ConfigChanges.UiMode | ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        public static MainActivity? Instance { get; private set; }

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Instance = this;
            MulticastHelper.AcquireLock();

            // Intercept back press using new Android API
            OnBackPressedDispatcher.AddCallback(this, new BackPressHandler(this));
        }

        protected override void OnDestroy()
        {
            MulticastHelper.ReleaseLock();
            base.OnDestroy();
        }
    }

    public class BackPressHandler : OnBackPressedCallback
    {
        private readonly MainActivity _activity;

        public BackPressHandler(MainActivity activity) : base(true)
        {
            _activity = activity;
        }

        
        public override void HandleOnBackPressed()
        {
            // Route back press through MAUI navigation
            var page = Microsoft.Maui.Controls.Application.Current?.Windows?.FirstOrDefault()?.Page; ;
            if (page is NavigationPage navPage)
            {
                var currentPage = navPage.CurrentPage;

                if (currentPage is Views.TouchpadPage)
                {
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        bool confirm = await currentPage.DisplayAlert(
                            "Disconnect",
                            "Are you sure you want to disconnect?",
                            "Yes",
                            "No");

                        if (confirm)
                        {
                            var tcp = IPlatformApplication.Current?.Services.GetService<Services.TcpMouseService>();
                            tcp?.Disconnect();
                            await navPage.PopAsync();
                        }
                    });
                }
                else if (currentPage is Views.DiscoveryPage)
                {
                    // Don't exit app from discovery page — do nothing
                }
               
                else
                {
                    // Default behavior for any other page
                    Enabled = false;
                    _activity.OnBackPressedDispatcher.OnBackPressed();
                    Enabled = true;
                }
            }
        }
    }
}