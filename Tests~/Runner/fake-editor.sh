#!/bin/sh
# test-check.sh で使う、偽の開いている Editor。「生きている」の印を書き、頼みのファイルに答える。
#   sh fake-editor.sh <プロジェクト> ok|refuse|silent
P="$1"; MODE="$2"; X="$P/Temp/KenChanToolsChecker"
mkdir -p "$X"
i=0
while [ $i -lt 30 ]; do
  date +%s > "$X/editor.alive"
  [ ! -f "$P/stop" ] || exit 0
  if [ -f "$X/request.txt" ] && [ "$MODE" != silent ]; then
    id=$(sed -n 1p "$X/request.txt")
    sed -n '2,3p' "$X/request.txt" | tr '\n' ' ' | sed 's/ $//' > "$P/request.seen"
    rm -f "$X/request.txt"
    if [ "$MODE" = ok ]; then
      d="$P/Logs/KenChanToolsChecker"; mkdir -p "$d"
      printf '{\n    "exitCode": 0,\n    "summary": "偽の Editor の結果"\n}\n' > "$d/result.json"
      printf 'KenChanTools Checker: 偽の Editor の結果\n' > "$d/result.txt"
      printf '%s\n\n' "$id" > "$X/done.txt"
    else
      printf '%s\n%s\n' "$id" "Editor に保存していないシーンがあるので回せない（Assets/Scenes/A.unity）。保存してから、もう1度頼む" > "$X/done.txt"
    fi
    exit 0
  fi
  sleep 1
  i=$((i + 1))
done
