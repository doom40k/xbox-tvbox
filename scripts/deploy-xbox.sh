#!/usr/bin/env bash
set -euo pipefail

# Usage: XBOX_IP=192.168.1.50 XBOX_USER=dev XBOX_PASS=1234 ./scripts/deploy-xbox.sh
XBOX_IP="${XBOX_IP:-}"
XBOX_USER="${XBOX_USER:-}"
XBOX_PASS="${XBOX_PASS:-}"
OUT_DIR="./dist-xbox"

if ! command -v gh >/dev/null 2>&1; then
  echo "gh CLI not found. Install via: brew install gh"
  exit 1
fi

echo "==> Waiting for latest 'Build Xbox UWP (x64)' GitHub Actions run..."
RUN_ID=$(gh run list --workflow=build-xbox.yml --limit 1 --json databaseId -q '.[0].databaseId')
if [[ -z "${RUN_ID}" ]]; then
  echo "No workflow run found for build-xbox.yml. Triggering one now..."
  gh workflow run build-xbox.yml
  sleep 4
  RUN_ID=$(gh run list --workflow=build-xbox.yml --limit 1 --json databaseId -q '.[0].databaseId')
fi

gh run watch "${RUN_ID}" --exit-status

if [[ "${SKIP_DOWNLOAD:-0}" == "1" ]] && find "${OUT_DIR}" -maxdepth 2 \( -name "*.msixbundle" -o -name "*.appxbundle" \) | grep -q .; then
  echo "==> Reusing existing artifacts in ${OUT_DIR} (SKIP_DOWNLOAD=1)."
elif [[ -f "${OUT_DIR}/.run_id" && "$(cat "${OUT_DIR}/.run_id")" == "${RUN_ID}" ]]; then
  echo "==> Reusing cached artifacts for run ${RUN_ID} in ${OUT_DIR}."
else
  rm -rf "${OUT_DIR}"
  echo "==> Downloading xbox-tvbox-x64 (~39.5MB, gh CLI prints no progress bar, please wait)..."
  gh run download "${RUN_ID}" --name xbox-tvbox-x64 --dir "${OUT_DIR}"
  echo "${RUN_ID}" > "${OUT_DIR}/.run_id"
fi

echo "==> Artifacts downloaded to ${OUT_DIR}:"
ls -lh "${OUT_DIR}"

if [[ -z "${XBOX_IP}" ]]; then
  echo ""
  echo "Set XBOX_IP to push automatically, or open https://<XBOX_IP>:11443 in your browser"
  echo "and upload the .msixbundle + Dependencies/x64/*.appx under ${OUT_DIR}."
  exit 0
fi

MSIX_FILE=$(find "${OUT_DIR}" -maxdepth 2 \( -name "*.msixbundle" -o -name "*.appxbundle" \) | head -n 1)
if [[ -z "${MSIX_FILE}" ]]; then
  echo "No .msixbundle found in ${OUT_DIR}"
  exit 1
fi

AUTH_ARGS=()
if [[ -n "${XBOX_USER}" ]]; then
  AUTH_ARGS=(-u "${XBOX_USER}:${XBOX_PASS}")
fi

FORM_ARGS=(-F "package=@${MSIX_FILE}")
idx=1
for dep in "${OUT_DIR}"/Dependencies/x64/*.appx; do
  [[ -e "$dep" ]] || continue
  FORM_ARGS+=(-F "dep${idx}=@${dep}")
  idx=$((idx + 1))
done

PKG_NAME=$(basename "${MSIX_FILE}")
echo "==> Deploying ${PKG_NAME} to Xbox (${XBOX_IP}:11443)..."
curl -k -f --progress-bar -X POST ${AUTH_ARGS[@]+"${AUTH_ARGS[@]}"} \
  "https://${XBOX_IP}:11443/api/appx/packagemanager/package?package=${PKG_NAME}" \
  "${FORM_ARGS[@]}"

echo ""
echo "==> Deploy triggered! Check Xbox Dev Home."
