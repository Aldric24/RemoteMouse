using System.ComponentModel.Design;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Management;

namespace RemoteMouse_Server
{
    internal static class MouseController
    {
        // ── Win32 ──────────────────────────────────────────────────
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, IntPtr dwExtraInfo);

        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        private const int WHEEL_DELTA = 120;

        // ── Smoothing state ────────────────────────────────────────
        private static float _velX;
        private static float _velY;
        private static readonly object _lock = new();

        // Decay factor — how quickly velocity drops when no input arrives
        // 0.75 = loses 25% of velocity each frame — feels natural
        private const float Decay = 0.75f;

        // Minimum velocity before we stop moving — prevents micro drifting
        private const float DeadZone = 0.1f;

        private static Thread? _smoothThread;
        private static bool _running;

        // ── Public API ─────────────────────────────────────────────
        private static DisplayMode display = new DisplayMode();
        public static void Start()
        {
            _running = true;
            _smoothThread = new Thread(SmoothLoop)
            {
                IsBackground = true,
                Name = "Mouse-Smooth",
                Priority = ThreadPriority.Highest
            };
            _smoothThread.Start();
        }

        public static void Stop()
        {
            _running = false;
        }

        /// <summary>
        /// Called by TcpCommandServer when a MOVE command arrives.
        /// Just updates the target velocity — rendering happens on smooth thread.
        /// </summary>
        public static void AddVelocity(int dx, int dy)
        {
            lock (_lock)
            {
                // Blend incoming delta into current velocity
                // This smooths out jittery packet arrival
                _velX = _velX * 0.5f + dx * 0.5f;
                _velY = _velY * 0.5f + dy * 0.5f;
            }
        }

        /// <summary>
        /// Runs at 120Hz. Applies current velocity to cursor,
        /// then decays velocity toward zero.
        /// </summary>
        private static void SmoothLoop()
        {
            double targetMs = 1000.0 / (float)GetDisplayRefreshRate(); // 8.33ms per frame
            var sw = Stopwatch.StartNew();
            double next = 0;

            while (_running)
            {
                double now = sw.Elapsed.TotalMilliseconds;

                if (now >= next)
                {
                    next += targetMs;

                    float vx, vy;
                    lock (_lock)
                    {
                        vx = _velX;
                        vy = _velY;

                        // Decay velocity each frame
                        _velX *= Decay;
                        _velY *= Decay;

                        // Kill micro movements
                        if (Math.Abs(_velX) < DeadZone) _velX = 0;
                        if (Math.Abs(_velY) < DeadZone) _velY = 0;
                    }

                    // Only call mouse_event if there's actual movement
                    int idx = (int)Math.Round(vx);
                    int idy = (int)Math.Round(vy);
                    if (idx != 0 || idy != 0)
                    {
                        mouse_event(MOUSEEVENTF_MOVE, idx, idy, 0, IntPtr.Zero);
                    }
                }
                else
                {
                    Thread.SpinWait(10);
                }
            }
        }
       
        public static void Click(bool rightClick = false)
        {
            var down = rightClick ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_LEFTDOWN;
            var up = rightClick ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP;
            mouse_event(down, 0, 0, 0, IntPtr.Zero);
            mouse_event(up, 0, 0, 0, IntPtr.Zero);
        }

        public static void Scroll(int delta)
        {
            mouse_event(MOUSEEVENTF_WHEEL, 0, 0, (uint)(delta * WHEEL_DELTA), IntPtr.Zero);
        }
        public static int GetDisplayRefreshRate()
        {
            try
            {
                var searcher = new ManagementObjectSearcher("SELECT CurrentRefreshRate FROM Win32_VideoController");
                foreach (var obj in searcher.Get())
                {
                    var refreshRate = obj["CurrentRefreshRate"];
                    if (refreshRate != null && int.TryParse(refreshRate.ToString(), out int rate))
                    {
                        return rate;
                    }
                }
            }
            catch
            {
                return 60; // Fallback to 60Hz
            }
            return 60;
        }
    }
}