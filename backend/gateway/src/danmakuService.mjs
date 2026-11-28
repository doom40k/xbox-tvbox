import * as cheerio from "cheerio";
import { fetch } from "undici";

const DEFAULT_DANMAKU_API = process.env.DANMAKU_API_URL || "https://api.dandanplay.net/api/v2";

export function parseDanmakuXml(xml) {
  const $ = cheerio.load(xml, { xmlMode: true });
  const results = [];

  $("d").each((_, el) => {
    const p = $(el).attr("p") || "";
    const text = $(el).text().trim();
    if (!text) return;
    const parts = p.split(",");
    const time = Number(parts[0] || 0);
    const mode = Number(parts[1] || 1);
    const colorInt = Number(parts[3] || 16777215);
    const color = `#${colorInt.toString(16).padStart(6, "0")}`;
    results.push({ time, mode, color, text });
  });

  results.sort((a, b) => a.time - b.time);
  return results;
}

export class DanmakuService {
  async fetchByUrl(url) {
    const res = await fetch(url, { headers: { "User-Agent": "okhttp/3.15" } });
    if (!res.ok) return [];
    const text = await res.text();
    if (text.trim().startsWith("<")) {
      return parseDanmakuXml(text);
    }
    try {
      const json = JSON.parse(text);
      return (json.comments || [])
        .map((c) => {
          if (c.p && c.m) {
            const parts = c.p.split(",");
            return {
              time: Number(parts[0] || 0),
              mode: Number(parts[1] || 1),
              color: parts[2] && parts[2].startsWith("#") ? parts[2] : "#ffffff",
              text: c.m,
            };
          }
          return {
            time: Number(c.time || 0),
            mode: Number(c.mode || 1),
            color: c.color || "#ffffff",
            text: c.text || "",
          };
        })
        .filter((c) => c.text.length > 0)
        .sort((a, b) => a.time - b.time);
    } catch {
      return [];
    }
  }

  async searchComments(title, episode) {
    if (!title) return [];
    try {
      const query = encodeURIComponent(episode ? `${title} ${episode}` : title);
      const searchRes = await fetch(`${DEFAULT_DANMAKU_API}/search/episodes?anime=${query}`, {
        headers: { "User-Agent": "okhttp/3.15", Accept: "application/json" },
      });
      if (!searchRes.ok) return [];
      const searchJson = await searchRes.json();
      const epId = searchJson.animes?.[0]?.episodes?.[0]?.episodeId;
      if (!epId) return [];

      const commentRes = await fetch(`${DEFAULT_DANMAKU_API}/comment/${epId}?withRelated=true`, {
        headers: { "User-Agent": "okhttp/3.15", Accept: "application/json" },
      });
      if (!commentRes.ok) return [];
      const commentJson = await commentRes.json();
      return (commentJson.comments || [])
        .map((c) => {
          const parts = (c.p || "").split(",");
          const colorInt = Number(parts[2] || 16777215);
          return {
            time: Number(parts[0] || 0),
            mode: Number(parts[1] || 1),
            color: `#${colorInt.toString(16).padStart(6, "0")}`,
            text: c.m || "",
          };
        })
        .filter((c) => c.text.length > 0)
        .sort((a, b) => a.time - b.time);
    } catch {
      return [];
    }
  }
}
