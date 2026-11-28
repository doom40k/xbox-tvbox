using System;
using System.Collections.Generic;
using System.Linq;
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
            if (!string.IsNullOrWhiteSpace(item.VodPic))
            {
                PosterImg.Source = new BitmapImage(new Uri(item.VodPic));
            }

            LoadingRing.IsActive = true;
            try
            {
                _detail = await ApiClient.Shared.GetDetailAsync(item.SiteKey, item.VodId);
                if (_detail != null)
                {
                    TitleText.Text = _detail.VodName;
                    MetaText.Text = $"{_detail.TypeName} · {_detail.VodYear} · {_detail.VodArea} · {_detail.VodRemarks}";
                    ActorText.Text = $"主演: {_detail.VodActor}";
                    DescText.Text = _detail.VodContent ?? "";
                    if (!string.IsNullOrWhiteSpace(_detail.VodPic))
                    {
                        PosterImg.Source = new BitmapImage(new Uri(_detail.VodPic));
                    }

                    FlagTabList.ItemsSource = _detail.PlaySources;
                    if (_detail.PlaySources.Count > 0)
                    {
                        SelectFlag(_detail.PlaySources[0]);
                    }
                }
            }
            catch (Exception ex)
            {
                DescText.Text = $"详情加载失败: {ex.Message}";
            }
            finally
            {
                LoadingRing.IsActive = false;
                PlayPrimaryBtn.Focus(FocusState.Programmatic);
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
            if (_detail == null || _activeGroup == null || _activeGroup.Episodes.Count == 0) return;
            var safeIdx = Math.Max(0, Math.Min(index, _activeGroup.Episodes.Count - 1));
            Frame.Navigate(typeof(PlayerPage), new PlayerNavArgs
            {
                Detail = _detail,
                Flag = _activeGroup.Flag,
                EpisodeIndex = safeIdx
            });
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
                FavoriteBtn.Content = res.Favorited ? "★ 已收藏" : "☆ 收藏";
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
            if (_detail != null)
            {
                Frame.Navigate(typeof(SearchPage), _detail.VodName);
            }
        }
    }
}
