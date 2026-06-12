# Antigravity Launcher

C#（Windows Forms）で作成されたランチャーアプリケーションです。

## 開発環境 (Antigravity 2.0)

このプロジェクトは、Visual Studioに依存せず、.NET SDKのコマンドラインツール（`dotnet` CLI）やVS Code等を利用して開発・ビルドできるように構成されています。
ターゲットフレームワークは `.NET 8.0` を使用しています。

## 必要な環境
- [.NET 8.0 SDK](https://dotnet.microsoft.com/ja-jp/download/dotnet/8.0)

## ビルドと起動

プロジェクトのルートディレクトリ（`Antigravity_Launcher.csproj` があるフォルダ）で、以下のコマンドを実行します。

### アプリの起動（実行）
```powershell
dotnet run
```
このコマンドは、必要に応じて自動的にビルドを行い、アプリを起動します。

### ビルドのみ
```powershell
dotnet build
```
ビルドに成功すると、実行可能ファイル（`.exe` や `.dll`）が `bin/Debug/net8.0-windows/` フォルダに出力されます。

### リリースビルド
```powershell
dotnet build -c Release
```
最適化された本番用のビルドが `bin/Release/net8.0-windows/` フォルダに出力されます。

## プロジェクト構成

- `AppLauncherForm.cs`: ランチャーのメインフォームとロジック（UI制御・プロセス起動など）。
- `Antigravity_Launcher_config.json`: ランチャーの配置アイテムや設定を保持するJSONデータファイル。ビルド時に出力ディレクトリにコピーされます。
- `ﾛｹｯﾄ.ico`: アプリケーションおよびウィンドウのアイコン。
- `Antigravity_Launcher.csproj`: プロジェクトファイル。.NET SDKスタイルのフォーマットで記述されています。

## 今後の開発について
- 新しいクラスやフォームを追加する場合は、このフォルダ内に `.cs` ファイルを作成するだけで自動的にコンパイル対象になります。
- 外部ライブラリ（NuGetパッケージ）を追加する場合は、以下のコマンドを使用します：
  ```powershell
  dotnet add package <パッケージ名>
  ```
