# ビルド・配布・オフライン利用ガイド

対象: [Issue #9](https://github.com/Shota-Hamada/DotnetAppBase/issues/9)  
状態: 配布設計案（ビルド・生成・配布スクリプト未実装、Windows実機未検証）

[テンプレート設計](template-design.md)、[設定ガイド](configuration-guide.md)、[テストガイド](testing-guide.md)、[運用ガイド](operation-guide.md)を前提とする。

## 1. 対象環境・配布物を区別する

| 種類 | 内容 | 利用者 |
| --- | --- | --- |
| テンプレートソース配布 | 選択TFM向けソース、dotnet new用定義、テスト、管理文書・Skills、依存取得情報 | 新規業務アプリの開発者 |
| 依存・オフライン準備物 | 検証済みの開発ツール・NuGetローカルフィード・許可済みDLL/targets・来歴とハッシュ | 開発・ビルド端末の管理者 |
| 実行用配布 | 生成アプリをビルドしたCLI/GUI、必要DLL/SQL、設定例、使用手順、来歴 | 業務アプリの運用端末 |

テンプレート本体のタグと生成アプリのリリース版は別管理する。テンプレートのソース配布を実行可能アプリと呼ばない。開発SDKのインストールが必要な開発端末と、ランタイムだけが必要な実行端末を混同しない。

### 1.1 Windows環境の検証対象

| 観点 | net48 | net10 |
| --- | --- | --- |
| ビルド | Windows、.NET Framework 4.8 Developer Pack/参照アセンブリ、対応MSBuild/WPFツール、テンプレート生成用SDK | Windows、.NET 10 SDK、対応WPFツール |
| CLI実行 | 対応Windows＋.NET Framework 4.8互換ランタイム | 対応Windows＋.NET 10 Runtime（フレームワーク依存） |
| GUI実行 | 対応Windowsデスクトップ＋4.8互換ランタイム | 対応Windowsデスクトップ＋.NET 10 Desktop Runtime（フレームワーク依存） |
| アーキテクチャ | x64を初期検証候補。AnyCPU/x86とネイティブ依存は個別検証 | win-x64を初期検証候補。x86/Arm64は個別検証 |

Windows 11（サポート中の版）のデスクトップを両版の初期検証候補とする。実配備先がWindows 10やWindows Server 2016/2019/2022等の場合は、エディション・OSビルド・累積更新・ランタイム/依存DLLの公式サポートを確認し、対象マトリクスを決める。古いWindows 10の全エディション・版で.NET 10がサポートされるとは扱わない。Windows Server CoreはGUI動作保証の対象外とし、CLIも公式対応と実機試験が済むまで保証しない。開発/CIのWindows環境でのビルド成功は、配備先WindowsやWPF実画面の成功を意味しない。

SDK/Visual Studio Build Tools、MSBuild、PowerShell、NuGet、依存DLLの実際の版は適合試験後に固定する。net48の旧形式csproj/WPF等でdotnet CLIではなくMSBuildが必要な場合は別手順を採る。両版のglobal.jsonは検証済みの完全なSDK版を指定する候補とし、rollForwardの具体設定はセキュリティ更新と再現性を踏まえて決める。dotnetコマンドは対象テンプレートのルートを作業ディレクトリとして実行し、意図したglobal.jsonが使われることを確認する。

## 2. 依存管理・オフライン構築

### 2.1 接続可能な準備端末（承認済みネットワーク）

1. 対象テンプレートのタグ/コミット、TFM、プラットフォーム、構成・SDK/ビルドツール/ランタイムの版を記録する。
2. 直接・推移的なNuGet依存、テストSDK、対象ランタイムパック（使用時）、参照アセンブリ、ApplicationLogging/OmniFileAccess等のDLL/targets・ネイティブ依存を列挙する。依存版、取得元コミット/配布版、ライセンス・配布許諾、SHA-256を記録する。
3. 許可されたフィード等から必要な実物を取得する。PackageReferenceでは版固定およびpackages.lock.json/locked restoreを候補とし、実プロジェクト・ツール対応を検証する。旧形式/packages.configが必要な場合は対応するバージョン管理・復元方式を固定する。意図しない最新版への置換や異なる版のDLLの混在を許容しない。
4. 必要な全.nupkgを承認済みローカルフィードへまとめる。オンライン時のグローバルキャッシュだけをコピーして成功とせず、クリーン環境で必要パッケージの全体を検証する。ライセンスや社内ポリシー上再配布不可の資産は同梱しない。
5. SDK/Developer Pack/Build Tools・Runtime用のオフラインインストーラや必要ワークロードを管理者が用意する。取得時の信頼性・署名・脆弱性情報を必要に応じ確認し、ネットワーク制約に合わせ取り込み承認を行う。
6. 依存一覧・ハッシュ、復元設定、準備済みのソース/配布物を隔離環境へ移送する。秘密情報・フィード資格情報・実設定は含めない。

PackageReferenceのロックファイルだけではパッケージ実体やSDKを供給できない。オフラインでの脆弱性情報・署名の有効性確認には制約がある。ネット接続可能な準備環境で確認した日時・結果・不足を記録し、更新時に再評価する。

### 2.2 オフライン検証端末

- 承認済みのインストーラを使い、必要ツールを導入し、ネットワークを遮断するか外部接続を制限する（管理者が行う）。既存運用端末に無断で導入しない。
- 明示的なオフラインNuGet.Config（例: offline/NuGet.Config）で外部ソースを除外し、ローカルフィードを指定する。復元時に設定ファイルを明示し、暗黙のNuGetソース利用・依存の自動更新を避ける。外部の監査ソースやワークロード取得なども含め通信要否を実機検証する。
- 空の専用パッケージキャッシュを使い、準備物だけで復元できるかを検証。欠落・ハッシュ不一致・互換性不備・復元失敗は停止し、許可環境で準備物を追加・レビューする。外部取得・失敗無視・監査警告無視を既定にしない。
- [テストガイド](testing-guide.md)の両TFM検証、G01〜G12、C08、T20を実施。実DBを必要としないFake実行を確認する。外部リポジトリへの相対参照やSDKキャッシュだけに依存していないことも確認する。

NuGet.Configの候補（配布ルートのoffline/NuGet.Config、未作成・未検証）:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="offline" value="./packages" />
  </packageSources>
</configuration>
```

同じディレクトリ内にpackages/を配置する想定。実際には選択された.NET SDK/復元方式で相対パス解決、ロックファイル対応、監査要件を確認する。ローカルフィードには承認済みの取得元・版を保持する。

## 3. 共通Windows PowerShellスクリプト（設計案）

ローカル実行と将来のGitHub Actions/GitLab CIで同じ手順を使い、CI用にビルド処理を二重実装しない。Windows PowerShell 5.1とPowerShell 7の両方を候補とし、対象Windows・CLI・SDKの差を確認して必要な版を明示する。実装後に確定する候補インターフェース:

| スクリプト候補 | 役割・入力 |
| --- | --- |
| scripts/Restore.ps1 | -Target net48/net10、-Mode Online/Offline、-NuGetConfig/必要時パッケージ保存先、版・復元結果の確認 |
| scripts/Build.ps1 | -Target、-Configuration Debug/Release、既に復元済みのソースをビルド |
| scripts/Test.ps1 | -Target、-Configuration、既定は単体/Fake結合/依存検証。実DBテスト自動実行なし |
| scripts/Package.ps1 | -Target、-Version、-Kind TemplateSource/Runtime、-OutputDirectory（新規/空）、検証の証跡・来歴・ハッシュ |
| scripts/Verify-Package.ps1 | -PackageDirectory、マニフェスト・必要ファイル・ハッシュ、秘密の混入等を確認 |

処理の共通部分は必要になった時に小さな関数へ抽出する。初期から巨大なビルドフレームワークを作らない。各スクリプトは作業ディレクトリと入力を検証し、対象TFMを越えた書込みを避ける。元ソース、既存成果物、ユーザー設定は削除・上書きしない。外部コマンドの終了コードを直後に確認し、未実行・失敗・未発見テストを成功として終了しない。秘密は引数/ログに出さず、戻りコード0のみを成功とする。対象外は明示する。PowerShellのネイティブコマンド異常時の挙動差は両版で試験する。

実装後の手順例（現在未実装）:

```powershell
# 対象環境・SDK・依存・ローカルフィードを明示してから実行する。
# 例: net48。net10も別途同じ手順で実施。
.\scripts\Restore.ps1 -Target net48 -Mode Offline -NuGetConfig .\offline\NuGet.Config
if ($LASTEXITCODE -ne 0) { throw "復元失敗" }
.\scripts\Build.ps1 -Target net48 -Configuration Release
if ($LASTEXITCODE -ne 0) { throw "ビルド失敗" }
.\scripts\Test.ps1 -Target net48 -Configuration Release
if ($LASTEXITCODE -ne 0) { throw "テスト失敗" }
```

内部で選択テンプレートルートへ移動し、SDK形式・対応ロックファイルが確認できた場合はdotnet restore --configfile / --locked-mode、および後続のbuild/test --no-restore等を使用する候補。ビルド後のテストは同じ構成・成果物を使う。実際のSDK形式、net48のMSBuild、テストホスト、WPFビルドと.NET 10 SDKの相性を先に検証し、コマンドは確定後に記載する。#6のコマンド例と整合するよう実装時に追記する。

## 4. パッケージ構成と版管理

初期はZIP等のフォルダ単位の配布を候補とする。単一EXE、インストーラ、自動更新、OSサービス登録は初期必須にしない。net10はフレームワーク依存を推奨候補とし、自己完結型は配備環境の管理要件・容量・更新/脆弱性対応を比較して個別判断する。net48を自己完結型と扱わない。

```text
DotnetAppBase-<version>-<tfm>-template/
├── template/                      # 選択されたTFMの生成元
│   ├── .template.config/
│   ├── TemplateApp.sln
│   ├── src/、tests/
│   ├── AGENTS.md、.agents/skills/  # 生成アプリ用規則
│   └── README.md、docs/、libs/等
└── manifest.json、SHA256SUMS.txt、LICENSES/
```

上記は選択TFMの配布物例。生成アプリ用指示・管理文書のステージングと対象外ファイル除外は[AIエージェント運用ガイド](agent-guide.md)、[Git運用ガイド](git-workflow.md)、[テンプレート設計](template-design.md)に従う。

生成アプリの実行用配布例（未実装）:

```text
EquipmentTool-<version>-<tfm>-x64/
├── cli/
│   ├── EquipmentTool.Cli.exe、必要な依存DLL等
│   ├── application.Production.example.json
│   ├── applicationlogging.example.json
│   └── sql/
├── gui/
│   ├── EquipmentTool.Gui.exe、必要な依存DLL等
│   ├── application.Production.example.json
│   ├── applicationlogging.example.json
│   └── sql/
├── README.md、CHANGELOG.md
├── manifest.json、SHA256SUMS.txt、LICENSES/
└── template-origin.json
```

各実行フォルダは設定・依存を自己完結させ、CLI/GUIは外部のソース・別TFMへ依存しない。実配備では管理者が設定例からapplication.jsonとapplicationlogging.jsonを用意する（本番値は同梱しない）。.NET 10のフレームワーク依存/自己完結、ネイティブDLL、.deps.json/.runtimeconfig.json、net48のexe.config等は実ビルドに合わせ必要ファイルを収録する。実行用配布はテスト用データ・開発ソース・開発キャッシュ・秘密・実ログを含めない。サイズ・同名DLL衝突・ランタイム依存を検証する。

### 4.1 来歴・版

- テンプレートはSemVer形式（MAJOR.MINOR.PATCH、必要時pre-release）を候補とする。設計レビュー前の版を正式リリースと扱わない。破壊的な公開契約変更・互換性をレビューする。実アプリの版は独立管理する。
- manifest.jsonには製品名、パッケージ種別、版、完全なコミットSHA、TFM、CPU、構成、使用SDK/依存版、作成日時、検証証跡参照、ライセンス・取得元、ファイル一覧を記録する候補。
- template-origin.jsonは生成元の来歴（#4）を示す。アプリのリリース版・SHAとは区別する。成果物のSHA-256を記録し、マニフェスト自身やハッシュ一覧自身を同一リストで循環参照させない。アーカイブ外にパッケージ全体のハッシュを提供する場合は信頼された経路で配布する。ハッシュだけで発行者の真正性を保証しない。
- 同じ版に異なる内容を上書きしない。正式版は承認済みソース・検証結果から作成し、変更時は版を更新する。正式版の公開・Release作成は人の承認を要する。

## 5. 配備・更新・切り戻し

1. 対象アプリ/版/TFM/Windows・必要ランタイム・パッケージハッシュ/来歴を管理者が確認する。
2. 新しい版を別フォルダへ展開し、権限を設定。稼働版の実設定・秘密・業務SQL、出力領域・ログを必要に応じ安全にバックアップする。配布物の設定例から実設定を作り、移行差分を確認する。
3. 承認済み検証先で起動・終了、設定/ログ、必要なFakeまたは制限された実DB試験を行う。本番のFake利用を禁止し、実行中処理を停止/完了待ちしてから切り替える。
4. 起動パス・ショートカット・スケジュール等を管理者が切り替え、版・ログ・出力を確認する。自動デプロイは初期対象外。更新前後で成果物を混同しない。
5. 問題時は稼働状態・成果物確定・設定互換性を確認し、承認のうえ旧版の実行先と対応設定へ戻す。既存の完成データ・ログを消さない。DB変更が必要になった場合のスキーマ移行・復旧は別設計とする（初期は読み取り専用）。

## 6. 配布・実機検証（未実施）

| ID | 検証 |
| --- | --- |
| D01 | Windowsの両TFMで固定SDK/参照アセンブリ/依存によるクリーンな復元・ビルド・テスト（Debug/Releaseの必要構成） |
| D02 | 各版の2名称のテンプレート生成・ビルド、管理文書/Skills継承、独立性、外部資産名・ハッシュ維持 |
| D03 | 承認済みフィード/キャッシュと導入済みツールのみで、遮断環境から復元・ビルド・生成/Fake実行 |
| D04 | CLI/GUIの実行パッケージを開発ツールのない対象Windowsで起動、設定・ログ・SQLとDLLの同梱、不足時の診断 |
| D05 | 本番Fake拒否、設定・秘密の除外、マニフェスト/ハッシュ/ライセンス、既存ファイル保護 |
| D06 | 版更新・別フォルダ展開・管理者の切り戻し、設定と完成データの保持 |
| D07 | 必要な実機・実DB・WPFデスクトップ検証とCI/ローカル手順の一致 |

#4のG01〜G12、#6のT/C、#8のAAI08を追跡する。現時点の対応OS・SDK/Build Tools版、実依存パッケージ、署名・配布許諾、WPF実機・SQL Server・オフライン復元、実サイズは未検証。スクリプト・配布物・インストール・CIは後続実装とする。

参考:
- [Microsoft Learn: Windowsへの.NET導入・サポートOS](https://learn.microsoft.com/ja-jp/dotnet/core/install/windows)
- [Microsoft Learn: .NET Framework Developer PackとRuntime](https://learn.microsoft.com/ja-jp/dotnet/framework/install/guide-for-developers)
- [Microsoft Learn: PackageReferenceとロックファイル](https://learn.microsoft.com/ja-jp/nuget/consume-packages/package-references-in-project-files)
- [Microsoft Learn: NuGet復元](https://learn.microsoft.com/ja-jp/nuget/consume-packages/package-restore)
