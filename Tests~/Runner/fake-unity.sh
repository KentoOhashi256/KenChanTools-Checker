#!/bin/sh
# test-check.sh で使う、偽の Unity。FAKE_MODE で動きを決める。
LOG=""; PROJECT=""
for a in "$@"; do
  case "$prev" in -logFile) LOG="$a" ;; -projectPath) PROJECT="$a" ;; esac
  prev="$a"
done
[ "$LOG" = "-" ] && LOG=/dev/stdout
echo "fake-unity $*" > "$LOG"
count() { n=$(cat "$FAKE_STATE" 2>/dev/null || echo 0); n=$((n + 1)); echo "$n" > "$FAKE_STATE"; echo "$n"; }
write_result() {
  d="$PROJECT/Logs/KenChanToolsChecker"; mkdir -p "$d"
  printf '{\n    "formatVersion": 1,\n    "exitCode": 1,\n    "summary": "偽物の結果"\n}\n' > "$d/result.json"
  printf 'KenChanTools Checker: 偽物の結果\n' > "$d/result.txt"
}
case "${FAKE_MODE:-ok}" in
  ok) write_result; exit 1 ;;
  compile)
    cat >> "$LOG" <<'EOF'
Assets\Scripts\Broken.cs(1,42): error CS0029: Cannot implicitly convert type 'string' to 'int'
Assets\Scripts\Broken.cs(1,42): error CS0029: Cannot implicitly convert type 'string' to 'int'
Assets\Scripts\Other.cs(3,9): error CS0103: The name "x" does not exist in the current context
Assets\Scripts\Warn.cs(2,1): warning CS0168: The variable 'e' is declared but never used
Scripts have compiler errors.
EOF
    exit 1 ;;
  license) count >/dev/null; echo "No valid Unity Editor license found. Please activate your license." >> "$LOG"; exit 1 ;;
  license-once)
    if [ "$(count)" -eq 1 ]; then echo "No valid Unity Editor license found." >> "$LOG"; exit 1; fi
    write_result; exit 1 ;;
  hang) echo $$ > "$FAKE_PIDFILE"; sleep 60; exit 0 ;;
  noresult) exit 0 ;;
  install) # git の URL で入れたパッケージを、1度開いたときに Library/PackageCache に置く
    c="$PROJECT/Library/PackageCache/com.kenchantools.checker@9z9z9z/Runner~"
    if [ ! -d "$c" ]; then mkdir -p "$c"; cp "$FAKE_INSTALL_FROM" "$c/check.sh"; exit 0; fi
    write_result; exit 1 ;;
  fail-if-called) echo "fake-unity が呼ばれた（呼ばれてはいけない）" >&2; exit 3 ;;
esac
