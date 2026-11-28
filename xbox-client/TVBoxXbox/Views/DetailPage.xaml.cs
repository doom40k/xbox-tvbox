using System;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class DetailPage : Page
    {
        private VodDetail _detail;
        private PlaySourceGroup _activeGroup;

        public DetailPage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            if (!(e.Parameter is VodItem item)) return;

            TitleText.Text = item.VodName ?? "";
            SourceNameText.Text = string.IsNullOrWhiteSpace(item.SiteName) ? (item.SiteKey ?? "未知片源") : item.SiteName;
            if (Uri.TryCreate(item.VodPic, UriKind.Absolute, out var initUri))
            {
                PosterImg.Source = new BitmapImage(initUri);
                BackdropImg.Source = new BitmapImage(initUri);
            }

            LoadingRing.IsActive = true;
            StatusText.Text = "正在拉取播放线路与剧集...";
            try
            {
                _detail = await ApiClient.Shared.GetDetailAsync(item.SiteKey, item.VodId);
                if (_detail != null)
                {
                    TitleText.Text = _detail.VodName;
                    SourceNameText.Text = string.IsNullOrWhiteSpace(_detail.SiteName) ? (_detail.SiteKey ?? "未知片源") : _detail.SiteName;
                    MetaText.Text = $"{_detail.TypeName} · {_detail.VodYear} · {_detail.VodArea} · {_detail.VodRemarks}";
                    ActorText.Text = string.IsNullOrWhiteSpace(_detail.VodActor) ? "" : $"主演: {_detail.VodActor}";
                    DescText.Text = _detail.VodContent ?? "";
                    if (Uri.TryCreate(_detail.VodPic, UriKind.Absolute, out var detailUri))
                    {
                        PosterImg.Source = new BitmapImage(detailUri);
                        BackdropImg.Source = new BitmapImage(detailUri);
                    }

                    FlagTabList.ItemsSource = _detail.PlaySources;
                    if (_detail.PlaySources.Count > 0)
                    {
                        StatusText.Text = "";
                        SelectFlag(_detail.PlaySources[0]);
                        PlayPrimaryBtn.IsEnabled = true;
                        PlayPrimaryBtn.Focus(FocusState.Programmatic);
                    }
                    else
                    {
                        PlayPrimaryBtn.IsEnabled = false;
                        StatusText.Text = "当前源暂无可播放地址，请点击「全网换源」选择其他片源";
                        AltSearchBtn.Focus(FocusState.Programmatic);
                    }
                }
                else
                {
                    PlayPrimaryBtn.IsEnabled = false;
                    StatusText.Text = "未获取到详情，请点击「全网换源」搜索其他站点";
                    AltSearchBtn.Focus(FocusState.Programmatic);
                }
            }
            catch (Exception ex)
            {
                PlayPrimaryBtn.IsEnabled = false;
                StatusText.Text = $"详情加载失败: {ex.Message}，请尝试「全网换源」";
                AltSearchBtn.Focus(FocusState.Programmatic);
            }
            finally
            {
                LoadingRing.IsActive = false;
            }
        }

        private void EpisodeGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (EpisodeGrid.ItemsPanelRoot is ItemsWrapGrid wrap && e.NewSize.Width > 0)
            {
                double avail = e.NewSize.Width - 16;
                int cols = Math.Max(4, (int)Math.Floor(avail / 200));
                wrap.ItemWidth = Math.Max(150, Math.Floor(avail / cols) - 20);
                wrap.ItemHeight = 62;
            }
        }

        private void SelectFlag(PlaySourceGroup group)
        {
            _activeGroup = group;
            EpisodeGrid.ItemsSource = group?.Episodes;
        }

        private void FlagBtn_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.Tag is PlaySourceGroup grp)
            {
                SelectFlag(grp);
            }
        }

        private void PlayEpisodeAt(int index)
        {
            if (_detail == null || _activeGroup == null || _activeGroup.Episodes.Count == 0)
            {
                AltSearchBtn_Click(null, null);
                return;
            }
            var safeIdx = Math.Max(0, Math.Min(index, _activeGroup.Episodes.Count - 1));
            Frame.Navigate(typeof(PlayerPage), new PlayerNavArgs
            {
                Detail = _detail,
                Flag = _activeGroup.Flag,
                EpisodeIndex = safeIdx
            });
        }

        private void BackBtn_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack) Frame.GoBack();
        }

        private void PlayPrimaryBtn_Click(object sender, RoutedEventArgs e) => PlayEpisodeAt(0);

        private void EpisodeGrid_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is EpisodeItem ep && _activeGroup != null)
            {
                var idx = _activeGroup.Episodes.IndexOf(ep);
                PlayEpisodeAt(idx >= 0 ? idx : 0);
            }
        }

        private async void FavoriteBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_detail == null) return;
            try
            {
                var res = await ApiClient.Shared.ToggleFavoriteAsync(new FavoriteRecord
                {
                    SiteKey = _detail.SiteKey,
                    SiteName = _detail.SiteName,
                    VodId = _detail.VodId,
                    VodName = _detail.VodName,
                    VodPic = _detail.VodPic,
                    VodRemarks = _detail.VodRemarks
                });
                FavoriteBtn.Content = res.Favorited ? "★  已收藏" : "☆  收藏";
            }
            catch { }
        }

        private void ReverseBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_activeGroup?.Episodes == null) return;
            _activeGroup.Episodes.Reverse();
            EpisodeGrid.ItemsSource = null;
            EpisodeGrid.ItemsSource = _activeGroup.Episodes;
        }

        private void AltSearchBtn_Click(object sender, RoutedEventArgs e)
        {
            var title = !string.IsNullOrWhiteSpace(_detail?.VodName) ? _detail.VodName : TitleText.Text;
            if (!string.IsNullOrWhiteSpace(title))
            {
                Frame.Navigate(typeof(SearchPage), title);
            }
        }
    }
}
