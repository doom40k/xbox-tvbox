# TVBox Xbox (原生 Xbox Series X UWP + N100 后端网关)

将 `q215613905/TVBoxOS` 移植为 **原生 Xbox UWP 客户端（非 Edge / 非 WebView）+ N100 后端解析网关** 架构：

- **`xbox-client/`**：原生 C# + XAML + WinUI 2 (`x64`) Xbox UWP 应用，专注 10-Foot 界面、手柄 `XYFocus` 导航、`MediaPlayer` + `FFmpegInteropX` 双核硬解与原生弹幕层。
- **`backend/`**：部署在 N100 小主机的 Docker Compose 服务（全后端采用 **纯 JS + `pnpm`**；如需扩展 Python T4 爬虫则使用 **`uv`** 管理）：
  - `gateway` (`4567`)：配置订阅解密与相对路径补全（默认源 `https://tvbox-public.gaoops.top/`）、M3U/TXT 直播与 EPG、弹幕聚合、流媒体防盗链反代、手机扫码推字遥控 (`/remote` + `/ws/remote`)。
  - `sniffer` (`4568`)：Playwright 无头嗅探服务。
  - `redroid` (`8989`) + `spider-android/`：运行裁剪自 `TVBoxOS` 的无头 Android Spider Bridge，兼容 `tvbox-public.gaoops.top` 中 49 个 `csp_*` JAR 源。
- **`.github/workflows/` + `scripts/deploy-xbox.sh`**：在 M1 Pro Mac 上编码，推到 GitHub Actions 云端自动编译打包，再用 `gh` 拉取推送至 Xbox。

## 1. 在 N100 上启动后端服务

`gateway` 与 `sniffer` 镜像支持在 GitHub Actions（`Build & Push Backend Docker Images`）中自动构建为 `linux/amd64` 镜像：
- 在仓库 Secrets 配置 `DOCKERHUB_TOKEN`（Access Token）后会自动推送到 `hangbale/tvbox-xbox-gateway:latest` 和 `hangbale/tvbox-xbox-sniffer:latest`（同时也会推送到 `ghcr.io/doom40k/tvbox-xbox-*:latest`）。

```bash
cd backend
docker compose pull && docker compose up -d
```

若需要运行 `.jar` (`csp_*`) 源（`tvbox-public.gaoops.top` 中大部分站点为 JAR 源）：
1. 确保 N100 宿主机加载了 Android 容器内核模块并放开 binder 设备权限：
   ```bash
   sudo modprobe binder_linux devices="binder,hwbinder,vndbinder"
   sudo chmod 666 /dev/binder /dev/hwbinder /dev/vndbinder
   echo 'KERNEL=="*binder", MODE="0666"' | sudo tee /etc/udev/rules.d/99-redroid-binder.rules
   ```
2. 在 GitHub Actions 触发 `Build Android Spider Bridge APK` 下载 `spider-bridge.apk`
3. 在 N100 执行：`./backend/scripts/setup-redroid.sh ./spider-bridge.apk 127.0.0.1:5555`

## 2. 使用 GitHub Actions + `gh` 打包并部署到 Xbox Series X

1. 在 Xbox 商店下载安装绿色图标 **Xbox Dev Mode**，使用免费个人开发者账号激活进入 Dev Home，记下 Xbox IP（例如 `192.168.1.50`）。
2. 将本仓库推至你的 GitHub 仓库后，在 Mac 终端运行：

```bash
chmod +x scripts/deploy-xbox.sh
XBOX_IP=192.168.1.50 ./scripts/deploy-xbox.sh
```

首次安装若提示证书不受信任，可在 Xbox Device Portal (`https://<Xbox-IP>:11443` → Apps manager → Install Certificate) 上传 `dist-xbox/TemporaryKey.cer`。

3. 打开 Xbox 上的 **TVBox Xbox** → 进入 **⚙️ 仓库设置**，填入 N100 局域网地址（例如 `http://192.168.1.100:4567`）保存即可开始观影。
