using System;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class SettingsPage : Page
    {
        private bool _suppressToggles;

        public SettingsPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _suppressToggles = true;
            GatewayUrlBox.Text = AppSettingsService.GatewayUrl;
            KernelSwitch.IsOn = AppSettingsService.UseFFmpegKernel;
            DanmakuSwitch.IsOn = AppSettingsService.EnableDanmaku;
            _suppressToggles = false;

            try
            {
                var cfg = await ApiClient.Shared.GetConfigAsync();
                ConfigUrlBox.Text = cfg.ConfigUrl ?? "";
                var hist = await ApiClient.Shared.GetHistoryAsync();
                HistoryGrid.ItemsSource = hist.Items;
                var favs = await ApiClient.Shared.GetFavoritesAsync();
                FavoritesGrid.ItemsSource = favs.Items;
            }
            catch (Exception ex)
            {
                FeedbackText.Text = $"无法读取服务端配置: {ex.Message}";
            }
        }

        private void SaveGateway_Click(object sender, RoutedEventArgs e)
        {
            AppSettingsService.GatewayUrl = GatewayUrlBox.Text;
            FeedbackText.Text = $"已保存网关地址: {AppSettingsService.GatewayUrl}";
        }

        private async void SaveConfig_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var res = await ApiClient.Shared.UpdateConfigAsync(url: ConfigUrlBox.Text.Trim());
                FeedbackText.Text = $"订阅更新成功，共加载 {res.Sites.Count} 个数据源";
            }
            catch (Exception ex)
            {
                FeedbackText.Text = $"订阅更新失败: {ex.Message}";
            }
        }

        private void KernelSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_suppressToggles) AppSettingsService.UseFFmpegKernel = KernelSwitch.IsOn;
        }

        private void DanmakuSwitch_Toggled(object sender, RoutedEventArgs e)
        {
            if (!_suppressToggles) AppSettingsService.EnableDanmaku = DanmakuSwitch.IsOn;
        }

        private void HistoryGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is HistoryRecord rec)
            {
                Frame.Navigate(typeof(DetailPage), new VodItem
                {
                    SiteKey = rec.SiteKey,
                    SiteName = rec.SiteName,
                    VodId = rec.VodId,
                    VodName = rec.VodName,
                    VodPic = rec.VodPic
                });
            }
        }

        private void FavoritesGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is FavoriteRecord fav)
            {
                Frame.Navigate(typeof(DetailPage), new VodItem
                {
                    SiteKey = fav.SiteKey,
                    SiteName = fav.SiteName,
                    VodId = fav.VodId,
                    VodName = fav.VodName,
                    VodPic = fav.VodPic
                });
            }
        }
    }
}
