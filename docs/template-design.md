# テンプレート構成・命名・生成方式

対象: [Issue #4](https://github.com/Shota-Hamada/DotnetAppBase/issues/4)  
状態: 設計レビュー案（未実装・未検証）

[目的と設計思想](vision.md)、[基本アーキテクチャ](architecture.md)、[ロードマップ](roadmap.md)を前提とする。本書のツリー・コマンド・設定は実装目標であり、現在利用できるテンプレートを示すものではない。

## 1. 基本方針

- net48とnet10は独立したソーステンプレートとして管理する。生成時にどちらか一方を選び、他方を生成物に含めない。両方の公開契約・機能は可能な範囲で揃えるが、依存ライブラリやビルド条件は個別に検証する。
- Core、Infrastructure、Bootstrap、CLI、GUIの5プロジェクトを維持する。テストは別プロジェクトとする。CLI/GUIから同じCoreの業務APIを使用し、依存方向は[基本アーキテクチャ](architecture.md)に従う。
- 生成元のアプリ識別子は `TemplateApp` に統一し、生成時のみ指定したアプリ名に置換する。DotnetAppBaseはテンプレート製品名であり、生成アプリの名前空間にはしない。
- 初期提供方式はローカルの `dotnet new` ソリューションテンプレートを推奨する。手動コピーによる置換漏れを減らし、インターネット接続を前提としない。実装・検証後に採否を確定する。
- 生成物は業務アプリの独立したソースリポジトリとする。実行時にDotnetAppBase本体への参照を必要としない。

## 2. 生成元の構成

以下は目標構成例。空フォルダや未使用の基盤クラスを先回りして作る必要はない。テストの分割方法は#6、生成アプリ用の管理文書・AIルールは#7/#8、配布内容は#9で確定する。

```text
DotnetAppBase/
├── README.md
├── docs/                          # テンプレート本体の設計・管理資料
│   └── template-design.md
└── templates/
    ├── net48/
    │   ├── .template.config/
    │   │   └── template.json
    │   ├── TemplateApp.sln
    │   ├── global.json
    │   ├── README.md
    │   ├── .gitignore
    │   ├── src/
    │   │   ├── TemplateApp.Core/TemplateApp.Core.csproj
    │   │   ├── TemplateApp.Infrastructure/TemplateApp.Infrastructure.csproj
    │   │   ├── TemplateApp.Bootstrap/TemplateApp.Bootstrap.csproj
    │   │   ├── TemplateApp.Cli/TemplateApp.Cli.csproj
    │   │   └── TemplateApp.Gui/TemplateApp.Gui.csproj
    │   ├── tests/
    │   │   └── TemplateApp.Core.Tests/TemplateApp.Core.Tests.csproj
    │   ├── libs/                  # 対象TFMの検証済み外部DLL等（候補）
    │   └── sql/                   # サンプルSQL（候補）
    └── net10/
        ├── .template.config/
        │   └── template.json
        ├── TemplateApp.sln
        ├── global.json
        ├── README.md
        ├── .gitignore
        ├── src/
        │   ├── TemplateApp.Core/TemplateApp.Core.csproj
        │   ├── TemplateApp.Infrastructure/TemplateApp.Infrastructure.csproj
        │   ├── TemplateApp.Bootstrap/TemplateApp.Bootstrap.csproj
        │   ├── TemplateApp.Cli/TemplateApp.Cli.csproj
        │   └── TemplateApp.Gui/TemplateApp.Gui.csproj
        ├── tests/
        │   └── TemplateApp.Core.Tests/TemplateApp.Core.Tests.csproj
        ├── libs/                  # net10用（net48用DLLを流用しない）
        └── sql/
```

| プロジェクト | net48版 | net10版 |
| --- | --- | --- |
| Core / CLI | net48 | net10.0 |
| GUI | net48 (WPF) | net10.0-windows (WPF) |
| Infrastructure / Bootstrap | net48 | 原則net10.0 |
| Core.Tests（例） | net48 | net10.0 |

net10版のInfrastructure/Bootstrapは、Windows専用の依存ライブラリが必要な場合にTFMの適合性を再評価する。CLIを一般のnet10.0のままWindows専用プロジェクトへ参照させることは前提にしない。依存ライブラリの互換性を検証して、必要ならCLIを含む参照元のTFM変更を明示的にレビューする。初期動作保証は両版ともWindows。テストフレームワーク・SDK形式csprojへの移行可否、具体的な依存バージョンは実装時の検証対象。

## 3. 生成後の構成

例: net48版またはnet10版を選び、アプリ名を `EquipmentTool` と指定した場合。両版の生成後の構造は同じで、TFMと対応ライブラリは選択した版に従う。

```text
EquipmentTool/
├── EquipmentTool.sln
├── global.json
├── README.md
├── .gitignore
├── template-origin.json           # 生成元情報（提案）
├── src/
│   ├── EquipmentTool.Core/
│   │   ├── EquipmentTool.Core.csproj
│   │   ├── Features/
│   │   │   └── ExportQuery/
│   │   │       ├── ExportQueryService.cs
│   │   │       ├── ExportQueryRequest.cs
│   │   │       └── ExportQueryResult.cs
│   │   └── Ports/
│   ├── EquipmentTool.Infrastructure/
│   │   ├── EquipmentTool.Infrastructure.csproj
│   │   ├── Adapters/
│   │   └── Fakes/
│   ├── EquipmentTool.Bootstrap/
│   │   ├── EquipmentTool.Bootstrap.csproj
│   │   ├── Configuration/
│   │   └── DependencyInjection/
│   ├── EquipmentTool.Cli/
│   │   ├── EquipmentTool.Cli.csproj
│   │   ├── Program.cs
│   │   ├── Common/                # CommonOptions / CommandRunner等
│   │   ├── Commands/
│   │   ├── Prompts/
│   │   └── Presenters/
│   └── EquipmentTool.Gui/
│       ├── EquipmentTool.Gui.csproj
│       ├── App.xaml
│       ├── App.xaml.cs
│       ├── Views/
│       ├── ViewModels/
│       └── Resources/
├── tests/
│   └── EquipmentTool.Core.Tests/
│       └── EquipmentTool.Core.Tests.csproj
├── libs/
│   ├── ApplicationLogging.dll     # 配布可否・依存DLL・版は要検証
│   └── OmniFileAccess.dll         # 同上、名称は保持
└── sql/
    └── sample.sql
```

生成元にも同じプロジェクト内構造を置く（ルート名だけTemplateAppにする）。サンプル業務は#3のSQLファイル実行・CSV出力の設計例に対応し、契約・実際のファイルは#5/#6以降で確定する。上記DLLは名称・配置例であり、現物の同梱やnet10対応を保証しない。アプリ固有のGit管理・設定は生成後に開始する。

## 4. Feature Folderの適用範囲

| 方式 | 利点 | 注意点 |
| --- | --- | --- |
| 役割別（Services、Requests、Results等） | 各種類のファイルを探しやすく、小規模では直感的 | 機能追加時に複数フォルダを移動し、関連ファイルが分散しやすい |
| 機能別（Features/ExportQuery等） | Serviceと入出力契約など、同じ変更理由を持つファイルをまとめやすい | 共通Portや共通処理の重複、機能同士の結合に注意 |
| 併用（推奨） | 業務機能はまとまり、UI基盤と技術的な共通部品は役割ごとに再利用できる | 共通化の基準と責務境界を文書化する必要がある |

初期はCoreで `Features/<機能名>/` を採用し、Service、Request、Result、機能固有モデルを近接配置する。複数機能が使用する外部I/O契約は `Ports/` に置く。機能固有Portも、意味が明確なら当該Feature内への配置を許容する。再利用の必要が判明した時に共通化する。

InfrastructureはAdapters/Fakes、BootstrapはConfiguration/DependencyInjection、CLIはCommands/Prompts/Presenters/Common、GUIはViews/ViewModels/Resourcesを初期の役割別構成とする。CLI/GUIの機能数が増えて同一機能のファイル探索が難しくなった段階で、各プロジェクト内のFeature単位のサブフォルダを検討する。PrismのViewModel自動解決規則とXAML参照を壊さないことを確認してから変更する。

例: 機材検索を追加する場合はCoreのFeatures/SearchEquipment、CLIのCommands等、GUIのViews/ViewModelsへファイルを追加し、必要なPort/Adapter/Fakeと登録点・テストを更新する。機能フォルダがCLIやGUIを横断する物理プロジェクトになるわけではない。共通RunnerやPrism起動基盤の改修は原則不要とする。

## 5. 命名・置換規則

生成名は最初は単一のPascalCaseを推奨するASCII識別子（英字開始、英数字とアンダースコアのみ）に限定する案とする。C#予約語、Windowsの予約デバイス名、既存名と大文字小文字だけ異なる衝突、予約プレースホルダーTemplateAppは拒否する。空白、記号、ピリオド、パス区切り、相対パスを名前に使用しない。表示名の日本語化は別の設定・リソースで扱う。名前検証は生成前チェックの要件であり、dotnet newがこれら全てを自動検証することを前提としない。

接尾辞は `Core`、`Infrastructure`、`Bootstrap`、`Cli`、`Gui` に統一する。文書上のCLI/GUIは一般名称、実際のプロジェクト名はCli/Guiと区別する。

| 置換箇所 | 生成前 | 生成後（例） |
| --- | --- | --- |
| ソリューション名 | TemplateApp.sln | EquipmentTool.sln |
| プロジェクトフォルダ | src/TemplateApp.Core/ | src/EquipmentTool.Core/ |
| csprojファイル | TemplateApp.Core.csproj | EquipmentTool.Core.csproj |
| RootNamespace / AssemblyName | TemplateApp.Gui | EquipmentTool.Gui |
| C# namespace / using | TemplateApp.Core.Features.ExportQuery | EquipmentTool.Core.Features.ExportQuery |
| ProjectReference相対パス | ../TemplateApp.Core/TemplateApp.Core.csproj | ../EquipmentTool.Core/EquipmentTool.Core.csproj |
| sln内プロジェクト名と参照パス | TemplateApp.Cli | EquipmentTool.Cli |
| XAML x:Class | TemplateApp.Gui.App | EquipmentTool.Gui.App |
| XAML xmlns | clr-namespace:TemplateApp.Gui.Views | clr-namespace:EquipmentTool.Gui.Views |
| XAML別アセンブリ指定 | assembly=TemplateApp.Gui | assembly=EquipmentTool.Gui |
| Pack URI | pack://application:,,,/TemplateApp.Gui;component/Resources/Theme.xaml | pack://application:,,,/EquipmentTool.Gui;component/Resources/Theme.xaml |
| テスト名・参照 | TemplateApp.Core.Tests | EquipmentTool.Core.Tests |
| アプリ固有の設定名・スクリプト・README例 | TemplateApp.Cli.exe | EquipmentTool.Cli.exe |

追加で旧形式csprojの明示的なCompile/Page/Resource、AssemblyInfo、リソースの論理名、Prismの名前解決、NuGetパッケージ名（アプリ自身のもののみ）、ソリューションGUID等もチェックする。GUIDは必要に応じて生成方法を決め、生成後のプロジェクト参照と一致させる。生成後に旧上流のアプリ固有識別子（Template.Cli、WpfMaterialPrismTemplate等）が残らないよう、取り込み時にTemplateAppへ正規化する。

### 5.1 置換しないもの

ApplicationLogging、OmniFileAccess、NLog、Prism、Spectre.Console等の外部アセンブリ、外部名前空間、PackageReference、ライセンス、版番号、既存DLL・targetsの正式名称は維持する。外部ライブラリのファイル内容を一律置換しない。ヒントパス等のアプリ固有部分だけ必要時に置換する。

バイナリと変更不要の外部配布ファイルはテンプレートのcopyOnly等の候補で保護し、生成前後のSHA-256を比較する。外部ファイル名に予約語がないことも確認する。ライセンスと配布許諾の確認ができないバイナリは同梱しない。生成処理はTFM、外部仕様、SQLの業務内容を勝手に変更しない。

## 6. 生成方式

| 方法 | 評価 |
| --- | --- |
| 手動コピーと名前変更 | 簡単に開始できるが、XAML・参照・設定の置換漏れが起きやすい |
| 独自PowerShellテンプレートエンジン | 入力制御可能だが置換・除外・配布・検証を独自保守する負担が増える |
| dotnet new（推奨案） | 標準のテンプレートエンジンを使用できる。ローカルから導入可能。安全な名前と出力先の事前検証は別途必要 |

`templates/net48` と `templates/net10` に異なるidentity/shortNameを持つ `.template.config/template.json` を置く。例としてnet48版は次の設定を候補とする（設定断片であり実装済みではない）。

```json
{
  "$schema": "http://json.schemastore.org/template",
  "identity": "DotnetAppBase.Template.Net48",
  "name": "DotnetAppBase (.NET Framework 4.8)",
  "shortName": "dotnetappbase-net48",
  "sourceName": "TemplateApp",
  "preferNameDirectory": true,
  "tags": { "language": "C#", "type": "solution" }
}
```

net10版はidentityを `DotnetAppBase.Template.Net10`、shortNameを `dotnetappbase-net10` とする。sourceNameはソースの文字列とファイル名の置換に利用する。除外・copyOnlyの完全な設定と必要時のGUID置換を実装で追加し、両版のソリューション単位の生成を検証する。テンプレートを生成する前に生成元そのものがビルドできることも目標とする。

### 6.1 生成手順（実装後の利用例・現時点では未実行）

1. レビュー済みのタグ・コミット、または版を固定したローカルテンプレート配布物を用意する。
2. SDKと依存パッケージを確認し、アプリ名を検証する。出力先が存在しないか空で、テンプレート本体・既存リポジトリ・他アプリを指していないことを確認する。解決済み絶対パスで判断する。
3. 選択した版のテンプレートを登録し、生成予定をdry-runで確認する。問題がない場合だけ生成する。
4. 生成元情報を記録し、名前・参照・ビルドを確認してから独立リポジトリとしてGit管理を始める。

```powershell
# 将来のCLI利用例。現在のDotnetAppBaseでは未実装。
dotnet --list-sdks
dotnet new install ./templates/net48
dotnet new install ./templates/net10
dotnet new list dotnetappbase

# 事前に上記の名前・出力先検証を実施した前提で、どちらか一方を選ぶ。
dotnet new dotnetappbase-net48 -n EquipmentTool -o ../EquipmentTool --dry-run
dotnet new dotnetappbase-net48 -n EquipmentTool -o ../EquipmentTool

# net10を選ぶ場合の別例
dotnet new dotnetappbase-net10 -n EquipmentTool -o ../EquipmentTool10 --dry-run
dotnet new dotnetappbase-net10 -n EquipmentTool -o ../EquipmentTool10
```

`--force` は使用しない。dotnet newの競合検出だけに頼らず、本プロジェクトの方針として既存非空フォルダへの生成を禁止する。dry-run後も本生成直前に再確認する。必要なら小さなPowerShell起動補助で事前検証・記録を自動化するが、命名置換エンジンは独自実装しない。実装までは上記を使用可能なコマンドと扱わない。テンプレート固有の自動復元は初期は行わず、依存復元とビルドを別手順とする。

### 6.2 生成対象と除外

選択した版のソース、テスト、ビルド定義、必要なリソース、サンプルSQL、許諾済みの外部資産、生成アプリ用README・設定例を対象とする。本体の.git、.template.config、本体のIssue履歴・開発資料、他TFMのテンプレート、bin/obj/.vs/TestResults、ユーザー固有設定、ログ、秘密情報、実際の接続情報を含めない。生成アプリ用のAGENTS.md・管理テンプレートについては#7/#8の決定を反映する。

## 7. SDK・オフライン要件

| 項目 | net48版 | net10版 |
| --- | --- | --- |
| 生成ツール | .NET 10 SDKを共通候補とする | 同左 |
| 開発・ビルド | Windows、.NET Framework 4.8 Developer Pack（参照アセンブリ）、対応MSBuild/WPFビルドツール | Windows、.NET 10 SDK、WPFビルド対応 |
| 実行 | .NET Framework 4.8を実行可能なWindows環境 | 対象.NET 10 Runtime / Windows Desktop Runtime（framework-dependentの場合） |
| SDK版固定 | 検証済み完全版番号をglobal.jsonに記載する案 | 同左 |

.NET FrameworkのランタイムだけではSDK生成・ビルド環境の代わりにはならない。net48版のSDK形式csproj・WPF生成ビルド、IDE/MSBuild・依存ライブラリの実際の組み合わせは未検証。対応OS・SDK・ビルドツールを実機検証後に記録する。global.jsonのrollForward方針も再現性と更新運用を検討し、未確認のSDK版番号は記載しない。

オフライン端末にはSDK/Developer Pack、必要なビルドツール、固定した版のテンプレート配布物、依存DLL・全ての推移的NuGet依存を含むローカルフィード等を事前に配置する。NuGet.Configはアプリまたは配布手順から管理し、ネットワークなしで復元・ビルド・実行できるかを検証する。秘密情報は含めない。実際の配布ファイルと復元コマンドは#9に引き継ぐ。

## 8. バージョンと生成後の管理

生成元を追跡可能にするため、生成アプリのルートに `template-origin.json` を保存する案とする。内容はテンプレート製品名、版（タグまたはアーティファクト版）、生成元の完全なGitコミットSHA、選択したTFM、使用SDK、アプリ名、生成日とする。依存ライブラリの版・取得元・ライセンス・ハッシュは別途依存一覧で管理する。

生成元コミットSHAは配布工程または生成手順で取得した実値を記録する（自分自身のコミットSHAをソースに書き込む方式は採らない）。配布物の版とSHAの対応を記録し、ローカル登録済みテンプレートの版違いを確認する。自動記録方式は後続実装で確定し、実現するまでは生成者が実値を記録する。絶対パスや利用者情報・秘密情報は記録しない。

生成後は別Gitリポジトリとして管理し、業務コード・設定・版管理を独立させる。本体更新時に生成先を再生成して上書きしない。必要な基盤改修は生成元との差分と変更理由を確認し、生成先ごとにIssue/PRで取り込む。自動同期・自動マイグレーションは初期対象外。

## 9. 生成テスト計画（全項目未実行）

| ID | 検証内容 | 合格条件 |
| --- | --- | --- |
| G01 | 両版のテンプレートをローカル導入 | 別shortNameで選択でき、版の取り違えがない |
| G02 | 正常生成（各版・異なる2名） | 5本体プロジェクトとテストが選択TFMで生成され、他方を含まない |
| G03 | 置換完全性 | sln/csproj/フォルダ/C#/XAML/Pack URI/参照/設定/スクリプトの整合。由来記録等の明示的な例外以外に旧アプリ識別子が残らない |
| G04 | 外部資産保護 | 外部DLL名・名前空間・参照・ライセンスが維持され、copyOnly対象のハッシュが一致 |
| G05 | 不正アプリ名 | 空名、予約語・予約デバイス名、パス、空白等を事前検証で拒否しファイルを書かない |
| G06 | 既存ファイル保護 | 非空フォルダ、既存リポジトリ、元テンプレートを拒否し、ファイル内容が変わらない |
| G07 | 生成の除外 | 開発用キャッシュ、秘密情報、本体メタデータ、他TFMを含まない |
| G08 | 参照境界 | #3の許可表に合致し、循環、Coreから外側への参照、CLI/GUI相互参照なし |
| G09 | Windowsビルド・テスト | 両版の生成元と生成先が復元・ビルド・テスト可能。XAMLコンパイル成功 |
| G10 | 動作確認 | 両版でCLIとWPFが起動し、同じ入力で同じFake業務APIを利用し、画面・テーマ・リソースが表示される |
| G11 | オフライン | ネットワークを遮断したクリーンな検証環境でローカル導入、復元、ビルド、Fake実行が成功 |
| G12 | 独立性・来歴 | 元テンプレートを移動しても生成先がビルド・実行でき、来歴情報から生成元が特定できる（依存環境の準備は前提） |

記録にはTFM、Windows版、SDK/MSBuild版、テンプレート版・SHA、入力名、コマンド、終了コードと結果、期待値との差、未実施理由を含める。詳細なテスト構成は#6、実環境とCIは#9で定義する。失敗時は生成物を利用可能とせず原因修正後に再実行する。

## 10. 既存文書との差分と未決事項

| 観点 | 今回の提案・理由 |
| --- | --- |
| コピー方式 | 移行前READMEのコピー方式から、標準dotnet newを初期提供候補にする。改名漏れと独自処理の保守負担を抑える |
| 名前空間 | DotnetAppBase.*、上流テンプレートの名前からTemplateApp.*の単一予約名へ移行する設計 |
| フォルダ | 5プロジェクト構成を維持し、Coreは機能別、その他は役割別の併用を採用する案 |
| 独立性 | net48/net10の物理分離、生成後の独立管理、上書きしない更新方式を具体化する |
| 外部資産 | 正式名称とファイル内容の維持、配布許諾およびTFMごとの互換性検証を明記する |

未決・未検証: template.jsonの完全な設定、WPF/旧形式csprojへの適用、SDKとMSBuildの組み合わせ、各依存ライブラリの互換性・配布許諾、SDK版固定、名前と出力先検証の自動化、来歴記録・配布パッケージ方法。#5で配置する公開契約、#6で生成・機能追加テスト、#7/#8で生成アプリの管理文書、#9で配布・CI、#10で整合性と実装着手をレビューする。今回の変更は設計文書のみで、ソース・設定・生成コマンドの実動作は未検証。

## 参考資料

標準ツールの仕様確認に使用（2026-12-19）。DotnetAppBaseにおける動作確認とは区別する。

- Microsoft Learn: [作成者向けの .NET テンプレート](https://learn.microsoft.com/ja-jp/dotnet/core/tools/custom-templates)
- Microsoft Learn: [dotnet new](https://learn.microsoft.com/ja-jp/dotnet/core/tools/dotnet-new)
- Microsoft Learn: [dotnet new install](https://learn.microsoft.com/ja-jp/dotnet/core/tools/dotnet-new-install)
- Microsoft Learn: [.NET Framework Developer Pack / Targeting Pack](https://learn.microsoft.com/ja-jp/dotnet/framework/install/guide-for-developers)
