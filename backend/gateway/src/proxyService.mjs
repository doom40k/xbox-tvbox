import crypto from "node:crypto";
import { Readable } from "node:stream";
import sharp from "sharp";
import { fetch } from "undici";

const TOKEN_TTL_MS = 6 * 60 * 60 * 1000;
const IMAGE_CACHE_MAX = 400;
const DEFAULT_IMAGE_UA = "Dalvik/2.1.0 (Linux; U; Android 13; M2102J2SC Build/TKQ1.220829.002)";

/**
 * Parse TVBox inline image/media modifiers (@Headers=, @Cookie=, @User-Agent=, @Referer=)
 * matching MyOkhttpDownLoader.java in TVBoxOS.
 */
export function parseTvBoxUrlModifiers(rawUrl) {
  let raw = String(rawUrl || "").trim();
  if (!raw) return { url: "", headers: {} };

  const headers = {};
  if (raw.includes("@Headers=")) {
    try {
      const hStr = decodeURIComponent(raw.split("@Headers=")[1].split("@")[0]);
      Object.assign(headers, JSON.parse(hStr));
    } catch {}
  }
  if (raw.includes("@Cookie=")) {
    headers.Cookie = raw.split("@Cookie=")[1].split("@")[0];
  }
  if (raw.includes("@User-Agent=")) {
    headers["User-Agent"] = raw.split("@User-Agent=")[1].split("@")[0];
  }
  if (raw.includes("@Referer=")) {
    headers.Referer = raw.split("@Referer=")[1].split("@")[0];
  }

  let cleanUrl = raw.split("@")[0].trim();
  if (cleanUrl.startsWith("//")) cleanUrl = `https:${cleanUrl}`;
  cleanUrl = cleanUrl.replace(/^(https?:)\/([^/])/, "$1//$2");

  return { url: cleanUrl, headers };
}

export function isWebpBuffer(buf) {
  return (
    buf.length >= 12 &&
    buf.subarray(0, 4).toString("ascii") === "RIFF" &&
    buf.subarray(8, 12).toString("ascii") === "WEBP"
  );
}

export class ProxyService {
  constructor() {
    this.tokens = new Map();
    this.imageCache = new Map();
  }

  register(url, headers = {}) {
    this.pruneExpired();
    const key = crypto
      .createHash("sha256")
      .update(`${url}|${JSON.stringify(headers)}`)
      .digest("hex")
      .slice(0, 24);
    this.tokens.set(key, { url, headers, createdAt: Date.now() });
    return key;
  }

  buildImageProxyUrl(rawPic, origin) {
    const trimmed = String(rawPic || "").trim();
    if (!trimmed) return "";
    if (trimmed.includes("/api/proxy/image?")) return trimmed;
    const encoded = Buffer.from(trimmed, "utf8").toString("base64url");
    return `${origin}/api/proxy/image?u=${encoded}`;
  }

  pruneExpired() {
    const now = Date.now();
    for (const [k, v] of this.tokens.entries()) {
      if (now - v.createdAt > TOKEN_TTL_MS) this.tokens.delete(k);
    }
  }

  rewriteM3u8(playlist, baseUrl, headers, selfOrigin) {
    return playlist
      .split(/\r?\n/)
      .map((line) => {
        const trimmed = line.trim();
        if (!trimmed) return line;

        if (trimmed.startsWith("#")) {
          return line.replace(/URI="([^"]+)"/g, (_, uri) => {
            const abs = new URL(uri, baseUrl).toString();
            const tok = this.register(abs, headers);
            return `URI="${selfOrigin}/api/proxy/stream?token=${tok}"`;
          });
        }

        const abs = new URL(trimmed, baseUrl).toString();
        const tok = this.register(abs, headers);
        return `${selfOrigin}/api/proxy/stream?token=${tok}`;
      })
      .join("\n");
  }

  async handleImage(req, reply) {
    const { u, url: plainUrl } = req.query;
    const rawInput = u ? Buffer.from(String(u), "base64url").toString("utf8") : String(plainUrl || "");
    const { url, headers } = parseTvBoxUrlModifiers(rawInput);
    if (!url || (!url.startsWith("http://") && !url.startsWith("https://"))) {
      return reply.code(400).send({ error: "Invalid image url" });
    }

    const cached = this.imageCache.get(rawInput);
    if (cached) {
      return reply
        .header("Content-Type", cached.contentType)
        .header("Cache-Control", "public, max-age=86400")
        .send(cached.body);
    }

    const reqHeaders = {
      "User-Agent": DEFAULT_IMAGE_UA,
      Accept: "image/avif,image/webp,image/apng,image/jpeg,image/png,*/*;q=0.8",
      ...headers,
    };

    try {
      const parsedUrl = new URL(url);
      if (!reqHeaders.Referer) {
        if (parsedUrl.hostname.includes("doubanio.com") || parsedUrl.hostname.includes("douban.com")) {
          reqHeaders.Referer = "https://movie.douban.com/";
        } else {
          reqHeaders.Referer = `${parsedUrl.origin}/`;
        }
      }
    } catch {}

    const upstream = await fetch(url, { headers: reqHeaders, redirect: "follow" });
    if (!upstream.ok) {
      return reply.code(upstream.status).send({ error: `Image upstream returned ${upstream.status}` });
    }

    let body = Buffer.from(await upstream.arrayBuffer());
    let contentType = upstream.headers.get("content-type") || "image/jpeg";

    // Xbox UWP XAML BitmapImage does not natively ship WebP WIC codec; transcode WebP -> JPEG on N100
    if (contentType.includes("webp") || url.toLowerCase().includes(".webp") || isWebpBuffer(body)) {
      body = await sharp(body).jpeg({ quality: 88 }).toBuffer();
      contentType = "image/jpeg";
    }

    if (this.imageCache.size >= IMAGE_CACHE_MAX) {
      const firstKey = this.imageCache.keys().next().value;
      if (firstKey) this.imageCache.delete(firstKey);
    }
    this.imageCache.set(rawInput, { body, contentType });

    return reply
      .header("Content-Type", contentType)
      .header("Cache-Control", "public, max-age=86400")
      .send(body);
  }

  async handleStream(req, reply) {
    const { token, url: directUrl } = req.query;
    const rawTarget = token
      ? this.tokens.get(token)
      : directUrl
        ? { url: directUrl, headers: {}, createdAt: Date.now() }
        : undefined;

    if (!rawTarget || !rawTarget.url) {
      return reply.code(404).send({ error: "Invalid or expired proxy token" });
    }

    const parsedMod = parseTvBoxUrlModifiers(rawTarget.url);
    const target = {
      url: parsedMod.url,
      headers: { ...parsedMod.headers, ...rawTarget.headers },
    };

    const reqHeaders = {
      "User-Agent": "okhttp/3.15",
      ...target.headers,
    };
    if (req.headers.range) {
      reqHeaders.Range = String(req.headers.range);
    }

    const upstream = await fetch(target.url, { headers: reqHeaders, redirect: "follow" });
    if (!upstream.ok && upstream.status !== 206) {
      return reply.code(upstream.status).send({ error: `Upstream returned ${upstream.status}` });
    }

    const contentType = upstream.headers.get("content-type") || "application/octet-stream";
    const isM3u8 =
      contentType.includes("mpegurl") ||
      target.url.toLowerCase().includes(".m3u8");

    if (isM3u8) {
      const text = await upstream.text();
      if (text.trimStart().startsWith("#EXTM3U")) {
        const origin = `${req.protocol}://${req.headers.host}`;
        const rewritten = this.rewriteM3u8(text, target.url, target.headers, origin);
        return reply
          .header("Content-Type", "application/vnd.apple.mpegurl; charset=utf-8")
          .send(rewritten);
      }
      return reply.header("Content-Type", contentType).send(text);
    }

    reply.code(upstream.status);
    for (const h of ["content-type", "content-length", "content-range", "accept-ranges"]) {
      const val = upstream.headers.get(h);
      if (val) reply.header(h, val);
    }

    if (!upstream.body) {
      return reply.send();
    }

    const buf = target.url.match(/\.(png|jpg|jpeg|gif|bmp)(\?|$)/i)
      ? Buffer.from(await upstream.arrayBuffer())
      : null;

    if (buf) {
      const tsSync = buf.indexOf(0x47);
      const cleaned = tsSync > 0 && tsSync < 2048 ? buf.subarray(tsSync) : buf;
      return reply.header("Content-Type", "video/mp2t").send(cleaned);
    }

    return reply.send(Readable.fromWeb(upstream.body));
  }
}
