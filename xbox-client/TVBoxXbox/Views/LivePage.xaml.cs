using System;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class LivePage : Page
    {
        private MediaPlayer _player;
        private bool _suppressSourceChange;

        public LivePage()
        {
            this.InitializeComponent();
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _player = new MediaPlayer();
            LivePlayer.SetMediaPlayer(_player);
            await LoadLiveIndexAsync(0);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            _player?.Pause();
            _player?.Dispose();
            _player = null;
        }

        private async System.Threading.Tasks.Task LoadLiveIndexAsync(int idx)
        {
            try
            {
                var res = await ApiClient.Shared.GetLiveChannelsAsync(idx);
                _suppressSourceChange = true;
                LiveSourceBox.ItemsSource = res.Sources;
                if (idx >= 0 && idx < res.Sources.Count) LiveSourceBox.SelectedIndex = idx;
                _suppressSourceChange = false;

                GroupList.ItemsSource = res.Groups;
                if (res.Groups.Count > 0)
                {
                    GroupList.SelectedIndex = 0;
                    ChannelList.ItemsSource = res.Groups[0].Channels;
                }
            }
            catch (Exception ex)
            {
                ChannelNowPlaying.Text = $"直播加载失败: {ex.Message}";
            }
        }

        private async void LiveSourceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressSourceChange) return;
            if (LiveSourceBox.SelectedItem is LiveSourceInfo info)
            {
                await LoadLiveIndexAsync(info.Index);
            }
        }

        private void GroupList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GroupList.SelectedItem is LiveGroup group)
            {
                ChannelList.ItemsSource = group.Channels;
            }
        }

        private void ChannelList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is LiveChannel ch && ch.ProxyUrls.Count > 0 && _player != null)
            {
                ChannelNowPlaying.Text = $"正在播放: {ch.Name}";
                _player.Source = MediaSource.CreateFromUri(new Uri(ch.ProxyUrls[0]));
                _player.Play();
                ChannelDrawer.Visibility = Visibility.Collapsed;
            }
        }

        private void ToggleDrawer_Click(object sender, RoutedEventArgs e)
        {
            ChannelDrawer.Visibility = ChannelDrawer.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }
    }
}
