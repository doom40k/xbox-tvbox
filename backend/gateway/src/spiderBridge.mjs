import { fetch } from "undici";

const SPIDER_BRIDGE_URL = process.env.SPIDER_BRIDGE_URL || "http://redroid:8989";
const SPIDER_PROXY_BASE = process.env.SPIDER_PROXY_BASE || "http://redroid:9978";

/**
 * Rewrite Android-local TVBox proxy URLs ("proxy://do=..." or "http://127.0.0.1:9978/proxy?...")
 * so the gateway container can reach redroid's RemoteServer over the Docker network.
 */
export function rewriteSpiderProxyUrl(rawUrl) {
  let u = String(rawUrl || "").trim();
  if (!u) return u;
  if (u.startsWith("proxy://")) {
    return `${SPIDER_PROXY_BASE}/proxy?${u.slice("proxy://".length)}`;
  }
  return u
    .replace(/^http:\/\/127\.0\.0\.1:9978/i, SPIDER_PROXY_BASE)
    .replace(/^http:\/\/localhost:9978/i, SPIDER_PROXY_BASE);
}

/**
 * Normalize TVBox playerContent `url` field (supports plain string, video://, proxy://,
 * or JSON array ["原画","https://...","超清","https://..."]).
 */
export function normalizePlayUrlField(rawUrlField) {
  let raw = rawUrlField;
  if (Array.isArray(raw)) {
    const urls = [];
    for (let i = 0; i < raw.length; i++) {
      const val = String(raw[i] ?? "").trim();
      if (val.startsWith("http") || val.startsWith("proxy://") || val.startsWith("video://")) {
        urls.push(rewriteSpiderProxyUrl(val));
      }
    }
    return { url: urls[0] || "", fromArray: true };
  }

  let str = String(raw || "").trim();
  if (str.startsWith("[") && str.endsWith("]")) {
    try {
      const parsed = JSON.parse(str);
      if (Array.isArray(parsed)) {
        return normalizePlayUrlField(parsed);
      }
    } catch {}
  }

  return { url: rewriteSpiderProxyUrl(str), fromArray: false };
}

/**
 * Parse TVBox vod_play_from ("线路1$$$线路2") and vod_play_url ("第1集$url1#第2集$url2$$$...")
 * into structured PlaySourceGroup[] for the Xbox UI.
 */
export function parsePlaySources(vodPlayFrom, vodPlayUrl) {
  if (!vodPlayUrl) return [];
  const flags = (vodPlayFrom || "默认线路").split("$$$");
  const groups = vodPlayUrl.split("$$$");

  return groups
    .map((groupStr, idx) => {
      const flag = (flags[idx] || `线路${idx + 1}`).trim();
      const episodes = groupStr
        .split("#")
        .map((entry) => entry.trim())
        .filter(Boolean)
        .map((entry, epIdx) => {
          const dollarIdx = entry.indexOf("$");
          if (dollarIdx === -1) {
            return { name: `第${epIdx + 1}集`, url: entry };
          }
          return {
            name: entry.slice(0, dollarIdx).trim() || `第${epIdx + 1}集`,
            url: entry.slice(dollarIdx + 1).trim(),
          };
        })
        .filter((ep) => ep.url.length > 0);

      if (episodes.length === 0) return null;
      return { flag, episodes };
    })
    .filter(Boolean);
}

export function normalizeVodItem(raw, site) {
  return {
    vod_id: String(raw.vod_id ?? ""),
    vod_name: String(raw.vod_name ?? ""),
    vod_pic: String(raw.vod_pic ?? ""),
    vod_remarks: raw.vod_remarks ? String(raw.vod_remarks) : undefined,
    vod_year: raw.vod_year ? String(raw.vod_year) : undefined,
    vod_area: raw.vod_area ? String(raw.vod_area) : undefined,
    vod_actor: raw.vod_actor ? String(raw.vod_actor) : undefined,
    vod_director: raw.vod_director ? String(raw.vod_director) : undefined,
    vod_content: raw.vod_content ? String(raw.vod_content) : undefined,
    type_name: raw.type_name ? String(raw.type_name) : undefined,
    siteKey: site?.key,
    siteName: site?.name,
  };
}

export class SpiderBridge {
  async post(path, payload, timeoutMs = 25000) {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), timeoutMs);
    try {
      const res = await fetch(`${SPIDER_BRIDGE_URL}${path}`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(payload),
        signal: controller.signal,
      });
      if (!res.ok) {
        const msg = await res.text().catch(() => "");
        throw new Error(`Spider bridge ${path} failed (${res.status}): ${msg}`);
      }
      return await res.json();
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      throw new Error(
        `无法连接 Android JAR 爬虫容器 (${SPIDER_BRIDGE_URL}): ${message}。请确认 N100 上的 redroid + spider-android 容器已启动。`
      );
    } finally {
      clearTimeout(timer);
    }
  }

  sitePayload(site, mainSpider) {
    return {
      siteKey: site.key,
      api: site.api,
      ext: typeof site.ext === "string" ? site.ext : site.ext ? JSON.stringify(site.ext) : "",
      jar: site.jar || mainSpider || "",
    };
  }

  async home(site, mainSpider) {
    const data = await this.post("/spider/home", this.sitePayload(site, mainSpider));
    return {
      classes: data.class || [],
      filters: data.filters || {},
      list: (data.list || []).map((v) => normalizeVodItem(v, site)),
    };
  }

  async category(site, mainSpider, tid, pg, extend) {
    const data = await this.post("/spider/category", {
      ...this.sitePayload(site, mainSpider),
      tid,
      pg,
      filter: Object.keys(extend).length > 0,
      extend,
    });
    return {
      page: Number(data.page || pg || 1),
      pagecount: Number(data.pagecount || 1),
      total: data.total ? Number(data.total) : undefined,
      list: (data.list || []).map((v) => normalizeVodItem(v, site)),
    };
  }

  async detail(site, mainSpider, vodId) {
    const data = await this.post("/spider/detail", {
      ...this.sitePayload(site, mainSpider),
      ids: [vodId],
    });
    const raw = data.list?.[0];
    if (!raw) return null;
    const base = normalizeVodItem(raw, site);
    return {
      ...base,
      playSources: parsePlaySources(
        raw.vod_play_from ? String(raw.vod_play_from) : undefined,
        raw.vod_play_url ? String(raw.vod_play_url) : undefined
      ),
    };
  }

  async search(site, mainSpider, keyword, quick = false) {
    const data = await this.post("/spider/search", {
      ...this.sitePayload(site, mainSpider),
      key: keyword,
      quick,
    });
    return (data.list || []).map((v) => normalizeVodItem(v, site));
  }

  async play(site, mainSpider, flag, id, vipFlags = []) {
    const data = await this.post("/spider/player", {
      ...this.sitePayload(site, mainSpider),
      flag,
      id,
      vipFlags,
    });

    let headers = {};
    if (typeof data.header === "string" && data.header.trim()) {
      try {
        headers = JSON.parse(data.header);
      } catch {
        headers = {};
      }
    } else if (data.header && typeof data.header === "object") {
      headers = data.header;
    }

    const { url: normalizedUrl, fromArray } = normalizePlayUrlField(data.url);
    let rawUrl = normalizedUrl;
    let parse = data.parse !== undefined && data.parse !== null ? Number(data.parse) : undefined;
    const jx = Number(data.jx || 0);

    if (rawUrl.startsWith("video://")) {
      rawUrl = rawUrl.slice("video://".length);
      parse = 1;
    } else if (fromArray || String(data.url || "").startsWith("proxy://")) {
      parse = 0;
    } else if (parse === undefined) {
      const isDirectVideo = /\.(m3u8|mp4|flv|mkv|ts|mpd)(\?|$)/i.test(rawUrl) || rawUrl.includes("/proxy?");
      parse = isDirectVideo ? 0 : 1;
    }

    return {
      url: rawUrl,
      rawUrl,
      parse,
      jx,
      headers,
      danmaku: data.danmaku ? String(data.danmaku) : undefined,
      format: data.format ? String(data.format) : undefined,
    };
  }
}
