import crypto from "node:crypto";
import { Readable } from "node:stream";
import { fetch } from "undici";

const TOKEN_TTL_MS = 6 * 60 * 60 * 1000;

export class ProxyService {
  constructor() {
    this.tokens = new Map();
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

  async handleStream(req, reply) {
    const { token, url: directUrl } = req.query;
    const target = token
      ? this.tokens.get(token)
      : directUrl
        ? { url: directUrl, headers: {}, createdAt: Date.now() }
        : undefined;

    if (!target) {
      return reply.code(404).send({ error: "Invalid or expired proxy token" });
    }

    const reqHeaders = {
      "User-Agent": "okhttp/3.15",
      ...target.headers,
    };
    if (req.headers.range) {
      reqHeaders.Range = String(req.headers.range);
    }

    const upstream = await fetch(target.url, { headers: reqHeaders });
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
