package com.github.tvbox.osc.server;

import com.github.catvod.crawler.JarLoader;
import com.github.catvod.crawler.Spider;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.Iterator;
import java.util.List;
import java.util.Map;

import fi.iki.elonen.NanoHTTPD;

/**
 * Headless HTTP bridge exposing TVBoxOS JarLoader + Spider execution to the N100 BFF Gateway.
 * Listens on 0.0.0.0:8989 inside the redroid container.
 */
public class SpiderBridgeServer extends NanoHTTPD {

    public static final int BRIDGE_PORT = 8989;
    private static volatile SpiderBridgeServer instance;
    private final JarLoader jarLoader = new JarLoader();

    public static synchronized void startBridge() {
        if (instance != null) return;
        try {
            SpiderBridgeServer server = new SpiderBridgeServer(BRIDGE_PORT);
            server.start(NanoHTTPD.SOCKET_READ_TIMEOUT, false);
            instance = server;
        } catch (IOException e) {
            e.printStackTrace();
        }
    }

    public SpiderBridgeServer(int port) {
        super("0.0.0.0", port);
    }

    @Override
    public Response serve(IHTTPSession session) {
        String uri = session.getUri();
        if ("/health".equals(uri)) {
            return jsonResponse(Response.Status.OK, "{\"ok\":true}");
        }
        if (session.getMethod() != Method.POST) {
            return jsonResponse(Response.Status.METHOD_NOT_ALLOWED, "{\"error\":\"POST required\"}");
        }

        try {
            Map<String, String> files = new HashMap<>();
            session.parseBody(files);
            String rawBody = files.get("postData");
            if (rawBody != null && !rawBody.isEmpty()) {
                try {
                    // NanoHTTPD decodes the raw POST body using ISO-8859-1, so UTF-8
                    // multi-byte sequences (Chinese keywords, ext, tids, filter values)
                    // arrive mojibake'd. Round-trip the bytes back through ISO-8859-1 to
                    // recover the original UTF-8 payload.
                    rawBody = new String(rawBody.getBytes(StandardCharsets.ISO_8859_1), StandardCharsets.UTF_8);
                } catch (Throwable ignored) {
                }
            }
            JSONObject body = rawBody == null || rawBody.isEmpty() ? new JSONObject() : new JSONObject(rawBody);

            String siteKey = body.optString("siteKey", "");
            String api = body.optString("api", "");
            String ext = body.optString("ext", "");
            String jar = body.optString("jar", "");

            Spider spider = jarLoader.getSpider(siteKey, api, ext, jar);

            if ("/spider/home".equals(uri)) {
                String homeStr = spider.homeContent(true);
                JSONObject homeObj = toJsonObject(homeStr);
                if (!homeObj.has("list") || homeObj.optJSONArray("list") == null || homeObj.optJSONArray("list").length() == 0) {
                    String videoStr = spider.homeVideoContent();
                    JSONObject videoObj = toJsonObject(videoStr);
                    if (videoObj.has("list")) {
                        homeObj.put("list", videoObj.getJSONArray("list"));
                    }
                }
                return jsonResponse(Response.Status.OK, homeObj.toString());
            }

            if ("/spider/category".equals(uri)) {
                String tid = body.optString("tid", "");
                String pg = body.optString("pg", "1");
                boolean filter = body.optBoolean("filter", false);
                HashMap<String, String> extendMap = new HashMap<>();
                JSONObject extendObj = body.optJSONObject("extend");
                if (extendObj != null) {
                    Iterator<String> keys = extendObj.keys();
                    while (keys.hasNext()) {
                        String k = keys.next();
                        extendMap.put(k, extendObj.optString(k, ""));
                    }
                }
                String res = spider.categoryContent(tid, pg, filter, extendMap);
                return jsonResponse(Response.Status.OK, nonEmptyJson(res));
            }

            if ("/spider/detail".equals(uri)) {
                List<String> ids = toStringList(body.optJSONArray("ids"));
                String res = spider.detailContent(ids);
                return jsonResponse(Response.Status.OK, nonEmptyJson(res));
            }

            if ("/spider/search".equals(uri)) {
                String key = body.optString("key", "");
                boolean quick = body.optBoolean("quick", true);
                String res = spider.searchContent(key, quick);
                return jsonResponse(Response.Status.OK, nonEmptyJson(res));
            }

            if ("/spider/player".equals(uri)) {
                String flag = body.optString("flag", "");
                String id = body.optString("id", "");
                List<String> vipFlags = toStringList(body.optJSONArray("vipFlags"));
                String res = spider.playerContent(flag, id, vipFlags);
                return jsonResponse(Response.Status.OK, nonEmptyJson(res));
            }

            if ("/spider/cookies".equals(uri)) {
                return handleCookieInjection(body);
            }

            return jsonResponse(Response.Status.NOT_FOUND, "{\"error\":\"Unknown endpoint\"}");
        } catch (Throwable t) {
            JSONObject err = new JSONObject();
            try {
                err.put("error", t.getMessage() == null ? t.toString() : t.getMessage());
            } catch (Exception ignored) {
            }
            return jsonResponse(Response.Status.INTERNAL_ERROR, err.toString());
        }
    }


    /**
     * Inject CDN clearance cookies into the app-wide Android CookieManager so spider
     * okhttp requests (which read WebView cookies) carry them. Accepts either
     * {"url":..., "value":"name=value; Path=/"} or Playwright-style
     * {"cookies":[{"name":...,"value":...,"domain":...,"path":...,"secure":true}]}.
     */
    private Response handleCookieInjection(JSONObject body) {
        try {
            android.webkit.CookieManager cm = android.webkit.CookieManager.getInstance();
            cm.setAcceptCookie(true);
            int count = 0;
            org.json.JSONArray list = body.optJSONArray("cookies");
            if (list != null) {
                for (int i = 0; i < list.length(); i++) {
                    JSONObject c = list.optJSONObject(i);
                    if (c == null) continue;
                    String domain = c.optString("domain", "").replaceFirst("^\\.", "");
                    String path = c.optString("path", "/");
                    String url = (c.optBoolean("secure", true) ? "https://" : "http://") + domain + path;
                    String value = c.optString("name", "") + "=" + c.optString("value", "")
                            + "; Path=" + path + "; Domain=" + domain
                            + (c.optBoolean("secure", true) ? "; Secure" : "");
                    cm.setCookie(url, value);
                    count++;
                }
            } else {
                String url = body.optString("url", "");
                String value = body.optString("value", "");
                if (!url.isEmpty() && !value.isEmpty()) {
                    cm.setCookie(url, value);
                    count++;
                }
            }
            cm.flush();
            JSONObject ok = new JSONObject();
            ok.put("ok", true);
            ok.put("injected", count);
            String check = cm.getCookie("https://www.libvio.io/");
            ok.put("sample", check == null ? "" : check);
            return jsonResponse(Response.Status.OK, ok.toString());
        } catch (Throwable t) {
            JSONObject err = new JSONObject();
            try {
                err.put("error", t.getMessage() == null ? t.toString() : t.getMessage());
            } catch (Exception ignored) {
            }
            return jsonResponse(Response.Status.INTERNAL_ERROR, err.toString());
        }
    }

    private static JSONObject toJsonObject(String raw) {
        if (raw == null || raw.trim().isEmpty()) return new JSONObject();
        try {
            return new JSONObject(raw);
        } catch (Throwable ignored) {
            return new JSONObject();
        }
    }

    private static String nonEmptyJson(String raw) {
        if (raw == null || raw.trim().isEmpty()) return "{}";
        return raw;
    }

    private static List<String> toStringList(JSONArray arr) {
        List<String> list = new ArrayList<>();
        if (arr == null) return list;
        for (int i = 0; i < arr.length(); i++) {
            list.add(arr.optString(i, ""));
        }
        return list;
    }

    private static Response jsonResponse(Response.Status status, String json) {
        return NanoHTTPD.newFixedLengthResponse(status, "application/json; charset=utf-8", json);
    }
}
