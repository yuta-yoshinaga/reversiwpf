# ReversiWPF
リバーシアルゴリズムをC#で実装

## Description
リバーシのアルゴリズムをC#で実装したプロジェクトです。

## Features
- CPU との対戦と、二人での対戦ができます
- CPU の強さは「弱い」「普通」「やや強い」「強い」の 4 段階です。先手と後手を選べます
- 「やや強い」と「強い」は、相手の返し手を何手か先まで読んで手を選びます
- 盤の大きさは 6x6 から 20x20 まで、2 マス刻みで選べます
- コマ、盤、枠の色と、画面のテーマを変えられます
- 置けるマスを示すアシストがあります
- ゲームの速さと、終了時のアニメーションの有無を選べます
- 待った (`UNDO`)、棋譜、最後に置いた石の印があります
- CPU 対戦の戦績を強さごとに数えます。待ったを使った対局は数えません
- 途中で閉じても、次に起動したときに続きから始められます
- GitHub で新しい版を確認し、承諾後に更新できます

### キーボード操作
| キー | 動作 |
| --- | --- |
| 矢印キー | マスを選ぶ |
| Enter、Space | 選んだマスに置く |
| Esc | マスの選択をやめる |
| Ctrl+Z | 待った |
| F2 | 新しい対局 |

## Usage
### Download
Windows と .NET Framework 4.6.1 以降が必要です。[最新リリース](https://github.com/yuta-yoshinaga/reversiwpf/releases/latest) から、どちらかをダウンロードしてください。

- **インストーラー (通常はこちら)**: `ReversiWpf-Setup-x.y.z.exe` を実行します。管理者権限は不要で、使っているユーザーだけにインストールされます
- **zip**: `ReversiWpf-x.y.z.zip` を展開し、`ReversiWpf.exe` を実行します

署名がないため「Windows によって PC が保護されました」と表示されることがあります。その場合は「詳細情報」→「実行」を選んでください。`.sha256` ファイルで、ダウンロードしたファイルが壊れていないかを確かめられます。

アンインストールは Windows の設定の「アプリ」から行えます。設定、戦績、途中の対局は `C:\ProgramData\Y.Y Magic\ReversiWpf` に残ります。

### 更新の確認
起動時に 1 日 1 回 GitHub (`api.github.com`) に接続して新しい版を調べます。対局や設定の内容は送信しません。更新を承諾したときだけインストーラーをダウンロードし、SHA-256 を確認して入れ替えます。zip 版ではダウンロードページを開きます。設定画面の「起動時に確認」を外すと、「今すぐ確認」を押したとき以外は接続しません。

## Development
### Get the source
```sh
git clone https://github.com/yuta-yoshinaga/reversiwpf.git
cd reversiwpf
```

### Test
Docker または .NET SDK 10 が必要です。`bash scripts/lint.sh` でアプリと試験プロジェクトをビルドし、`bash scripts/test.sh` で Model の xUnit 試験を実行します。

### API Document
[API Document](https://yuta-yoshinaga.github.io/reversiwpf/)

## Future Releases
TensorFlowを使って、AIの更新がしたい。

## Contribution
1. Fork it  
2. Create your feature branch  
3. Commit your changes  
4. Push to the branch  
5. Create new Pull Request

## License
[MIT](LICENSE)
