import Fastify from "fastify";
import { chromium } from "playwright";

const PORT = Number(process.env.PORT || 4568);
const MEDIA_REGEX = /\.(m3u8|mp4|flv|mpd|mkv)(\?|$)/i;

const app = Fastify({ logger: true });
let browser = null;

async function getBrowser() {
  if (!browser || !browser.isConnected()) {
    browser = await chromium.launch({
      headless: true,
      args: ["--no-sandbox", "--disable-dev-shm-usage", "--autoplay-policy=no-user-gesture-required"],
    });
  }
  return browser;
}

app.get("/health", async () => ({ ok: true }));

app.post("/sniff", async (req) => {
  const { url, headers = {}, timeoutMs = 15000 } = req.body || {};
  if (!url) return { url: "", headers: {} };

  const b = await getBrowser();
  const context = await b.newContext({
    userAgent: headers["User-Agent"] || "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/128.0.0.0 Safari/537.36",
    extraHTTPHeaders: headers,
  });

  const page = await context.newPage();
  let matchedUrl = "";
  let matchedHeaders = {};

  const foundPromise = new Promise((resolve) => {
    const timer = setTimeout(() => resolve(false), timeoutMs);
    page.on("request", (request) => {
      const reqUrl = request.url();
      if (!matchedUrl && MEDIA_REGEX.test(reqUrl)) {
        matchedUrl = reqUrl;
        matchedHeaders = {
          Referer: request.headers()["referer"] || url,
          "User-Agent": request.headers()["user-agent"] || "",
        };
        clearTimeout(timer);
        resolve(true);
      }
    });
    page.on("response", (response) => {
      const ct = (response.headers()["content-type"] || "").toLowerCase();
      const resUrl = response.url();
      if (!matchedUrl && (ct.includes("mpegurl") || ct.startsWith("video/"))) {
        matchedUrl = resUrl;
        matchedHeaders = { Referer: url };
        clearTimeout(timer);
        resolve(true);
      }
    });
  });

  try {
    await page.goto(url, { waitUntil: "domcontentloaded", timeout: timeoutMs }).catch(() => {});
    await foundPromise;
  } finally {
    await context.close();
  }

  return { url: matchedUrl, headers: matchedHeaders };
});

app.listen({ port: PORT, host: "0.0.0.0" }).catch((err) => {
  app.log.error(err);
  process.exit(1);
});
