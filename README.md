# ReversiWPF

[![CI](https://github.com/yuta-yoshinaga/reversiwpf/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/yuta-yoshinaga/reversiwpf/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/yuta-yoshinaga/reversiwpf)](https://github.com/yuta-yoshinaga/reversiwpf/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Windows で遊べるリバーシです。C# と WPF で作っています。

**[アプリをダウンロード](https://github.com/yuta-yoshinaga/reversiwpf/releases/latest)**（Windows 10・11 の 64 ビット版）

<img src=".github/images/board.png" alt="対局中の画面" width="480">

## できること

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

## アプリの入れ方

Windows 10 (バージョン 1607) 以降の 64 ビット版が必要です。.NET を別にインストールする必要はありません。[最新リリース](https://github.com/yuta-yoshinaga/reversiwpf/releases/latest) から、どちらかをダウンロードしてください。

- **インストーラー (通常はこちら)**: `ReversiWpf-Setup-x.y.z.exe` を実行します。管理者権限は不要で、使っているユーザーだけにインストールされます
- **zip**: `ReversiWpf-x.y.z.zip` を展開し、`ReversiWpf.exe` を実行します

署名がないため「Windows によって PC が保護されました」と表示されることがあります。その場合は「詳細情報」→「実行」を選んでください。`.sha256` ファイルで、ダウンロードしたファイルが壊れていないかを確かめられます。

アンインストールは Windows の設定の「アプリ」から行えます。設定、戦績、途中の対局は `C:\ProgramData\Y.Y Magic\ReversiWpf` に残ります。

### 更新
起動時に 1 日 1 回 GitHub (`api.github.com`) に接続して新しい版を調べます。対局や設定の内容は送信しません。更新を承諾したときだけインストーラーをダウンロードし、SHA-256 を確認して入れ替えます。zip 版ではダウンロードページを開きます。設定画面の「起動時に確認」を外すと、「今すぐ確認」を押したとき以外は接続しません。

## 仕組み

| 場所 | 役割 |
|---|---|
| `ReversiWpf/Model/` | ルール、CPU、設定、戦績、更新の確認。画面には依存しない |
| `ReversiWpf/MainWindow.xaml` | 対局の画面 |
| `ReversiWpf/SettingWindow.xaml` | 設定の画面 |
| `ReversiWpf.Tests/` | `Model/` の試験 |
| `tools/UpdateTest/` | Windows で本物のアプリを操作する試験 |
| `installer/` | インストーラーの設定 |

クラスの説明は [API ドキュメント](https://yuta-yoshinaga.github.io/reversiwpf/) で読めます。`develop` にマージするたびに更新されます。

## ほかの版

同じリバーシを、ほかの言語でも作っています。

2 色のアプリ: [Electron（Windows・Mac・Linux）](https://github.com/yuta-yoshinaga/electron_reversi) ／ [Windows Forms（Windows）](https://github.com/yuta-yoshinaga/reversiform)

4 色のアプリ: [Electron（Windows・Mac・Linux）](https://github.com/yuta-yoshinaga/electron_reversi4color) ／ [WPF（Windows）](https://github.com/yuta-yoshinaga/reversi4colorwpf) ／ [Windows Forms（Windows）](https://github.com/yuta-yoshinaga/reversi4colorform)

ブラウザで遊べる 2 色の版: [Go](https://github.com/yuta-yoshinaga/reversigo) ／ [Rust](https://github.com/yuta-yoshinaga/reversirust) ／ [Zig](https://github.com/yuta-yoshinaga/reversizig) ／ [Kotlin](https://github.com/yuta-yoshinaga/reversikotlin) ／ [Swift](https://github.com/yuta-yoshinaga/reversiswift) ／ [Haskell](https://github.com/yuta-yoshinaga/reversihaskell) ／ [Elixir](https://github.com/yuta-yoshinaga/reversielixir) ／ [Ruby](https://github.com/yuta-yoshinaga/reversiruby) ／ [PHP](https://github.com/yuta-yoshinaga/reversiphp) ／ [Python](https://github.com/yuta-yoshinaga/ReversiPython) ／ [Java](https://github.com/yuta-yoshinaga/reversijava) ／ [Spring Boot](https://github.com/yuta-yoshinaga/reversispring) ／ [Node.js](https://github.com/yuta-yoshinaga/reversinodejs) ／ [ASP.NET Core](https://github.com/yuta-yoshinaga/ReversiAspDotNetCore) ／ [C](https://github.com/yuta-yoshinaga/reversic) ／ [C++](https://github.com/yuta-yoshinaga/reversicplusplus) ／ [D](https://github.com/yuta-yoshinaga/reversid) ／ [Objective-C](https://github.com/yuta-yoshinaga/reversiobjectivec) ／ [COBOL](https://github.com/yuta-yoshinaga/reversicobol)

ブラウザで遊べる 4 色の版: [Java](https://github.com/yuta-yoshinaga/reversi4colorjava) ／ [PHP](https://github.com/yuta-yoshinaga/reversi4colorphp)

## 開発

```sh
git clone https://github.com/yuta-yoshinaga/reversiwpf.git
cd reversiwpf
```

Docker または .NET SDK 10 が必要です。

| コマンド | 内容 |
|---|---|
| `bash scripts/lint.sh` | アプリと試験のビルド。警告があれば失敗 |
| `bash scripts/test.sh` | `Model/` の試験 |

ほかのコマンドと開発の決まりは [CLAUDE.md](CLAUDE.md) にあります。変更は `develop` 向けの Pull Request で送ってください。

`master` にマージすると、アプリを添付した [Release](https://github.com/yuta-yoshinaga/reversiwpf/releases) が作られます。

## コントリビューション

コントリビューション歓迎です！手順は [CONTRIBUTING.md](CONTRIBUTING.md) を参照してください。

1. Fork する
2. `develop` からブランチを作る (`git switch -c feat/amazing-feature`)
3. コミットする (`git commit -m 'feat: add amazing feature'`)
4. push する (`git push origin feat/amazing-feature`)
5. `develop` へ Pull Request を送る

## ライセンス

[MIT](LICENSE)
