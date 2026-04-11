using Microsoft.Maui.Controls;
using RemoteMouse.Models;
using RemoteMouse.Services;
using System.Collections.ObjectModel;

namespace RemoteMouse.Views
{
    public partial class DiscoveryPage : ContentPage
    {
        private readonly DiscoveryService _discovery;
        private readonly TcpMouseService _tcp;
        private readonly ObservableCollection<ServerInfo> _servers = new();

        public DiscoveryPage(DiscoveryService discoveryService, TcpMouseService tcpMouseService)
        {
            InitializeComponent();
            _discovery = discoveryService;
            _tcp = tcpMouseService;
        }
        protected override void OnAppearing()
        {
            base.OnAppearing();
            ServerList.ItemsSource = _servers;
            StartDiscovery();
        }
        private void StartDiscovery()
        {
            _servers.Clear();
            StatusLabel.Text = "Scanning for servers...";
            Spinner.IsRunning = true;
            EmptyState.IsVisible = true;
            ServerList.IsVisible = false;

            _discovery.ServerDiscovered -= OnServerDiscovered;
            _discovery.ServerDiscovered += OnServerDiscovered;
            _discovery.ServerLost -= OnServerLost;        
            _discovery.ServerLost += OnServerLost;
            _discovery.StartListening();
        }
        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _discovery.ServerDiscovered -= OnServerDiscovered;
            _discovery.ServerLost -= OnServerLost;
            _discovery.StopListening();
        }

        private async Task ConnectToServer(string ip)
        {
            StatusLabel.Text = $"Connecting to {ip}...";
            Spinner.IsRunning = true;
            EmptyState.IsVisible = true;
            ServerList.IsVisible = false;

            bool connected = await _tcp.ConnectAsync(ip);

            if (connected)
            {
                await Navigation.PushAsync(new TouchpadPage(_tcp));
                //Navigation.RemovePage(this);
            }
            else
            {
                StatusLabel.Text = $"Could not connect to {ip}";
                Spinner.IsRunning = false;
                EmptyState.IsVisible = true;
                ServerList.IsVisible = _servers.Count > 0;
            }
        }
        private async void OnServerSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not ServerInfo selected) return;

            // Reset selection so same item can be tapped again
            ServerList.SelectedItem = null;

            await ConnectToServer(selected.IpAddress);
        }
        private async void OnManualConnectClicked(object sender, EventArgs e)
        {
            var ip = IpEntry.Text?.Trim();
            if (string.IsNullOrEmpty(ip)) return;
            await ConnectToServer(ip);
        }
        private void OnServerDiscovered(ServerInfo server)
        {
            if (_servers.Any(s => s.IpAddress == server.IpAddress)) return;

            _servers.Add(server);

            // Show list, hide empty state
            ServerList.IsVisible = true;
            EmptyState.IsVisible = false;
        }
        private void OnServerLost(string ip)
        {
            var server = _servers.FirstOrDefault(s => s.IpAddress == ip);
            if (server == null) return;

            _servers.Remove(server);

            // If list is now empty go back to scanning state
            if (_servers.Count == 0)
            {
                ServerList.IsVisible = false;
                EmptyState.IsVisible = true;
                StatusLabel.Text = "Scanning for servers...";
                Spinner.IsRunning = true;
            }
        }
        protected override bool OnBackButtonPressed()
        {
            // Do nothing — don't let Android exit the app from discovery page
            return true;
        }
    }
}