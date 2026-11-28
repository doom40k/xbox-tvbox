using FFmpegInteropX;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TVBoxXbox.Models;
using TVBoxXbox.Services;
using Windows.Foundation.Collections;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.Streaming.Adaptive;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Navigation;

namespace TVBoxXbox.Views
{
    public sealed partial class PlayerPage : Page
    {
        private PlayerNavArgs _args;
        private PlaySourceGroup _group;
        private int _epIndex;
        private MediaPlayer _player;
        private FFmpegMediaSource _ffmpegSource;
        private PlayResponse _lastPlayRes;
        private bool _useFfmpeg;
        private bool _danmakuEnabled;
        private List<DanmakuComment> _comments = new List<DanmakuComment>();
        private int _danmakuCursor;
        private DispatcherTimer _danmakuTimer;
        private readonly Random _rng = new Random();

        public PlayerPage()
        {
            this.InitializeComponent();
            _useFfmpeg = AppSettingsService.UseFFmpegKernel;
            _danmakuEnabled = AppSettingsService.EnableDanmaku;
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _args = e.Parameter as PlayerNavArgs;
            if (_args?.Detail == null) return;

            _group = _args.Detail.PlaySources.Find(g => g.Flag == _args.Flag) ?? _args.Detail.PlaySources[0];
            _epIndex = _args.EpisodeIndex;

            _player = new MediaPlayer();
            _player.MediaEnded += Player_MediaEnded;
            _player.MediaFailed += Player_MediaFailed;
            VideoPlayer.SetMediaPlayer(_player);

            _danmakuTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _danmakuTimer.Tick += DanmakuTimer_Tick;
            _danmakuTimer.Start();

            Window.Current.CoreWindow.Dispatcher.AcceleratorKeyActivated += CoreWindow_AcceleratorKeyActivated;
            UpdateButtons();
            await LoadEpisodeAsync(_epIndex);
        }

        protected override async void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            Window.Current.CoreWindow.Dispatcher.AcceleratorKeyActivated -= CoreWindow_AcceleratorKeyActivated;
            _danmakuTimer?.Stop();
            await SaveHistoryAsync();
            DisposePlayer();
        }

        private void DisposePlayer()
        {
            if (_player != null)
            {
                _player.Pause();
                _player.Source = null;
                _player.Dispose();
                _player = null;
            }
            _ffmpegSource?.Dispose();
            _ffmpegSource = null;
        }

        private async Task LoadEpisodeAsync(int index)
        {
            if (_group == null || index < 0 || index >= _group.Episodes.Count) return;
            _epIndex = index;
            var ep = _group.Episodes[index];
            TitleText.Text = $"{_args.Detail.VodName} · {ep.Name}";
            LoadingRing.IsActive = true;
            _danmakuCursor = 0;
            _comments.Clear();
            DanmakuCanvas.Children.Clear();

            try
            {
                var playRes = await ApiClient.Shared.ResolvePlayAsync(_args.Detail.SiteKey, _group.Flag, ep.Url);
                _lastPlayRes = playRes;
                await StartPlaybackAsync(playRes);

                if (_danmakuEnabled)
                {
                    _ = LoadDanmakuAsync(_args.Detail.VodName, ep.Name, playRes.Danmaku);
                }
            }
            catch (Exception ex)
            {
                TitleText.Text = $"解析失败: {ex.Message}";
            }
            finally
            {
                LoadingRing.IsActive = false;
            }
        }

        private async Task StartPlaybackAsync(PlayResponse playRes)
        {
            if (_player == null || playRes == null) return;
            _ffmpegSource?.Dispose();
            _ffmpegSource = null;

            var streamUrl = string.IsNullOrWhiteSpace(playRes.ProxyUrl) ? playRes.Url : playRes.ProxyUrl;
            if (!Uri.TryCreate(streamUrl, UriKind.Absolute, out var streamUri))
            {
                TitleText.Text = "解析返回空播放地址，请按 B 返回换源";
                return;
            }

            if (_useFfmpeg)
            {
                var cfg = new MediaSourceConfig
                {
                    FFmpegOptions = new PropertySet
                    {
                        { "reconnect", 1 },
                        { "reconnect_streamed", 1 },
                        { "reconnect_delay_max", 2 }
                    }
                };
                _ffmpegSource = await FFmpegMediaSource.CreateFromUriAsync(streamUrl, cfg);
                _player.Source = _ffmpegSource.CreateMediaPlaybackItem();
            }
            else if (streamUrl.IndexOf(".m3u8", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var amsResult = await AdaptiveMediaSource.CreateFromUriAsync(streamUri);
                if (amsResult.Status == AdaptiveMediaSourceCreationStatus.Success && amsResult.MediaSource != null)
                {
                    _player.Source = MediaSource.CreateFromAdaptiveMediaSource(amsResult.MediaSource);
                }
                else
                {
                    _useFfmpeg = true;
                    UpdateButtons();
                    await StartPlaybackAsync(playRes);
                    return;
                }
            }
            else
            {
                _player.Source = MediaSource.CreateFromUri(streamUri);
            }
            _player.Play();
        }

        private async Task LoadDanmakuAsync(string title, string epName, string danmakuUrl)
        {
            try
            {
                var res = await ApiClient.Shared.GetDanmakuAsync(title, epName, danmakuUrl);
                _comments = res?.Comments ?? new List<DanmakuComment>();
                _danmakuCursor = 0;
            }
            catch { }
        }

        private void DanmakuTimer_Tick(object sender, object e)
        {
            if (!_danmakuEnabled || _player == null || _comments.Count == 0) return;
            var posSec = _player.PlaybackSession.Position.TotalSeconds;
            while (_danmakuCursor < _comments.Count && _comments[_danmakuCursor].Time <= posSec)
            {
                var c = _comments[_danmakuCursor++];
                if (posSec - c.Time <= 1.5)
                {
                    SpawnDanmaku(c);
                }
            }
        }

        private void SpawnDanmaku(DanmakuComment comment)
        {
            var width = ActualWidth > 0 ? ActualWidth : 1920;
            var tb = new TextBlock
            {
                Text = comment.Text,
                FontSize = 26,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(ParseHexColor(comment.Color))
            };
            int track = _rng.Next(0, 10);
            Canvas.SetTop(tb, 84 + track * 36);
            Canvas.SetLeft(tb, width);
            DanmakuCanvas.Children.Add(tb);

            tb.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var transform = new CompositeTransform();
            tb.RenderTransform = transform;

            var anim = new DoubleAnimation
            {
                From = 0,
                To = -(width + tb.DesiredSize.Width + 40),
                Duration = new Duration(TimeSpan.FromSeconds(7))
            };
            var sb = new Storyboard();
            sb.Children.Add(anim);
            Storyboard.SetTarget(anim, transform);
            Storyboard.SetTargetProperty(anim, nameof(CompositeTransform.TranslateX));
            sb.Completed += (s, args) => DanmakuCanvas.Children.Remove(tb);
            sb.Begin();
        }

        private static Color ParseHexColor(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex) || hex.Length < 7) return Colors.White;
            try
            {
                byte r = Convert.ToByte(hex.Substring(1, 2), 16);
                byte g = Convert.ToByte(hex.Substring(3, 2), 16);
                byte b = Convert.ToByte(hex.Substring(5, 2), 16);
                return Color.FromArgb(235, r, g, b);
            }
            catch { return Colors.White; }
        }

        private async void Player_MediaEnded(MediaPlayer sender, object args)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () =>
            {
                if (_group != null && _epIndex + 1 < _group.Episodes.Count)
                {
                    await LoadEpisodeAsync(_epIndex + 1);
                }
            });
        }

        private async void Player_MediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () =>
            {
                if (!_useFfmpeg && _lastPlayRes != null)
                {
                    _useFfmpeg = true;
                    UpdateButtons();
                    try
                    {
                        await StartPlaybackAsync(_lastPlayRes);
                    }
                    catch (Exception ex)
                    {
                        TitleText.Text = $"播放失败: {ex.Message}";
                    }
                }
                else
                {
                    TitleText.Text = $"播放失败: {args.ErrorMessage}";
                }
            });
        }

        private async Task SaveHistoryAsync()
        {
            if (_args?.Detail == null || _group == null || _epIndex >= _group.Episodes.Count) return;
            try
            {
                long posMs = _player != null ? (long)_player.PlaybackSession.Position.TotalMilliseconds : 0;
                long durMs = _player != null ? (long)_player.PlaybackSession.NaturalDuration.TotalMilliseconds : 0;
                await ApiClient.Shared.SaveHistoryAsync(new HistoryRecord
                {
                    SiteKey = _args.Detail.SiteKey,
                    SiteName = _args.Detail.SiteName,
                    VodId = _args.Detail.VodId,
                    VodName = _args.Detail.VodName,
                    VodPic = _args.Detail.VodPic,
                    PlayFlag = _group.Flag,
                    EpisodeName = _group.Episodes[_epIndex].Name,
                    EpisodeIndex = _epIndex,
                    PositionMs = posMs,
                    DurationMs = durMs
                });
            }
            catch { }
        }

        private void CoreWindow_AcceleratorKeyActivated(CoreDispatcher sender, AcceleratorKeyEventArgs args)
        {
            if (args.EventType != CoreAcceleratorKeyEventType.KeyDown && args.EventType != CoreAcceleratorKeyEventType.SystemKeyDown)
                return;

            if (args.VirtualKey == VirtualKey.GamepadMenu || args.VirtualKey == VirtualKey.GamepadView)
            {
                TopOsdBar.Visibility = TopOsdBar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                args.Handled = true;
            }
            else if (args.VirtualKey == VirtualKey.GamepadRightShoulder)
            {
                _ = LoadEpisodeAsync(_epIndex + 1);
                args.Handled = true;
            }
            else if (args.VirtualKey == VirtualKey.GamepadLeftShoulder)
            {
                _ = LoadEpisodeAsync(_epIndex - 1);
                args.Handled = true;
            }
        }

        private void UpdateButtons()
        {
            KernelBtn.Content = _useFfmpeg ? "内核: FFmpeg软硬解" : "内核: 原生硬解";
            DanmakuBtn.Content = _danmakuEnabled ? "弹幕: 开" : "弹幕: 关";
        }

        private void BackBtn_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack) Frame.GoBack();
        }

        private async void PrevEp_Click(object sender, RoutedEventArgs e) => await LoadEpisodeAsync(_epIndex - 1);
        private async void NextEp_Click(object sender, RoutedEventArgs e) => await LoadEpisodeAsync(_epIndex + 1);

        private async void SwitchKernel_Click(object sender, RoutedEventArgs e)
        {
            _useFfmpeg = !_useFfmpeg;
            AppSettingsService.UseFFmpegKernel = _useFfmpeg;
            UpdateButtons();
            if (_lastPlayRes != null)
            {
                await StartPlaybackAsync(_lastPlayRes);
            }
            else
            {
                await LoadEpisodeAsync(_epIndex);
            }
        }

        private void ToggleDanmaku_Click(object sender, RoutedEventArgs e)
        {
            _danmakuEnabled = !_danmakuEnabled;
            AppSettingsService.EnableDanmaku = _danmakuEnabled;
            if (!_danmakuEnabled) DanmakuCanvas.Children.Clear();
            UpdateButtons();
        }
    }
}
