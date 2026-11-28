import { fetch } from "undici";

export function parseLivePlaylist(content) {
  const lines = content
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter(Boolean);

  if (lines.some((l) => l.startsWith("#EXTINF"))) {
    return parseM3u(lines);
  }
  return parseTxt(lines);
}

function parseM3u(lines) {
  const groupMap = new Map();
  let currentName = "未知频道";
  let currentGroup = "默认分组";
  let currentLogo;
  let currentTvgName;

  for (const line of lines) {
    if (line.startsWith("#EXTM3U")) continue;
    if (line.startsWith("#EXTINF")) {
      const commaIdx = line.lastIndexOf(",");
      currentName = commaIdx >= 0 ? line.slice(commaIdx + 1).trim() : "未命名";
      currentGroup = extractAttr(line, "group-title") || "默认分组";
      currentLogo = extractAttr(line, "tvg-logo");
      currentTvgName = extractAttr(line, "tvg-name") || currentName;
      continue;
    }
    if (line.startsWith("#")) continue;

    if (!groupMap.has(currentGroup)) groupMap.set(currentGroup, new Map());
    const channelMap = groupMap.get(currentGroup);
    const existing = channelMap.get(currentName);
    if (existing) {
      if (!existing.urls.includes(line)) existing.urls.push(line);
    } else {
      channelMap.set(currentName, {
        name: currentName,
        urls: [line],
        logo: currentLogo,
        epgName: currentTvgName,
      });
    }
  }

  return Array.from(groupMap.entries()).map(([name, chMap]) => ({
    name,
    channels: Array.from(chMap.values()),
  }));
}

function parseTxt(lines) {
  const groupMap = new Map();
  let currentGroup = "默认分组";

  for (const line of lines) {
    if (line.includes(",#genre#")) {
      currentGroup = line.split(",")[0].trim() || "默认分组";
      continue;
    }
    const commaIdx = line.indexOf(",");
    if (commaIdx <= 0) continue;
    const chName = line.slice(0, commaIdx).trim();
    const chUrl = line.slice(commaIdx + 1).trim();
    if (!chUrl) continue;

    if (!groupMap.has(currentGroup)) groupMap.set(currentGroup, new Map());
    const channelMap = groupMap.get(currentGroup);
    const existing = channelMap.get(chName);
    if (existing) {
      if (!existing.urls.includes(chUrl)) existing.urls.push(chUrl);
    } else {
      channelMap.set(chName, {
        name: chName,
        urls: [chUrl],
        epgName: chName,
      });
    }
  }

  return Array.from(groupMap.entries()).map(([name, chMap]) => ({
    name,
    channels: Array.from(chMap.values()),
  }));
}

function extractAttr(line, attr) {
  const match = line.match(new RegExp(`${attr}="([^"]*)"`, "i"));
  return match?.[1]?.trim() || undefined;
}

export class LiveService {
  constructor() {
    this.cache = new Map();
  }

  async fetchChannels(source) {
    const cached = this.cache.get(source.url);
    if (cached && Date.now() - cached.at < 10 * 60 * 1000) {
      return cached.groups;
    }

    const res = await fetch(source.url, {
      headers: { "User-Agent": source.ua || "okhttp/3.15" },
    });
    if (!res.ok) {
      throw new Error(`Failed to fetch live source ${source.name}: HTTP ${res.status}`);
    }
    const text = await res.text();
    const groups = parseLivePlaylist(text).map((g) => ({
      ...g,
      channels: g.channels.map((ch) => ({
        ...ch,
        logo: ch.logo || (source.logo ? source.logo.replace("{name}", encodeURIComponent(ch.name)) : undefined),
      })),
    }));

    this.cache.set(source.url, { at: Date.now(), groups });
    return groups;
  }

  async fetchEpg(epgTemplate, channelName, date) {
    if (!epgTemplate) return [];
    const targetDate = date || new Date().toISOString().slice(0, 10);
    const url = epgTemplate
      .replace("{name}", encodeURIComponent(channelName))
      .replace("{date}", encodeURIComponent(targetDate));

    try {
      const res = await fetch(url, { headers: { "User-Agent": "okhttp/3.15" } });
      if (!res.ok) return [];
      const json = await res.json();
      return (json.epg_data || []).map((item) => ({
        start: item.start || "",
        end: item.end || "",
        title: item.title || "",
      }));
    } catch {
      return [];
    }
  }
}
