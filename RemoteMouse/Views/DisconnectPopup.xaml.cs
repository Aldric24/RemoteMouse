using CommunityToolkit.Maui.Views;

namespace RemoteMouse.Views
{
    public partial class DisconnectPopup : Popup
    {
        public DisconnectPopup()
        {
            InitializeComponent();
        }

        private void OnDisconnectClicked(object sender, EventArgs e)
            => Close(true);

        private void OnCancelClicked(object sender, EventArgs e)
            => Close(false);
    }
}