using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class HomePage : Page
    {
        private ConfigResponse _config;
        private HomeResponse _currentHome;
        private VodItem _focusedVod;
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

                if (home.List != null && home.List.Count > 0)
                {
                    UpdateHero(home.List[0]);
                }
                else
                {
                    StatusBanner.Text = "当前站点首页暂无推荐，请点击分类或切换源";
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

        private void UpdateHero(VodItem vod)
        {
            if (vod == null) return;
            _focusedVod = vod;
            var isMetaSite = IsMetadataOnlySite(_currentHome?.Site, vod);
            HeroTag.Text = isMetaSite ? "豆瓣精选 · 点击卡片自动搜全网资源" : $"{_currentHome?.Site?.Name} · 精选推荐";
            HeroTitle.Text = vod.VodName ?? "";
            HeroMeta.Text = string.IsNullOrWhiteSpace(vod.VodRemarks) ? "按 A 键或点击搜播寻找可播放线路" : vod.VodRemarks;
            HeroDetailBtn.Visibility = isMetaSite ? Visibility.Collapsed : Visibility.Visible;

            if (Uri.TryCreate(vod.VodPic, UriKind.Absolute, out var uri))
            {
                HeroPoster.Source = new BitmapImage(uri);
                HeroBackdrop.Source = new BitmapImage(uri);
            }
        }

        private static bool IsMetadataOnlySite(SiteBean site, VodItem vod)
        {
            if (vod?.VodId != null && vod.VodId.StartsWith("msearch", StringComparison.OrdinalIgnoreCase))
                return true;
            if (site == null) return false;
            if (string.Equals(site.Api, "csp_Douban", StringComparison.OrdinalIgnoreCase))
                return true;
            return site.Searchable == 0 && (site.Name?.Contains("首页") == true || site.Name?.Contains("推荐") == true);
        }

        private void VodGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (VodGrid.ItemsPanelRoot is ItemsWrapGrid wrap && e.NewSize.Width > 0)
            {
                double avail = e.NewSize.Width - 16;
                int cols = Math.Max(3, (int)Math.Floor(avail / 250));
                double cardW = Math.Floor(avail / cols) - 20;
                wrap.ItemWidth = Math.Max(180, cardW);
                wrap.ItemHeight = Math.Round(wrap.ItemWidth * 1.45);
            }
        }

        private void VodGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (VodGrid.SelectedItem is VodItem vod)
            {
                UpdateHero(vod);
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
                UpdateHero(vod);
                if (string.IsNullOrWhiteSpace(vod.SiteKey)) vod.SiteKey = _currentHome?.Site?.Key;
                if (string.IsNullOrWhiteSpace(vod.SiteName)) vod.SiteName = _currentHome?.Site?.Name;

                // TVBox standard behavior: metadata cards (e.g. Douban) search across playable sources first
                if (IsMetadataOnlySite(_currentHome?.Site, vod))
                {
                    Frame.Navigate(typeof(SearchPage), vod.VodName);
                }
                else
                {
                    Frame.Navigate(typeof(DetailPage), vod);
                }
            }
        }

        private void HeroSearchBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_focusedVod?.VodName))
            {
                Frame.Navigate(typeof(SearchPage), _focusedVod.VodName);
            }
        }

        private void HeroDetailBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_focusedVod == null) return;
            if (string.IsNullOrWhiteSpace(_focusedVod.SiteKey)) _focusedVod.SiteKey = _currentHome?.Site?.Key;
            Frame.Navigate(typeof(DetailPage), _focusedVod);
        }
    }
}
