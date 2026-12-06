#!/bin/sh
# KenChanTools Checker の AI 用のコマンド。Checker のウィンドウの「準備」で書き出した物（手で直さない）。
# 使い方: sh Tools/KenChanToolsChecker/check.sh [--timeout 秒]
# 終わりの番号: 0 = 通った / 1 = 落ちた / 2 = 動かせなかった。結果は Logs/KenChanToolsChecker/result.txt
# 中身は、パッケージの中の本体を探して呼ぶだけ。パッケージの版を上げても書き直さなくてよい。
# kenchantools-checker-launcher: 1
PROJECT=$(cd "$(dirname "$0")/../.." && pwd)

for d in "$PROJECT/Packages/com.kenchantools.checker" "$PROJECT"/Library/PackageCache/com.kenchantools.checker@*; do
  if [ -f "$d/Runner~/check.sh" ]; then exec sh "$d/Runner~/check.sh" --project "$PROJECT" "$@"; fi
done

# Packages/manifest.json で、file: の形で入れたとき
p=$(sed -n 's/.*"com\.kenchantools\.checker" *: *"file:\([^"]*\)".*/\1/p' "$PROJECT/Packages/manifest.json" 2>/dev/null | head -n 1)
if [ -n "$p" ]; then
  case "$p" in /*|[A-Za-z]:*) ;; *) p="$PROJECT/Packages/$p" ;; esac
  if [ -f "$p/Runner~/check.sh" ]; then exec sh "$p/Runner~/check.sh" --project "$PROJECT" "$@"; fi
fi

echo "[KenChanTools Checker] 中身が見つからない。Unity でこのプロジェクトを1度開いてから、もう1度呼ぶ" >&2
exit 2
