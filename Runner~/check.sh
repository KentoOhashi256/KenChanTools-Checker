#!/bin/sh
# KenChanTools Checker の本体（AI 用のコマンド）。
# ふだんは、プロジェクトに書き出した Tools/KenChanToolsChecker/check.sh から呼ばれる。直に呼んでもよい:
#   sh <パッケージ>/Runner~/check.sh --project <Unity のプロジェクト> [--trigger ai] [--branch 名前] [--timeout 秒] [--settings ファイル]
# 終わりの番号: 0 = 回したチェックが全部通った / 1 = 落ちた物がある / 2 = 動かせなかった物がある
# Editor が開いていれば、Editor に頼んで回す。閉じていれば、画面なしで Unity を起動して回す。
# 結果は <プロジェクト>/Logs/KenChanToolsChecker/result.txt（短い文）と result.json（詳しい形）。
#
# 環境変数（ふだんは要らない）:
#   UNITY_EDITOR   … Unity の本体の場所。無ければ Unity Hub の決まった場所から探す
#   KCT_TIMEOUT    … 時間切れの秒（--timeout と同じ。初めは 900）
# Mac の古い bash（3.2）でも動くよう、新しい書き方は使わない。
set -u

PROJECT=""
TRIGGER="ai"
BRANCH=""
BRANCH_GIVEN=0
TIMEOUT="${KCT_TIMEOUT:-900}"
SETTINGS=""   # 「いつ回すか」の設定ファイル。PR ではマージ先の物を渡す。無ければプロジェクトの物
ALIVE_SECONDS="${KCT_ALIVE_SECONDS:-30}"   # Editor が開いているとみなす、「生きている」の印の新しさ
GONE_SECONDS="${KCT_GONE_SECONDS:-120}"    # 頼んだ後、印がこれだけ止まったら Editor が閉じたとみなす

need_value() { [ $# -ge 2 ] || { echo "$1 の後に値が要る" >&2; exit 2; }; }
while [ $# -gt 0 ]; do
  case "$1" in
    --project) need_value "$@"; PROJECT="$2"; shift 2 ;;
    --trigger) need_value "$@"; TRIGGER="$2"; shift 2 ;;
    --branch) need_value "$@"; BRANCH="$2"; BRANCH_GIVEN=1; shift 2 ;;
    --timeout) need_value "$@"; TIMEOUT="$2"; shift 2 ;;
    --settings) need_value "$@"; SETTINGS="$2"; shift 2 ;;
    -h|--help) sed -n '2,7p' "$0"; exit 0 ;;
    *) echo "知らない引数: $1（--help で使い方）" >&2; exit 2 ;;
  esac
done
case "$TIMEOUT" in ''|*[!0-9]*) echo "--timeout は秒の数: $TIMEOUT" >&2; exit 2 ;; esac
case "$TRIGGER" in pr|push|editor|ai) ;; *) echo "--trigger は pr / push / editor / ai のどれか: $TRIGGER" >&2; exit 2 ;; esac

[ -n "$PROJECT" ] || PROJECT=$(pwd)
PROJECT=$(cd "$PROJECT" 2>/dev/null && pwd) || { echo "プロジェクトのフォルダが無い" >&2; exit 2; }
[ -f "$PROJECT/ProjectSettings/ProjectVersion.txt" ] || { echo "Unity のプロジェクトではない: $PROJECT" >&2; exit 2; }

RESULT_DIR="$PROJECT/Logs/KenChanToolsChecker"
RESULT_JSON="$RESULT_DIR/result.json"
RESULT_TXT="$RESULT_DIR/result.txt"
UNITY_LOG="$RESULT_DIR/unity.log"
EXCHANGE="$PROJECT/Temp/KenChanToolsChecker"
mkdir -p "$RESULT_DIR"
STARTED=$(date +%s)

if [ "$BRANCH_GIVEN" -eq 0 ] && command -v git >/dev/null 2>&1; then
  BRANCH=$(git -C "$PROJECT" rev-parse --abbrev-ref HEAD 2>/dev/null || true)
  [ "$BRANCH" != "HEAD" ] || BRANCH=""
fi

say() { echo "[KenChanTools Checker] $*" >&2; }
native() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else printf '%s' "$1"; fi; }

# ── 結果のファイルを、Unity の代わりに書く（Unity が動けなかったとき）──────────
# 形は Editor の RunReport と同じ。

json_str() { printf '%s' "$1" | tr -d '\000-\037' | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g'; }

check_name() {
  case "$1" in
    code-rules) echo "コードの規則" ;;
    editmode) echo "EditMode テスト" ;;
    missing-references) echo "参照切れ" ;;
    scene-list) echo "シーン一覧" ;;
  esac
}
ALL_IDS="code-rules editmode missing-references scene-list"

# write_report <終わりの番号> <全体の一言> <行のファイル> <詳しい行のファイル>
#   行のファイル: 1行に「id|状態|一言」。状態は passed / failed / could_not_run
#   詳しい行のファイル: 1行に「id|題|理由|場所|行」
write_report() {
  code=$1; summary=$2; rows=$3; details=$4
  now=$(date -u +%Y-%m-%dT%H:%M:%SZ)
  secs=$(( $(date +%s) - STARTED ))
  {
    printf '{\n    "formatVersion": 1,\n    "trigger": "%s",\n    "branch": "%s",\n' "$(json_str "$TRIGGER")" "$(json_str "$BRANCH")"
    printf '    "finishedAt": "%s",\n    "seconds": %s.0,\n    "exitCode": %s,\n    "summary": "%s",\n    "results": [' "$now" "$secs" "$code" "$(json_str "$summary")"
    first=1
    while IFS='|' read -r id status line; do
      [ -n "$id" ] || continue
      [ $first -eq 1 ] || printf ','
      first=0
      total=$(grep -c "^$id|" "$details" 2>/dev/null || true)
      [ -n "$total" ] || total=0
      printf '\n        {\n            "id": "%s",\n            "name": "%s",\n            "status": "%s",\n            "summary": "%s",\n            "detailCount": %s,\n            "details": [' \
        "$id" "$(check_name "$id")" "$status" "$(json_str "$line")" "$total"
        dfirst=1
        grep "^$id|" "$details" 2>/dev/null | head -n 50 | while IFS='|' read -r _id title message path lineno; do
          [ $dfirst -eq 1 ] || printf ','
          dfirst=0
          printf '\n                { "title": "%s", "message": "%s", "path": "%s", "line": %s }' \
            "$(json_str "$title")" "$(json_str "$message")" "$(json_str "$path")" "${lineno:-0}"
        done
      printf '\n            ]\n        }'
    done < "$rows"
    printf '\n    ]\n}\n'
  } > "$RESULT_JSON"

  {
    echo "KenChanTools Checker: $summary"
    while IFS='|' read -r id status line; do
      [ -n "$id" ] || continue
      case "$status" in passed) m="✓" ;; failed) m="✗" ;; could_not_run) m="!" ;; *) m="－" ;; esac
      echo "$m $(check_name "$id") … $line"
      grep "^$id|" "$details" 2>/dev/null | head -n 50 | while IFS='|' read -r _id title message path lineno; do
        where=""
        [ -z "$path" ] || { where=" ($path"; [ "${lineno:-0}" = 0 ] || where="$where:$lineno"; where="$where)"; }
        echo "    $title$where … $message"
      done
      total=$(grep -c "^$id|" "$details" 2>/dev/null || true)
      [ "${total:-0}" -le 50 ] || echo "    ほか $((total - 50)) 件"
    done < "$rows"
  } > "$RESULT_TXT"
}

TMP_ROWS="$RESULT_DIR/.rows.tmp"
TMP_DETAILS="$RESULT_DIR/.details.tmp"

# 4つとも「動かせなかった（理由）」にする
report_could_not_run() {
  : > "$TMP_ROWS"; : > "$TMP_DETAILS"
  for id in $ALL_IDS; do echo "$id|could_not_run|動かせなかった（$1）" >> "$TMP_ROWS"; done
  write_report 2 "4つ中 4つ動かせなかった" "$TMP_ROWS" "$TMP_DETAILS"
  rm -f "$TMP_ROWS" "$TMP_DETAILS"
}

# コンパイルエラー: コードの規則が ✗（場所つき）、ほかの3つは「動かせなかった（コンパイルエラー）」
report_compile_errors() {
  : > "$TMP_ROWS"; : > "$TMP_DETAILS"
  # Assets\Scripts\A.cs(12,5): error CS0029: 理由
  tr -d '\r' < "$1" \
    | sed -n -E 's/^(.+)\(([0-9]+),[0-9]+\): error ([A-Z]+[0-9]+): (.*)$/code-rules|コンパイルエラー \3|\4|\1|\2/p' \
    | sed 's#\\#/#g' | awk '!seen[$0]++' > "$TMP_DETAILS"
  n=$(grep -c . "$TMP_DETAILS" || true)
  if [ "${n:-0}" -eq 0 ]; then
    echo "code-rules|failed|コンパイルエラー（場所はログ: Logs/KenChanToolsChecker/unity.log）" >> "$TMP_ROWS"
  else
    echo "code-rules|failed|コンパイルエラー ${n}件" >> "$TMP_ROWS"
  fi
  for id in editmode missing-references scene-list; do echo "$id|could_not_run|動かせなかった（コンパイルエラー）" >> "$TMP_ROWS"; done
  write_report 1 "4つ中 1つ落ちた・3つ動かせなかった" "$TMP_ROWS" "$TMP_DETAILS"
  rm -f "$TMP_ROWS" "$TMP_DETAILS"
}

finish() {
  cat "$RESULT_TXT" 2>/dev/null
  code=$(sed -n 's/.*"exitCode": *\([0-9]*\).*/\1/p' "$RESULT_JSON" 2>/dev/null | head -n 1)
  echo "（詳しくは Logs/KenChanToolsChecker/result.json）"
  exit "${code:-2}"
}

# ── Editor が開いているか ───────────────────────────────────────────

alive_age() {
  f="$EXCHANGE/editor.alive"
  [ -f "$f" ] || { echo 999999; return; }
  t=$(tr -dc '0-9' < "$f")
  now=$(date +%s)
  case "$t" in ''|????????????*) echo 999999; return ;; esac   # 秒の形でない（古い形）
  if [ "$t" -gt $((now + 5)) ]; then echo 999999; else echo $((now - t)); fi
}

run_in_editor() {
  id="$(date +%s)-$$"
  rm -f "$EXCHANGE/done.txt" "$RESULT_JSON"
  printf '%s\n%s\n%s\nnew\n' "$id" "$TRIGGER" "$BRANCH" > "$EXCHANGE/request.tmp" && mv -f "$EXCHANGE/request.tmp" "$EXCHANGE/request.txt"
  say "Editor が開いているので、Editor に頼んで回す（コードとアセットを読み直してから回す）"
  waited=0
  while :; do
    if [ -f "$EXCHANGE/done.txt" ] && [ "$(sed -n 1p "$EXCHANGE/done.txt" | tr -d '\r')" = "$id" ]; then
      error=$(sed -n 2p "$EXCHANGE/done.txt" | tr -d '\r')
      rm -f "$EXCHANGE/done.txt"
      if [ -n "$error" ]; then report_could_not_run "$error"; fi
      [ -f "$RESULT_JSON" ] || report_could_not_run "Editor が結果のファイルを書かなかった"
      finish
    fi
    if [ "$waited" -ge "$TIMEOUT" ]; then
      rm -f "$EXCHANGE/request.txt"
      report_could_not_run "時間切れ: Editor が ${TIMEOUT}秒 答えなかった。Editor は止めていない"
      finish
    fi
    if [ "$(alive_age)" -gt "$GONE_SECONDS" ]; then
      rm -f "$EXCHANGE/request.txt"
      say "Editor が閉じたようなので、画面なしで回す"
      return 0
    fi
    sleep 1
    waited=$((waited + 1))
  done
}

# ── 画面なしで Unity を起動する ────────────────────────────────────

find_unity() {
  if [ -n "${UNITY_EDITOR:-}" ]; then printf '%s' "$UNITY_EDITOR"; return 0; fi
  v=$(sed -n 's/^m_EditorVersion: *//p' "$PROJECT/ProjectSettings/ProjectVersion.txt" | tr -d '\r ')
  roots="/c/Program Files/Unity/Hub/Editor|/Applications/Unity/Hub/Editor|$HOME/Unity/Hub/Editor"
  # Unity Hub で、決まった場所の外に入れたとき
  for s in "${APPDATA:-}/UnityHub/secondaryInstallPath.json" "$HOME/Library/Application Support/UnityHub/secondaryInstallPath.json" "$HOME/.config/UnityHub/secondaryInstallPath.json"; do
    [ -f "$s" ] || continue
    extra=$(sed -e 's/^"//' -e 's/"$//' -e 's#\\\\#/#g' "$s" | tr -d '\r\n')
    if [ -n "$extra" ] && command -v cygpath >/dev/null 2>&1; then extra=$(cygpath -u "$extra"); fi
    [ -z "$extra" ] || roots="$extra|$roots"
  done
  old_ifs=$IFS; IFS='|'
  for r in $roots; do
    for c in "$r/$v/Editor/Unity.exe" "$r/$v/Unity.app/Contents/MacOS/Unity" "$r/$v/Editor/Unity"; do
      if [ -x "$c" ]; then IFS=$old_ifs; printf '%s' "$c"; return 0; fi
    done
  done
  IFS=$old_ifs
  return 1
}

kill_tree() {
  if [ -r "/proc/$1/winpid" ]; then
    taskkill //PID "$(cat "/proc/$1/winpid")" //T //F >/dev/null 2>&1 || kill -9 "$1" 2>/dev/null
  else
    pkill -TERM -P "$1" 2>/dev/null; kill -TERM "$1" 2>/dev/null
    sleep 5
    pkill -KILL -P "$1" 2>/dev/null; kill -KILL "$1" 2>/dev/null
  fi
}

# 戻り値: Unity の終わりの番号。時間切れは 124
run_unity_once() {
  rm -f "$RESULT_JSON" "$UNITY_LOG"
  if [ -n "$SETTINGS" ]; then
    "$UNITY" -batchmode -nographics -projectPath "$(native "$PROJECT")" \
      -executeMethod KenChanTools.Checker.BatchEntry.Run -kctTrigger "$TRIGGER" -kctBranch "$BRANCH" \
      -kctSettings "$(native "$SETTINGS")" -logFile "$(native "$UNITY_LOG")" >/dev/null 2>&1 &
  else
    "$UNITY" -batchmode -nographics -projectPath "$(native "$PROJECT")" \
      -executeMethod KenChanTools.Checker.BatchEntry.Run -kctTrigger "$TRIGGER" -kctBranch "$BRANCH" \
      -logFile "$(native "$UNITY_LOG")" >/dev/null 2>&1 &
  fi
  pid=$!
  waited=0
  while kill -0 "$pid" 2>/dev/null; do
    if [ "$waited" -ge "$TIMEOUT" ]; then
      kill_tree "$pid"
      wait "$pid" 2>/dev/null
      return 124
    fi
    sleep 1
    waited=$((waited + 1))
  done
  wait "$pid"
}

license_failed() {
  grep -qiE "no valid unity (editor )?license|license is not active|not been activated|failed to (activate|update|validate) (the )?licen|licensing.*(has failed|initialization failed)" "$UNITY_LOG" 2>/dev/null
}

run_batch() {
  UNITY=$(find_unity) || {
    report_could_not_run "Unity が見つからない。この PC に、プロジェクトと同じ版の Unity を Unity Hub で入れる（場所が違うなら UNITY_EDITOR に渡す）"
    finish
  }
  tries=0
  while :; do
    tries=$((tries + 1))
    say "Unity を画面なしで起動して回す（初めての起動は時間がかかる。時間切れ ${TIMEOUT}秒）"
    run_unity_once
    rc=$?
    if [ "$rc" -eq 124 ]; then
      report_could_not_run "時間切れ: ${TIMEOUT}秒で終わらなかったので Unity を止めた。ログ: Logs/KenChanToolsChecker/unity.log"
      finish
    fi
    [ ! -f "$RESULT_JSON" ] || finish
    if grep -q "Scripts have compiler errors" "$UNITY_LOG" 2>/dev/null || grep -qE "\): error CS[0-9]+:" "$UNITY_LOG" 2>/dev/null; then
      report_compile_errors "$UNITY_LOG"
      finish
    fi
    if grep -qiE "another unity instance is running|multiple unity instances cannot open the same project" "$UNITY_LOG" 2>/dev/null; then
      report_could_not_run "このプロジェクトを開いている Unity があるが、答えない。その Unity を閉じるか、Checker のウィンドウが入っているか確かめる"
      finish
    fi
    if license_failed; then
      if [ "$tries" -lt 2 ]; then say "ライセンスの確かめに失敗したので、もう1度起動する"; sleep 5; continue; fi
      report_could_not_run "ライセンスの失敗。Unity Hub でサインインとライセンスを確かめる"
      finish
    fi
    report_could_not_run "結果のファイルが無い（Unity の終わりの番号 $rc）。ログ: Logs/KenChanToolsChecker/unity.log"
    finish
  done
}

# ── 本筋 ──────────────────────────────────────────────────────────

if [ "$(alive_age)" -le "$ALIVE_SECONDS" ]; then
  run_in_editor
fi
run_batch
