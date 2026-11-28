using System;
using Windows.ApplicationModel.Activation;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using TVBoxXbox.Views;

namespace TVBoxXbox
{
    sealed partial class App : Application
    {
        public static Frame RootContentFrame { get; set; }

        public App()
        {
            this.InitializeComponent();
            // Enforce Xbox gamepad XY directional navigation instead of virtual mouse pointer mode
            this.RequiresPointerMode = ApplicationRequiresPointerMode.WhenRequested;
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            // Disable automatic 200% DPI scaling on Xbox for crisp 4K/1080p TV layout
            try
            {
                ApplicationViewScaling.TrySetDisableLayoutScaling(true);
                ApplicationView.GetForCurrentView().SetDesiredBoundsMode(ApplicationViewBoundsMode.UseCoreWindow);
            }
            catch { }

            if (!(Window.Current.Content is Frame rootFrame))
            {
                rootFrame = new Frame();
                Window.Current.Content = rootFrame;
            }

            if (rootFrame.Content == null)
            {
                rootFrame.Navigate(typeof(MainShellPage), e.Arguments);
            }

            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            Window.Current.Activate();
        }

        private void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            if (e.Handled) return;
            if (RootContentFrame != null && RootContentFrame.CanGoBack)
            {
                e.Handled = true;
                RootContentFrame.GoBack();
            }
        }
    }
}
