#!/bin/sh
# Runner~/check.sh の試験。本物の Unity の代わりに、決まった動きをする偽物（fake-unity.sh）を使う。
#   sh Tests~/Runner/test-check.sh
# Unity が要らないので数十秒で終わる。本物の Unity での確かめは Tests~/Fixtures の見本で行う。
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
CHECK="$HERE/../../Runner~/check.sh"
LAUNCHER="$HERE/../../Runner~/launcher.sh"
WORK="${TMPDIR:-/tmp}/kct-runner-test-$$"
PASS=0; FAIL=0

ok() { PASS=$((PASS + 1)); echo "  ok   $1"; }
ng() { FAIL=$((FAIL + 1)); echo "  NG   $1"; }
expect_code() { if [ "$2" = "$3" ]; then ok "$1（終わりの番号 $3）"; else ng "$1: 終わりの番号 $2（待っていたのは $3）"; fi; }
expect_in() { if grep -qF -- "$2" "$3" 2>/dev/null; then ok "$1"; else ng "$1: 「$2」が $3 に無い"; fi; }
expect_not_in() { if grep -qF -- "$2" "$3" 2>/dev/null; then ng "$1: 「$2」が $3 にある"; else ok "$1"; fi; }
json_ok() {
  if command -v node >/dev/null 2>&1; then
    if node -e 'JSON.parse(require("fs").readFileSync(process.argv[1],"utf8"))' "$1" 2>/dev/null; then ok "$2: JSON として読める"; else ng "$2: JSON として読めない"; fi
  fi
}

new_project() {
  P="$WORK/$1"
  mkdir -p "$P/ProjectSettings" "$P/Temp/KenChanToolsChecker"
  printf 'm_EditorVersion: 6000.3.6f1\n' > "$P/ProjectSettings/ProjectVersion.txt"
}
R() { echo "$P/Logs/KenChanToolsChecker/$1"; }

export UNITY_EDITOR="$HERE/fake-unity.sh"
mkdir -p "$WORK"

echo "■ 画面なし: Unity が結果を書いた"
new_project batch-ok
FAKE_MODE=ok sh "$CHECK" --project "$P" --branch main >"$WORK/out.txt" 2>&1; c=$?
expect_code "結果の番号をそのまま返す" "$c" 1
expect_in "結果の文を出す" "偽物の結果" "$WORK/out.txt"
expect_in "ブランチを Unity に渡す" "-kctBranch main" "$(R unity.log)"
FAKE_MODE=ok sh "$CHECK" --project "$P" --trigger pr --branch develop --settings "$P/base.json" >/dev/null 2>&1
expect_in "設定のファイルを Unity に渡す" "-kctSettings" "$(R unity.log)"
expect_in "きっかけを Unity に渡す" "-kctTrigger pr" "$(R unity.log)"

echo "■ 画面なし: コンパイルエラー"
new_project compile
FAKE_MODE=compile sh "$CHECK" --project "$P" >/dev/null 2>&1; c=$?
expect_code "落ちた扱い" "$c" 1
expect_in "コードの規則が ✗ で件数つき" "✗ コードの規則 … コンパイルエラー 2件" "$(R result.txt)"
expect_in "場所（ファイルと行）が出る" "コンパイルエラー CS0029 (Assets/Scripts/Broken.cs:1) … Cannot implicitly convert type 'string' to 'int'" "$(R result.txt)"
expect_in "ほかの3つは動かせなかった" "! 参照切れ … 動かせなかった（コンパイルエラー）" "$(R result.txt)"
expect_in "全体の一言" "4つ中 1つ落ちた・3つ動かせなかった" "$(R result.json)"
expect_in "JSON の場所" '"path": "Assets/Scripts/Broken.cs", "line": 1' "$(R result.json)"
json_ok "$(R result.json)" "コンパイルエラーの結果"

echo "■ 画面なし: ライセンスの失敗は1回だけやり直す"
new_project license-once
FAKE_MODE=license-once FAKE_STATE="$WORK/license-once.count" sh "$CHECK" --project "$P" >/dev/null 2>&1; c=$?
expect_code "2回目で通る" "$c" 1
new_project license-always
FAKE_MODE=license FAKE_STATE="$WORK/license.count" sh "$CHECK" --project "$P" >/dev/null 2>&1; c=$?
expect_code "2回とも失敗なら動かせなかった" "$c" 2
expect_in "理由はライセンス" "動かせなかった（ライセンスの失敗" "$(R result.txt)"
expect_in "起動は2回まで" "2" "$WORK/license.count"
json_ok "$(R result.json)" "ライセンスの結果"

echo "■ 画面なし: 時間切れで Unity を止める"
new_project hang
start=$(date +%s)
FAKE_MODE=hang FAKE_PIDFILE="$WORK/hang.pid" sh "$CHECK" --project "$P" --timeout 3 >/dev/null 2>&1; c=$?
took=$(( $(date +%s) - start ))
expect_code "動かせなかった" "$c" 2
expect_in "理由は時間切れ" "時間切れ: 3秒で終わらなかったので Unity を止めた" "$(R result.txt)"
if [ "$took" -lt 20 ]; then ok "待ちすぎない（${took}秒）"; else ng "待ちすぎた（${took}秒）"; fi
sleep 1
if [ -f "$WORK/hang.pid" ] && kill -0 "$(cat "$WORK/hang.pid")" 2>/dev/null; then ng "偽の Unity が止まっていない"; else ok "偽の Unity は止まった"; fi

echo "■ 画面なし: 結果のファイルが無い"
new_project noresult
FAKE_MODE=noresult sh "$CHECK" --project "$P" >/dev/null 2>&1; c=$?
expect_code "動かせなかった" "$c" 2
expect_in "理由" "結果のファイルが無い（Unity の終わりの番号 0）" "$(R result.txt)"

echo "■ 画面なし: Unity が見つからない"
new_project nounity
# 試す PC に本物の Unity があると見つかってしまうので、版を存在しない物にする
printf 'm_EditorVersion: 1.0.0f1\n' > "$P/ProjectSettings/ProjectVersion.txt"
UNITY_EDITOR="" HOME="$WORK/nohome" APPDATA="$WORK/nohome" sh "$CHECK" --project "$P" >/dev/null 2>&1; c=$?
expect_code "動かせなかった" "$c" 2
expect_in "理由" "Unity が見つからない" "$(R result.txt)"

echo "■ Editor が開いている: 頼んで、Editor が結果を書く"
new_project editor-ok
date +%s > "$P/Temp/KenChanToolsChecker/editor.alive"
sh "$HERE/fake-editor.sh" "$P" ok &
FAKE_MODE=fail-if-called sh "$CHECK" --project "$P" --trigger ai --branch dev >"$WORK/out.txt" 2>&1; c=$?
wait
expect_code "Editor の結果の番号" "$c" 0
expect_in "Editor の結果を出す" "偽の Editor の結果" "$WORK/out.txt"
expect_in "頼みにきっかけとブランチが入る" "ai dev" "$P/request.seen"
expect_not_in "画面なしの Unity は起動しない" "fake-unity" "$WORK/out.txt"

echo "■ Editor が開いている: 保存していないシーンで断られる"
new_project editor-refuse
date +%s > "$P/Temp/KenChanToolsChecker/editor.alive"
sh "$HERE/fake-editor.sh" "$P" refuse &
FAKE_MODE=fail-if-called sh "$CHECK" --project "$P" >/dev/null 2>&1; c=$?
wait
expect_code "動かせなかった" "$c" 2
expect_in "Editor の理由を出す" "動かせなかった（Editor に保存していないシーンがあるので回せない" "$(R result.txt)"
json_ok "$(R result.json)" "断られた結果"

echo "■ Editor が開いている: 答えないまま時間切れ"
new_project editor-silent
sh "$HERE/fake-editor.sh" "$P" silent &
sleep 1
FAKE_MODE=fail-if-called sh "$CHECK" --project "$P" --timeout 3 >/dev/null 2>&1; c=$?
touch "$P/stop"; wait
expect_code "動かせなかった" "$c" 2
expect_in "理由" "時間切れ: Editor が 3秒 答えなかった。Editor は止めていない" "$(R result.txt)"
if [ -f "$P/Temp/KenChanToolsChecker/request.txt" ]; then ng "頼みのファイルが残った"; else ok "頼みのファイルを片付けた"; fi

echo "■ Editor が頼んだ後に閉じたら、画面なしで回す"
new_project editor-gone
date +%s > "$P/Temp/KenChanToolsChecker/editor.alive"
FAKE_MODE=ok KCT_GONE_SECONDS=2 sh "$CHECK" --project "$P" >"$WORK/out.txt" 2>&1; c=$?
expect_code "画面なしの結果" "$c" 1
expect_in "画面なしに切り替えたと言う" "Editor が閉じたようなので" "$WORK/out.txt"

echo "■ 古い「生きている」の印では、Editor が開いているとみなさない"
new_project stale
echo $(( $(date +%s) - 600 )) > "$P/Temp/KenChanToolsChecker/editor.alive"
FAKE_MODE=ok sh "$CHECK" --project "$P" >"$WORK/out.txt" 2>&1; c=$?
expect_code "画面なしで回る" "$c" 1
expect_not_in "Editor に頼まない" "Editor に頼んで" "$WORK/out.txt"

echo "■ 書き出したコマンドが、パッケージの本体を見つけて呼ぶ"
new_project launcher
mkdir -p "$P/Tools/KenChanToolsChecker" "$P/Packages/com.kenchantools.checker/Runner~"
cp "$LAUNCHER" "$P/Tools/KenChanToolsChecker/check.sh"
cp "$CHECK" "$P/Packages/com.kenchantools.checker/Runner~/check.sh"
FAKE_MODE=ok sh "$P/Tools/KenChanToolsChecker/check.sh" --branch x >/dev/null 2>&1; c=$?
expect_code "Packages の下の本体" "$c" 1
rm -rf "$P/Packages/com.kenchantools.checker"
mkdir -p "$P/Library/PackageCache/com.kenchantools.checker@1a2b3c/Runner~"
cp "$CHECK" "$P/Library/PackageCache/com.kenchantools.checker@1a2b3c/Runner~/check.sh"
FAKE_MODE=ok sh "$P/Tools/KenChanToolsChecker/check.sh" >/dev/null 2>&1; c=$?
expect_code "git で入れた物（Library/PackageCache）" "$c" 1
rm -rf "$P/Library"
FAKE_MODE=noresult sh "$P/Tools/KenChanToolsChecker/check.sh" >"$WORK/out.txt" 2>&1; c=$?
expect_code "中身がまだ無い" "$c" 2
expect_in "Unity で1度開くように言う" "Unity でこのプロジェクトを1度開いてから" "$WORK/out.txt"
FAKE_MODE=install FAKE_INSTALL_FROM="$CHECK" sh "$P/Tools/KenChanToolsChecker/check.sh" >"$WORK/out.txt" 2>&1; c=$?
expect_code "中身が無ければ Unity で1度開いて、置かれた本体で回す" "$c" 1
expect_in "1度開くと言う" "画面なしで1度開く" "$WORK/out.txt"

rm -rf "$WORK"
echo
echo "通った $PASS ・ 落ちた $FAIL"
[ "$FAIL" -eq 0 ]
