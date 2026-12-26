# コンポーネント契約・DI・実行制御

対象: [Issue #5](https://github.com/Shota-Hamada/DotnetAppBase/issues/5)  
状態: 設計レビュー案（ソース未実装・動作未検証）

前提: [基本アーキテクチャ](architecture.md)、[テンプレート設計](template-design.md)、[設定ガイド](configuration-guide.md)。以下のAPI、型・メソッド名・CLI利用例は実装候補であり、外部ライブラリの実在APIと区別する。

## 1. 責務と公開境界

| コンポーネント | 必須の責務 | 任意・必要時の拡張 |
| --- | --- | --- |
| Core / Application Service | 1ユースケースの業務ルール、処理順序、業務入力検証、結果返却 | 進捗、キャンセル可能なI/O、複数Portの組み合わせ |
| Core / Request・Result | 業務入力・結果をUI非依存の型で表す | 型付きパラメータ、警告、詳細結果 |
| Core / Port | 外部I/Oの最小限の契約、失敗・キャンセルの意味 | 複数の代替実装 |
| Infrastructure / Adapter・Fake | Portを実装、外部型の変換、資源解放 | EF6/EF Core、追加フォーマットや通信 |
| CLI / Command | 解析済み引数からRequestを構築、Serviceを実行、Presenterへ結果を渡す | Prompt利用、対話入力 |
| CLI / CommonOptions・Runner | 共通引数、実行制御、終了コード・異常処理 | 長時間処理用進捗 |
| CLI / Prompt・Presenter・ConsoleOutput | Promptは入力、Presenterは表現生成、ConsoleOutputは出力の所有 | 表・JSON・Text、対話UI |
| GUI / ViewModel | 入力状態、Request変換、非同期実行、表示・進捗・キャンセル | Prismナビゲーション、追加画面 |
| Bootstrap | 検証済み設定、実装選択・組み立て支援を共有 | 登録支援の追加（必要時のみ） |

CoreはCLI、GUI、Infrastructure、Bootstrap、DIコンテナ、DB型、Spectre.Console、Prismに依存しない。CLI/GUIは相互参照せず、具象Adapterを直接生成しない。全機能に共通基底クラス、共通Serviceインターフェース、汎用Result<T>、Mediatorを強制しない。小さいServiceは具象型をコンストラクタ注入してもよい。複数実装・UI単体テストなど実際の目的があれば機能固有インターフェースを採用する。

## 2. Coreの契約例: SQLファイル実行・CSV出力

例は両TFMで同じ意味を持つ。従来形式のC#クラス・Task・CancellationToken・IProgressを使用する候補。以下は契約抜粋で、DTOのコンストラクタ、入力検証、名前空間・using、実装は省略する。

```csharp
public interface IExportQueryService
{
    Task<ExportQueryResult> ExecuteAsync(
        ExportQueryRequest request,
        IProgress<OperationProgress> progress,
        CancellationToken cancellationToken);
}
public interface ISqlSource
{
    Task<string> ReadAsync(string sqlPath, CancellationToken token);
}
public interface IQueryExecutor
{
    Task<QueryResult> ExecuteAsync(
        string databaseName, string sql,
        IReadOnlyList<QueryParameter> parameters,
        CancellationToken token);
}
public interface ICsvExporter
{
    Task WriteAsync(
        QueryResult data, string outputPath, CancellationToken token);
}
```

| 型・メンバー候補 | 必須/任意 | 意味 |
| --- | --- | --- |
| ExportQueryRequest.DatabaseName | 必須 | 構成済み論理接続先名（秘密情報を含めない） |
| ExportQueryRequest.SqlPath / CsvPath | 必須 | 解決済み絶対パス、互いに異なる |
| ExportQueryRequest.Parameters | 任意（既定は空） | 名前、型、値を持つ一覧、重複名は禁止 |
| QueryParameter.Name / Kind / Value | 必須（Valueはnull可） | 許可したDB非依存の型（文字列、整数、decimal、bool、日時等）。SQL型・サイズ・精度への変換はAdapterで実施 |
| QueryResult.Columns / Rows | 必須 | 順序付き列名と行（IReadOnlyList等）、セルは許可されたCLR値またはnull。列名の空・重複、行幅不一致、未対応型は拒否 |
| ExportQueryResult.CsvPath / RowCount | 必須 | 正常確定したファイルと出力行数。0行は成功 |
| OperationProgress.Stage / Completed / Total | 進捗が必要な場合 | 段階名と件数。総数不明はTotal=null、割合を捏造しない |

DTOはコンストラクタ等で初期化し、処理中にUIから変更されないスナップショットを持つ。列・行の並びは維持し、実際のDB固有型（DbDataReader、DbConnection、DbContext、SqlParameter等）は公開しない。SQLの入力・出力ファイル名と論理DB名をCoreのRequestとし、接続文字列はInfrastructure側に閉じる。IProgressはnullを許容する任意の通知先（net48でも表現可能な契約として記載）、CancellationTokenは長時間I/Oで必須の引数（キャンセル不要なテスト等はCancellationToken.None）。短い純粋処理に両者を強制しない。

### 2.1 Serviceの処理順序

```mermaid
flowchart TD
    A["Request検証"] --> B["ISqlSource: SQL取得"]
    B --> C["IQueryExecutor: DB問い合わせ / Fake"]
    C --> D["結果セット検証・CSV出力"]
    D --> E["完成ファイル確定"]
    E --> F["ExportQueryResult返却"]
```

Serviceが各Portをコンストラクタで受け取り、上記を順にawaitする。処理途中でキャンセルを確認し、失敗した段階以降を実行しない。例: ServiceはSQL取得・問い合わせ結果・出力確定という業務の順序を管理し、CSVのエスケープやDB接続はAdapterに委ねる。成功時のみResultを返し、失敗を空の結果で隠さない。

### 2.2 エラー契約

| 種別（候補型） | Core/Adapterでの扱い | ホストでの扱い |
| --- | --- | --- |
| InvalidRequestException | 入力形式・業務入力不正、未登録DB論理名等。安全な検証項目・メッセージ | 入力修正を促す、CLI 2 |
| OperationCanceledException | 渡されたトークンに対応する取消を伝搬 | 取消とタイムアウトを実行制御側が判定 |
| OperationTimeoutException | Providerが明示的に報告した接続・コマンドタイムアウトを変換（元例外保持） | タイムアウトとして表示、CLI 124 |
| OperationFailedException | SQL実行失敗、ファイルI/O、未対応結果等。段階・安全なエラーコードを保持 | CLI 1、GUIは安全なメッセージ |
| その他の例外 | 予想外の不具合として伝搬 | CLI 1、診断ログと利用者向け通知 |

失敗の細目が実際に必要になった段階で例外型を追加する。Coreは終了コード・UI文言・SQLクライアント例外の型に依存しない。例外を握り潰さず、例外詳細に含まれるパス、SQL、接続文字列、値はログや画面へ無条件に転記しない。入力チェックはUIの利便性のためにも行うが、業務制約はServiceで必ず検証する。

## 3. Adapter / Fakeの設計

| Port | 実Adapter候補 | Fake / テスト |
| --- | --- | --- |
| ISqlSource | UTF-8の信頼できるローカルSQLファイルを読む | テストは固定SQLを返すFake等。初期のFake実行でも実ファイルを読める |
| IQueryExecutor | ADO.NET SQL Server、論理名から接続設定を選択 | FakeQueryExecutor: 同一の列・行契約、固定結果。異常・遅延・取消をテストで再現 |
| ICsvExporter | CSVファイルAdapter、任意列APIが適合すればOmniFileAccessを利用 | テストでは記録用Fake、ユーザー向けFake実行は実CSVを書き出す |

実Adapter/Fakeとも同じ入力・成功・失敗・取消契約を守る。Fakeは本番の動作や性能を保証しない。FakeモードではSQL Serverに接続せず、明示の固定データを生成する。接続失敗時にFakeへ自動切替しない。Fakeのエラー注入はテスト構成のみとする。

### 3.1 SQL実行

- SQL Serverを初期対象とし、信頼できる管理済みSQLファイルの読み取り専用・単一結果セットを対象とする。接続アカウントの権限で更新等を禁止する。SELECT文字列の判定だけでは書き込みや情報アクセスを防げない。無制限にユーザー入力SQLを実行するサービスにはしない。
- SQLファイルの文字列連結による値置換はしない。DbParameterで型・長さ・精度・値を設定し、nullはDBNull.Valueへ変換する。GO、sqlcmd用構文、ストアドプロシージャ実行、複数結果セット等はサンプル範囲外。対応しない形式は明示エラーとし、全結果セットを検査する（判定方法は実装検証）。
- 接続、コマンド、Readerは1処理内で確実に解放する。OpenAsync、ExecuteReaderAsync、ReadAsync等にトークンを渡し、接続・コマンドの個別タイムアウトも設定する。
- 最大行数の既定案は10,000行。上限超過は切り捨てず失敗とする。列数・セルサイズ・全体のメモリ上限と大きなLOBの取り扱いも実装試験で決める。大規模ストリーミング・任意SQLの汎用実行、EFの必須採用は初期対象外。
- DBクライアントの具体的な選択・バージョン（Microsoft.Data.SqlClientを優先評価、net48の既存System.Data.SqlClientも互換性比較）、Providerの取消・タイムアウト識別は未検証。メッセージ文字列だけでタイムアウトと判定しない。再試行は既定無効。

### 3.2 CSV出力

| 項目 | 初期契約案 |
| --- | --- |
| ヘッダー | 列順を維持。0行でもヘッダーを出力 |
| 区切り / 改行 | カンマ / CRLF、引用符を二重化し必要なフィールドを引用 |
| 文字コード | UTF-8 BOMなし（機械処理用） |
| 値 | nullは空欄（空文字との区別なし）、数値はInvariantCulture、日時はISO 8601のラウンドトリップ形式を基本、タイムゾーンを推測で付加しない |
| 書き込み | 出力先と同じディレクトリに固有名の一時ファイルを新規作成。書込み・Flush・Close完了後、キャンセルを最終確認し、上書きしない移動で完成ファイルに確定 |
| 競合・異常 | 既存ファイルは保持。移動時競合も失敗。一時ファイルを後始末し、後始末失敗を診断。強制終了時の残存はあり得る |
| 表計算利用 | 初期はデータ忠実性を優先した機械処理用。CSV引用だけで数式解釈は防げない。信頼できないCSVは表計算で直接開かない。Excel向けの安全なテキスト出力モードは別契約化・検証する |

結果セットの検証後、指定CSV以外を変更しない。出力先親ディレクトリは既存で書込み可能であることを要求する。既存ファイルを削除してから移動する方式や、一時ファイルを別ボリュームからコピーして完成とする方式は採らない。確定後の取消では完成CSVを消さない。ネットワーク共有・電源断時の耐久性や移動の原子性は保証せず、実環境で検証する。

OmniFileAccessのREADMEでは型付きCSVが確認できるが任意列ヘッダー・null・引用符・逐次書き込み・取消・一時ファイル制御の契約は未確認。まず実際の公開APIとテストを確認し、適合しなければInfrastructure内の専用Adapter、または独立Issueで汎用CSV機能を拡張する。OmniFileAccessにSQL接続や業務ルールを持たせない。

## 4. CLI開発基盤

既存dotnet-cli-templateのAPI設計（対象コミットは取り込み時固定）を基準とする。Template.Cli.Core相当はCLI/Commonにソース取り込みし、Template.Application相当は本テンプレートのCoreに統合する。System.CommandLine 2.0.0 / Spectre.Console 0.49.1は上流調査時の候補であり、両TFMの動作は未検証。

| コンポーネント | 公開API候補（上流記載を基準） | 利用・責務 |
| --- | --- | --- |
| CommonOptions | Register(RootCommand), Read(ParseResult) | ルートへ1回登録、解析成功後のみ読み込む |
| ExecutionOptions | Format, OutputPath, Quiet, Verbose, NonInteractive, NoColor, TimeoutSeconds | 共通の表示・実行オプションであり、Core Requestへ入れない |
| CommandRunner | RunAsync(ExecutionOptions, Func<CancellationToken, Task>, CancellationToken) | await、取消・期限・例外と終了コード。既存契約を基準とし、出力確定境界対応を検証 |
| ConsoleOutput | WriteResult<T>(T, ExecutionOptions, Func<T, Table>, Func<T, string>), WriteInfo/Warning/Error/Verbose | 結果は指定形式のstdoutまたはファイル、診断はstderr。TextWriterを所有しない |
| InteractiveMenu | CanShow(), Show(IReadOnlyList<MenuEntry>) | 引数なし・対話可能時の任意メニュー。Promptが生成したstring[]を通常の解析へ戻す |
| SqlExportCommand（新規） | Create(IExportQueryService, CommandRunner, ConsoleOutput等) → Command（候補） | 引数・Request・Service・Presenterの連携 |
| SqlExportPrompt（任意） | BuildArguments() → string[]（候補） | 必要な入力を対話収集し、処理実行はしない |
| SqlExportPresenter（新規） | ToTable(ExportQueryResult), ToText(ExportQueryResult)（候補） | 表示内容を作るだけ。JSONは共通シリアライザへ任せる |

共通オプションは継承でなく合成で共有する。Commandを追加してルートへ登録することは許容し、Runner等を業務機能ごとに改修しない。

### 4.1 利用例（未実装）

```powershell
EquipmentTool.Cli.exe sql-export --db MainDb --sql ./sql/sample.sql --csv ./results/summary.csv --non-interactive --format json --timeout 60
```

| 引数 | 必須/任意 | 内容 |
| --- | --- | --- |
| --db | 必須 | DB論理名。パスワードを受け取らない |
| --sql | 必須 | SQLファイル |
| --csv | 必須 | 業務CSV出力先 |
| --format | 任意 | 上流のTable/Json/Text。既定案Table（非端末はANSIなし） |
| --output | 任意 | 上流の結果メタデータ出力先。業務CSVとは別物 |
| --timeout | 任意 | 処理期限の秒数。1〜2147483、未指定時は設定の既定値 |
| --quiet / --verbose | 任意 | 排他。quietでも警告・エラーは残す |
| --non-interactive / --no-color | 任意 | 自動実行時の対話禁止・色抑制 |
| --config | 任意 | 起動時に読む設定ファイル選択（詳細は設定ガイド）。上流からの追加候補 |

CLIでは --csv を新設し、既存 --output と衝突させない。同じパスや元SQL上書きの指定は拒否する。既存共通オプションの実際のスペル・設定選択の事前解析方法は実装時に照合する。SQLパラメータのCLI入力構文は初期サンプルでは固定・型付きの契約範囲内のみとし、任意入力構文は追加設計する。

自動実行では不足引数を対話補完せず2を返す。引数なしの対話可能な端末のみメニューを許可し、非端末の引数なしはヘルプ/利用エラー（2）。helpは0でServiceや実DBを初期化しない。コマンド1回実行後に終了する。JSONは結果1件のみ（CSVの行データでなく出力パス・行数等）、stdoutへ進捗・ログ・ANSIを混入しない。失敗時はstdoutへ成功結果を書かず、stderrへ診断。--outputの結果ファイルも新規作成のみとし、上流の部分ファイル残存仕様は一時ファイル確定方式へ改善検討する（業務CSVとメタデータの二ファイル同時確定は保証しない）。

### 4.2 Commandの処理イメージ

```text
ParseResult → CommonOptions.Read → 入力・パス変換
 → Runner.RunAsync(options, 処理, 外部取消トークン)
    → Service.ExecuteAsync(request, progress, linkedToken)
    → Presenter / ConsoleOutputで結果表示
 → ExitCode
```

新規Serviceへ追加のCLI/GUIを接続する場合も、共通APIを再利用し業務ルールを重複させない。

## 5. GUI開発基盤

WPF + Prismを利用する。ViewModelのコンストラクタでIExportQueryService（及び必要に応じて設定済み既定値等）を受け取る。ViewModelがView、DB接続、DIコンテナを直接生成・解決しない。

| ViewModelの契約候補 | 役割 |
| --- | --- |
| DatabaseName / SqlPath / CsvPath | 入力状態。ファイルダイアログや入力表示はGUI側 |
| ExecuteCommand / CancelCommand | 1実行を開始 / 実行中のみ取消要求 |
| IsBusy / Progress / Status / Result / Error | UI表示用状態（Core Resultとは別） |
| 実行Task（内部） | UIイベントから非同期に実行・例外捕捉・完了待機する |

WPF UIスレッドでProgress<OperationProgress>を生成し、通知の画面反映はSynchronizationContext/Dispatcherを利用する。ServiceとAdapterはUIに依存せず、CPU負荷・同期I/OがUIを止める場合は実測してホスト側で適切に分離する。Prism 8系との非同期Command連携は具体APIを検証し、async voidは必要なUIイベント境界に限定して例外を捕捉する。連打・二重実行を禁止し、開始時の入力値をスナップショット化する。終了後に遅着した進捗通知は処理ID等で無視する。

実行開始 → IsBusy=true → 実行Taskをawait → 成功/取消/期限/エラーの表示 → finallyでトークン資源解放・IsBusy=false。ウィンドウ閉鎖中の処理は取消要求して完了を待ってから終了する。取消中は操作を再開しない。強制終了は取消成功とは区別する。

## 6. BootstrapとDIの登録・破棄

[ADR-0002](decisions/0002-host-composition-root.md) の方針を具体化する。共有するのは設定検証・Port実装選択・Service生成でありコンテナではない。CLIはProgramでMicrosoft DI、GUIはPrism AppでPrismのコンテナを使用する。

### 6.1 初期候補: 明示的なファクトリで共有

Bootstrap内に機能ごとの小さな構築メソッドを置く。抽象DI登録フレームワークを作らない。設定ローダーは設定ガイドを参照。

```csharp
// Bootstrap・設計上のシグネチャ（実装未作成）
public static IExportQueryService CreateExportQueryService(
    ValidatedAppSettings settings,
    ILogger<ExportQueryService> logger);
```

Bootstrapのメソッド内で設定をもとにISqlSource、IQueryExecutor（SQL ServerまたはFake）、ICsvExporterを生成し、CoreのServiceへコンストラクタ注入する。公開契約はCore型・設定型・ログ抽象のみ。初期のService/Adapterは処理間で変化する状態や開いた資源を保持しない。DB接続等は各呼出し内部で所有・解放し、共有インスタンスを登録できる条件を満たす。将来、長寿命の破棄対象を必要とする場合は登録・所有方式を別途レビューする。

| ホスト | 登録例（要検証） | 所有 |
| --- | --- | --- |
| CLI / Program | 設定とログを準備し、IExportQueryServiceをBootstrapで構築。services.AddSingleton<IExportQueryService>(instance) 等でMS DIに登録、providerを一度だけBuild | Programがprovider・外部生成ログ資源の寿命を管理 |
| GUI / Prism App | Shell生成前に設定・ログを準備し、RegisterTypesでcontainerRegistry.RegisterInstance<IExportQueryService>(instance) 等。ViewModelをPrismで解決 | Prismの起動・終了、Appが外部生成ログ資源の寿命を管理 |

上記のinstanceは非IDisposableを前提にした初期サンプル。外部生成インスタンスの破棄規則はコンテナと登録方法に依存するため、破棄対象の登録を同じように扱わない。Microsoft DIのインスタンス登録は外部所有、コンテナが生成した依存関係はコンテナ所有とし、Prism.Unityでは実際の所有・破棄を検証する。二重Dispose禁止。追加登録のためだけにGUI内でMicrosoft ServiceProviderを構築しない。DI登録点の追加は許容するが、共通ローダーを業務Serviceごとに変更しない。

### 6.2 ライフタイム・終了順序

| 対象 | 寿命の候補 |
| --- | --- |
| 検証済み設定 | プロセス単位の読み取り専用スナップショット |
| 状態を持たないService・Adapter | 初期はプロセス単位、スレッド安全性を検証 |
| DB接続・Reader・ファイルStream | 1処理単位、Adapter内で所有 |
| ViewModel・Commandの実行状態 | 画面/操作単位、他プロセスとの共有なし |
| CTS/Progress | 実行単位、ホストが所有。完了・購読解除後に破棄 |
| LoggerFactory等 | プロセス単位、所有者を明示 |

起動: CLI解析（help等は先に返す）/GUI起動設定選択 → 設定検証 → ログ初期化 → Service構築・登録 → 実行可能状態。設定読込み失敗時はロガーの準備前でもstderrまたはGUI起動エラーで安全な通知を行う。ログ初期化失敗も暗黙に無視しない。

終了: 新規処理停止 → 実行中Taskへ取消・完了待機 → 業務資源解放・必要な最終ログ → ホストの登録資源やViewModelの終了 → ログのFlush/ShutdownとLoggerFactory/provider破棄。具体的な順序はロガーの寿命・コンテナ管理に合わせて検証し、ログ出力資源が先に破棄されないようにする。正常・異常いずれも一度だけ終了処理を行う。プロセス強制終了時のFlushは保証しない。

### 6.3 ログ

Coreは必要に応じてMicrosoft.Extensions.Logging.AbstractionsのILogger<T>を利用し、ApplicationLoggingやNLogを直接参照しない。Infrastructureまたはホスト側でApplicationLoggingを統合する。既存READMEに記載されたAddApplicationLoggingFromJsonとApplicationLoggingLifecycle.FlushAndShutdownを候補とする。CLIでMS DIのAddLoggingを使う方式を優先評価する。GUIでは追加のMicrosoft DIコンテナを作らず、既存ロギングProvider/LoggerFactoryを明示生成する方法をソース・実機で確認する。ApplicationLoggingに必要な独立初期化APIがない場合は上流Issueを起票して検討し、無断で二重コンテナを導入しない。

処理ID、機能名、段階、成功/失敗、件数、経過時間を記録する。ログとstdoutを分離。SQL本文、パラメータ値、接続文字列、認証情報、抽出データを出力しない。例外詳細も伏字・分類を行う。ログ設定の配置・最終運用は設定ガイドと#9を参照。

## 7. 実行制御と終了コード

### 7.1 進捗と取消・タイムアウト

ホストが外部取消（CLI Ctrl+C / GUI Cancel・閉鎖）用CTSと操作期限用CTSを所有し、リンクしたトークンをServiceから全Portへ伝搬する。CLIは既存Runnerのリンク方式を使用し、GUIは同じ意味の制御を行う。共通化の必要が判明した時だけ抽出する。接続/コマンドタイムアウトは外側の操作全体期限と別。既定値・範囲は設定ガイド参照。

進捗は段階（SQL読込/問い合わせ/CSV出力）・判明した件数を報告する。CLIは任意のstderr表示、quietでは抑制、非端末でANSIなし。GUIはUIへの通知を間引く。処理結果と通知を分離し、100%は成功確定時のみ。取消は協調的であり、トークンを無視するAPIを強制停止する契約ではない。Task.WhenAnyで処理を放置したり、.Result/.WaitでUIを塞がない。取消要求後も実処理と後始末をawaitしてから終了する。

### 7.2 CLI終了コード

上流dotnet-cli-templateの設計と整合させ、旧READMEのキャンセル3案を廃止する。

| コード | 意味 | 判定 |
| --- | --- | --- |
| 0 | 成功 | 正常結果の確定と必要な結果通知が完了、help等 |
| 1 | 実行失敗 | DB/ファイルI/O、設定・ログ初期化等の実行環境不備、予想外の例外、結果通知失敗 |
| 2 | 引数不正 | 解析不正、必須不足、入力不正、明示された--configの引数形式不正 |
| 124 | タイムアウト | 操作期限の取消、明示識別できるProviderタイムアウト |
| 130 | 取消 | ユーザー/外部停止トークンによる取消（期限と同時なら外部優先） |

設定ファイル不存在・不正値等は1（実行環境の初期化失敗）を提案し、既存APIのInvalidArguments=2とは入力引数の不正に限定して区別する。ユーザー指定値自体に誤りがある場合は2。紐づかないOperationCanceledExceptionは一般の異常（1）。取消と期限の優先は処理が取消として中断した場合の規則であり、通常の失敗を後発の取消で隠さない。

### 7.3 出力確定境界

CSVへの最終移動を業務出力の確定点にする。確定前の取消は完成ファイルを作らず130/124。確定後に取消要求が到着しただけなら、成功済みCSVを取り消さない。正常な結果通知は続け、成功した場合は0。確定後に結果通知等が実際に失敗した場合は1を返し、stderr/GUIで「CSV確定済み・結果通知失敗」を明示する。既存Runnerが出力直前に取消チェックする動作と差があるため、取り込み時に確定済みの状態を区別する拡張が必要。取消で実際に中断された場合と成功済み副作用を誤認しないことを受入条件とする。二ファイルのトランザクション・強制終了時のロールバックは保証しない。

## 8. 両TFMの制約

| 観点 | net48 | net10 |
| --- | --- | --- |
| 共通API | Task、CancellationToken、IProgress、IReadOnlyList、通常のclassを基準 | 同じ外部契約を維持 |
| ファイル・接続 | 利用可能なAsyncオーバーロード・同期Disposeを確認。usingで資源管理 | await using等を必要時利用、外部契約は揃える |
| WPF | Prism/Unity/Material Designの対応版・旧csproj/XAML、UIスレッドと終了検証 | net10.0-windowsおよび既存依存の適合性検証 |
| DI・設定・ログ | 対応するMicrosoft.Extensions.* / Prism / DLL版を固定、binding redirectも確認 | 対応版固定、実行時依存の競合確認 |
| JSON・DB | シリアライザ、SqlClient、ADO.NETの実装互換を検証 | 同じJSON契約・SQL結果・例外分類を検証 |

新しいランタイムAPI（Task.WaitAsync、File.Moveのoverwrite引数等）をnet48共通実装の前提にしない。テスト・実装に必要なSDKや依存版は#4/#9に従い実機で確定する。

## 9. 受入検証（実装後、不実施）

1. 両TFMでCLIとGUIが同一Request/Result・Port契約を解決できる。Fakeで同一入力のCSVと行数が一致。
2. 既存5プロジェクトの参照境界を維持し、Bootstrapにコンテナがなく、GUIはPrismのみで解決できる。
3. 実装切替、設定エラー・本番Fake拒否、起動失敗・終了時の資源解放、ログFlush。
4. CLI終了コード0/1/2/124/130、非対話、JSONと診断分離、--output/--csvの区別、help時の未初期化。
5. 取消・期限競合、DB/ファイル取消の実効性、確定前後・出力先競合、メタデータ失敗、残存一時ファイル検知、GUI二重実行防止。
6. CSVの0行・複数行・列順・特殊文字・null・日付・数値・上限・未対応型、実DB権限制限・SQLパラメータ、複数結果セット拒否。
7. 上流のCLI API、Prism登録/破棄、ApplicationLoggingのコンテナなし初期化・Flush、OmniFileAccessの動的列機能、各パッケージのnet48/net10対応を確認。

## 10. 既存設計との差分・後続Issue

- 旧READMEの同一Service・IProgress/CancellationToken、Adapter分離方針を維持。例示APIを具体化し、共通基底クラスを強制しない。
- CLI終了コード3を130へ変更し、操作期限124を追加。上流の共通CLI API/出力契約を優先。確定済み出力の取消区別と設定エラー分類は本設計の提案。
- 既存#3のBootstrap方針を明示的Factory＋各ホスト登録へ具体化。DI所有権、GUIログ初期化は未検証であり、実装で妥当性を判断する。
- CSVの仕様・上限・期限・設定既定値は初期サンプル向けの提案。実DB/Windowsの検証結果を受けて修正する。

#6で機能追加・単体/結合/実機テスト手順、#9で配布・ログ運用、#10で横断レビューと実装着手判定を行う。設計レビュー後のソース取り込み・API検証・実装・ビルド・テストはCodexなどコード実行環境を備えたエージェントで行う候補。Windows実機が必要なWPF等は対応環境で別途実施する。本Issueでは文書のみ変更する。

## 参考・確認範囲

- [dotnet-cli-template API設計](https://github.com/Shota-Hamada/dotnet-cli-template/blob/main/docs/api-design.md)（blob SHA: 74426945d41a97f64ed3573063971e43bedaf0ac）
- [wpf-material-prism-template App.xaml.cs](https://github.com/Shota-Hamada/wpf-material-prism-template/blob/main/src/WpfMaterialPrismTemplate/App.xaml.cs)（blob SHA: c2f99e82df3984163061f5bec6737b087f73774d）
- [ApplicationLogging README](https://github.com/Shota-Hamada/ApplicationLogging)（blob SHA: 712add29f90046629813197020a0c84cd4229162）
- [OmniFileAccess README](https://github.com/Shota-Hamada/OmniFileAccess)（blob SHA: fd67abf50f5731c10ea1efb0d8301ab651bd7cd2）
- Microsoft Learn: [DIガイドライン](https://learn.microsoft.com/ja-jp/dotnet/core/extensions/dependency-injection-guidelines)、[ADO.NET非同期処理](https://learn.microsoft.com/en-us/sql/connect/ado-net/asynchronous-programming)
- Prism: [型の登録](https://docs.prismlibrary.com/docs/current/dependency-injection/registering-types/)
- OWASP: [CSV Injection](https://community.owasp.org/attacks/CSV_Injection)

上記は公開資料の確認範囲であり、全ソース・DLLや対象版の実動作は未確認。

## Issue #33 の実装上の補足

net48 の CsvFileExporter は QueryResult の値を CellValue.Format で文字列化し、CSV の生成・非上書き確定・後始末を OmniFileAccess の動的 CSV API へ委譲する。確定状態と Core への例外変換、配布条件は [統合記録](issue-33-omnifileaccess-integration.md)を参照。上記の設計候補と実装済み範囲は区別する。
