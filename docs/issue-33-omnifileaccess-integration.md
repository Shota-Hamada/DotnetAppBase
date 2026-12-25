# Issue #33 OmniFileAccess 統合

## 責務と参照

OmniFileAccess PR #35 のマージコミットは `83458bb4ec56b088040c23528c2a5fd70be2a3aa`。本変更の DotnetAppBase 基点は `9433ecb6a332e09bb90f80dff8557f030564caa7`。net48 の配布資産 `package/binaries/net48/OmniFileAccess/OmniFileAccess.dll` を利用する。DLL実体の SHA-256 と再配布許諾は、この作業環境では未確認であるため、リポジトリにバイナリを同梱しない。正式配布前に取得元コミット、DLLと依存DLLのハッシュ、各ライセンス本文を台帳へ記録する。

```mermaid
flowchart LR
  CLI["CLI"] --> Service["Core: ExportQueryService"]
  Service --> Port["Core: ICsvExporter"]
  Port --> Adapter["Infrastructure: CsvFileExporter"]
  Adapter --> Omni["OmniFileAccess net48"]
  Omni --> CSV["CSV"]
  CLI --> Meta["ResultPresenter: 結果メタデータ"]
```

Coreは列と行の検証、DataLimits、CellValue.Formatによる数値・日時の文字列表現、処理順序とPort契約を所有する。Infrastructureは1行単位でセルを文字列に変換し、ヘッダー、エスケープ、非同期I/O、取消確認、非上書き確定、一時ファイル削除をOmniFileAccessへ委譲する。BootstrapのDI登録は維持する。CLIとCoreはOmniFileAccessの型を直接参照しない。不要になった独自のCSV生成・一時ファイル処理とAdapter内部のテスト注入フックを削除した。メタデータのJSON出力はResultPresenterが引き続き所有する。

## 公開契約と確定状態

`ICsvExporter.WriteAsync(QueryResult, string, CancellationToken)` は変更しない。CSVはUTF-8 BOMなし、CRLF、カンマ区切り、元の列順、0行でもヘッダーあり。1列の空セルは `""` で記録する。既存ファイルは上書きしない。OmniFileAccessの自動リトライは無効にし、入力の再列挙と別の出力先への自動再出力を防ぐ。QueryResultの行は既にDataLimits内のスナップショットであり、Adapterは追加の全行コピーを作らない。

OmniFileAccessの `CsvFileCleanupException` はInfrastructure内で `OperationFailedException(Stage="Csv", Code="CleanupFailed")` に変換する。`DestinationCommitted` と元例外は保持する。確定前の通常I/O失敗は `WriteFailed`、通常の取消はそのまま伝搬する。確定前の取消と削除失敗が重なれば `CleanupFailed` として元の取消原因を内包し、CLIは終了1を返す。確定後の削除失敗も終了1とし、stderrへ「CSV確定済み・後始末異常。」を記す。完成CSVは削除・再出力しない。正常確定後の結果通知失敗は別の「CSV確定済み・結果通知失敗。」で区別する。stdoutは成功結果だけに使用する。

`OperationFailedException` へ `DestinationCommitted` を追加した。既存の3引数コンストラクタと既定値falseを維持し、確定後の障害を4引数コンストラクタで表す。CLI終了コード0/1/2/124/130の意味は維持する。OmniFileAccessのハードリンク確定はOS・ファイルシステムの機能と権限に依存し、ネットワーク共有やWindows Server、電源断時の耐久性を保証済みとは扱わない。

## DLLの取得・参照とオフライン利用

OmniFileAccessの許可済み取得方法で PR #35 マージコミットのソースを取得し、上流の `scripts/build-package.ps1` でpackageを作る。net48配布ディレクトリ全体をビルド環境へ用意する。System.Text.Json 8.0.5、System.Text.Encodings.Web、Microsoft.Bcl.AsyncInterfaces、System.Memory、System.Buffers、System.Runtime.CompilerServices.Unsafe、System.Threading.Tasks.Extensionsなどの実行時依存DLLを同梱ディレクトリから実行先へ解決する。CLIの `AutoGenerateBindingRedirects` を維持し、ApplicationLoggingおよびBootstrapのSystem.Text.Json 8.0.5との版競合を実行先で検査する。対応するDLLと依存DLLを許可なくDotnetAppBaseの公開リポジトリへコミットしない。

Windows PowerShell例（`$omniDll` と `$loggingDll` は許可済み配布物の絶対パスに置き換える）。

```powershell
$omniDll = "C:\validation\OmniFileAccess\package\binaries\net48\OmniFileAccess\OmniFileAccess.dll"
$loggingDll = "C:\validation\ApplicationLogging\net48\ApplicationLogging.dll"
Get-FileHash -Algorithm SHA256 $omniDll
Get-ChildItem (Split-Path $omniDll) -Filter *.dll | Get-FileHash -Algorithm SHA256
Set-Location templates/net48
dotnet build TemplateApp.sln "-p:OmniFileAccessAssemblyPath=$omniDll" "-p:ApplicationLoggingAssemblyPath=$loggingDll"
& ./tests/TemplateApp.Tests/bin/Debug/net48/TemplateApp.Tests.exe
python tools/test-cli-process.py src/TemplateApp.Cli/bin/Debug/net48/TemplateApp.Cli.exe
python tools/check-references.py dotnet
```

`OmniFileAccessAssemblyPath` の未指定・不存在はビルドで拒否する。パス名からTFMは判定しない。事前検査で実アセンブリの `TargetFrameworkAttribute`、公開動的CSV API、取得元とSHA-256を照合し、Adapter実行時にもTFMを確認する。旧APIならビルドまたは事前検査で拒否する。上流の `offline/packages` はソースビルドのNuGetキャッシュであり、実行用DLLの代わりにはならない。DLL直接参照では `package/binaries/net48/OmniFileAccess` 内の依存DLLを実行先に用意する。

## 検証と引継ぎ

変更前のInfrastructure試験はヘッダー、特殊文字、1列の空セル、0行、既存ファイル、書込異常、取消、同一パス競合を対象としていた。変更後もバイト一致、非上書き、開始前取消、後からの取消時の完成CSV保持、Barrierによる同時書込開始、CLIの後始末異常分類を検査する。公開のCsvFileCleanupExceptionを組み立て、確定前後の例外変換と原因保持も検査する。確定境界そのものの決定的注入は上流OmniFileAccessの内部テストで実施済みだが、DotnetAppBase側では上流の内部テストAPIに依存せず、境界直前・直後の取消や実際の削除失敗を決定的には再現できない。これらを本統合の合格済みと扱わない。

この作業環境には.NET SDK、Windows net48実行環境、許可済みOmniFileAccess/ApplicationLogging DLLがない。テンプレートのglobal.jsonはSDK 10.0.405、rollForward=disableを要求する。Windows実機のビルド、CLI実プロセス、binding redirect、T06、結果メタデータの競合についての変更後実績は未検証である。実行後、テスト件数、stdout/stderr、ログ、実際にロードしたDLLのパス・TFM・SHA-256、binding redirect、残存tmpを記録する。Issue #24にはCSVの業務契約と実DBからの型変換、#25には同じCore契約のGUI通知、#26にはnet10向け中立net8.0資産への参照切替と両版回帰を引き継ぐ。

## レビュー指摘に対する検証境界

OmniFileAccess側は確定直前・直後の取消、削除失敗、二重障害と確定状態を内部テストで決定的に検査する。DotnetAppBase側は公開APIだけを使い、T06で同一パスの実並行出力の成功1件、失敗側の `Csv/WriteFailed` と未確定状態、完成CSVのバイト列と一時ファイル残存0件を検査する。開始前取消と後始末異常は別試験とする。公開 `CsvFileCleanupException` の変換からCLI終了1、stderr分類、成功通知なしまでを検査する。任意の削除失敗を本リポジトリから注入する仕組みは追加しない。

結果メタデータはCLIの `ResultPresenter` が所有する。既存ファイルの保護に加え、同一パスへの同時出力で成功1件、失敗1件、完成内容1件分、stdout空、一時ファイル残存0件を試験する。CSVとメタデータの確定方式を同一の実装として扱わない。

後始末異常のCLI診断はApplicationLoggingへ `Stage`、`Code`、`DestinationCommitted` だけを記録する。元例外、例外全文、出力パスは無条件にログへ渡さない。stderrは既存の安全な固定文言、stdoutは成功結果専用、終了コードは1を維持する。診断自体が失敗しても終了コードとstderrの分類を変えない。

## Windows net48 必須検証の実行手順

現Cloud環境はLinuxで.NET SDK、Windows net48ランタイム、承認済みDLLがないため、以下は未実施である。Windows 10/11またはWindows Server、.NET Framework 4.8、SDK 10.0.405、Windows PowerShell 5.1、Python 3を用意する。OmniFileAccess PR #35マージコミット `83458bb4ec56b088040c23528c2a5fd70be2a3aa` から許可された方法でnet48配布ディレクトリを取得する。ApplicationLoggingは利用許可済みのnet48配布物を取得する。配布物の出所、使用・再配布条件、依存DLLの出所を人が確認する。

公開リポジトリにDLLを追加せず、検証端末内に次の台帳を作る。各 `sha256` には `Get-FileHash -Algorithm SHA256` の実測値を記入する。`dependencies` には両配布物の実行時DLLを全て列挙する。台帳と実ファイルを検証記録として保管する。

```json
{
  "OmniFileAccess": {
    "path": "OmniFileAccess/package/binaries/net48/OmniFileAccess/OmniFileAccess.dll",
    "sha256": "<実測SHA-256>",
    "source": "Shota-Hamada/OmniFileAccess@83458bb4ec56b088040c23528c2a5fd70be2a3aa",
    "usage": "<確認した利用・再配布条件>"
  },
  "ApplicationLogging": {
    "path": "ApplicationLogging/net48/ApplicationLogging.dll",
    "sha256": "<実測SHA-256>",
    "source": "<承認済み取得元とコミットまたは配布識別子>",
    "usage": "<確認した利用・再配布条件>"
  },
  "dependencies": [
    {
      "path": "<依存DLLの台帳からの相対パス>",
      "sha256": "<実測SHA-256>",
      "source": "<取得元と版>",
      "usage": "<確認した利用・再配布条件>"
    }
  ]
}
```

PowerShellでPR #34のチェックアウトを開き、次を実行する。`verify-dll-assets.ps1` は実ファイルのアセンブリ名、TFM、新しい動的CSV API、ハッシュと台帳の記入を検査する。出力する `REF` を台帳の依存DLLと照合する。

```powershell
$repo = "C:\validation\DotnetAppBase"
$manifest = "C:\validation\assets.json"
$assets = Get-Content $manifest -Raw | ConvertFrom-Json
$omniDll = Join-Path (Split-Path $manifest) $assets.OmniFileAccess.path
$loggingDll = Join-Path (Split-Path $manifest) $assets.ApplicationLogging.path
Set-Location "$repo\templates\net48"
.\tools\verify-dll-assets.ps1 -ManifestPath $manifest
dotnet --info
dotnet build TemplateApp.sln "-p:OmniFileAccessAssemblyPath=$omniDll" "-p:ApplicationLoggingAssemblyPath=$loggingDll"
& .\tests\TemplateApp.Tests\bin\Debug\net48\TemplateApp.Tests.exe
python .\tools\test-cli-process.py .\src\TemplateApp.Cli\bin\Debug\net48\TemplateApp.Cli.exe
python .\tools\check-references.py dotnet
.\tools\check-runtime-assets.ps1 -ManifestPath $manifest -CliExe .\src\TemplateApp.Cli\bin\Debug\net48\TemplateApp.Cli.exe
```

失敗したコマンド以降は合格として記録しない。単体・結合テストの全件数と失敗件数、T06、メタデータ同時出力、CLIの0/1/2/124/130とstdout/stderr・ログの分離、完成CSVと既存ファイル、一時ファイル残存を記録する。`check-runtime-assets.ps1` はCLI実行先の実DLLハッシュを台帳と比較し、CLI・Bootstrap・OmniFileAccess・ApplicationLoggingが参照するDLLのアセンブリ版とbinding redirectを検査する。特にSystem.Text.Jsonとその依存DLLを確認する。実プロセス実行の成功だけで、別の端末や完全オフライン配置の成功を推定しない。

負例は隔離した台帳とDLLコピーで検査する。`OmniFileAccessAssemblyPath` の未指定・不存在はビルド失敗を確認する。実DLLをnet8.0資産に差し替え、台帳ハッシュをその実測値に更新した場合は事前検査のTFM拒否を確認する。旧APIのDLLを同様に指定した場合はAPI拒否を確認する。DLLの名前・ハッシュが台帳と違う場合の拒否も確認する。各負例は新しいPowerShellプロセスで実行し、元の台帳と配布物を変更しない。
