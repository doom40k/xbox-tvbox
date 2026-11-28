import vm from "node:vm";
import * as cheerio from "cheerio";
import { fetch } from "undici";
import { normalizeVodItem, parsePlaySources } from "./spiderBridge.mjs";

export class CmsAndJsEngine {
  constructor() {
    this.scriptCache = new Map();
  }

  async fetchText(url, headers = {}) {
    const res = await fetch(url, {
      headers: {
        "User-Agent": "okhttp/3.15",
        ...headers,
      },
    });
    if (!res.ok) throw new Error(`HTTP ${res.status} fetching ${url}`);
    return await res.text();
  }

  async cmsHome(site) {
    const text = await this.fetchText(`${site.api}?ac=list`);
    const data = JSON.parse(text);
    return {
      classes: (data.class || []).map((c) => ({
        type_id: String(c.type_id),
        type_name: c.type_name,
      })),
      filters: data.filters || {},
      list: (data.list || []).map((v) => normalizeVodItem(v, site)),
    };
  }

  async cmsCategory(site, tid, pg) {
    const sep = site.api.includes("?") ? "&" : "?";
    const text = await this.fetchText(`${site.api}${sep}ac=detail&t=${encodeURIComponent(tid)}&pg=${encodeURIComponent(pg)}`);
    const data = JSON.parse(text);
    return {
      page: Number(data.page || pg || 1),
      pagecount: Number(data.pagecount || 1),
      total: data.total ? Number(data.total) : undefined,
      list: (data.list || []).map((v) => normalizeVodItem(v, site)),
    };
  }

  async cmsDetail(site, vodId) {
    const sep = site.api.includes("?") ? "&" : "?";
    const text = await this.fetchText(`${site.api}${sep}ac=detail&ids=${encodeURIComponent(vodId)}`);
    const data = JSON.parse(text);
    const raw = data.list?.[0];
    if (!raw) return null;
    return {
      ...normalizeVodItem(raw, site),
      playSources: parsePlaySources(
        raw.vod_play_from ? String(raw.vod_play_from) : undefined,
        raw.vod_play_url ? String(raw.vod_play_url) : undefined
      ),
    };
  }

  async cmsSearch(site, keyword) {
    const sep = site.api.includes("?") ? "&" : "?";
    const text = await this.fetchText(`${site.api}${sep}ac=detail&wd=${encodeURIComponent(keyword)}`);
    const data = JSON.parse(text);
    return (data.list || []).map((v) => normalizeVodItem(v, site));
  }

  async jsCall(site, method, args) {
    const extUrl = typeof site.ext === "string" ? site.ext : "";
    const scriptUrl = site.api.includes("drpy") && extUrl.endsWith(".js") ? extUrl : site.api;
    let code = this.scriptCache.get(scriptUrl);
    if (!code) {
      code = await this.fetchText(scriptUrl);
      this.scriptCache.set(scriptUrl, code);
    }

    const sandbox = {
      console,
      URL,
      URLSearchParams,
      Buffer,
      cheerio,
      req: async (url, options = {}) => {
        const res = await fetch(url, {
          method: options.method || "GET",
          headers: { "User-Agent": "okhttp/3.15", ...(options.headers || {}) },
          body: options.data ? String(options.data) : undefined,
        });
        const content = await res.text();
        return { content, headers: Object.fromEntries(res.headers.entries()) };
      },
      module: { exports: {} },
      exports: {},
    };

    const runnable = code
      .replace(/export\s+function\s+__jsEvalReturn\s*\(/g, "function __jsEvalReturn(")
      .replace(/export\s+default\s+/g, "module.exports = ");

    const ctx = vm.createContext(sandbox);
    vm.runInContext(runnable, ctx, { timeout: 5000 });

    const spiderObj = sandbox.__jsEvalReturn ? sandbox.__jsEvalReturn() : sandbox.module.exports;
    if (!spiderObj || typeof spiderObj[method] !== "function") {
      throw new Error(`JS spider ${site.key} does not implement ${method}()`);
    }
    const result = await spiderObj[method](...args);
    return typeof result === "string" ? JSON.parse(result) : result;
  }

  async playDirect(id) {
    const isDirect = /\.(m3u8|mp4|flv|mkv|ts)(\?|$)/i.test(id);
    return {
      url: id,
      rawUrl: id,
      parse: isDirect ? 0 : 1,
      jx: isDirect ? 0 : 1,
      headers: {},
    };
  }
}
