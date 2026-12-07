#!/bin/sh
# KenChanTools Checker の Gitea 用の本体。書き出した自動処理（.gitea/workflows/kenchantools-checker.yml）が、
# 受け口の決まったフォルダにプロジェクトを写した後で、Tools/KenChanToolsChecker/gitea.sh を通して呼ぶ。
#   sh <パッケージ>/Runner~/gitea.sh --project <Unity のプロジェクト>
# 受け取る環境変数（自動処理のファイルが渡す）:
#   KCT_API KCT_TOKEN KCT_REPO KCT_EVENT KCT_SHA KCT_PR KCT_BASE KCT_REF_NAME KCT_SERVER KCT_RUN_NUMBER
# すること:
#   1. 「いつ回すか」の設定を読む。PR ではマージ先のブランチの物、push では push されたコミットの物
#   2. どの行にも当てはまらなければ、Unity を起動しない。PR では4つとも「✓ 回していない」の印を付ける
#      （マージを止める設定で、印を待ち続けないように）。push では何も付けない
#   3. 当てはまれば check.sh で回し、チェックごとに印を付ける。PR で落ちた物があれば、コメントを1つ書く
#      （前に書いたコメントがあれば書き換える。全部通ったら「通った」に書き換える）
# PR と push が同じコミットで動くことがあるので、push の印は名前を分ける（PR の印を上書きしないように）
# Mac の古い bash（3.2）でも動くよう、新しい書き方は使わない。
set -u

PROJECT=""
while [ $# -gt 0 ]; do
  case "$1" in
    --project) PROJECT="$2"; shift 2 ;;
    *) echo "知らない引数: $1" >&2; exit 2 ;;
  esac
done
HERE="$(cd "$(dirname "$0")" && pwd)"
PROJECT=$(cd "${PROJECT:-.}" && pwd) || exit 2

for v in KCT_API KCT_TOKEN KCT_REPO KCT_EVENT KCT_SHA; do
  eval "val=\${$v:-}"
  [ -n "$val" ] || { echo "[KenChanTools Checker] $v が無い（自動処理のファイルが古いか、手で呼んだ）" >&2; exit 2; }
done
KCT_PR="${KCT_PR:-}"; KCT_BASE="${KCT_BASE:-}"; KCT_REF_NAME="${KCT_REF_NAME:-}"
KCT_SERVER="${KCT_SERVER:-}"; KCT_RUN_NUMBER="${KCT_RUN_NUMBER:-}"

say() { echo "[KenChanTools Checker] $*" >&2; }
# Temp/ は Unity が閉じるときに消すので、Logs/ の下に置く
WORKTMP="$PROJECT/Logs/KenChanToolsChecker/gitea"
mkdir -p "$WORKTMP"
SETTINGS_REL="ProjectSettings/KenChanToolsChecker/Settings.json"
RESULT_JSON="$PROJECT/Logs/KenChanToolsChecker/result.json"
RESULT_TXT="$PROJECT/Logs/KenChanToolsChecker/result.txt"
ALL_IDS="code-rules editmode missing-references scene-list"

check_name() {
  case "$1" in
    code-rules) echo "コードの規則" ;;
    editmode) echo "EditMode テスト" ;;
    missing-references) echo "参照切れ" ;;
    scene-list) echo "シーン一覧" ;;
  esac
}

# ── きっかけ・ブランチ・設定 ───────────────────────────────────────

case "$KCT_EVENT" in
  pull_request|pull_request_target)
    TRIGGER=pr; BRANCH="$KCT_BASE"
    # マージ先のブランチの設定を読む（PR の中身の設定で、自分のチェックを外せないように）
    prefix=$(git -C "$PROJECT" rev-parse --show-prefix 2>/dev/null)
    SETTINGS="$WORKTMP/settings-base.json"
    if ! git -C "$PROJECT" show "refs/remotes/origin/$KCT_BASE:$prefix$SETTINGS_REL" > "$SETTINGS" 2>/dev/null; then
      rm -f "$SETTINGS"; SETTINGS=""
    fi
    ;;
  push)
    TRIGGER=push; BRANCH="$KCT_REF_NAME"
    SETTINGS="$PROJECT/$SETTINGS_REL"; [ -f "$SETTINGS" ] || SETTINGS=""
    ;;
  *) say "このきっかけでは回さない: $KCT_EVENT"; exit 0 ;;
esac

# 設定の行に当てはまる物があるか。設定のファイルが無ければ、最初から入っている行（PR・Editor・AI で全部）
any_row_matches() {
  if [ -z "$SETTINGS" ]; then
    case "$TRIGGER" in pr|editor|ai) return 0 ;; *) return 1 ;; esac
  fi
  # Unity の JsonUtility が書いた形を、1行ずつの「ブランチ|きっかけ」にする
  tr -d '\r\n' < "$SETTINGS" | sed 's/.*"rows"[^[]*\[//' | tr '}' '\n' | while IFS= read -r row; do
    b=$(printf '%s' "$row" | sed -n 's/.*"branch" *: *"\([^"]*\)".*/\1/p')
    t=$(printf '%s' "$row" | sed -n 's/.*"trigger" *: *"\([^"]*\)".*/\1/p')
    [ -n "$t" ] || continue
    # チェックを1つも選んでいない行は、回す物が無いので数えない
    if printf '%s' "$row" | grep -q '"allChecks" *: *false' && printf '%s' "$row" | grep -q '"checks" *: *\[ *\]'; then continue; fi
    printf '%s|%s\n' "${b:-*}" "$t"
  done > "$WORKTMP/rows.txt"
  while IFS='|' read -r pattern trig; do
    [ "$trig" = "$TRIGGER" ] || continue
    # sh の case で * だけを「何でも」にする（Editor 側と同じ。? と [ は文字のまま比べる）
    pattern=$(printf '%s' "$pattern" | sed -e 's/\\/\\\\/g' -e 's/?/\\?/g' -e 's/\[/\\[/g')
    # shellcheck disable=SC2254
    case "$BRANCH" in $pattern) return 0 ;; esac
  done < "$WORKTMP/rows.txt"
  return 1
}

# ── Gitea の API ────────────────────────────────────────────────────

api() { # api <METHOD> <パス> [本文のファイル] … 本文の JSON を標準出力に出す。失敗は 1
  if [ -n "${3:-}" ]; then
    curl -sS -f -m 30 -X "$1" -H "Authorization: token $KCT_TOKEN" -H "Content-Type: application/json" \
      --data-binary "@$3" "$KCT_API$2"
  else
    curl -sS -f -m 30 -X "$1" -H "Authorization: token $KCT_TOKEN" "$KCT_API$2"
  fi
}

json_str() { printf '%s' "$1" | tr -d '\000-\037' | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g'; }

CONTEXT="Checker"; [ "$TRIGGER" = push ] && CONTEXT="Checker（push）"
TARGET_URL=""
[ -z "$KCT_SERVER" ] || [ -z "$KCT_RUN_NUMBER" ] || TARGET_URL="$KCT_SERVER/$KCT_REPO/actions/runs/$KCT_RUN_NUMBER"
POST_FAILED=0

# set_status <id> <success|failure|error|pending> <一言>
set_status() {
  desc=$(printf '%s' "$3" | cut -c1-120)
  printf '{"state":"%s","context":"%s / %s","description":"%s","target_url":"%s"}' \
    "$2" "$CONTEXT" "$(check_name "$1")" "$(json_str "$desc")" "$TARGET_URL" > "$WORKTMP/status.json"
  if ! api POST "/repos/$KCT_REPO/statuses/$KCT_SHA" "$WORKTMP/status.json" >/dev/null; then
    say "印を付けられなかった: $(check_name "$1")"
    POST_FAILED=1
  fi
}

# ── 本筋 ──────────────────────────────────────────────────────────

if ! any_row_matches; then
  say "「いつ回すか」の設定に当てはまる行が無いので、Unity は起動しない（きっかけ $TRIGGER・ブランチ ${BRANCH:-?}）"
  [ "$TRIGGER" = pr ] || exit 0
  for id in $ALL_IDS; do set_status "$id" success "回していない（設定で外した）"; done
  exit $POST_FAILED
fi

for id in $ALL_IDS; do set_status "$id" pending "回している…"; done

if [ -n "$SETTINGS" ]; then
  sh "$HERE/check.sh" --project "$PROJECT" --trigger "$TRIGGER" --branch "$BRANCH" --settings "$SETTINGS"
else
  sh "$HERE/check.sh" --project "$PROJECT" --trigger "$TRIGGER" --branch "$BRANCH"
fi
CHECK_CODE=$?

# result.json から、チェックごとの「id|状態|一言」を取り出す（全体の一言は results より前にあるので飛ばす）
sed -n '/"results"/,$p' "$RESULT_JSON" 2>/dev/null \
  | sed -n -e 's/^ *"id": *"\(.*\)",* *$/I|\1/p' -e 's/^ *"status": *"\(.*\)",* *$/S|\1/p' -e 's/^ *"summary": *"\(.*\)",* *$/M|\1/p' \
  | sed -e 's/\\"/"/g' -e 's/\\\\/\\/g' \
  | awk -F'|' '$1=="I"{id=$2} $1=="S"{st=$2} $1=="M"{print id "|" st "|" substr($0,3)}' > "$WORKTMP/results.txt"

if [ ! -s "$WORKTMP/results.txt" ]; then
  for id in $ALL_IDS; do set_status "$id" error "動かせなかった（結果のファイルが無い）"; done
  exit 1
fi

while IFS='|' read -r id status line; do
  case "$status" in
    passed) set_status "$id" success "$line" ;;
    failed) set_status "$id" failure "$line" ;;
    could_not_run) set_status "$id" error "$line" ;;
    *) set_status "$id" success "回していない（設定で外した）" ;;
  esac
done < "$WORKTMP/results.txt"

# ── PR のコメント（1つだけ。書き換えて使う）──────────────────────────

MARK="kct-checker-comment"
if [ "$TRIGGER" = pr ] && [ -n "$KCT_PR" ]; then
  existing=""
  if api GET "/repos/$KCT_REPO/issues/$KCT_PR/comments?limit=50" > "$WORKTMP/comments.json" 2>/dev/null; then
    existing=$(tr -d '\r\n' < "$WORKTMP/comments.json" | sed 's/},{"id":/}\
{"id":/g' | grep -F "$MARK" | head -n 1 | sed -n 's/^\[*{"id":\([0-9]*\).*/\1/p')
  fi
  short=$(printf '%s' "$KCT_SHA" | cut -c1-7)
  {
    echo "<!-- $MARK -->"
    if [ "$CHECK_CODE" -eq 0 ]; then
      echo "### ✓ KenChanTools Checker: $(sed -n '1s/^KenChanTools Checker: //p' "$RESULT_TXT")"
      echo
      echo "コミット $short で回した結果。前に落ちていた所は直りました。"
    else
      echo "### KenChanTools Checker: $(sed -n '1s/^KenChanTools Checker: //p' "$RESULT_TXT")"
      echo
      echo "コミット $short で回した結果。直して push すると、このコメントが書き換わります。"
      echo
      echo '```text'
      sed '1d' "$RESULT_TXT"
      echo '```'
    fi
  } > "$WORKTMP/comment.md"
  awk 'BEGIN{printf "{\"body\":\""} {gsub(/\\/,"\\\\"); gsub(/"/,"\\\""); gsub(/\t/,"\\t"); gsub(/\r/,""); printf "%s\\n", $0} END{printf "\"}"}' \
    "$WORKTMP/comment.md" > "$WORKTMP/comment.json"
  if [ -n "$existing" ]; then
    api PATCH "/repos/$KCT_REPO/issues/comments/$existing" "$WORKTMP/comment.json" >/dev/null || { say "コメントを書き換えられなかった"; POST_FAILED=1; }
  elif [ "$CHECK_CODE" -ne 0 ]; then
    api POST "/repos/$KCT_REPO/issues/$KCT_PR/comments" "$WORKTMP/comment.json" >/dev/null || { say "コメントを書けなかった"; POST_FAILED=1; }
  fi
fi

# 仕事そのものは、印とコメントを付けられたら成功にする（合否は4つの印で見る）
exit $POST_FAILED
