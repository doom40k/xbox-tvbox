using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class CategoryPage : Page
    {
        private CategoryNavArgs _args;
        private int _page = 1;
        private int _pageCount = 1;
        private readonly Dictionary<string, string> _extend = new Dictionary<string, string>();

        public CategoryPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _args = e.Parameter as CategoryNavArgs;
            if (_args == null) return;
            TitleText.Text = $"{_args.Site.Name} · {_args.Category.TypeName}";
            FilterRows.ItemsSource = _args.Filters;
            await LoadPageAsync(1);
        }

        private async Task LoadPageAsync(int page)
        {
            if (_args == null) return;
            LoadingRing.IsActive = true;
            try
            {
                var res = await ApiClient.Shared.GetCategoryAsync(_args.Site.Key, _args.Category.TypeId, page, _extend);
                _page = res.Page;
                _pageCount = Math.Max(1, res.PageCount);
                ResultGrid.ItemsSource = res.List;
                PageIndicator.Text = $"第 {_page} / {_pageCount} 页";
            }
            catch (Exception ex)
            {
                PageIndicator.Text = $"加载失败: {ex.Message}";
            }
            finally
            {
                LoadingRing.IsActive = false;
            }
        }

        private async void FilterOption_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string val)
            {
                // Find owning FilterGroup via visual parent DataContext
                DependencyObject parent = VisualTreeHelper.GetParent(btn);
                while (parent != null && !(parent is FrameworkElement fe && fe.DataContext is FilterGroup))
                {
                    parent = VisualTreeHelper.GetParent(parent);
                }
                if (parent is FrameworkElement groupEl && groupEl.DataContext is FilterGroup grp)
                {
                    _extend[grp.Key] = val;
                    await LoadPageAsync(1);
                }
            }
        }

        private void BackBtn_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack) Frame.GoBack();
        }

        private async void PrevPageBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_page > 1) await LoadPageAsync(_page - 1);
        }

        private async void NextPageBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_page < _pageCount) await LoadPageAsync(_page + 1);
        }

        private void ResultGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is VodItem vod)
            {
                if (string.IsNullOrWhiteSpace(vod.SiteKey)) vod.SiteKey = _args?.Site?.Key;
                Frame.Navigate(typeof(DetailPage), vod);
            }
        }
    }
}
