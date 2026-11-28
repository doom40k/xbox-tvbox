#!/usr/bin/env bash
set -euo pipefail

APK_PATH="${1:-./spider-bridge.apk}"
ADB_TARGET="${2:-127.0.0.1:5555}"

if ! command -v adb >/dev/null 2>&1; then
  echo "adb not found. Install android-tools on N100 (e.g. sudo apt install -y adb)."
  exit 1
fi

echo "Connecting to redroid at ${ADB_TARGET}..."
adb disconnect "${ADB_TARGET}" >/dev/null 2>&1 || true
adb connect "${ADB_TARGET}"
timeout 60 adb -s "${ADB_TARGET}" wait-for-device || {
  echo "redroid did not become ready within 60s. Check: adb devices && docker logs --tail 50 tvbox-xbox-redroid"
  exit 1
}

echo "Installing ${APK_PATH}..."
if ! adb -s "${ADB_TARGET}" install -r -d "${APK_PATH}"; then
  echo "Signature mismatch or downgrade detected, uninstalling old package and reinstalling..."
  adb -s "${ADB_TARGET}" uninstall com.github.tvbox.osc.jun || true
  adb -s "${ADB_TARGET}" install "${APK_PATH}"
fi

echo "Starting TVBoxOS headless SpiderBridgeServer..."
adb -s "${ADB_TARGET}" shell am start -n com.github.tvbox.osc.jun/com.github.tvbox.osc.ui.activity.HomeActivity

echo "Checking bridge health on port 8989..."
sleep 3
curl -fsS "http://127.0.0.1:8989/health" || echo "Bridge warming up..."
