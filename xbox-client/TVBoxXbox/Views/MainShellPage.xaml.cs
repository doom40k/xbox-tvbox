using Newtonsoft.Json;
using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace TVBoxXbox.Views
{
    public sealed partial class MainShellPage : Page
    {
        private CancellationTokenSource _wsCts;

        public MainShellPage()
        {
            this.InitializeComponent();
            App.RootContentFrame = ContentFrame;
            Loaded += MainShellPage_Loaded;
        }

        private async void MainShellPage_Loaded(object sender, RoutedEventArgs e)
        {
            NavHomeBtn.Focus(FocusState.Programmatic);
            ContentFrame.Navigate(typeof(HomePage));
            await CheckBackendAsync();
            _ = ListenRemoteWebSocketAsync();
        }

        private async Task CheckBackendAsync()
        {
            try
            {
                var cfg = await ApiClient.Shared.GetConfigAsync();
                StatusText.Text = $"已连接 ({cfg.Sites.Count} 源)";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"未连接 N100\n请到设置填写 IP\n({ex.Message})";
            }
        }

        private async Task ListenRemoteWebSocketAsync()
        {
            _wsCts?.Cancel();
            _wsCts = new CancellationTokenSource();
            var token = _wsCts.Token;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    using (var ws = new ClientWebSocket())
                    {
                        await ws.ConnectAsync(ApiClient.Shared.GetWebSocketRemoteUri(), token);
                        var buffer = new byte[4096];
                        while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                        {
                            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                            if (result.MessageType == WebSocketMessageType.Close) break;
                            var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                            var cmd = JsonConvert.DeserializeObject<RemoteCommandMessage>(json);
                            if (cmd != null)
                            {
                                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => HandleRemoteCommand(cmd));
                            }
                        }
                    }
                }
                catch { }
                try { await Task.Delay(4000, token); } catch { break; }
            }
        }

        private async void HandleRemoteCommand(RemoteCommandMessage cmd)
        {
            if (cmd.Type == "search" && !string.IsNullOrWhiteSpace(cmd.Value))
            {
                ContentFrame.Navigate(typeof(SearchPage), cmd.Value);
            }
            else if (cmd.Type == "config" && !string.IsNullOrWhiteSpace(cmd.Value))
            {
                try
                {
                    await ApiClient.Shared.UpdateConfigAsync(url: cmd.Value);
                    ContentFrame.Navigate(typeof(HomePage));
                    await CheckBackendAsync();
                }
                catch { }
            }
        }

        private void NavHome_Click(object sender, RoutedEventArgs e) => ContentFrame.Navigate(typeof(HomePage));
        private void NavLive_Click(object sender, RoutedEventArgs e) => ContentFrame.Navigate(typeof(LivePage));
        private void NavSearch_Click(object sender, RoutedEventArgs e) => ContentFrame.Navigate(typeof(SearchPage));
        private void NavSettings_Click(object sender, RoutedEventArgs e) => ContentFrame.Navigate(typeof(SettingsPage));
    }
}
