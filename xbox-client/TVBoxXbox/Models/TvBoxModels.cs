using Newtonsoft.Json;
using System.Collections.Generic;

namespace TVBoxXbox.Models
{
    public class SiteBean
    {
        [JsonProperty("key")] public string Key { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("type")] public int Type { get; set; }
        [JsonProperty("api")] public string Api { get; set; }
        [JsonProperty("searchable")] public int Searchable { get; set; }
        [JsonProperty("filterable")] public int Filterable { get; set; }
    }

    public class LiveSourceInfo
    {
        [JsonProperty("index")] public int Index { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("epg")] public string Epg { get; set; }
    }

    public class ConfigResponse
    {
        [JsonProperty("configUrl")] public string ConfigUrl { get; set; }
        [JsonProperty("activeSiteKey")] public string ActiveSiteKey { get; set; }
        [JsonProperty("notice")] public string Notice { get; set; }
        [JsonProperty("wallpaper")] public string Wallpaper { get; set; }
        [JsonProperty("sites")] public List<SiteBean> Sites { get; set; } = new List<SiteBean>();
        [JsonProperty("lives")] public List<LiveSourceInfo> Lives { get; set; } = new List<LiveSourceInfo>();
    }

    public class CategoryClass
    {
        [JsonProperty("type_id")] public string TypeId { get; set; }
        [JsonProperty("type_name")] public string TypeName { get; set; }
    }

    public class FilterOption
    {
        [JsonProperty("n")] public string Name { get; set; }
        [JsonProperty("v")] public string Value { get; set; }
    }

    public class FilterGroup
    {
        [JsonProperty("key")] public string Key { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("value")] public List<FilterOption> Options { get; set; } = new List<FilterOption>();
    }

    public class VodItem
    {
        [JsonProperty("vod_id")] public string VodId { get; set; }
        [JsonProperty("vod_name")] public string VodName { get; set; }
        [JsonProperty("vod_pic")] public string VodPic { get; set; }
        [JsonProperty("vod_remarks")] public string VodRemarks { get; set; }
        [JsonProperty("vod_year")] public string VodYear { get; set; }
        [JsonProperty("vod_area")] public string VodArea { get; set; }
        [JsonProperty("vod_actor")] public string VodActor { get; set; }
        [JsonProperty("vod_director")] public string VodDirector { get; set; }
        [JsonProperty("vod_content")] public string VodContent { get; set; }
        [JsonProperty("type_name")] public string TypeName { get; set; }
        [JsonProperty("siteKey")] public string SiteKey { get; set; }
        [JsonProperty("siteName")] public string SiteName { get; set; }
    }

    public class HomeResponse
    {
        [JsonProperty("site")] public SiteBean Site { get; set; }
        [JsonProperty("classes")] public List<CategoryClass> Classes { get; set; } = new List<CategoryClass>();
        [JsonProperty("filters")] public Dictionary<string, List<FilterGroup>> Filters { get; set; } = new Dictionary<string, List<FilterGroup>>();
        [JsonProperty("list")] public List<VodItem> List { get; set; } = new List<VodItem>();
    }

    public class CategoryResponse
    {
        [JsonProperty("page")] public int Page { get; set; }
        [JsonProperty("pagecount")] public int PageCount { get; set; }
        [JsonProperty("list")] public List<VodItem> List { get; set; } = new List<VodItem>();
    }

    public class EpisodeItem
    {
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("url")] public string Url { get; set; }
    }

    public class PlaySourceGroup
    {
        [JsonProperty("flag")] public string Flag { get; set; }
        [JsonProperty("episodes")] public List<EpisodeItem> Episodes { get; set; } = new List<EpisodeItem>();
    }

    public class VodDetail : VodItem
    {
        [JsonProperty("playSources")] public List<PlaySourceGroup> PlaySources { get; set; } = new List<PlaySourceGroup>();
    }

    public class SearchResponse
    {
        [JsonProperty("items")] public List<VodItem> Items { get; set; } = new List<VodItem>();
    }

    public class PlayResponse
    {
        [JsonProperty("url")] public string Url { get; set; }
        [JsonProperty("rawUrl")] public string RawUrl { get; set; }
        [JsonProperty("proxyUrl")] public string ProxyUrl { get; set; }
        [JsonProperty("headers")] public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
        [JsonProperty("danmaku")] public string Danmaku { get; set; }
    }

    public class LiveChannel
    {
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("urls")] public List<string> Urls { get; set; } = new List<string>();
        [JsonProperty("proxyUrls")] public List<string> ProxyUrls { get; set; } = new List<string>();
        [JsonProperty("logo")] public string Logo { get; set; }
        [JsonProperty("epgName")] public string EpgName { get; set; }
    }

    public class LiveGroup
    {
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("channels")] public List<LiveChannel> Channels { get; set; } = new List<LiveChannel>();
    }

    public class LiveChannelsResponse
    {
        [JsonProperty("sources")] public List<LiveSourceInfo> Sources { get; set; } = new List<LiveSourceInfo>();
        [JsonProperty("activeIndex")] public int ActiveIndex { get; set; }
        [JsonProperty("groups")] public List<LiveGroup> Groups { get; set; } = new List<LiveGroup>();
    }

    public class EpgProgram
    {
        [JsonProperty("start")] public string Start { get; set; }
        [JsonProperty("end")] public string End { get; set; }
        [JsonProperty("title")] public string Title { get; set; }
    }

    public class EpgResponse
    {
        [JsonProperty("programs")] public List<EpgProgram> Programs { get; set; } = new List<EpgProgram>();
    }

    public class DanmakuComment
    {
        [JsonProperty("time")] public double Time { get; set; }
        [JsonProperty("mode")] public int Mode { get; set; }
        [JsonProperty("color")] public string Color { get; set; }
        [JsonProperty("text")] public string Text { get; set; }
    }

    public class DanmakuResponse
    {
        [JsonProperty("comments")] public List<DanmakuComment> Comments { get; set; } = new List<DanmakuComment>();
    }

    public class HistoryRecord
    {
        [JsonProperty("siteKey")] public string SiteKey { get; set; }
        [JsonProperty("siteName")] public string SiteName { get; set; }
        [JsonProperty("vodId")] public string VodId { get; set; }
        [JsonProperty("vodName")] public string VodName { get; set; }
        [JsonProperty("vodPic")] public string VodPic { get; set; }
        [JsonProperty("playFlag")] public string PlayFlag { get; set; }
        [JsonProperty("episodeName")] public string EpisodeName { get; set; }
        [JsonProperty("episodeIndex")] public int EpisodeIndex { get; set; }
        [JsonProperty("positionMs")] public long PositionMs { get; set; }
        [JsonProperty("durationMs")] public long DurationMs { get; set; }
        [JsonProperty("updatedAt")] public long UpdatedAt { get; set; }
    }

    public class FavoriteRecord
    {
        [JsonProperty("siteKey")] public string SiteKey { get; set; }
        [JsonProperty("siteName")] public string SiteName { get; set; }
        [JsonProperty("vodId")] public string VodId { get; set; }
        [JsonProperty("vodName")] public string VodName { get; set; }
        [JsonProperty("vodPic")] public string VodPic { get; set; }
        [JsonProperty("vodRemarks")] public string VodRemarks { get; set; }
        [JsonProperty("addedAt")] public long AddedAt { get; set; }
    }

    public class RemoteCommandMessage
    {
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("value")] public string Value { get; set; }
    }

    public class PlayerNavArgs
    {
        public VodDetail Detail { get; set; }
        public string Flag { get; set; }
        public int EpisodeIndex { get; set; }
        public long ResumePositionMs { get; set; }
    }

    public class CategoryNavArgs
    {
        public SiteBean Site { get; set; }
        public CategoryClass Category { get; set; }
        public List<FilterGroup> Filters { get; set; }
    }
}
