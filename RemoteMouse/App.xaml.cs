using RemoteMouse.Services;
using RemoteMouse.Views;

namespace RemoteMouse
{
    public partial class App : Application
    {
        [Obsolete]
        public App(DiscoveryService discoveryService, TcpMouseService tcpMouseService)
        {
            InitializeComponent();

            // Start with a NavigationPage wrapping DiscoveryPage
            // NavigationPage gives us the ability to push/pop pages
            // as the user moves from discovery → touchpad and back
            MainPage = new NavigationPage(new DiscoveryPage(discoveryService, tcpMouseService));
        }
    }
}