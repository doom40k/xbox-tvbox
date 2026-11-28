export function renderRemoteControlHtml() {
  return `<!doctype html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1" />
  <title>Xbox TVBox 手机遥控助手</title>
  <style>
    :root { color-scheme: dark; }
    body { margin: 0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; background: #0f1115; color: #f1f5f9; padding: 20px; }
    .card { max-width: 480px; margin: 0 auto 16px; background: #181c24; border: 1px solid #2a3140; border-radius: 14px; padding: 16px; }
    h1 { font-size: 20px; margin: 0 0 8px; color: #4ade80; }
    h2 { font-size: 15px; margin: 0 0 10px; color: #cbd5e1; }
    input { width: 100%; box-sizing: border-box; padding: 12px; border-radius: 10px; border: 1px solid #334155; background: #0b0d12; color: #fff; font-size: 16px; margin-bottom: 10px; }
    button { width: 100%; padding: 12px; border: 0; border-radius: 10px; background: #107c10; color: #fff; font-size: 16px; font-weight: 600; cursor: pointer; }
    button:active { opacity: 0.85; }
    .status { font-size: 13px; color: #94a3b8; margin-top: 8px; }
  </style>
</head>
<body>
  <div class="card">
    <h1>Xbox TVBox 扫码输入助手</h1>
    <div id="conn" class="status">正在连接局域网服务...</div>
  </div>
  <div class="card">
    <h2>🔍 发送片名到 Xbox 搜索</h2>
    <input id="searchInput" placeholder="输入电影 / 剧集名称..." />
    <button onclick="sendAction('search', 'searchInput')">发送到 Xbox 搜索</button>
  </div>
  <div class="card">
    <h2>⚙️ 推送订阅源接口链接</h2>
    <input id="configInput" placeholder="https://tvbox-public.gaoops.top/" />
    <button onclick="sendAction('config', 'configInput')">推送并切换数据源</button>
  </div>
  <script>
    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
    const ws = new WebSocket(proto + '//' + location.host + '/ws/remote');
    const conn = document.getElementById('conn');
    ws.onopen = () => { conn.textContent = '✅ 已连接，可直接向 Xbox 推送内容'; conn.style.color = '#4ade80'; };
    ws.onclose = () => { conn.textContent = '⚠️ 连接已断开，请刷新页面'; conn.style.color = '#f87171'; };
    function sendAction(type, inputId) {
      const value = document.getElementById(inputId).value.trim();
      if (!value) return;
      ws.send(JSON.stringify({ type, value }));
      alert('已推送到 Xbox！');
    }
  </script>
</body>
</html>`;
}
