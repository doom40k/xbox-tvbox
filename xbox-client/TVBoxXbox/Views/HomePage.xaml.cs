using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class HomePage : Page
    {
        private ConfigResponse _config;
        private HomeResponse _currentHome;
        private bool _suppressSiteSelection;

        public HomePage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            await LoadHomeAsync(null);
        }

        private async Task LoadHomeAsync(string siteKey)
        {
            LoadingRing.IsActive = true;
            StatusBanner.Text = "";
            try
            {
                if (_config == null)
                {
                    _config = await ApiClient.Shared.GetConfigAsync();
                    NoticeText.Text = _config.Notice ?? "";
                    _suppressSiteSelection = true;
                    SiteSelector.ItemsSource = _config.Sites;
                    SiteSelector.SelectedItem = _config.Sites.FirstOrDefault(s => s.Key == (_config.ActiveSiteKey ?? ""));
                    _suppressSiteSelection = false;
                }

                var home = await ApiClient.Shared.GetHomeAsync(siteKey);
                _currentHome = home;
                CategoryTabList.ItemsSource = home.Classes;
                VodGrid.ItemsSource = home.List;

                if (home.List == null || home.List.Count == 0)
                {
                    StatusBanner.Text = "当前站点首页暂无推荐，请点击上方分类或切换播放源。";
                }
            }
            catch (Exception ex)
            {
                StatusBanner.Text = $"加载失败: {ex.Message}";
            }
            finally
            {
                LoadingRing.IsActive = false;
            }
        }

        private async void SiteSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressSiteSelection) return;
            if (SiteSelector.SelectedItem is SiteBean site)
            {
                await LoadHomeAsync(site.Key);
            }
        }

        private async void RefreshBtn_Click(object sender, RoutedEventArgs e)
        {
            _config = null;
            await LoadHomeAsync(null);
        }

        private void CategoryBtn_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is CategoryClass cat && _currentHome?.Site != null)
            {
                List<FilterGroup> filters = null;
                _currentHome.Filters?.TryGetValue(cat.TypeId, out filters);
                Frame.Navigate(typeof(CategoryPage), new CategoryNavArgs
                {
                    Site = _currentHome.Site,
                    Category = cat,
                    Filters = filters ?? new List<FilterGroup>()
                });
            }
        }

        private void VodGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is VodItem vod)
            {
                if (string.IsNullOrWhiteSpace(vod.SiteKey)) vod.SiteKey = _currentHome?.Site?.Key;
                Frame.Navigate(typeof(DetailPage), vod);
            }
        }
    }
}
