# Issue #33 OmniFileAccess 統合

## 責務と参照

OmniFileAccess PR #35 のマージコミットは `83458bb4ec56b088040c23528c2a5fd70be2a3aa`。PR #34の開発基点は `9433ecb6a332e09bb90f80dff8557f030564caa7`、今回のフォローアップ基点はPR #34マージ後の `918ca563b05c25f1c1d5deefb7f88ea2bc83f1e9`。net48 の配布資産 `package/binaries/net48/OmniFileAccess/OmniFileAccess.dll` を利用する。DLL本体と依存DLLのSHA-256は後掲のWindows実機検証で確認済み。公開再配布許諾は未確認のため、DLLはリポジトリに同梱しない。正式配布前に各ライセンス本文を確認する。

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

Windowsでの取得物台帳、事前検査、ビルド、全テスト、実プロセスと実行先依存DLLの検査は下記の「Windows net48 必須検証の実行手順」に従う。

`OmniFileAccessAssemblyPath` の未指定・不存在はビルドで拒否する。パス名からTFMは判定しない。事前検査で実アセンブリの `TargetFrameworkAttribute`、公開動的CSV API、取得元とSHA-256を照合し、Adapter実行時にもTFMを確認する。旧APIならビルドまたは事前検査で拒否する。上流の `offline/packages` はソースビルドのNuGetキャッシュであり、実行用DLLの代わりにはならない。DLL直接参照では `package/binaries/net48/OmniFileAccess` 内の依存DLLを実行先に用意する。

## 検証と引継ぎ

変更前のInfrastructure試験はヘッダー、特殊文字、1列の空セル、0行、既存ファイル、書込異常、取消、同一パス競合を対象としていた。変更後もバイト一致、非上書き、開始前取消、サービス完了後の取消時の完成CSV保持、Barrierによる同時書込開始、CLIの後始末異常分類を検査する。公開のCsvFileCleanupExceptionを組み立て、確定前後の例外変換と原因保持も検査する。確定境界そのものの決定的注入は上流OmniFileAccessの内部テストで実施済みだが、DotnetAppBase側では上流の内部テストAPIに依存せず、境界直前・直後の取消や実際の削除失敗を決定的には再現できない。これらを本統合の合格済みと扱わない。

PR #34の先行Cloud環境には.NET SDK、Windows net48実行環境、許可済みOmniFileAccess/ApplicationLogging DLLがなかった。その時点の制約と後続のWindows実機結果を区別して末尾に記す。テンプレートのglobal.jsonはSDK 10.0.405、rollForward=disableを要求する。DLLの実行先ハッシュ・版・binding redirectは静的検査、CLIのCSV・ログ出力は実プロセス試験として記録する。静的検査だけで個々のDLLの実ロードを証明したとは扱わない。Issue #24にはCSVの業務契約と実DBからの型変換、#25には同じCore契約のGUI通知、#26にはnet10向け中立net8.0資産への参照切替と両版回帰を引き継ぐ。

## レビュー指摘に対する検証境界

OmniFileAccess側は確定直前・直後の取消、削除失敗、二重障害と確定状態を内部テストで決定的に検査する。DotnetAppBase側は公開APIだけを使い、T06で同一パスの実並行出力の成功1件、失敗側の `Csv/WriteFailed` と未確定状態、完成CSVのバイト列と一時ファイル残存0件を検査する。開始前取消と後始末異常は別試験とする。公開 `CsvFileCleanupException` の変換からCLI終了1、stderr分類、成功通知なしまでを検査する。任意の削除失敗を本リポジトリから注入する仕組みは追加しない。

結果メタデータはCLIの `ResultPresenter` が所有する。既存ファイルの保護に加え、同一パスへの同時出力で成功1件、失敗1件、完成内容1件分、stdout空、一時ファイル残存0件を試験する。CSVとメタデータの確定方式を同一の実装として扱わない。

後始末異常のCLI診断はApplicationLoggingへ `Stage`、`Code`、`DestinationCommitted` だけを記録する。元例外、例外全文、出力パスは無条件にログへ渡さない。stderrは既存の安全な固定文言、stdoutは成功結果専用、終了コードは1を維持する。診断自体が失敗しても終了コードとstderrの分類を変えない。

## Windows net48 必須検証の実行手順

以下はPR #34の先行Cloud段階で作成した手順である。当時は実行できなかったが、後掲のWindows実機記録で実施状況を更新している。Windows 10/11またはWindows Server、.NET Framework 4.8、SDK 10.0.405、Windows PowerShell 5.1、Python 3を用意する。OmniFileAccess PR #35マージコミット `83458bb4ec56b088040c23528c2a5fd70be2a3aa` から許可された方法でnet48配布ディレクトリを取得する。ApplicationLoggingは利用許可済みのnet48配布物を取得する。配布物の出所、使用・再配布条件、依存DLLの出所を人が確認する。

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

失敗したコマンド以降は合格として記録しない。単体・結合テストの全件数と失敗件数、T06、メタデータ同時出力、CLIの0/1/2/124/130とstdout/stderr・ログの分離、完成CSVと既存ファイル、一時ファイル残存を記録する。`check-runtime-assets.ps1` はCLI実行先の実DLLハッシュを台帳と比較し、CLI・Bootstrap・Infrastructure・OmniFileAccess・ApplicationLoggingが参照する外部DLLのアセンブリ版とbinding redirectを静的に検査する。特にSystem.Text.Jsonとその依存DLLを確認する。個々のDLLの実ロードを証明する試験とは区別する。実プロセス実行の成功だけで、別の端末や完全オフライン配置の成功を推定しない。

負例は隔離した台帳とDLLコピーで検査する。`OmniFileAccessAssemblyPath` の未指定・不存在はビルド失敗を確認する。実DLLをnet8.0資産に差し替え、台帳ハッシュをその実測値に更新した場合は事前検査のTFM拒否を確認する。旧APIのDLLを同様に指定した場合はAPI拒否を確認する。DLLの名前・ハッシュが台帳と違う場合の拒否も確認する。各負例は新しいPowerShellプロセスで実行し、元の台帳と配布物を変更しない。

## Windows実機検証記録（2026-12-26）

### 実行環境と検証対象

| 項目 | 実測 |
| --- | --- |
| DotnetAppBase | `main` 基点 `9433ecb6a332e09bb90f80dff8557f030564caa7`。検証開始時のPR #34 head `c57a0783f990938ae4dc288b9bcee0499b505504`、第1回修正後 `89cbcccd6858c4ef9e079ff0e4c0a955ffe30881`、最終ソース修正後 `d15211362e8bf91232c5d945977db0d603e6502b`。各検証対象でMacとWindowsのコミット一致を確認 |
| Windows | Windows 10系 build 19045、Windows PowerShell 5.1.19041.6392、.NET Framework v4 Full Version `4.8.09037` / Release `533325`、net48参照アセンブリあり |
| ビルド | WindowsのVisual Studio 2022 Community MSBuild 17.14.23。SDK 8.0.425 / 9.0.305は既設。SDK 10.0.405を許可後にIssue専用領域へZIP展開し、`global.json` 配下で選択を確認 |
| Python・Git | Python 3.12.7を許可後に同じ隔離領域へ展開。Git 2.46.0.windows.1 |
| 復元 | WindowsからGitHub・NuGetへの接続不可。Macで取得した150個のnupkgをSHA-256照合後に隔離ローカルフィードへ展開し、`--source` で復元。Windowsの既存NuGet設定・キャッシュは変更していない |
| 検証領域 | ユーザー一時領域内のIssue専用ディレクトリ。既存の開発・検証資産は上書きしていない |

WindowsからGitHubへ接続できなかったため、MacでGit bundleを作って転送した。開始時bundleのSHA-256は転送前後で `45a19f30049242b3bfed3376be05dd1d29975a60c94f73e990b2bfa723d645d6`、第1回修正後bundleは `7721a61ffadac8475d36d52f4cfffa8518abbaa544ad80107cd027783390f161`、最終ソース修正後bundleは `35b65e63d72e365899d5426ed2c9e447a4d263f1dddbc0c43fb8f74ab1cbc3d0` で一致した。接続情報と端末固有パスは公開記録に含めない。

公式配布物の検査値は、Microsoft SDK 10.0.405 Windows x64 ZIPのSHA-512 `0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282`、Python 3.12.7 Windows embeddable x64 ZIPの公式MD5 `4c0a5a44d4ca1d0bc76fe08ea8b76adc`。両ZIPは展開テストを通過し、Windowsへの転送ハッシュも一致した。

### 外部ライブラリと依存DLL

今回の検証用ローカル利用は人から許可された。両リポジトリの指定コミットのツリーにはLICENSE/COPYING/NOTICEがない。公開再配布条件は未提示のため、DLLはDotnetAppBaseのGitへ追加せず、再配布もしていない。OmniFileAccessとApplicationLoggingはMacのSDK 8.0.425で、各上流の `scripts/build-package.ps1 -SkipTests` を使い正式なnet48配布ディレクトリを生成した。OmniFileAccessは警告0・エラー0、ApplicationLoggingは既存CS8604警告1・エラー0。上流テストをMacで実施したとは扱わない。ApplicationLogging PR #50の既報はnet48クロスビルドまでで、Windows net48実行は未実施だった。

| ライブラリ | 取得元コミット | TFM | アセンブリ版 | Windows実物SHA-256 | 利用・再配布 |
| --- | --- | --- | --- | --- | --- |
| OmniFileAccess | `83458bb4ec56b088040c23528c2a5fd70be2a3aa`（PR #35マージ） | `.NETFramework,Version=v4.8` | `1.0.0.0` | `9f6bef3ae686d32beca9888c18c069212f96845a0393139f526b9f60cb9912bf` | 隔離検証での利用を許可。公開再配布条件は未確認 |
| ApplicationLogging | `13ffdcb85046cd18e1e486e6f9cc27be9a6233e4`（PR #50マージ） | `.NETFramework,Version=v4.8` | `1.0.0.0` | `ec8c28a0b5410e19a1756400fdd742e69c9371da0ba61a1f79f37517d7c61b02` | 隔離検証での利用を許可。公開再配布条件は未確認 |

依存DLLは配布ディレクトリから20件を列挙した。共通する9件は両配布物で同一ハッシュだった。下表のSHA-256とアセンブリ版はWindowsの実ファイルから取得した。ライセンス列はNuGetのnuspecに記された式または旧 `licenseUrl` であり、公開再配布の判断は別途必要である。

| NuGet取得元・版 | アセンブリ版 | SHA-256 | nuspecのライセンス表記 |
| --- | --- | --- | --- |
| Microsoft.Bcl.AsyncInterfaces@8.0.0 | 8.0.0.0 | `80678203bd0203a6594f4e330b22543c0de5059382bb1c9334b7868b8f31b1bc` | license=MIT |
| Microsoft.Extensions.Configuration.Abstractions@8.0.0 | 8.0.0.0 | `47bcc0dd74ab89d355309b86aa9bc4da05b250a7d3ae558e424bbb85588d2e95` | license=MIT |
| Microsoft.Extensions.DependencyInjection.Abstractions@8.0.0 | 8.0.0.0 | `c5a119ec89471194b505140fba13001fa05f81c4b4725b80bb63ccb4e1408c1e` | license=MIT |
| Microsoft.Extensions.DependencyInjection@8.0.0 | 8.0.0.0 | `18b39777ee45220217459641991ab700bc9253acaf0940cf6e017e9392b43698` | license=MIT |
| Microsoft.Extensions.Logging.Abstractions@8.0.0 | 8.0.0.0 | `5907c585797617c998df0953d2a05d334a9d80f04a5c0bc20377725327e3355d` | license=MIT |
| Microsoft.Extensions.Logging@8.0.0 | 8.0.0.0 | `c7756fe1d2641d905a61d11ccdda2acc94c3379a81ba5a280aaf4c1fe4f289ab` | license=MIT |
| Microsoft.Extensions.Options@8.0.0 | 8.0.0.0 | `854f50bfd46336b9a7a0a8803e608d53874cb2e5e1cb7f0ff78865395ad87ef4` | license=MIT |
| Microsoft.Extensions.Primitives@8.0.0 | 8.0.0.0 | `3c6ea55594433e2f0340227bd1588fbab1ba8a10c99319b528cc5573259340cb` | license=MIT |
| NLog.Extensions.Logging@6.2.0 | 6.0.0.0 | `cd0235f03de73fb6a67db937493a1a24dd4e02c436d96d59217fc0005dee4ed1` | license=BSD-2-Clause |
| NLog.Targets.Network@6.1.5 | 6.0.0.0 | `9560b7c879dd5eadba43b772136cb1750419238be59fa0acf2fa0d0cd7f2339b` | license=BSD-3-Clause |
| NLog@6.2.1 | 6.0.0.0 | `2b7d5e7b8ce533002ba08b8aa3667e72a32bc41abc56ffd9d50d4b9287816a9e` | license=BSD-3-Clause |
| System.Buffers@4.5.1 | 4.0.3.0 | `accccfbe45d9f08ffeed9916e37b33e98c65be012cfff6e7fa7b67210ce1fefb` | licenseUrl=https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |
| System.Diagnostics.DiagnosticSource@8.0.0 | 8.0.0.0 | `c8a5ca93d8e40dafd48759226f70f90af8ccbc3a8df45d4e6fd5dc5626b05ab9` | license=MIT |
| System.Memory@4.5.5 | 4.0.1.2 | `bf3fb84664f4097f1a8a9bc71a51dcf8cf1a905d4080a4d290da1730866e856f` | licenseUrl=https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |
| System.Numerics.Vectors@4.5.0 | 4.1.4.0 | `1d3ef8698281e7cf7371d1554afef5872b39f96c26da772210a33da041ba1183` | licenseUrl=https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |
| System.Runtime.CompilerServices.Unsafe@6.0.0 | 6.0.0.0 | `37768488e8ef45729bc7d9a2677633c6450042975bb96516e186da6cb9cd0dcf` | license=MIT |
| System.Text.Encodings.Web@8.0.0 | 8.0.0.0 | `e9c4f5eed186cb129c527c4b8d67d163ea2f2396e9d8b96e30b5e7c12203ce84` | license=MIT |
| System.Text.Json@8.0.5 | 8.0.0.5 | `86c3f263ae9b4469ab1266c80471087082447eb4a38e6b97bf5e84de15c07a1d` | license=MIT |
| System.Threading.Tasks.Extensions@4.5.4 | 4.2.0.1 | `4f81ffd0dc7204db75afc35ea4291769b07c440592f28894260eea76626a23c6` | licenseUrl=https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |
| System.ValueTuple@4.5.0 | 4.0.3.0 | `e905d102585b22c6df04f219af5cbdbfa7bc165979e9788b62df6dcc165e10f4` | licenseUrl=https://github.com/dotnet/corefx/blob/master/LICENSE.TXT |

### 実行コマンドと結果

Windowsの隔離チェックアウトで以下を実行した。`<隔離領域>` は公開記録で実パスを伏せた表記であり、DLLパスは同領域の上流配布ディレクトリを指す。PowerShellスクリプトには端末設定を変更しないプロセス限定の `-ExecutionPolicy Bypass` を用いた。

```powershell
$dotnet = '<隔離領域>\sdk10\dotnet.exe'
$python = '<隔離領域>\python312\python.exe'
$manifest = '<隔離領域>\assets.json'
$omniDll = '<隔離領域>\omni-package\binaries\net48\OmniFileAccess\OmniFileAccess.dll'
$loggingDll = '<隔離領域>\logging-package\binaries\net48\ApplicationLogging\ApplicationLogging.dll'
Set-Location '<隔離領域>\DotnetAppBase\templates\net48'
.\tools\verify-dll-assets.ps1 -ManifestPath $manifest
& $dotnet restore TemplateApp.sln --source '<隔離領域>\feed' '-p:NuGetAudit=false' "-p:OmniFileAccessAssemblyPath=$omniDll" "-p:ApplicationLoggingAssemblyPath=$loggingDll"
& $dotnet build TemplateApp.sln --no-restore "-p:OmniFileAccessAssemblyPath=$omniDll" "-p:ApplicationLoggingAssemblyPath=$loggingDll"
& .\tests\TemplateApp.Tests\bin\Debug\net48\TemplateApp.Tests.exe
& $python .\tools\test-cli-process.py .\src\TemplateApp.Cli\bin\Debug\net48\TemplateApp.Cli.exe
& $python .\tools\check-references.py $dotnet
.\tools\check-runtime-assets.ps1 -ManifestPath $manifest -CliExe .\src\TemplateApp.Cli\bin\Debug\net48\TemplateApp.Cli.exe
```

| 対象 | 期待値 | 実測 | 判定 |
| --- | --- | --- | --- |
| `verify-dll-assets.ps1` | 本体2件・依存20件のハッシュ、TFM、新APIと台帳の一致 | 22件通過 | 合格 |
| `dotnet restore TemplateApp.sln` | 隔離ローカルフィードから復元 | 5プロジェクト復元、終了0 | 合格 |
| `dotnet build TemplateApp.sln --no-restore` | net48、警告0・エラー0 | 5プロジェクト生成、警告0・エラー0 | 合格 |
| 全単体・結合テスト | 全件成功 | 74件成功・失敗0。追加5回の反復と最終ソースコミットでの再実行も毎回74件成功・失敗0。計7回、518件成功 | 合格 |
| T06実並行競合・T13メタデータ同時出力 | 毎回、同一パス成功1件・失敗1件、既存ファイル保持、完成内容正常、tmp残存0 | 74件の試験内で両試験を計7回通過。T06失敗側は `Csv/WriteFailed`、`DestinationCommitted=false` | 合格 |
| `test-cli-process.py` | 実プロセスの入出力・ログ・CSVを検査 | 修正後13件成功・失敗0。終了コード0/1/2、stdout/stderr分離、既存CSVと結果メタデータ保持、最終JSONLマーカー、秘密文字列非出力を確認 | 合格 |
| 終了コード124/130 | 取消・期限を分類 | `CommandExecution` のnet48試験で各分類を通過。CLI実プロセスからの強制取消・期限注入は未実施 | 単体試験は合格、実プロセスは未実施 |
| `check-references.py` | 許可参照だけ | Core・Infrastructure・Bootstrap・Cliの4件通過、禁止参照の負例も通過 | 合格 |
| `check-runtime-assets.ps1` | 実行先ハッシュ、依存版、binding redirect一致 | 42項目通過。CLI実行先configに `System.Runtime.CompilerServices.Unsafe` の `0.0.0.0-6.0.0.0 → 6.0.0.0` が1件。`System.Text.Json` 実アセンブリ版 `8.0.0.5` | 合格 |
| DLL負例 | ハッシュ違い、不存在、net8.0資産、旧APIを拒否 | 4種類を隔離台帳・独立PowerShellプロセスで拒否。旧APIは `b550ca628859f0e0f4c0e6da11407fe0aedc835b` のnet48 DLL | 合格 |
| DLL未指定ビルド負例 | `OmniFileAccessAssemblyPath` 未指定を拒否 | build終了1、指定不足を報告 | 合格 |

CSVのUTF-8 BOMなし、CRLF、引用符・特殊文字、1列空セル、0行ヘッダー、非上書き、取消、書込異常後のtmp削除は上記74件中のT04/T06/T07試験で実測した。CSV確定後の通知失敗と後始末分類はT09、結果メタデータの非上書きと同時出力はT13、CLIの最終ログとFlushは13件の実プロセス試験で確認した。完成CSVを削除・再出力する処理は行っていない。

### 発見した問題と修正

1. Windows PowerShell 5.1はBOMなしUTF-8の日本語文字列を誤読し、`verify-dll-assets.ps1` で構文エラー3件、`check-runtime-assets.ps1` で6件を出した。両ファイルにUTF-8 BOMを追加し、`Parser.ParseFile` で2件中2件エラー0を確認した。
2. WindowsのCLI stdout/stderrとApplicationLogging JSONLは文字コードが異なる。`test-cli-process.py` がJSONLも端末の既定文字コードで読んで失敗した。JSONL読込だけUTF-8を明示し、最終行の終了マーカーと秘密文字列不在も確認するようにした。修正後の実プロセス13件は成功した。
3. `verify-dll-assets.ps1` はnet8.0 DLLの属性読取で`System.Runtime`の解決に失敗し、TFM分類前に例外が出た。属性を読めないDLLを対象TFMとして受け入れない固定の診断へ変えた。正規22件の通過とnet8.0資産のTFM拒否を再確認した。

### 未検証事項とIssue #24への判断

CSV確定境界の直前・直後で取消と一時ファイル削除失敗を決定的に重ねる試験はDotnetAppBase側で未実施であり、公開例外を使った契約試験と上流内部試験の範囲にとどまる。CLIの124/130を実プロセスへ注入する試験、Windowsネットワーク共有・ハードリンク非対応領域・電源断、配布先クリーン端末での導入、公開再配布条件の確認も未実施。今回のローカルフィード復元を他端末での完全オフライン配布合格とは扱わない。

Windows net48でのIssue #33の指定コマンドとCSV/CLIの基本契約は合格した。Issue #24への技術的な移行は可能だが、外部DLLの公開再配布条件と残る運用境界の採否は人の判断を要する。Issue #24のSQL Server Adapterにはこの時点で着手しなかった。PR #34はこの記録時点でDraftを維持し、その後mainへマージされた。

## PR #34マージ後の最終レビュー対応（2026-12-26）

直前の節はPR #34時点の記録であり、その後PR #34はmainへマージされた。以下はmain `918ca563b05c25f1c1d5deefb7f88ea2bc83f1e9` を基点にしたフォローアップの実績である。Windows検証対象ソース `fde656c9792b20bca0464bd9d166afe3bcc19917` とMacのコミットが一致することをGit bundleのSHA-256 `9d3d1de51cea27fe7dbb763b4118b6db436f23457e47fe2c34f1aca8e6ad6c87` とチェックアウトのHEADで確認した。SDK 10.0.405、Python 3.12.7、許可済みの上流DLL、隔離NuGetフィードは前節と同じものを再利用した。検証領域は別チェックアウトとし、既存資産を上書きしていない。

| 指摘 | 修正と検証境界 |
| --- | --- |
| 取消試験 | `InfrastructureTests.cs` の名称を「サービス完了後の取消で完成CSV保持」に変更。サービス完了後の完成物保護を引き続き検査する。確定境界の決定的な取消・削除失敗注入はOmniFileAccess側の内部試験が担い、DotnetAppBase側には重複する注入機構を追加しない |
| 実行時DLL | `check-runtime-assets.ps1` にInfrastructureの参照を追加。現在の5アセンブリが参照するnet48標準の `mscorlib`、`System`、`System.Core` だけを実行先DLL検査から除外し、他の参照DLLがなければ不合格にする。台帳SHA-256、実アセンブリ版、binding redirectの検査は維持 |
| CLI取消・期限 | 終了コード124/130の単体試験は合格済み。Ctrl+C、実プロセスのタイムアウト、資源解放、CSV確定前後、終了コードとstdout/stderrは[Issue #23の残課題](issue-23-implementation.md)としてnet48版完成判定までに検証する。今回のPRで試験器や製品機能を増やさない |

Windows PowerShell 5.1の独立プロセスから、前節に示した同じ `verify-dll-assets.ps1`、`dotnet restore TemplateApp.sln`、`dotnet build TemplateApp.sln --no-restore`、テストexe、`test-cli-process.py`、`check-references.py`、`check-runtime-assets.ps1` を実行した。SDK、Python、DLLパスは前節の隔離領域を指す。DLL負例はCLI出力先ディレクトリの隔離コピーを使い、原本と台帳を変更していない。

| 対象 | 期待値 | 実測 | 判定 |
| --- | --- | --- | --- |
| DLL事前検査・復元・ビルド | 22件一致、5プロジェクト生成 | 22件合格、復元成功、ビルド警告0・エラー0 | 合格 |
| 全単体・結合テスト | 74件全件成功 | 74件成功・失敗0を4回、累計296件成功。T06/T13も各回通過 | 合格 |
| CLI実プロセス | 前回13件を維持 | 13件成功・失敗0。0/1/2、CSV保護、ログ最終行を確認 | 合格 |
| 参照境界 | 4プロジェクトと負例 | 4プロジェクトと禁止参照負例が通過 | 合格 |
| 実行時DLL静的検査 | ハッシュ・版・redirect・Infrastructure参照 | 44項目合格。前回42項目にInfrastructure→Core/OmniFileAccessの2参照を追加 | 合格 |
| 実行時DLL負例 | 外部DLL不存在と版不一致を拒否 | `System.Text.Json.dll` を除いたコピーと、`TemplateApp.Core.dll` を版 `9.0.0.0` に差し替えたコピーをそれぞれ拒否 | 合格 |

実行時DLLスクリプトの44件は**静的検査**の件数である。CLIの13件は別プロセスで業務経路を実行した実績だが、全ての依存DLLがその経路で実ロードされたことの証明ではない。前回の74件・13件という1回あたりの件数は維持した。実行時DLL静的検査だけがInfrastructureの2参照分増えた。テスト名称の修正は件数を変えていない。

CLI実プロセスの124/130と資源解放、確定境界への決定的な注入、ネットワーク共有・クリーン端末の配布、外部DLLの公開再配布条件は引き続き未実施または未確認である。Issue #24へCSV契約と実DB型変換を引き継ぐ技術的な準備はできたが、net48版全体の完成判定と配布許可は別途人の判断を要する。Issue #24のSQL Server Adapterにはこのフォローアップでも着手していない。
