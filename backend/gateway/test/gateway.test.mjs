import assert from "node:assert/strict";
import test from "node:test";
import { decodeTvBoxConfigText, resolveRelativeUrl } from "../src/configService.mjs";
import { parseDanmakuXml } from "../src/danmakuService.mjs";
import { parseLivePlaylist } from "../src/liveService.mjs";
import { ProxyService, isWebpBuffer, parseTvBoxUrlModifiers } from "../src/proxyService.mjs";
import { normalizePlayUrlField, parsePlaySources, rewriteSpiderProxyUrl } from "../src/spiderBridge.mjs";

test("decodeTvBoxConfigText handles JSONC comments and ** base64 prefix", () => {
  const plainWithComment = `{\n// comment\n"sites": []\n}`;
  assert.deepEqual(JSON.parse(decodeTvBoxConfigText(plainWithComment)), { sites: [] });

  const payload = JSON.stringify({ sites: [{ key: "k", name: "n", type: 3, api: "csp_Test" }] });
  const encoded = `12345678**${Buffer.from(payload, "utf8").toString("base64")}`;
  assert.deepEqual(JSON.parse(decodeTvBoxConfigText(encoded)), JSON.parse(payload));
});

test("resolveRelativeUrl resolves ./ paths and preserves ;md5; suffix", () => {
  assert.equal(
    resolveRelativeUrl("https://tvbox-public.gaoops.top/", "./jar/spider.jar;md5;abc123"),
    "https://tvbox-public.gaoops.top/jar/spider.jar;md5;abc123"
  );
  assert.equal(
    resolveRelativeUrl("https://tvbox-public.gaoops.top/", "csp_Douban"),
    "csp_Douban"
  );
});

test("parsePlaySources splits $$$ and #/$ correctly", () => {
  const groups = parsePlaySources(
    "蓝光$$$超清",
    "第1集$https://a.com/1.m3u8#第2集$https://a.com/2.m3u8$$$HD$https://b.com/1.mp4"
  );
  assert.equal(groups.length, 2);
  assert.equal(groups[0].flag, "蓝光");
  assert.equal(groups[0].episodes[1].url, "https://a.com/2.m3u8");
  assert.equal(groups[1].episodes[0].name, "HD");
});

test("parseLivePlaylist parses M3U and TXT formats", () => {
  const m3u = `#EXTM3U
#EXTINF:-1 group-title="央视" tvg-logo="http://logo/1.png",CCTV1
http://live/cctv1.m3u8
#EXTINF:-1 group-title="央视",CCTV1
http://live/cctv1_bak.m3u8`;
  const m3uGroups = parseLivePlaylist(m3u);
  assert.equal(m3uGroups.length, 1);
  assert.equal(m3uGroups[0].channels[0].urls.length, 2);

  const txt = `卫视,#genre#\n湖南卫视,http://live/hn.m3u8`;
  const txtGroups = parseLivePlaylist(txt);
  assert.equal(txtGroups[0].name, "卫视");
  assert.equal(txtGroups[0].channels[0].name, "湖南卫视");
});

test("ProxyService rewrites M3U8 segments and keys to /api/proxy/stream", () => {
  const proxy = new ProxyService();
  const raw = `#EXTM3U
#EXT-X-KEY:METHOD=AES-128,URI="enc.key"
#EXTINF:10.0,
seg1.ts`;
  const out = proxy.rewriteM3u8(
    raw,
    "https://cdn.example.com/live/index.m3u8",
    { Referer: "https://ref.com" },
    "http://192.168.1.10:4567"
  );
  assert.match(out, /URI="http:\/\/192\.168\.1\.10:4567\/api\/proxy\/stream\?token=[a-f0-9]+"/);
  assert.match(out, /\nhttp:\/\/192\.168\.1\.10:4567\/api\/proxy\/stream\?token=[a-f0-9]+/);
});

test("parseDanmakuXml extracts sorted comments", () => {
  const xml = `<i><d p="12.5,1,25,16711680,0,0,0,0">第二条</d><d p="3.2,1,25,16777215,0,0,0,0">第一条</d></i>`;
  const list = parseDanmakuXml(xml);
  assert.equal(list.length, 2);
  assert.equal(list[0].text, "第一条");
  assert.equal(list[1].color, "#ff0000");
});

test("parseTvBoxUrlModifiers extracts @Referer/@User-Agent and cleans URL", () => {
  const raw = "https://img9.doubanio.com/view/photo/p123.webp@Referer=https://www.douban.com/@User-Agent=TestUA";
  const parsed = parseTvBoxUrlModifiers(raw);
  assert.equal(parsed.url, "https://img9.doubanio.com/view/photo/p123.webp");
  assert.equal(parsed.headers.Referer, "https://www.douban.com/");
  assert.equal(parsed.headers["User-Agent"], "TestUA");

  assert.equal(parseTvBoxUrlModifiers("https:/img1.doubanio.com/a.jpg").url, "https://img1.doubanio.com/a.jpg");
  assert.equal(isWebpBuffer(Buffer.from("RIFF1234WEBP")), true);
});

test("ProxyService builds stateless /api/proxy/image URLs", () => {
  const proxy = new ProxyService();
  const out = proxy.buildImageProxyUrl("https://img9.doubanio.com/p1.webp@Referer=https://www.douban.com/", "http://10.0.0.5:4567");
  assert.match(out, /^http:\/\/10\.0\.0\.5:4567\/api\/proxy\/image\?u=/);
  assert.equal(proxy.buildImageProxyUrl(out, "http://10.0.0.5:4567"), out);
});

test("rewriteSpiderProxyUrl and normalizePlayUrlField handle proxy:// and quality arrays", () => {
  assert.equal(
    rewriteSpiderProxyUrl("proxy://do=ali&id=123"),
    "http://redroid:9978/proxy?do=ali&id=123"
  );
  assert.equal(
    rewriteSpiderProxyUrl("http://127.0.0.1:9978/proxy?do=quark&id=abc"),
    "http://redroid:9978/proxy?do=quark&id=abc"
  );
  const arrRes = normalizePlayUrlField(JSON.stringify(["原画", "proxy://do=ali&id=1", "超清", "https://cdn/2.mp4"]));
  assert.equal(arrRes.fromArray, true);
  assert.equal(arrRes.url, "http://redroid:9978/proxy?do=ali&id=1");
});
