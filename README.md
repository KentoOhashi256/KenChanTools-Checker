# KenChanTools Checker

ゲームを動かさずに確かめる4つのチェックを、**Editor のボタン・AI のコマンド・Gitea の PR** から同じ形で回す Unity のパッケージです。

| チェック | 見る物 |
| --- | --- |
| コードの規則 | コンパイルが通るか。使ってはいけない命令（一覧に書いた物）を使っていないか |
| EditMode テスト | プロジェクトの EditMode テストが通るか（テストが無ければ「テストなし」で通る） |
| 参照切れ | ゲームに入るシーンと Prefab に、消えたスクリプトや切れた参照（Missing）が無いか |
| シーン一覧 | ビルドに入れるシーンが、実際にあるか・重複していないか・1つ以上あるか |

## 入れる

Unity 6000.3 以上。PC に Git のコマンドが要ります（GitHub Desktop だけの人は、Git を別に入れてください）。

`Packages/manifest.json` の `dependencies` に1行足します。

```json
"com.kenchantools.checker": "https://github.com/KentoOhashi256/KenChanTools-Checker.git#v0.1.0"
```

版を上げるときは、末尾の `#v0.1.0` を変えます。

## 使う

メニューの `KenChanTools > Checker` を開きます。

- **チェック**: 「チェックする」を押すと4つを回し、落ちた所（ファイルと行）を出します。落ちた所を押すと、その場所を開きます
- **いつ回すか**: どのブランチで、何をきっかけに（PR・push・Editor・AI）、どのチェックを回すかを決めます。設定は `ProjectSettings/KenChanToolsChecker/Settings.json` に入り、チームで同じになります
- **準備**: 次の物を書き出します。書き出した物はコミットしてください
  - **AI 用のコマンド**（`Tools/KenChanToolsChecker/check.sh`）。「AI に伝える文をコピー」で、AI への指示（CLAUDE.md など）に貼る文が手に入ります
  - **Gitea の自動処理**（`.gitea/workflows/kenchantools-checker.yml`）。受け口の建て方は [Documentation~/gitea-runner.md](Documentation~/gitea-runner.md)
  - **使ってはいけない命令の一覧**（`ProjectSettings/KenChanToolsChecker/BannedApi.txt`）

### AI のコマンド

```sh
sh Tools/KenChanToolsChecker/check.sh
```

- 終わりの番号: 0 = 全部通った / 1 = 落ちた物がある / 2 = 動かせなかった（ライセンス・時間切れ・コンパイルエラーなど）
- 結果は `Logs/KenChanToolsChecker/result.txt`（短い文）と `result.json`（詳しい形）
- Editor が開いていれば Editor に頼んで回し、閉じていれば Unity を画面なしで起動して回します
- Windows では Git Bash などの `sh` から呼びます

## ライセンス

MIT（[LICENSE.md](LICENSE.md)）
