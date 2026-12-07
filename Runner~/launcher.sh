#!/bin/sh
# KenChanTools Checker の入口。Checker のウィンドウの「準備」で書き出した物（手で直さない）。
#   Tools/KenChanToolsChecker/check.sh … AI 用のコマンド。sh Tools/KenChanToolsChecker/check.sh [--timeout 秒]
#     終わりの番号: 0 = 通った / 1 = 落ちた / 2 = 動かせなかった。結果は Logs/KenChanToolsChecker/result.txt
#   Tools/KenChanToolsChecker/gitea.sh … Gitea の自動処理が呼ぶ
# 中身は、パッケージの中の同じ名前の本体（Runner~/check.sh・Runner~/gitea.sh）を探して呼ぶだけ。
# パッケージの版を上げても書き直さなくてよい。
# kenchantools-checker-launcher: 1
PROJECT=$(cd "$(dirname "$0")/../.." && pwd)
BODY=$(basename "$0")

find_body() {
  for d in "$PROJECT/Packages/com.kenchantools.checker" "$PROJECT"/Library/PackageCache/com.kenchantools.checker@*; do
    if [ -f "$d/Runner~/$BODY" ]; then printf '%s' "$d/Runner~/$BODY"; return 0; fi
  done
  # Packages/manifest.json で、file: の形で入れたとき
  p=$(sed -n 's/.*"com\.kenchantools\.checker" *: *"file:\([^"]*\)".*/\1/p' "$PROJECT/Packages/manifest.json" 2>/dev/null | head -n 1)
  if [ -n "$p" ]; then
    case "$p" in /*|[A-Za-z]:*) ;; *) p="$PROJECT/Packages/$p" ;; esac
    if [ -f "$p/Runner~/$BODY" ]; then printf '%s' "$p/Runner~/$BODY"; return 0; fi
  fi
  return 1
}

# git の URL で入れたパッケージは、Unity が1度プロジェクトを開くまでディスクに無い。そのときは画面なしで1度開く
open_once() {
  v=$(sed -n 's/^m_EditorVersion: *//p' "$PROJECT/ProjectSettings/ProjectVersion.txt" 2>/dev/null | tr -d '\r ')
  u="${UNITY_EDITOR:-}"
  if [ -z "$u" ]; then
    for c in "/c/Program Files/Unity/Hub/Editor/$v/Editor/Unity.exe" "/Applications/Unity/Hub/Editor/$v/Unity.app/Contents/MacOS/Unity" "$HOME/Unity/Hub/Editor/$v/Editor/Unity"; do
      if [ -x "$c" ]; then u="$c"; break; fi
    done
  fi
  [ -n "$u" ] || return 1
  p="$PROJECT"; command -v cygpath >/dev/null 2>&1 && p=$(cygpath -m "$PROJECT")
  echo "[KenChanTools Checker] パッケージを読み込むため、Unity を画面なしで1度開く（初めてだけ。時間がかかる）" >&2
  "$u" -batchmode -nographics -quit -projectPath "$p" -logFile - >/dev/null 2>&1
  return 0
}

body=$(find_body) || { open_once && body=$(find_body); } || {
  echo "[KenChanTools Checker] 中身が見つからない。Unity でこのプロジェクトを1度開いてから、もう1度呼ぶ" >&2
  exit 2
}
exec sh "$body" --project "$PROJECT" "$@"
