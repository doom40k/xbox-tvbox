import Fastify from "fastify";
import cors from "@fastify/cors";
import websocket from "@fastify/websocket";
import QRCode from "qrcode";
import { fetch } from "undici";
import { ConfigService } from "./configService.mjs";
import { DanmakuService } from "./danmakuService.mjs";
import { CmsAndJsEngine } from "./drpyEngine.mjs";
import { LiveService } from "./liveService.mjs";
import { ProxyService } from "./proxyService.mjs";
import { renderRemoteControlHtml } from "./remoteHtml.mjs";
import { SpiderBridge } from "./spiderBridge.mjs";
import { StorageService } from "./storageService.mjs";

const PORT = Number(process.env.PORT || 4567);
const SNIFFER_URL = process.env.SNIFFER_URL || "http://sniffer:4568";

const app = Fastify({ logger: true });
await app.register(cors, { origin: true });
await app.register(websocket);

const configService = new ConfigService();
const spiderBridge = new SpiderBridge();
const cmsAndJs = new CmsAndJsEngine();
const liveService = new LiveService();
const danmakuService = new DanmakuService();
const proxyService = new ProxyService();
const storage = new StorageService();

const wsClients = new Set();

function isJarSpider(site) {
  return site.type === 3 && site.api.startsWith("csp_");
}

function isJsSpider(site) {
  return site.type === 3 && !site.api.startsWith("csp_");
}

function requestOrigin(req) {
  return `${req.protocol}://${req.headers.host}`;
}

function rewriteVodPics(items, origin) {
  if (!Array.isArray(items)) return items;
  return items.map((item) =>
    item && item.vod_pic
      ? { ...item, vod_pic: proxyService.buildImageProxyUrl(item.vod_pic, origin) }
      : item
  );
}

async function ensureConfigLoaded(url, refresh = false) {
  const settings = storage.getSettings();
  return configService.loadConfig(url || settings.configUrl, refresh);
}

app.get("/health", async () => ({ ok: true, time: Date.now() }));

app.get("/api/config", async (req) => {
  const { url, refresh } = req.query;
  if (url) storage.setConfigUrl(url);
  const loaded = await ensureConfigLoaded(url, refresh === "1");
  const settings = storage.getSettings();
  const activeSiteKey =
    settings.activeSiteKey && loaded.config.sites.some((s) => s.key === settings.activeSiteKey)
      ? settings.activeSiteKey
      : loaded.config.sites[0]?.key || "";

  return {
    configUrl: loaded.url,
    activeSiteKey,
    notice: loaded.config.notice || "",
    wallpaper: loaded.config.wallpaper || "",
    spider: loaded.config.spider || "",
    sites: loaded.config.sites,
    lives: loaded.config.lives || [],
  };
});

app.post("/api/config", async (req) => {
  if (req.body?.url) storage.setConfigUrl(req.body.url);
  if (req.body?.activeSiteKey) storage.setActiveSiteKey(req.body.activeSiteKey);
  const loaded = await ensureConfigLoaded(req.body?.url, Boolean(req.body?.url));
  return {
    configUrl: loaded.url,
    activeSiteKey: storage.getSettings().activeSiteKey || loaded.config.sites[0]?.key || "",
    sites: loaded.config.sites,
    lives: loaded.config.lives || [],
  };
});

app.get("/api/home", async (req) => {
  const { config } = await ensureConfigLoaded();
  const siteKey = req.query.siteKey || storage.getSettings().activeSiteKey || config.sites[0]?.key;
  const site = config.sites.find((s) => s.key === siteKey) || config.sites[0];
  if (!site) throw new Error("No sites available in config");
  storage.setActiveSiteKey(site.key);
  const origin = requestOrigin(req);

  if (isJarSpider(site)) {
    const home = await spiderBridge.home(site, config.spider);
    return { site, ...home, list: rewriteVodPics(home.list, origin) };
  }
  if (isJsSpider(site)) {
    const res = await cmsAndJs.jsCall(site, "home", [true]);
    return {
      site,
      classes: res.class || [],
      filters: res.filters || {},
      list: rewriteVodPics(res.list || [], origin),
    };
  }
  const cms = await cmsAndJs.cmsHome(site);
  return { site, ...cms, list: rewriteVodPics(cms.list, origin) };
});

app.get("/api/category", async (req) => {
  const { config } = await ensureConfigLoaded();
  const site = config.sites.find((s) => s.key === req.query.siteKey);
  if (!site) throw new Error(`Unknown siteKey: ${req.query.siteKey}`);
  const pg = req.query.pg || "1";
  const extend = req.query.ext ? JSON.parse(req.query.ext) : {};
  const origin = requestOrigin(req);

  let result;
  if (isJarSpider(site)) {
    result = await spiderBridge.category(site, config.spider, req.query.tid, pg, extend);
  } else if (isJsSpider(site)) {
    result = await cmsAndJs.jsCall(site, "category", [req.query.tid, pg, Object.keys(extend).length > 0, extend]);
  } else {
    result = await cmsAndJs.cmsCategory(site, req.query.tid, pg);
  }
  return { ...result, list: rewriteVodPics(result.list || [], origin) };
});

app.get("/api/detail", async (req) => {
  const { config } = await ensureConfigLoaded();
  const site = config.sites.find((s) => s.key === req.query.siteKey);
  if (!site) throw new Error(`Unknown siteKey: ${req.query.siteKey}`);
  const origin = requestOrigin(req);

  let detail;
  if (isJarSpider(site)) {
    detail = await spiderBridge.detail(site, config.spider, req.query.id);
  } else if (isJsSpider(site)) {
    detail = await cmsAndJs.jsCall(site, "detail", [req.query.id]);
  } else {
    detail = await cmsAndJs.cmsDetail(site, req.query.id);
  }
  if (!detail) return null;
  return detail.vod_pic ? { ...detail, vod_pic: proxyService.buildImageProxyUrl(detail.vod_pic, origin) } : detail;
});

app.get("/api/search", async (req) => {
  const { config } = await ensureConfigLoaded();
  const keyword = (req.query.key || "").trim();
  if (!keyword) return { items: [] };
  const origin = requestOrigin(req);

  const targets = req.query.siteKey
    ? config.sites.filter((s) => s.key === req.query.siteKey)
    : config.sites.filter((s) => s.searchable === 1 && !s.api.includes("MyDrive")).slice(0, 18);

  const searchTimeoutMs = Number(process.env.SEARCH_TIMEOUT_MS || 20000);
  // Cap concurrency so we don't stampede the redroid Android VM on low-power hosts.
  const maxConcurrency = Math.min(Number(process.env.SEARCH_CONCURRENCY || 6), targets.length);

  const withTimeout = (promise, ms) =>
    Promise.race([promise, new Promise((_, rej) => setTimeout(() => rej(new Error(`search timeout after ${ms}ms`)), ms))]);

  const items = [];
  const errors = [];
  let cursor = 0;
  const runOne = async (site) => {
    try {
      const value = await withTimeout((async () => {
        if (isJarSpider(site)) return spiderBridge.search(site, config.spider, keyword, true);
        if (isJsSpider(site)) {
          const res = await cmsAndJs.jsCall(site, "search", [keyword, true]);
          return res.list || [];
        }
        return cmsAndJs.cmsSearch(site, keyword);
      })(), searchTimeoutMs);
      items.push(...value);
    } catch (err) {
      const message = err instanceof Error ? err.message : String(err);
      req.log.error({ site: site.key, error: message }, "search failed");
      errors.push({ site: site.key, siteName: site.name, error: message });
    }
  };

  await Promise.all(
    Array.from({ length: maxConcurrency }, async () => {
      while (cursor < targets.length) {
        const site = targets[cursor++];
        await runOne(site);
      }
    })
  );

  return { items: rewriteVodPics(items, origin), errors };
});

app.post("/api/play", async (req) => {
  const { config } = await ensureConfigLoaded();
  const site = config.sites.find((s) => s.key === req.body.siteKey);
  if (!site) throw new Error(`Unknown siteKey: ${req.body.siteKey}`);

  let playInfo = isJarSpider(site)
    ? await spiderBridge.play(site, config.spider, req.body.flag, req.body.id)
    : await cmsAndJs.playDirect(req.body.id);

  if (playInfo.parse === 1 && playInfo.rawUrl) {
    try {
      const sniffRes = await fetch(`${SNIFFER_URL}/sniff`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ url: playInfo.rawUrl, headers: playInfo.headers }),
      });
      if (sniffRes.ok) {
        const sniffed = await sniffRes.json();
        if (sniffed.url) {
          playInfo = {
            ...playInfo,
            url: sniffed.url,
            rawUrl: sniffed.url,
            parse: 0,
            headers: { ...playInfo.headers, ...(sniffed.headers || {}) },
          };
        }
      }
    } catch {
      // Fallback to returning rawUrl if sniffer container is unavailable
    }
  }

  if (!playInfo.url) {
    throw new Error("未获取到可播放地址，请尝试切换播放线路或全网换源");
  }

  const origin = requestOrigin(req);
  const token = proxyService.register(playInfo.url, playInfo.headers);
  const extHint = playInfo.url.toLowerCase().includes(".m3u8") ? "&ext=.m3u8" : "";
  return {
    ...playInfo,
    proxyUrl: `${origin}/api/proxy/stream?token=${token}${extHint}`,
  };
});

app.get("/api/proxy/stream", async (req, reply) => {
  return proxyService.handleStream(req, reply);
});

app.get("/api/proxy/image", async (req, reply) => {
  return proxyService.handleImage(req, reply);
});

app.get("/api/live/channels", async (req) => {
  const { config } = await ensureConfigLoaded();
  const lives = config.lives || [];
  const idx = Number(req.query.index || 0);
  const source = lives[idx] || lives[0];
  if (!source) return { sources: [], activeIndex: 0, groups: [] };
  const groups = await liveService.fetchChannels(source);
  const origin = `${req.protocol}://${req.headers.host}`;
  const headers = source.ua ? { "User-Agent": source.ua } : {};

  return {
    sources: lives.map((l, i) => ({ index: i, name: l.name, epg: l.epg || "" })),
    activeIndex: idx,
    groups: groups.map((g) => ({
      name: g.name,
      channels: g.channels.map((ch) => ({
        ...ch,
        proxyUrls: ch.urls.map((u) => {
          const hint = u.toLowerCase().includes(".m3u8") ? "&ext=.m3u8" : "";
          return `${origin}/api/proxy/stream?token=${proxyService.register(u, headers)}${hint}`;
        }),
      })),
    })),
  };
});

app.get("/api/live/epg", async (req) => {
  const { config } = await ensureConfigLoaded();
  const source = (config.lives || [])[Number(req.query.index || 0)];
  if (!source?.epg) return { programs: [] };
  return { programs: await liveService.fetchEpg(source.epg, req.query.name, req.query.date) };
});

app.get("/api/danmaku", async (req) => {
  if (req.query.url) {
    return { comments: await danmakuService.fetchByUrl(req.query.url) };
  }
  return { comments: await danmakuService.searchComments(req.query.title || "", req.query.episode) };
});

app.get("/api/user/history", async () => ({ items: storage.getHistory() }));
app.post("/api/user/history", async (req) => ({
  items: storage.upsertHistory(req.body),
}));
app.delete("/api/user/history", async (req) => {
  storage.removeHistory(req.query.siteKey, req.query.vodId);
  return { items: storage.getHistory() };
});

app.get("/api/user/favorites", async () => ({ items: storage.getFavorites() }));
app.post("/api/user/favorites", async (req) => storage.toggleFavorite(req.body));

app.get("/remote", async (_, reply) => reply.type("text/html; charset=utf-8").send(renderRemoteControlHtml()));

app.get("/api/qr", async (req, reply) => {
  const origin = `${req.protocol}://${req.headers.host}`;
  const text = req.query.text || `${origin}/remote`;
  const png = await QRCode.toBuffer(text, { width: 320, margin: 2 });
  return reply.type("image/png").send(png);
});

app.get("/ws/remote", { websocket: true }, (socket) => {
  wsClients.add(socket);
  socket.on("message", (raw) => {
    const text = raw.toString("utf8");
    for (const client of wsClients) {
      if (client !== socket) {
        try {
          client.send(text);
        } catch {
          wsClients.delete(client);
        }
      }
    }
  });
  socket.on("close", () => wsClients.delete(socket));
});

app.listen({ port: PORT, host: "0.0.0.0" }).catch((err) => {
  app.log.error(err);
  process.exit(1);
});
