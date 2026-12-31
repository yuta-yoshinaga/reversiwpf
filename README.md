# ReversiWPF
リバーシアルゴリズムをC#で実装

## Description
リバーシのアルゴリズムをC#で実装したプロジェクトです。

## Usage
### Download
通常は [Releases](https://github.com/yuta-yoshinaga/reversiwpf/releases) から `ReversiWpf-Setup-x.y.z.exe` をダウンロードして実行してください。管理者権限は不要で、使っているユーザーだけにインストールされます。インストールせずに使う場合は zip をダウンロードして展開し、`ReversiWpf.exe` を実行してください。Windows と .NET Framework 4.6.1 以降が必要です。署名がないため「Windows によって PC が保護されました」と表示されたら、「詳細情報」→「実行」を選んでください。アンインストールは Windows の設定の「アプリ」から行えます。設定は `C:\ProgramData\Y.Y Magic\ReversiWpf` に残ります。

### Install
```sh
git clone https://github.com/yuta-yoshinaga/reversiwpf.git
cd reversiwpf
```

### Test
Docker または .NET SDK 10 が必要です。`bash scripts/lint.sh` でアプリと試験プロジェクトをビルドし、`bash scripts/test.sh` で Model の xUnit 試験を実行します。

### Deploy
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
