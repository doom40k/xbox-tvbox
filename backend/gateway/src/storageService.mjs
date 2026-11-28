import fs from "node:fs";
import path from "node:path";
import { DEFAULT_CONFIG_URL } from "./configService.mjs";

const DATA_DIR = process.env.DATA_DIR || "./data";
const DB_FILE = path.join(DATA_DIR, "db.json");

export class StorageService {
  constructor() {
    fs.mkdirSync(DATA_DIR, { recursive: true });
    if (fs.existsSync(DB_FILE)) {
      try {
        this.state = JSON.parse(fs.readFileSync(DB_FILE, "utf8"));
      } catch {
        this.state = this.defaultState();
      }
    } else {
      this.state = this.defaultState();
      this.save();
    }
  }

  defaultState() {
    return {
      configUrl: process.env.TVBOX_CONFIG_URL || DEFAULT_CONFIG_URL,
      activeSiteKey: "",
      history: [],
      favorites: [],
    };
  }

  save() {
    fs.writeFileSync(DB_FILE, JSON.stringify(this.state, null, 2), "utf8");
  }

  getSettings() {
    return {
      configUrl: this.state.configUrl,
      activeSiteKey: this.state.activeSiteKey,
    };
  }

  setConfigUrl(url) {
    this.state.configUrl = url.trim();
    this.save();
  }

  setActiveSiteKey(siteKey) {
    this.state.activeSiteKey = siteKey;
    this.save();
  }

  getHistory() {
    return [...this.state.history].sort((a, b) => b.updatedAt - a.updatedAt);
  }

  upsertHistory(item) {
    const idx = this.state.history.findIndex(
      (h) => h.siteKey === item.siteKey && h.vodId === item.vodId
    );
    const record = { ...item, updatedAt: Date.now() };
    if (idx >= 0) {
      this.state.history[idx] = record;
    } else {
      this.state.history.unshift(record);
    }
    this.state.history = this.state.history.slice(0, 100);
    this.save();
    return this.getHistory();
  }

  removeHistory(siteKey, vodId) {
    this.state.history = this.state.history.filter(
      (h) => !(h.siteKey === siteKey && h.vodId === vodId)
    );
    this.save();
  }

  getFavorites() {
    return [...this.state.favorites].sort((a, b) => b.addedAt - a.addedAt);
  }

  toggleFavorite(item) {
    const exists = this.state.favorites.some(
      (f) => f.siteKey === item.siteKey && f.vodId === item.vodId
    );
    if (exists) {
      this.state.favorites = this.state.favorites.filter(
        (f) => !(f.siteKey === item.siteKey && f.vodId === item.vodId)
      );
      this.save();
      return { favorited: false, favorites: this.getFavorites() };
    }
    this.state.favorites.unshift({ ...item, addedAt: Date.now() });
    this.save();
    return { favorited: true, favorites: this.getFavorites() };
  }
}
