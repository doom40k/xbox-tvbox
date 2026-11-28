using Windows.Storage;

namespace TVBoxXbox.Services
{
    public static class AppSettingsService
    {
        private const string KeyGatewayUrl = "GatewayUrl";
        private const string KeyUseFFmpeg = "UseFFmpeg";
        private const string KeyEnableDanmaku = "EnableDanmaku";

        public static string GatewayUrl
        {
            get
            {
                var values = ApplicationData.Current.LocalSettings.Values;
                if (values.TryGetValue(KeyGatewayUrl, out var raw) && raw is string s && !string.IsNullOrWhiteSpace(s))
                {
                    return s.TrimEnd('/');
                }
                return "http://192.168.1.100:4567";
            }
            set => ApplicationData.Current.LocalSettings.Values[KeyGatewayUrl] = (value ?? "").Trim().TrimEnd('/');
        }

        public static bool UseFFmpegKernel
        {
            get
            {
                var values = ApplicationData.Current.LocalSettings.Values;
                return values.TryGetValue(KeyUseFFmpeg, out var raw) && raw is bool b && b;
            }
            set => ApplicationData.Current.LocalSettings.Values[KeyUseFFmpeg] = value;
        }

        public static bool EnableDanmaku
        {
            get
            {
                var values = ApplicationData.Current.LocalSettings.Values;
                return !values.TryGetValue(KeyEnableDanmaku, out var raw) || !(raw is bool b) || b;
            }
            set => ApplicationData.Current.LocalSettings.Values[KeyEnableDanmaku] = value;
        }
    }
}
