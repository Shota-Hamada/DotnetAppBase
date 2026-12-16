# 移行前設計資料（旧README保存）

> Issue #2 によるREADME再編前の内容を保存しています。以下は過去の設計案であり、最新の判断はvision.md・roadmap.mdと後続の正式設計文書を参照してください。特に終了コード、生成方式、命名、AIの役割、開発順序は再検討対象です。

# DotnetAppBase

.NET Framework 4.8 / .NET 10 を対象とした、CLI・GUI・ビジネスロジック・外部I/Oの開発基盤を一体として提供する業務アプリケーション開発用プロジェクトテンプレート。

> Status: 設計・初期開発段階。本READMEは目標構成を定義するものであり、実装済み機能を示すものではありません。

## 1. 目的

DotnetAppBaseは、CLI開発基盤、GUI開発基盤、ビジネスロジック開発基盤、外部I/O開発基盤および共通初期化機能を内包する統合開発基盤である。
CLI・GUIは単なる呼び出し口ではなく、それぞれのアプリケーション開発に必要な共通機能と実装例を備える。
GUIとCLIから共通のビジネスロジックを利用できる開発基盤を提供する。
新規アプリケーションの開発時に、プロジェクト構成、設定、ログ、DI、テスト等を毎回ゼロから設計する負担を減らす。

- GUIによる手動操作とCLIによる自動実行を両立する。
- ビジネスロジックをUI技術やデータアクセス技術から分離する。
- 外部システムが利用できない環境でもFake実装で開発・テストできるようにする。
- 改修しやすく、他の開発者が理解しやすいコードを目指す。
- バッチ処理、PowerShell、AIエージェント等からの自動実行を可能にする。

## 2. 対象環境

| 項目 | .NET Framework 4.8 | .NET 10 |
| --- | --- | --- |
| TFM (Core / CLI) | net48 | net10.0 |
| GUI (初期候補) | WPF / Prism / Material Design (net48) | WPF / Prism / Material Design (net10.0-windows) |
| CLI | Windows | Windowsを初期対象とし、非Windows対応を妨げない |
| DBアクセス (必要時) | EF6 / ADO.NET（SQLファイル実行） | EF Core / ADO.NET（SQLファイル実行） |
| DI | コンストラクタ注入、対応DIライブラリ | コンストラクタ注入、Microsoft.Extensions.DependencyInjection等 |
| 配布 | EXEおよび依存DLL | フレームワーク依存または自己完結型等 |

両テンプレートは設計思想、命名規則、公開契約を可能な範囲で統一する。
ランタイム固有の機能や依存ライブラリを無理に共通化せず、それぞれ独立してビルド・利用できる構成とする。
GUIはWindowsを対象とする。CLIのクロスプラットフォーム対応は依存ライブラリを含め個別に検証する。

## 3. 設計原則

- シンプルさを優先し、必要になる前に抽象化しない。
- 各機能はアプリケーションサービスを単位として実装する。
- CoreはGUI、CLI、Infrastructure、DIコンテナに依存しない。
- 外部I/Oの契約はCoreのPortsに配置し、Infrastructureで実装する。
- GUI/CLIは入力変換と結果表示を担当し、業務ルールを持たない。
- 依存関係の組み立てはBootstrapと各エントリーポイントに集約する。
- 継承よりも合成とコンストラクタ注入を優先する。
- 日本語のコメントでは処理内容だけでなく設計意図、制約、例外条件を説明する。
- 大規模なDDD、CQRS、独自フレームワークの導入は必須としない。

## 4. アーキテクチャ

Ports & Adaptersの考え方を取り入れた構成とする。

```mermaid
flowchart TD
    Automation["バッチ / PowerShell / AIエージェント"] --> CLI
    GUI["GUI / WPF"] --> Core
    CLI["CLI / サブコマンド"] --> Core
    GUI --> Bootstrap
    CLI --> Bootstrap
    Bootstrap --> Core
    Bootstrap --> Infra["Infrastructure"]
    Infra --> Core
    Infra -. 外部I/O .-> External["DB / File / API"]
    Tests --> Core
    Tests --> Infra
    subgraph Core["Core"]
        Services["Application Services"]
        Models["Models / Request / Result"]
        Ports["Ports / Interfaces"]
        Services --> Models
        Services --> Ports
    end
```

実線はプロジェクトの参照方向（外部自動化からCLIへの矢印のみ実行経路）を示す。
実行時にはCoreのサービスがPortを介してInfrastructureの実装を利用する。

| プロジェクト | 責務 | 参照可能な内部プロジェクト |
| --- | --- | --- |
| Core | 業務処理、入出力モデル、外部I/Oの契約 | なし |
| Infrastructure | DB、ファイル、外部API、ログ、Fake実装 | Core |
| Bootstrap | 設定、DI登録、実装切替、初期化 | Core, Infrastructure |
| CLI | 引数解析、サブコマンド、標準出力、終了コード | Core, Bootstrap |
| GUI | 画面、ViewModel、入力・進捗・結果表示 | Core, Bootstrap |
| Tests | 単体・結合テスト | テスト対象 |

Bootstrapは共通登録処理を提供し、CLIのProgramやGUIのAppが起動と終了時のライフサイクルを管理する。

## 5. リポジトリ構成（予定）

```text
DotnetAppBase/
├── README.md
├── .gitignore
├── docs/
│   ├── architecture.md
│   ├── development-guide.md
│   └── decisions/                  # 設計判断の記録（必要時）
└── templates/
    ├── net48/
    │   ├── DotnetAppBase.sln
    │   ├── src/
    │   │   ├── DotnetAppBase.Core/
    │   │   ├── DotnetAppBase.Infrastructure/
    │   │   ├── DotnetAppBase.Bootstrap/
    │   │   ├── DotnetAppBase.Cli/
    │   │   └── DotnetAppBase.Gui/
    │   ├── tests/
    │   │   ├── DotnetAppBase.Core.Tests/
    │   │   └── DotnetAppBase.Infrastructure.Tests/
    │   └── README.md
    └── net10/
        ├── DotnetAppBase.sln
        ├── src/
        │   ├── DotnetAppBase.Core/
        │   ├── DotnetAppBase.Infrastructure/
        │   ├── DotnetAppBase.Bootstrap/
        │   ├── DotnetAppBase.Cli/
        │   └── DotnetAppBase.Gui/
        ├── tests/
        │   ├── DotnetAppBase.Core.Tests/
        │   └── DotnetAppBase.Infrastructure.Tests/
        └── README.md
```

各プロジェクトは必要になった段階で作成する。空のフォルダや未使用のインターフェースを先回りして作成しない。

### 各プロジェクトの内部構成（両バージョン共通の目安）

```text
src/
├── DotnetAppBase.Core/
│   ├── Application/
│   │   ├── Services/
│   │   └── Contracts/              # Request / Result / 公開API
│   ├── Models/
│   └── Ports/
├── DotnetAppBase.Infrastructure/
│   ├── Adapters/
│   │   ├── Database/
│   │   ├── Files/
│   │   ├── Logging/
│   │   └── Export/
│   └── Fakes/
├── DotnetAppBase.Bootstrap/
│   ├── Configuration/
│   └── DependencyInjection/
├── DotnetAppBase.Cli/
│   ├── Commands/
│   ├── Options/
│   ├── Output/
│   ├── Prompts/
│   ├── application.json
│   └── Program.cs
└── DotnetAppBase.Gui/
    ├── Views/
    ├── ViewModels/
    ├── application.json
    └── App.xaml
```

## 6. アプリケーションサービスと契約

1つのユースケースを1つのアプリケーションサービスとして扱う。
CLIのサブコマンドやGUIの操作は同じサービスへ接続する。サービスとコマンドは原則1対1とするが、必要に応じて複数の入口から利用してよい。

例：検索サービスの公開契約（設計例、未実装）。

```csharp
public interface ISearchService
{
    Task<SearchResult> ExecuteAsync(
        SearchRequest request,
        IProgress<OperationProgress> progress,
        CancellationToken cancellationToken);
}
```

- Request: 業務処理に必要な入力。CLI引数や画面部品を含めない。
- Result: 業務処理の結果。画面表示や終了コードを含めない。
- IProgress: 必要な処理に対して進捗を通知する。
- CancellationToken: キャンセル可能な処理に対して使用する。
- Ports: DBやファイル等の外部I/Oを抽象化する。

すべてのサービスに共通基底クラスや同一のメソッドシグネチャを強制しない。

## 7. CLI設計

機能単位のサブコマンドを採用する。

```powershell
MyApp.exe --help
MyApp.exe search --from 2026-12-01 --to 2026-12-02
MyApp.exe search --format json
MyApp.exe collect --output ./results
```

上記は将来の利用イメージであり、実装済みコマンドではない。

- 引数の解析、入力チェック、Requestへの変換、結果表示を担当する。
- 共通オプションは必要に応じて共有する。継承を必須としない。
- 自動実行では対話入力を要求せず、終了コードで成否を通知する。
- 対話入力や表形式の表示は任意機能とする。
- 機械処理用のJSON出力と診断ログを混在させない。

CLIの共通オプション・終了コードはdotnet-cli-templateの実装仕様を確認して整合させる。終了コードの暫定案: 0=成功、1=実行失敗、2=引数・設定エラー、3=キャンセル。

## 8. 共通基盤機能

| 機能 | 方針 |
| --- | --- |
| 設定 | application.jsonを基本候補とし、起動時に読み込み・検証する |
| DI | 本物のAdapterとFakeを起動時に切り替える |
| ログ | 業務処理と診断情報を記録し、秘密情報は出力しない |
| 例外 | 想定内の業務エラーと予期しない例外を区別する |
| 進捗 | IProgress等を利用し、Coreが画面やコンソールを直接操作しない |
| キャンセル | CancellationTokenを伝搬する |
| テスト | Fakeを利用して外部環境なしで主要な処理を検証する |

設定例（未実装）:

```json
{
  "Adapters": {
    "DataSource": "Fake"
  }
}
```

本物の接続先や認証情報は環境別設定で管理し、秘密情報をGitにコミットしない。
設定ファイルの配置、優先順位、不正な設定値の扱いは実装時に明文化する。

## 9. 開発基盤の内製範囲と既存リポジトリの活用

CLI・GUI開発基盤はDotnetAppBaseの構成要素であり、外部テンプレートへの実行時依存を前提としない。既存のCLI/WPFテンプレートは初期実装のベースとしてソースを取り込み、以後はDotnetAppBase内で改修・拡張する。
一方、ApplicationLoggingとOmniFileAccessは独立した汎用ライブラリとして維持し、バイナリ参照で利用する。

| リポジトリ | 利用方法 | 現在の公開README上の対象 |
| --- | --- | --- |
| [ApplicationLogging](https://github.com/Shota-Hamada/ApplicationLogging) | DLL / targets参照。ILoggerによるログ、JSONL、UDP、終了時Flush | net48 / net8.0 |
| [OmniFileAccess](https://github.com/Shota-Hamada/OmniFileAccess) | DLL参照。CSV / JSON、必要時Excel Extensions | net48 / net8.0-windowsの配布成果物 |
| [dotnet-cli-template](https://github.com/Shota-Hamada/dotnet-cli-template) | CLIソースと共通機能を取り込む。System.CommandLine 2.0.0 / Spectre.Console 0.49.1 | net48 / net10.0（ビルド未検証との記載） |
| [wpf-material-prism-template](https://github.com/Shota-Hamada/wpf-material-prism-template) | WPFソースを取り込む。Prism.Unity / Material Design / MVVM | net48 / net8.0-windows |

ライブラリのソースを複製せず、検証済みバイナリと依存DLL、取得元コミット・バージョンを管理する。
CLIテンプレートのTemplate.Applicationは本リポジトリのCoreに統合し、業務処理の重複を避ける。
Template.Cli.Core相当の共通機能はDotnetAppBaseのCLI開発基盤に取り込む。初期はCLI内のフォルダで管理し、独立プロジェクトへの分離は再利用の必要性を踏まえて判断する。
CLIの共通引数・実行制御・対話入力・結果表示、GUIのPrism起動・MVVM・テーマ・共通画面機能は、それぞれDotnetAppBaseの開発基盤として提供する。
PrismのコンテナをGUIのComposition Rootとして利用し、Bootstrapは共通設定・実装選択・生成処理を提供する。コンテナを二重に持たないことを優先する。
Coreでは必要に応じてMicrosoft.Extensions.Logging.AbstractionsのILoggerを利用してよいが、ApplicationLoggingやNLogへの直接依存は禁止する。
.NET 10での既存DLLと依存パッケージの互換性は別途検証し、必要な場合は上流リポジトリで対応する。非Windows CLI対応はWindows固有依存の分離・検証後とする。

各テンプレートには必要に応じて次の構成を追加する。

```text
templates/<net48 または net10>/
├── libs/                      # 対象TFM別の検証済みDLL、targets、依存情報
├── sql/                       # 配布対象のサンプルSQL
│   └── equipment-summary.sql
├── src/
│   ├── DotnetAppBase.Core/
│   │   ├── Application/
│   │   │   ├── Services/      # ExportQueryService等
│   │   │   └── Contracts/
│   │   └── Ports/             # Query / SQL source / CSV writer等
│   ├── DotnetAppBase.Infrastructure/
│   │   ├── Adapters/
│   │   │   ├── Database/
│   │   │   │   ├── AdoNet/
│   │   │   │   └── EntityFramework/  # 必要時のみ
│   │   │   ├── Files/
│   │   │   └── Export/
│   │   └── Fakes/
│   ├── DotnetAppBase.Bootstrap/
│   ├── DotnetAppBase.Cli/
│   │   ├── Common/            # CommonOptions / CommandRunner等
│   │   ├── Commands/
│   │   ├── Prompts/
│   │   ├── Presenters/
│   │   └── applicationlogging.json
│   └── DotnetAppBase.Gui/
│       ├── Views/
│       ├── ViewModels/
│       └── applicationlogging.json
└── tests/
```

SQLと設定はビルド・配布時に実行ファイルの基準ディレクトリへコピーする。出力先などユーザー指定の相対パスは規則を明文化する。
オフライン環境用の依存DLL・NuGetキャッシュは取得元とバージョンを固定し、配布手順を整備する。

### 9.1 DBアクセス方針

EF6 / EF Coreは任意機能とし、SQL Serverを初期対象としたADO.NETによるSQLファイル実行を主要サンプルとする。

| 用途 | 実装候補 |
| --- | --- |
| 型付きCRUD・業務エンティティ | EF6 / EF Core、またはADO.NET |
| 既存SQL・集計・任意列の抽出 | ADO.NET / SqlCommand / DbDataReader |
| 定型データのCSV・JSON出力 | OmniFileAccess |
| 任意列のCSV出力 | OmniFileAccessの動的列対応を確認し、不足時は拡張または専用Adapter |
| DBなしでの開発 | FakeQueryExecutor |

CoreにDbConnection、DbDataReader、DbContext、SQLクライアント固有型を公開しない。列定義と行データを表す最小限の契約を利用する。
SQLファイルの読み込み、DB実行、CSV出力を別の責務として扱い、Application Serviceが処理を組み立てる。

```mermaid
flowchart LR
    CLI --> Service[ExportQueryService]
    GUI --> Service
    Service --> Source[ISqlSource]
    Service --> Query[IQueryExecutor]
    Service --> Writer[ICsvExporter]
    Source -. implementation .-> File[SQL File Adapter]
    Query -. implementation .-> ADO[ADO.NET Adapter]
    Query -. implementation .-> Fake[Fake Adapter]
    Writer -. implementation .-> CSV[OmniFileAccess Adapter]
    ADO --> DB[(SQL Server)]
    CSV --> Output[CSV File]
```

図は実行時の呼び出し関係を示す。実際のプロジェクト参照方向はInfrastructureからCoreである。

利用例（未実装）:

```powershell
MyApp.exe sql-export --db MainDb --sql ./sql/equipment-summary.sql --output ./results/summary.csv --non-interactive
```

- DB接続先は論理名で選択し、複数接続先を設定できるようにする。
- 初期サンプルは読み取り専用権限・単一結果セットを前提とする。更新系SQL、GO区切り、sqlcmd構文、複数結果セットは初期対象外とし、未対応入力は明示的にエラーとする。
- SQLパラメータは文字列置換ではなくDbParameterで設定する。信頼できるSQLファイルのみ実行し、DB権限で更新を防止する。
- CSVは列順、NULL、引用符、改行、文字コード、日付・数値の書式を定義する。Excel向けの数式注入対策は利用形態に応じて検討する。
- 初期実装は小規模結果をメモリに保持して簡素に実装し、大規模データは後続でストリーミング出力を検討する。
- キャンセル・タイムアウト・接続破棄を扱う。失敗時に完成済みCSVと誤認されないよう、一時ファイル経由で正常終了時に確定する。既存ファイルは既定で上書きしない。

### 9.2 OmniFileAccessの拡張方針

現行READMEでは型付きCSVの逐次書き込みが確認できるが、任意の列定義を伴う動的CSV出力の公開APIは確認できていない。
まずソース/APIとテストを確認し、不足する場合のみ次の拡張を検討する。

- 列名と列順を指定した動的CSV出力（0行でもヘッダーを出力）。
- 行単位の逐次書き込み、非同期処理・キャンセル。
- 既存のCSVオプション、エスケープ処理、文字コード指定を再利用する。

OmniFileAccessにはDB接続やSQL実行を持たせない。DB固有の処理はDotnetAppBaseのInfrastructureに残す。

## 10. 開発ロードマップ

- [x] 目的・アーキテクチャ・フォルダ構成の定義
- [ ] net48の最小構成を作成（Core / CLI / Tests）
- [ ] サンプルのApplication ServiceとFakeを実装
- [ ] Infrastructure / Bootstrapと設定切替を追加
- [ ] ADO.NETによるSQLファイル実行とCSV出力（Fake / 実DB）を実装
- [ ] OmniFileAccessの動的CSV出力対応を調査し、必要時に上流で拡張
- [ ] dotnet-cli-templateの共通機能を統合し、サブコマンド、ログ、終了コードを整備
- [ ] wpf-material-prism-templateを統合し、GUIから同一サービスを呼び出す
- [ ] net10版を作成し、公開契約と基本動作を揃える
- [ ] 既存ライブラリを含めた両バージョンのビルド・動作確認
- [ ] テンプレートから新規アプリを作成する手順を整備
- [ ] 必要に応じてdotnet new用テンプレートやAGENTS.md / Skillsを追加

初期段階ではコピーして利用可能なソリューションテンプレートを目標とする。
独自のテンプレート生成ツールや共通NuGetパッケージ化は、必要性が明確になってから検討する。

## 11. 開発・運用方針

コードの実装、動作確認、コミット、プッシュは原則として開発者自身が行う。
AIは設計相談、サンプルコード、レビュー、ドキュメント整備、テスト観点の提示を支援する。

機能追加時には責務、依存方向、テスト容易性を確認し、設計方針が変わった場合はREADMEや設計資料を更新する。
