using System;
using System.Threading.Tasks;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class SearchPage : Page
    {
        public SearchPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            try
            {
                QrImage.Source = new BitmapImage(new Uri(ApiClient.Shared.GetRemoteQrImageUrl()));
            }
            catch { }

            if (e.Parameter is string initialKeyword && !string.IsNullOrWhiteSpace(initialKeyword))
            {
                KeywordBox.Text = initialKeyword;
                await ExecuteSearchAsync(initialKeyword);
            }
            else
            {
                KeywordBox.Focus(FocusState.Programmatic);
            }
        }

        private void ResultGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (ResultGrid.ItemsPanelRoot is ItemsWrapGrid wrap && e.NewSize.Width > 0)
            {
                double avail = e.NewSize.Width - 16;
                int cols = Math.Max(3, (int)Math.Floor(avail / 250));
                double cardW = Math.Floor(avail / cols) - 20;
                wrap.ItemWidth = Math.Max(180, cardW);
                wrap.ItemHeight = Math.Round(wrap.ItemWidth * 1.45);
            }
        }

        private void BackBtn_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack) Frame.GoBack();
        }

        private async void SearchBtn_Click(object sender, RoutedEventArgs e)
        {
            await ExecuteSearchAsync(KeywordBox.Text);
        }

        private async Task ExecuteSearchAsync(string keyword)
        {
            var q = (keyword ?? "").Trim();
            if (string.IsNullOrEmpty(q)) return;

            LoadingRing.IsActive = true;
            StatusText.Text = $"正在全源并发搜索 \"{q}\"...";
            try
            {
                var res = await ApiClient.Shared.SearchAsync(q);
                ResultGrid.ItemsSource = res.Items;
                StatusText.Text = res.Items.Count > 0
                    ? $"找到 {res.Items.Count} 个结果，选择任意片源卡片进入播放详情"
                    : $"未找到与 \"{q}\" 相关的可播资源，请尝试缩短片名再搜";
                if (res.Items.Count > 0)
                {
                    ResultGrid.Focus(FocusState.Programmatic);
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = $"搜索出错: {ex.Message}";
            }
            finally
            {
                LoadingRing.IsActive = false;
            }
        }

        private void ResultGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is VodItem vod)
            {
                Frame.Navigate(typeof(DetailPage), vod);
            }
        }
    }
}
