# Gitea で PR ごとに回す

PR を出すと、受け口の機械が Unity を画面なしで動かし、チェックごとに印（✓ / ✗）を付けます。落ちた物があれば、PR にコメントを1つ書きます（直して push すると、同じコメントが書き換わります）。

> **注意:** PR のコードが、受け口の機械で動きます。信用できる人だけが PR を出せるリポジトリにだけ使ってください。

## 1. 受け口の機械を用意する

Mac か Windows の機械を1台。次の物を入れておきます。

- Unity Hub と、プロジェクトと同じ版の Unity（Hub で1度サインインして、ライセンスを有効にしておく）
- git と curl（Windows では Git for Windows。`bash` が PATH から呼べること）
- Git LFS を使うリポジトリなら git-lfs

## 2. 受け口（act_runner）を建てる

1. Gitea の公式から act_runner を入れる
2. 設定のファイルを作る: `act_runner generate-config > config.yaml`
3. `config.yaml` の次の所を直す
   ```yaml
   runner:
     capacity: 1                       # 1つずつ回す（Unity のプロジェクトのフォルダを使い回すため）
     labels:
       - "kenchantools-checker:host"   # この名前で、自動処理のファイルがこの機械を選ぶ
   ```
4. Gitea のリポジトリ（または組織）の「設定 → Actions → Runners → 新しい Runner を作る」で、登録用の鍵をもらう
5. 登録する（鍵は人が打つ。どこにも書き残さない）
   ```sh
   act_runner register --no-interactive --config config.yaml --instance <Gitea のアドレス> --token <登録用の鍵> --name <この機械の名前>
   ```
6. 動かす: `act_runner daemon --config config.yaml`。ずっと動かすなら、機械が起きたときに始まるようにする（Mac は launchd、Windows はタスク スケジューラなど）
   - **Mac では、SSH から `nohup` などで起動しない。** macOS の「ローカルネットワーク」の許可が付かず、git が LAN の Gitea に届かなくなる。`~/Library/LaunchAgents/` に plist を置いて、launchd で起動する（例は下）
   ```xml
   <?xml version="1.0" encoding="UTF-8"?>
   <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
   <plist version="1.0">
     <dict>
       <key>Label</key><string>com.kenchantools.checker-runner</string>
       <key>ProgramArguments</key>
       <array><string><act_runner の場所></string><string>daemon</string><string>--config</string><string>config.yaml</string></array>
       <key>WorkingDirectory</key><string><config.yaml のあるフォルダ></string>
       <key>EnvironmentVariables</key>
       <dict><key>PATH</key><string>/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:/usr/sbin:/sbin</string></dict>
       <key>RunAtLoad</key><true/>
       <key>KeepAlive</key><true/>
       <key>StandardOutPath</key><string><ログのファイル></string>
       <key>StandardErrorPath</key><string><ログのファイル></string>
     </dict>
   </plist>
   ```
   始める: `launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/com.kenchantools.checker-runner.plist`。止める: `launchctl bootout gui/$(id -u)/com.kenchantools.checker-runner`

リポジトリの「設定 → Actions」が有効になっていることも確かめます。

## 3. プロジェクトに自動処理のファイルを置く

1. Unity で メニューの `KenChanTools > Checker` を開き、「準備」の「Gitea の自動処理」で「書き出す」を押す
2. 書き出された物（`.gitea/workflows/kenchantools-checker.yml` と `Tools/KenChanToolsChecker/gitea.sh`）をコミットして push する

これで、PR を出すと回ります。いつ回すか（ブランチ・PR・push）は、Checker のウィンドウの「いつ回すか」で決めます。PR では、マージ先のブランチに入っている設定を使います。

## 4. 落ちたらマージできないようにする（使うときだけ）

リポジトリの「設定 → ブランチ」で、マージ先のブランチ（例: develop）に保護を付け、「ステータスチェックを必須にする」に次の4つを入れます。

`Checker / コードの規則`・`Checker / EditMode テスト`・`Checker / 参照切れ`・`Checker / シーン一覧`

設定で外したチェックは「✓ 回していない」になるので、マージは止まりません。

Gitea は、仕事そのものにも「Checker の仕事 / 受け口で回す (pull_request)」などの印を付けます。これは仕事が動いたかどうかの印なので、必須には入れません。

## うまく動かないとき

- 仕事のログに `Failed to connect to <アドレス> ... after 1 ms` と出て、git がプロジェクトを取れない（Mac）: 受け口を SSH から起動していないか確かめる。上の手順で launchd から起動し直す
- 4つの印が「動かせなかった」になる: PR のコメントか、仕事のログに理由が出る（ライセンス・時間切れ・Unity が見つからない、など）

## 知っておくと良いこと

- Unity のプロジェクトは、受け口の機械の `~/kenchantools-checker-work/<持ち主>_<リポジトリ>` に写して使い回します（2回目からは速い）。場所を変えるなら、`config.yaml` の `runner.envs` に `KCT_WORK_ROOT: <フォルダ>` を書きます
- 1回の上限は15分です。変えるなら `runner.envs` に `KCT_TIMEOUT: <秒>` を書きます
- Unity の場所が普通と違うなら、`runner.envs` に `UNITY_EDITOR: <Unity の実行ファイル>` を書きます
- push のときの印は `Checker（push） / …` という名前になり、PR の印とは分かれます
- 外のリポジトリから分けた（fork した）PR では、印を付けられません
