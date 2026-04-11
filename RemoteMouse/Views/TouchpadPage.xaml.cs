using RemoteMouse.Services;

namespace RemoteMouse.Views
{
    public partial class TouchpadPage : ContentPage
    {
        private readonly TcpMouseService _tcp;

        private float _lastX;
        private float _lastY;
        private bool _isDragging;
        private DateTime _touchStartTime;
        private float _touchStartX;
        private float _touchStartY;
        private float _scrollAccumulator;
        private float _sensitivity = 2.0f;

        private const float TapThreshold = 10f;
        private const int TapTimeThreshold = 200;
        private const float ScrollThreshold = 8f;

        private bool _isReconnecting;

        public TouchpadPage(TcpMouseService tcpMouseService)
        {
            InitializeComponent();
            _tcp = tcpMouseService;
            _tcp.Disconnected += OnDisconnected;
        }

        protected override void OnHandlerChanged()
        {
            base.OnHandlerChanged();
#if ANDROID
            SetupAndroidTouch();
#endif
        }

#if ANDROID
        private void SetupAndroidTouch()
        {
            var nativeView = TouchpadArea.Handler?.PlatformView as Android.Views.View;
            if (nativeView == null) return;
            nativeView.Touch += OnNativeTouch;
        }

        private void OnNativeTouch(object? sender, Android.Views.View.TouchEventArgs e)
        {
            // Block input while reconnecting
            if (_isReconnecting) return;

            var ev = e.Event;
            if (ev == null) return;

            int pointerCount = ev.PointerCount;

            switch (ev.ActionMasked)
            {
                case Android.Views.MotionEventActions.Down:
                case Android.Views.MotionEventActions.PointerDown:
                    if (pointerCount == 1)
                    {
                        _lastX = ev.GetX();
                        _lastY = ev.GetY();
                        _touchStartX = ev.GetX();
                        _touchStartY = ev.GetY();
                        _touchStartTime = DateTime.Now;
                        _isDragging = false;
                    }
                    else if (pointerCount == 2)
                    {
                        _lastY = GetMidpointY(ev);
                        _isDragging = false;
                    }
                    break;

                case Android.Views.MotionEventActions.Move:
                    if (pointerCount == 1)
                    {
                        float dx = ev.GetX() - _lastX;
                        float dy = ev.GetY() - _lastY;
                        _lastX = ev.GetX();
                        _lastY = ev.GetY();

                        if (Math.Abs(dx) > 0.3f || Math.Abs(dy) > 0.3f)
                        {
                            _isDragging = true;
                            _tcp.SendMove((int)(dx * _sensitivity), (int)(dy * _sensitivity));
                        }
                    }
                    else if (pointerCount == 2)
                    {
                        float midY = GetMidpointY(ev);
                        float dy = midY - _lastY;
                        _lastY = midY;
                        _scrollAccumulator += dy;

                        if (Math.Abs(_scrollAccumulator) >= ScrollThreshold)
                        {
                            _tcp.SendScroll((int)(_scrollAccumulator / ScrollThreshold));
                            _scrollAccumulator = 0;
                        }
                        _isDragging = true;
                    }
                    break;

                case Android.Views.MotionEventActions.Up:
                    float totalMovement = Math.Abs(ev.GetX() - _touchStartX) +
                                         Math.Abs(ev.GetY() - _touchStartY);
                    double elapsed = (DateTime.Now - _touchStartTime).TotalMilliseconds;

                    if (!_isDragging && totalMovement < TapThreshold && elapsed < TapTimeThreshold)
                        _tcp.SendClick(rightClick: false);

                    _isDragging = false;
                    _scrollAccumulator = 0;
                    break;

                case Android.Views.MotionEventActions.PointerUp:
                    if (pointerCount == 2)
                    {
                        _lastX = ev.GetX();
                        _lastY = ev.GetY();
                        _isDragging = false;
                        _scrollAccumulator = 0;
                    }
                    break;
            }

            e.Handled = true;
        }

        private float GetMidpointY(Android.Views.MotionEvent ev)
        {
            float total = 0;
            for (int i = 0; i < ev.PointerCount; i++)
                total += ev.GetY(i);
            return total / ev.PointerCount;
        }
#endif

        /// <summary>
        /// Called when connection drops — starts auto-reconnect flow.
        /// </summary>
        private void OnDisconnected()
        {
            if (_isReconnecting) return;
            _isReconnecting = true;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                // Show overlay immediately with prompt — no auto retry
                ReconnectStatusLabel.Text = $"Connection lost to\n{_tcp.LastIp}";
                ReconnectSpinner.IsVisible = false;
                ReconnectSpinner.IsRunning = false;
                ReconnectButtons.IsVisible = true;
                ReconnectOverlay.IsVisible = true;
            });
        }

        private async Task TryReconnectAsync()
        {
            ReconnectButtons.IsVisible = false;
            ReconnectSpinner.IsVisible = true;
            ReconnectSpinner.IsRunning = true;
            ReconnectStatusLabel.Text = $"Connecting to {_tcp.LastIp}...";

            bool reconnected = await _tcp.TryReconnectAsync((attempt, max) =>
            {
                ReconnectStatusLabel.Text = $"Connecting to {_tcp.LastIp}...\nAttempt {attempt} of {max}";
            });

            if (reconnected)
            {
                ReconnectStatusLabel.Text = "Reconnected ✓";
                await Task.Delay(800);
                ReconnectOverlay.IsVisible = false;
                ReconnectSpinner.IsRunning = false;
                _isReconnecting = false;
            }
            else
            {
                ReconnectStatusLabel.Text = $"Could not reach\n{_tcp.LastIp}";
                ReconnectSpinner.IsVisible = false;
                ReconnectSpinner.IsRunning = false;
                ReconnectButtons.IsVisible = true;
            }
        }
        
        private async void OnTryAgainClicked(object sender, EventArgs e)
        {
            ReconnectButtons.IsVisible = false;
            ReconnectSpinner.IsVisible = true;
            ReconnectSpinner.IsRunning = true;
            ReconnectStatusLabel.Text = "Retrying...";
            await TryReconnectAsync();
        }

        private async void OnFindNewServerClicked(object sender, EventArgs e)
        {
            _tcp.Disconnected -= OnDisconnected;
            _tcp.Disconnect();
            _isReconnecting = false;
            await Navigation.PopAsync();
        }

        private void OnLeftClickTapped(object sender, EventArgs e)
            => _tcp.SendClick(rightClick: false);

        private void OnRightClickTapped(object sender, EventArgs e)
            => _tcp.SendClick(rightClick: true);

        protected override bool OnBackButtonPressed()
        {
            // Show confirmation dialog on main thread
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                bool confirm = await DisplayAlert(
                    "Disconnect",
                    "Are you sure you want to disconnect?",
                    "Yes",
                    "No");

                if (confirm)
                {
                    _tcp.Disconnect();
                    await Navigation.PopAsync();
                }
            });

            // Return true to suppress default back behavior
            // while we wait for the dialog
            return true;
        }
    }
}