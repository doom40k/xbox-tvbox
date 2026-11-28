using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using TVBoxXbox.Models;

namespace TVBoxXbox.Services
{
    public class ApiClient
    {
        public static ApiClient Shared { get; } = new ApiClient();
        private readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };

        private string BaseUrl => AppSettingsService.GatewayUrl;

        private async Task<T> GetAsync<T>(string path)
        {
            var json = await _http.GetStringAsync($"{BaseUrl}{path}");
            return JsonConvert.DeserializeObject<T>(json);
        }

        private async Task<T> PostAsync<T>(string path, object body)
        {
            var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            var res = await _http.PostAsync($"{BaseUrl}{path}", content);
            res.EnsureSuccessStatusCode();
            var json = await res.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<T>(json);
        }

        public Task<ConfigResponse> GetConfigAsync(string url = null, bool refresh = false)
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(url)) query.Add($"url={Uri.EscapeDataString(url)}");
            if (refresh) query.Add("refresh=1");
            var qs = query.Count > 0 ? "?" + string.Join("&", query) : "";
            return GetAsync<ConfigResponse>($"/api/config{qs}");
        }

        public Task<ConfigResponse> UpdateConfigAsync(string url = null, string activeSiteKey = null)
            => PostAsync<ConfigResponse>("/api/config", new { url, activeSiteKey });

        public Task<HomeResponse> GetHomeAsync(string siteKey = null)
        {
            var qs = string.IsNullOrWhiteSpace(siteKey) ? "" : $"?siteKey={Uri.EscapeDataString(siteKey)}";
            return GetAsync<HomeResponse>($"/api/home{qs}");
        }

        public Task<CategoryResponse> GetCategoryAsync(string siteKey, string tid, int page, Dictionary<string, string> extend = null)
        {
            var ext = extend != null && extend.Count > 0 ? $"&ext={Uri.EscapeDataString(JsonConvert.SerializeObject(extend))}" : "";
            return GetAsync<CategoryResponse>($"/api/category?siteKey={Uri.EscapeDataString(siteKey)}&tid={Uri.EscapeDataString(tid)}&pg={page}{ext}");
        }

        public Task<VodDetail> GetDetailAsync(string siteKey, string vodId)
            => GetAsync<VodDetail>($"/api/detail?siteKey={Uri.EscapeDataString(siteKey)}&id={Uri.EscapeDataString(vodId)}");

        public Task<SearchResponse> SearchAsync(string keyword, string siteKey = null)
        {
            var sk = string.IsNullOrWhiteSpace(siteKey) ? "" : $"&siteKey={Uri.EscapeDataString(siteKey)}";
            return GetAsync<SearchResponse>($"/api/search?key={Uri.EscapeDataString(keyword)}{sk}");
        }

        public Task<PlayResponse> ResolvePlayAsync(string siteKey, string flag, string id)
            => PostAsync<PlayResponse>("/api/play", new { siteKey, flag, id });

        public Task<LiveChannelsResponse> GetLiveChannelsAsync(int index = 0)
            => GetAsync<LiveChannelsResponse>($"/api/live/channels?index={index}");

        public Task<EpgResponse> GetLiveEpgAsync(int index, string channelName)
            => GetAsync<EpgResponse>($"/api/live/epg?index={index}&name={Uri.EscapeDataString(channelName)}");

        public Task<DanmakuResponse> GetDanmakuAsync(string title, string episode, string url = null)
        {
            if (!string.IsNullOrWhiteSpace(url))
                return GetAsync<DanmakuResponse>($"/api/danmaku?url={Uri.EscapeDataString(url)}");
            return GetAsync<DanmakuResponse>($"/api/danmaku?title={Uri.EscapeDataString(title ?? "")}&episode={Uri.EscapeDataString(episode ?? "")}");
        }

        public Task<HistoryListWrapper> GetHistoryAsync()
            => GetAsync<HistoryListWrapper>("/api/user/history");

        public Task<HistoryListWrapper> SaveHistoryAsync(HistoryRecord record)
            => PostAsync<HistoryListWrapper>("/api/user/history", record);

        public Task<FavoriteListWrapper> GetFavoritesAsync()
            => GetAsync<FavoriteListWrapper>("/api/user/favorites");

        public Task<ToggleFavoriteResponse> ToggleFavoriteAsync(FavoriteRecord record)
            => PostAsync<ToggleFavoriteResponse>("/api/user/favorites", record);

        public string GetRemoteQrImageUrl() => $"{BaseUrl}/api/qr?text={Uri.EscapeDataString($"{BaseUrl}/remote")}";

        public Uri GetWebSocketRemoteUri()
        {
            var wsBase = BaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? "wss://" + BaseUrl.Substring(8)
                : "ws://" + BaseUrl.Substring(7);
            return new Uri($"{wsBase}/ws/remote");
        }
    }

    public class HistoryListWrapper
    {
        [JsonProperty("items")] public List<HistoryRecord> Items { get; set; } = new List<HistoryRecord>();
    }

    public class FavoriteListWrapper
    {
        [JsonProperty("items")] public List<FavoriteRecord> Items { get; set; } = new List<FavoriteRecord>();
    }

    public class ToggleFavoriteResponse
    {
        [JsonProperty("favorited")] public bool Favorited { get; set; }
        [JsonProperty("favorites")] public List<FavoriteRecord> Favorites { get; set; } = new List<FavoriteRecord>();
    }
}
