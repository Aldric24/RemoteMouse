using Android.Content;
using Android.Net.Wifi;

namespace RemoteMouse.Platforms.Android
{
    public static class MulticastHelper
    {
        private static WifiManager.MulticastLock? _lock;

        public static void AcquireLock()
        {
            var wifi = MauiApplication.Current
                .GetSystemService(Context.WifiService) as WifiManager;

            _lock = wifi?.CreateMulticastLock("RemoteMouse");
             _lock?.Acquire();
        }

        public static void ReleaseLock()
        {
            if (_lock?.IsHeld == true)
                _lock.Release();
        }
    }
}