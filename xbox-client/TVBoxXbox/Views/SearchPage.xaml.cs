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
                StatusText.Text = $"找到 {res.Items.Count} 条结果";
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
