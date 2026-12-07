#!/bin/sh
# Runner~/gitea.sh の試験。Gitea の API の代わりに偽の curl を、check.sh の代わりに偽物を使う。
#   sh Tests~/Runner/test-gitea.sh
# Gitea も Unity も要らない。本物の Gitea での確かめは、試し用のリポジトリで PR を出して行う。
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
WORK="${TMPDIR:-/tmp}/kct-gitea-test-$$"
PASS=0; FAIL=0

ok() { PASS=$((PASS + 1)); echo "  ok   $1"; }
ng() { FAIL=$((FAIL + 1)); echo "  NG   $1"; }
expect_code() { if [ "$2" = "$3" ]; then ok "$1（終わりの番号 $3）"; else ng "$1: 終わりの番号 $2（待っていたのは $3）"; fi; }
expect_in() { if grep -qF -- "$2" "$3" 2>/dev/null; then ok "$1"; else ng "$1: 「$2」が $3 に無い"; fi; }
expect_not_in() { if grep -qF -- "$2" "$3" 2>/dev/null; then ng "$1: 「$2」が $3 にある"; else ok "$1"; fi; }
expect_count() { n=$(grep -cF -- "$2" "$3" 2>/dev/null); n=${n:-0}; if [ "$n" = "$4" ]; then ok "$1（$4回）"; else ng "$1: $n回（待っていたのは $4回）"; fi; }
no_file() { if [ -e "$2" ]; then ng "$1: $2 がある"; else ok "$1"; fi; }

mkdir -p "$WORK/bin" "$WORK/runner"
# 本体は自分のいる所の check.sh を呼ぶので、写した本体の隣に偽の check.sh を置く
cp "$HERE/../../Runner~/gitea.sh" "$WORK/runner/gitea.sh"

# 偽の curl: 呼ばれ方を curl.log に、送った本文を bodies/ に残す
cat > "$WORK/bin/curl" <<'EOF'
#!/bin/sh
method=GET; data=""; url=""
while [ $# -gt 0 ]; do
  case "$1" in
    -X) method="$2"; shift 2 ;;
    --data-binary) data="${2#@}"; shift 2 ;;
    -H|-m) shift 2 ;;
    -*) shift ;;
    *) url="$1"; shift ;;
  esac
done
n=$(ls "$FAKE_DIR/bodies" 2>/dev/null | wc -l | tr -d ' '); n=$((n + 1))
mkdir -p "$FAKE_DIR/bodies"
if [ -n "$data" ]; then cp "$data" "$FAKE_DIR/bodies/$n.json"; else : > "$FAKE_DIR/bodies/$n.json"; fi
echo "$method $url #$n" >> "$FAKE_DIR/curl.log"
[ "${FAKE_CURL_FAIL:-0}" = 1 ] && exit 22
case "$method $url" in
  "GET "*"/comments"*) cat "${FAKE_COMMENTS:-/dev/null}" 2>/dev/null || echo "[]" ;;
  *) echo "{}" ;;
esac
EOF

# 偽の check.sh: 呼ばれ方を残し、FAKE_RESULT の結果を書いて FAKE_CODE で終わる
cat > "$WORK/runner/check.sh" <<'EOF'
#!/bin/sh
echo "$*" > "$FAKE_DIR/check-args.txt"
while [ $# -gt 0 ]; do case "$1" in --project) P="$2"; shift 2 ;; *) shift ;; esac; done
[ "${FAKE_RESULT:-}" = none ] && exit 2
mkdir -p "$P/Logs/KenChanToolsChecker"
cp "$FAKE_RESULT.json" "$P/Logs/KenChanToolsChecker/result.json"
cp "$FAKE_RESULT.txt" "$P/Logs/KenChanToolsChecker/result.txt"
exit "${FAKE_CODE:-0}"
EOF
chmod +x "$WORK/bin/curl" "$WORK/runner/check.sh"

# 結果の見本
result() { # result <名前> <終わりの番号> <id:状態:一言> ...
  f="$WORK/$1"; code="$2"; shift 2
  { printf '{\n    "formatVersion": 1,\n    "exitCode": %s,\n    "summary": "全体の一言",\n    "results": [\n' "$code"
    first=1
    for r in "$@"; do
      id=${r%%:*}; rest=${r#*:}; st=${rest%%:*}; msg=${rest#*:}
      [ $first = 1 ] || printf ',\n'; first=0
      printf '        {\n            "id": "%s",\n            "name": "名前",\n            "status": "%s",\n            "summary": "%s",\n            "detailCount": 1,\n            "details": [\n                {\n                    "title": "見出し",\n                    "message": "詳しく",\n                    "path": "Assets/A.cs",\n                    "line": 3\n                }\n            ]\n        }' "$id" "$st" "$msg"
    done
    printf '\n    ]\n}\n'; } > "$f.json"
  { echo "KenChanTools Checker: 全体の一言"; for r in "$@"; do echo "✗ ${r%%:*}"; echo "    見出し (Assets/A.cs:3) … 詳しく"; done; } > "$f.txt"
}
result fail 1 'code-rules:failed:使ってはいけない命令 1件' 'editmode:passed:3件 通った' 'missing-references:could_not_run:動かせなかった（"時間切れ"）' 'scene-list:skipped:回していない'
result pass 0 'code-rules:passed:問題なし' 'editmode:passed:3件 通った' 'missing-references:passed:問題なし' 'scene-list:passed:問題なし'

settings() { # settings <ファイル> <ブランチ:きっかけ[:checks]> ...
  f="$1"; shift
  { printf '{\n    "formatVersion": 1,\n    "rows": [\n'; first=1
    for r in "$@"; do
      b=${r%%:*}; rest=${r#*:}; t=${rest%%:*}; c=""; [ "$rest" = "$t" ] || c=${rest#*:}
      [ $first = 1 ] || printf ',\n'; first=0
      if [ -z "$c" ]; then all=true; list='[]'; elif [ "$c" = none ]; then all=false; list='[]'; else all=false; list="[
                \"$c\"
            ]"; fi
      printf '        {\n            "branch": "%s",\n            "trigger": "%s",\n            "allChecks": %s,\n            "checks": %s\n        }' "$b" "$t" "$all" "$list"
    done
    printf '\n    ]\n}\n'; } > "$f"
}

# リポジトリ（Unity のプロジェクトは Sample/ の下）。マージ先のブランチの設定は origin/<ブランチ> に置く
# new_repo <名前> <マージ先> [設定の行 ...]（行が無ければ、マージ先に設定のファイルを置かない）
new_repo() {
  R="$WORK/$1"; P="$R/Sample"; base="$2"; shift 2
  mkdir -p "$P/ProjectSettings/KenChanToolsChecker"
  git -C "$R" init -q; git -C "$R" config core.autocrlf false
  git -C "$R" config user.email t@example.invalid; git -C "$R" config user.name t
  if [ $# -gt 0 ]; then settings "$P/ProjectSettings/KenChanToolsChecker/Settings.json" "$@"; else echo keep > "$P/keep.txt"; fi
  git -C "$R" add -A; git -C "$R" commit -q -m base
  git -C "$R" update-ref "refs/remotes/origin/$base" HEAD
}

run_gitea() { # 環境変数は呼ぶ側で足す
  rm -rf "$WORK/fake"; mkdir -p "$WORK/fake"
  PATH="$WORK/bin:$PATH" FAKE_DIR="$WORK/fake" KCT_API="http://gitea.invalid/api/v1" KCT_TOKEN=secret-token \
    KCT_REPO="owner/repo" KCT_SHA=abc1234567 KCT_SERVER="http://gitea.invalid" KCT_RUN_NUMBER=7 \
    sh "$WORK/runner/gitea.sh" --project "$P" >"$WORK/out.txt" 2>&1
}
LOG="$WORK/fake/curl.log"
bodies_are_json() {
  command -v node >/dev/null 2>&1 || return 0
  bad=""
  for b in "$WORK"/fake/bodies/*.json; do
    [ -s "$b" ] || continue
    node -e 'JSON.parse(require("fs").readFileSync(process.argv[1],"utf8"))' "$b" 2>/dev/null || bad="$bad $(basename "$b")"
  done
  if [ -z "$bad" ]; then ok "$1: 送った本文は全部 JSON として読める"; else ng "$1: JSON として読めない本文:$bad"; fi
}
body_of() { cat "$WORK/fake/bodies/$(grep -F -- "$1" "$LOG" | tail -n 1 | sed 's/.*#//').json" 2>/dev/null; }

echo "■ PR: マージ先に設定のファイルが無い（最初から入っている行で回す）"
new_repo pr-default develop
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 run_gitea; c=$?
expect_code "印とコメントを付けられたら成功" "$c" 0
expect_in "きっかけは pr、ブランチはマージ先" "--trigger pr --branch develop" "$WORK/fake/check-args.txt"
expect_not_in "設定のファイルを渡さない" "--settings" "$WORK/fake/check-args.txt"
expect_count "印は 4つ×2回（回している・結果）" "POST http://gitea.invalid/api/v1/repos/owner/repo/statuses/abc1234567" "$LOG" 8
expect_in "落ちた → failure" '"state":"failure","context":"Checker / コードの規則","description":"使ってはいけない命令 1件"' "$WORK/fake/bodies/5.json"
expect_in "通った → success" '"state":"success","context":"Checker / EditMode テスト"' "$WORK/fake/bodies/6.json"
expect_in "動かせなかった → error（\" も崩れない）" '"state":"error","context":"Checker / 参照切れ","description":"動かせなかった（\"時間切れ\"）"' "$WORK/fake/bodies/7.json"
expect_in "回していない → success" '"state":"success","context":"Checker / シーン一覧","description":"回していない（設定で外した）"' "$WORK/fake/bodies/8.json"
expect_in "印から仕事のページへ" '"target_url":"http://gitea.invalid/owner/repo/actions/runs/7"' "$WORK/fake/bodies/8.json"
expect_in "前のコメントを探す" "GET http://gitea.invalid/api/v1/repos/owner/repo/issues/5/comments?limit=50" "$LOG"
expect_in "落ちたのでコメントを書く" "POST http://gitea.invalid/api/v1/repos/owner/repo/issues/5/comments" "$LOG"
expect_in "コメントに結果が入る" "見出し (Assets/A.cs:3)" "$WORK/fake/bodies/10.json"
expect_in "コメントに目印" "kct-checker-comment" "$WORK/fake/bodies/10.json"
expect_in "コメントにコミット" "コミット abc1234" "$WORK/fake/bodies/10.json"
expect_not_in "鍵を出力に出さない" "secret-token" "$WORK/out.txt"
bodies_are_json "PR"

echo "■ PR: 前のコメントがあれば書き換える"
cat > "$WORK/comments.json" <<'EOF'
[{"id":11,"body":"ほかの人のコメント","user":{"login":"a"}},{"id":42,"body":"<!-- kct-checker-comment -->\n前の結果","user":{"login":"gitea-actions"}}]
EOF
# Gitea は < > を < > で返すことがあるので、どちらでも見つける
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 FAKE_COMMENTS="$WORK/comments.json" run_gitea
expect_in "同じコメントを書き換える" "PATCH http://gitea.invalid/api/v1/repos/owner/repo/issues/comments/42" "$LOG"
expect_not_in "新しく書かない" "POST http://gitea.invalid/api/v1/repos/owner/repo/issues/5/comments" "$LOG"

echo "■ PR: 全部通ったら、前のコメントを「直った」に書き換える"
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/pass" FAKE_CODE=0 FAKE_COMMENTS="$WORK/comments.json" run_gitea
expect_in "書き換える" "PATCH http://gitea.invalid/api/v1/repos/owner/repo/issues/comments/42" "$LOG"
expect_in "直った文" "前に落ちていた所は直りました" "$WORK/fake/bodies/10.json"
bodies_are_json "通った PR"

echo "■ PR: 全部通って、前のコメントも無いなら書かない"
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/pass" FAKE_CODE=0 run_gitea
expect_not_in "POST しない" "POST http://gitea.invalid/api/v1/repos/owner/repo/issues/5/comments" "$LOG"
expect_not_in "PATCH しない" "PATCH" "$LOG"

echo "■ PR: マージ先の設定で PR を外していたら、Unity を起動せず「回していない」"
new_repo pr-off develop '*:editor' '*:ai'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 run_gitea; c=$?
expect_code "成功" "$c" 0
no_file "check.sh を呼ばない" "$WORK/fake/check-args.txt"
expect_count "印は4つだけ" "/statuses/" "$LOG" 4
expect_in "回していない" '"state":"success","context":"Checker / シーン一覧","description":"回していない（設定で外した）"' "$WORK/fake/bodies/4.json"
expect_not_in "コメントを書かない" "comments" "$LOG"

echo "■ PR: PR の中で設定を変えても、マージ先の設定を使う"
# マージ先（origin/develop）では PR で回す。PR の作業のファイルでは PR の行を消す
new_repo pr-base-wins develop '*:pr'
settings "$P/ProjectSettings/KenChanToolsChecker/Settings.json" '*:editor'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 run_gitea
expect_in "回す" "--trigger pr --branch develop" "$WORK/fake/check-args.txt"
expect_in "マージ先の設定を渡す" "--settings $P/Logs/KenChanToolsChecker/gitea/settings-base.json" "$WORK/fake/check-args.txt"
expect_in "渡した設定はマージ先の物" '"trigger": "pr"' "$P/Logs/KenChanToolsChecker/gitea/settings-base.json"

echo "■ PR: ブランチの形（release/*）"
new_repo pr-pattern release/1.0 'main:pr' 'release/*:pr'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=release/1.0 FAKE_RESULT="$WORK/pass" FAKE_CODE=0 run_gitea
expect_in "release/* に当てはまる" "--branch release/1.0" "$WORK/fake/check-args.txt"
new_repo pr-pattern2 develop 'main:pr' 'release/*:pr' 'rel?ase:pr'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/pass" FAKE_CODE=0 run_gitea
no_file "当てはまらなければ回さない" "$WORK/fake/check-args.txt"
new_repo pr-pattern3 release develop 'rel?ase:pr'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=release FAKE_RESULT="$WORK/pass" FAKE_CODE=0 run_gitea
no_file "? は文字のまま比べる（Editor 側と同じ）" "$WORK/fake/check-args.txt"

echo "■ PR: チェックを1つも選んでいない行は数えない"
new_repo pr-none develop '*:pr:none'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/pass" FAKE_CODE=0 run_gitea
no_file "回さない" "$WORK/fake/check-args.txt"
new_repo pr-one develop '*:pr:editmode'
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/pass" FAKE_CODE=0 run_gitea
expect_in "1つ選んでいれば回す" "--trigger pr" "$WORK/fake/check-args.txt"

echo "■ push: push の行が無ければ、何もしない"
new_repo push-none develop '*:pr' '*:editor'
KCT_EVENT=push KCT_REF_NAME=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 run_gitea; c=$?
expect_code "成功" "$c" 0
no_file "check.sh を呼ばない" "$WORK/fake/check-args.txt"
no_file "印も付けない（PR の印を上書きしない）" "$LOG"

echo "■ push: push の行があれば回し、印の名前を分ける"
new_repo push-on develop 'develop:push'
KCT_EVENT=push KCT_REF_NAME=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 run_gitea
expect_in "きっかけは push、ブランチは push した物" "--trigger push --branch develop --settings $P/ProjectSettings/KenChanToolsChecker/Settings.json" "$WORK/fake/check-args.txt"
expect_in "印の名前は Checker（push）" '"context":"Checker（push） / コードの規則"' "$WORK/fake/bodies/5.json"
expect_not_in "コメントは書かない" "comments" "$LOG"
bodies_are_json "push"

echo "■ 結果のファイルが無い"
new_repo noresult develop
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT=none run_gitea; c=$?
expect_code "失敗" "$c" 1
expect_in "動かせなかった印" '"state":"error","context":"Checker / コードの規則","description":"動かせなかった（結果のファイルが無い）"' "$WORK/fake/bodies/5.json"

echo "■ Gitea に届かない"
KCT_EVENT=pull_request KCT_PR=5 KCT_BASE=develop FAKE_RESULT="$WORK/fail" FAKE_CODE=1 FAKE_CURL_FAIL=1 run_gitea; c=$?
expect_code "失敗" "$c" 1
expect_in "理由を出す" "印を付けられなかった" "$WORK/out.txt"

echo "■ 呼ばれ方がおかしい"
PATH="$WORK/bin:$PATH" FAKE_DIR="$WORK/fake" KCT_API=x KCT_TOKEN=x KCT_REPO=x KCT_EVENT=pull_request \
  sh "$WORK/runner/gitea.sh" --project "$P" >"$WORK/out.txt" 2>&1; c=$?
expect_code "環境変数が足りなければ動かせなかった" "$c" 2
expect_in "足りない物を言う" "KCT_SHA が無い" "$WORK/out.txt"
KCT_EVENT=schedule run_gitea; c=$?
expect_code "知らないきっかけは何もしない" "$c" 0

echo "■ 入口: 名前で本体を選ぶ"
L="$WORK/launch/Tools/KenChanToolsChecker"; mkdir -p "$L" "$WORK/launch/Packages/com.kenchantools.checker/Runner~"
cp "$HERE/../../Runner~/launcher.sh" "$L/gitea.sh"; cp "$HERE/../../Runner~/launcher.sh" "$L/check.sh"
printf '#!/bin/sh\necho "gitea-body $*"\n' > "$WORK/launch/Packages/com.kenchantools.checker/Runner~/gitea.sh"
printf '#!/bin/sh\necho "check-body $*"\n' > "$WORK/launch/Packages/com.kenchantools.checker/Runner~/check.sh"
sh "$L/gitea.sh" > "$WORK/out.txt" 2>&1
expect_in "gitea.sh → 本体の gitea.sh" "gitea-body --project" "$WORK/out.txt"
sh "$L/check.sh" --timeout 5 > "$WORK/out.txt" 2>&1
expect_in "check.sh → 本体の check.sh（引数も渡す）" "check-body --project $WORK/launch --timeout 5" "$WORK/out.txt"

rm -rf "$WORK"
echo
echo "通った $PASS ・ 落ちた $FAIL"
[ "$FAIL" -eq 0 ]
