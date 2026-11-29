import crypto from "node:crypto";
import { fetch } from "undici";

const DEFAULT_UA = "okhttp/3.15";
export const DEFAULT_CONFIG_URL = "https://gitlab.com/gao777520/tvbox-config/raw/main/tvbox.json";

/**
 * Rewrite flaky jar hosts to stable mirrors so the redroid spider bridge can
 * download complete jars (the public CDN truncates large transfers).
 * Format: comma-separated "oldPrefix|newPrefix" pairs, e.g.
 *   JAR_URL_REWRITE=https://tvbox-public.gaoops.top/jar/=https://gitlab.com/gao777520/tvbox-config/raw/main/jar/
 */
const jarRewriteRules = (process.env.JAR_URL_REWRITE || "")
  .split(",")
  .map((pair) => pair.split("|"))
  .filter((pair) => pair.length === 2 && pair[0] && pair[1]);

export function rewriteJarUrl(url) {
  if (!url) return url;
  for (const [from, to] of jarRewriteRules) {
    if (url.startsWith(from)) return to + url.slice(from.length);
  }
  return url;
}

/**
 * Strip JS-style // and /* *\/ comments outside of string literals.
 */
export function stripJsonComments(input) {
  let out = "";
  let inString = false;
  let escaped = false;
  let inSingleComment = false;
  let inMultiComment = false;

  for (let i = 0; i < input.length; i++) {
    const ch = input[i];
    const next = input[i + 1];

    if (inSingleComment) {
      if (ch === "\n") {
        inSingleComment = false;
        out += ch;
      }
      continue;
    }

    if (inMultiComment) {
      if (ch === "*" && next === "/") {
        inMultiComment = false;
        i++;
      }
      continue;
    }

    if (inString) {
      out += ch;
      if (escaped) {
        escaped = false;
      } else if (ch === "\\") {
        escaped = true;
      } else if (ch === '"') {
        inString = false;
      }
      continue;
    }

    if (ch === '"') {
      inString = true;
      out += ch;
    } else if (ch === "/" && next === "/") {
      inSingleComment = true;
      i++;
    } else if (ch === "/" && next === "*") {
      inMultiComment = true;
      i++;
    } else {
      out += ch;
    }
  }
  return out.trim();
}

/**
 * Decrypt TVBox encrypted payloads matching ApiConfig.FindResult in TVBoxOS:
 * 1. Plain JSON / JSON with comments
 * 2. "<8chars>**<base64>"
 * 3. Hex-encoded "2423...2324" AES-128-CBC envelope
 */
export function decodeTvBoxConfigText(raw) {
  let content = raw.trim();
  const cleaned = stripJsonComments(content);
  if (cleaned.startsWith("{") || cleaned.startsWith("[")) {
    return cleaned;
  }

  const markerMatch = content.match(/[A-Za-z0-9]{8}\*\*/);
  if (markerMatch && markerMatch.index !== undefined) {
    const b64 = content.slice(markerMatch.index + markerMatch[0].length);
    content = Buffer.from(b64, "base64").toString("utf8").trim();
  }

  if (content.startsWith("2423")) {
    const compact = content.replace(/\s+/g, "");
    const sepIdx = compact.indexOf("2324");
    if (sepIdx > 0 && compact.length > sepIdx + 30) {
      const cipherHex = compact.slice(sepIdx + 4, compact.length - 26);
      const decodedHeader = Buffer.from(compact, "hex").toString("utf8").toLowerCase();
      const keyStart = decodedHeader.indexOf("$#") + 2;
      const keyEnd = decodedHeader.indexOf("#$");
      const keyRaw = decodedHeader.slice(keyStart, keyEnd).padEnd(16, "0").slice(0, 16);
      const ivRaw = decodedHeader.slice(-13).padEnd(16, "0").slice(0, 16);
      const decipher = crypto.createDecipheriv(
        "aes-128-cbc",
        Buffer.from(keyRaw, "utf8"),
        Buffer.from(ivRaw, "utf8")
      );
      const decrypted = Buffer.concat([
        decipher.update(Buffer.from(cipherHex, "hex")),
        decipher.final(),
      ]).toString("utf8");
      return stripJsonComments(decrypted);
    }
  }

  return stripJsonComments(content);
}

/**
 * Resolve relative TVBox paths ("./jar/spider.jar", "./FTY/drpy2.min.js") against the config base URL.
 * Preserves ";md5;..." suffix if present.
 */
export function resolveRelativeUrl(baseUrl, target) {
  if (!target) return target;
  const trimmed = String(target).trim();
  if (!trimmed) return trimmed;

  const [rawPath, md5Suffix] = trimmed.split(";md5;");
  if (
    rawPath.startsWith("http://") ||
    rawPath.startsWith("https://") ||
    rawPath.startsWith("clan://") ||
    rawPath.startsWith("assets://") ||
    rawPath.startsWith("csp_")
  ) {
    return trimmed;
  }

  if (rawPath.startsWith("./") || rawPath.startsWith("../") || rawPath.startsWith("/")) {
    try {
      const resolved = new URL(rawPath, baseUrl).toString();
      return md5Suffix ? `${resolved};md5;${md5Suffix}` : resolved;
    } catch {
      return trimmed;
    }
  }

  return trimmed;
}

export class ConfigService {
  constructor() {
    this.cachedConfig = null;
    this.cachedUrl = DEFAULT_CONFIG_URL;
    this.lastLoadedAt = 0;
  }

  async loadConfig(url, forceRefresh = false) {
    const targetUrl = (url || this.cachedUrl || DEFAULT_CONFIG_URL).trim();
    const cacheValid =
      !forceRefresh &&
      this.cachedConfig &&
      this.cachedUrl === targetUrl &&
      Date.now() - this.lastLoadedAt < 5 * 60 * 1000;

    if (cacheValid && this.cachedConfig) {
      return { url: targetUrl, config: this.cachedConfig };
    }

    const res = await fetch(targetUrl, {
      headers: { "User-Agent": DEFAULT_UA },
    });
    if (!res.ok) {
      throw new Error(`Failed to fetch TVBox config (${res.status}) from ${targetUrl}`);
    }

    const rawText = await res.text();
    const jsonText = decodeTvBoxConfigText(rawText);
    const parsed = JSON.parse(jsonText);

    const normalized = {
      ...parsed,
      spider: rewriteJarUrl(resolveRelativeUrl(targetUrl, parsed.spider)),
      wallpaper: resolveRelativeUrl(targetUrl, parsed.wallpaper),
      logo: resolveRelativeUrl(targetUrl, parsed.logo),
      sites: (parsed.sites || []).map((site) => normalizeSite(targetUrl, site)),
      lives: (parsed.lives || []).map((live) => ({
        ...live,
        url: resolveRelativeUrl(targetUrl, live.url) || live.url,
      })),
    };

    this.cachedConfig = normalized;
    this.cachedUrl = targetUrl;
    this.lastLoadedAt = Date.now();
    return { url: targetUrl, config: normalized };
  }

  getCachedConfig() {
    if (!this.cachedConfig) return null;
    return { url: this.cachedUrl, config: this.cachedConfig };
  }

  getSite(siteKey) {
    return this.cachedConfig?.sites.find((s) => s.key === siteKey);
  }
}

function normalizeSite(baseUrl, site) {
  const api = resolveRelativeUrl(baseUrl, site.api) || site.api;
  const jar = rewriteJarUrl(resolveRelativeUrl(baseUrl, site.jar));
  let ext = site.ext;
  if (typeof ext === "string" && (ext.startsWith("./") || ext.startsWith("../") || ext.startsWith("/"))) {
    ext = resolveRelativeUrl(baseUrl, ext);
  } else if (ext && typeof ext === "object" && !Array.isArray(ext)) {
    const cloned = { ...ext };
    for (const [k, v] of Object.entries(cloned)) {
      if (typeof v === "string" && (v.startsWith("./") || v.startsWith("../") || v.startsWith("/"))) {
        cloned[k] = resolveRelativeUrl(baseUrl, v);
      }
    }
    ext = cloned;
  }
  return { ...site, api, jar, ext };
}
