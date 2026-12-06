#!/bin/sh
# 完了の条件 A で使う「わざと壊した見本のプロジェクト」を作る。
#   sh make-fixture.sh <作る場所> [broken|clean|compile-error|no-tests|hang]
# broken        : 落ちるテスト・消えたスクリプト・切れた参照・無いシーンと重なったシーン・使ってはいけない命令
# clean         : 上を全部直した物（4つとも ✓ になるはず）
# compile-error : broken にコンパイルエラーを足した物
# no-tests      : clean からテストを抜いた物（EditMode が「✓ テストなし」になるはず）
# hang          : clean に終わらないテストを足した物（AI 用のコマンドの時間切れを確かめる）
# 環境変数 UNITY_EDITOR に Unity の本体を渡せる。無ければ Unity Hub の決まった場所から探す。
set -eu
DEST="$1"
VARIANT="${2:-broken}"
HERE="$(cd "$(dirname "$0")" && pwd)"
PKG="$(cd "$HERE/../.." && pwd)"
VERSION="6000.3.6f1"

if [ -z "${UNITY_EDITOR:-}" ]; then
  for c in "/c/Program Files/Unity/Hub/Editor/$VERSION/Editor/Unity.exe" \
           "/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity"; do
    if [ -x "$c" ]; then UNITY_EDITOR="$c"; break; fi
  done
fi
[ -n "${UNITY_EDITOR:-}" ] || { echo "Unity $VERSION が見つからない。UNITY_EDITOR に場所を渡す" >&2; exit 2; }

native() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else printf '%s' "$1"; fi; }

[ ! -e "$DEST" ] || { echo "もうある: $DEST" >&2; exit 2; }
mkdir -p "$(dirname "$DEST")"
"$UNITY_EDITOR" -batchmode -nographics -quit -createProject "$(native "$DEST")" -logFile "$(native "$DEST.create.log")"

# パッケージ（この Checker）とテストの仕組みを足す
node -e '
const fs=require("fs");const f=process.argv[1];const m=JSON.parse(fs.readFileSync(f));
m.dependencies["com.kenchantools.checker"]="file:"+process.argv[2];
m.dependencies["com.unity.test-framework"]="1.6.0";
fs.writeFileSync(f,JSON.stringify(m,null,2));' "$DEST/Packages/manifest.json" "$(native "$PKG")"

mkdir -p "$DEST/Assets/Scripts" "$DEST/Assets/Editor" "$DEST/Assets/Tests/EditMode" "$DEST/ProjectSettings/KenChanToolsChecker"
cp "$HERE/files/DoomedBehaviour.cs" "$DEST/Assets/Scripts/"
cp "$HERE/files/FixtureBuilder.cs" "$DEST/Assets/Editor/"
cp "$HERE/files/SampleTests.asmdef" "$HERE/files/SampleTests.cs" "$DEST/Assets/Tests/EditMode/"
"$UNITY_EDITOR" -batchmode -nographics -projectPath "$(native "$DEST")" -executeMethod FixtureBuilder.Build -logFile "$(native "$DEST.build.log")"

# 消して、参照切れを作る
rm -f "$DEST/Assets/Scripts/DoomedBehaviour.cs" "$DEST/Assets/Scripts/DoomedBehaviour.cs.meta"
rm -rf "$DEST/Assets/Doomed" "$DEST/Assets/Doomed.meta"
rm -f "$DEST/Assets/Editor/FixtureBuilder.cs" "$DEST/Assets/Editor/FixtureBuilder.cs.meta"
cp "$HERE/files/UsesBanned.cs" "$DEST/Assets/Scripts/"
printf '# 見本の一覧\nUnityEngine.Input.GetKey ; 新しい Input System を使う\n' > "$DEST/ProjectSettings/KenChanToolsChecker/BannedApi.txt"

fix_all() {
  sed -i.bak 's/Assert.AreEqual(1, 2, "わざと落とす")/Assert.AreEqual(2, 2)/' "$DEST/Assets/Tests/EditMode/SampleTests.cs" && rm -f "$DEST/Assets/Tests/EditMode/SampleTests.cs.bak"
  rm -f "$DEST/Assets/Scripts/UsesBanned.cs"
  # Main.unity から壊れた2つを除いた、問題のないシーン一覧にする
  rm -f "$DEST/Assets/Scenes/Main.unity" "$DEST/Assets/Scenes/Main.unity.meta"
  node -e '
const fs=require("fs");const f=process.argv[1];let s=fs.readFileSync(f,"utf8");
const lines=s.split("\n");const out=[];
for(let i=0;i<lines.length;i++){const l=lines[i];
  if(/^  - enabled: 1$/.test(l)&&i+1<lines.length&&/path: Assets\/Scenes\/(Main|Removed)\.unity/.test(lines[i+1])){i+=2;continue;}
  out.push(l);}
fs.writeFileSync(f,out.join("\n"));' "$DEST/ProjectSettings/EditorBuildSettings.asset"
}

case "$VARIANT" in
  broken) ;;
  clean) fix_all ;;
  no-tests) fix_all; rm -rf "$DEST/Assets/Tests" "$DEST/Assets/Tests.meta" ;;
  hang) fix_all; cp "$HERE/files/HangTests.cs" "$DEST/Assets/Tests/EditMode/" ;;
  compile-error) printf 'public class Broken { void M() { int x = "s"; } }\n' > "$DEST/Assets/Scripts/Broken.cs" ;;
  *) echo "知らない種類: $VARIANT" >&2; exit 2 ;;
esac
echo "作った: $DEST（$VARIANT）"
