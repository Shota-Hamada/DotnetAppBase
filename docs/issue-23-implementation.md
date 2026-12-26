# Issue #23 先行実装報告（V03、net48）

## 状態と作業計画

最新 main a0e32b3（PR #31 マージ後）から実装。AGENTS.md、implement-issue、add-feature、component-design、configuration-guide、testing-guide、operation-guide、design-review、dependency-validation の契約を基準とした。設定検証→Bootstrapの登録→CLI実行・結果通知→ログの起動終了→単体/実プロセス試験の順で進めた。

**先行実装・レビュー待ち。Windows必須検証とライブラリ採用判定は未完了。** Linux の補助試験で既存CSV同時確定試験の不合格を検出したため、既存回帰を全件合格とは扱わない。

## 実装と責務・変更方法

|配置|役割と公開契約|
|---|---|
|Bootstrap/SettingsLoader|Load(path, environment) で単一JSON、配備プロファイル、必須項目、値域、未知/重複キー、論理名を検証する。環境変数の関数差替えはテスト用|
|Bootstrap/ValidatedAppSettings|検証済みProfile、TimeoutSeconds、DataLimits、DatabaseNamesを公開。接続文字列は内部の読み取り専用コピー|
|Bootstrap/ExportRegistration|AddExportQuery(services, settings, databaseName) が既存PortとExportQueryServiceを登録。コンテナ生成・保持なし|
|Bootstrap/ConfigurationException|秘密値を含めない起動エラー|
|Cli/CliArguments|1回実行のsql-export、必須入力、共通引数、パス正規化・衝突検査。helpは設定/ログ初期化前に処理|
|Cli/CommandExecution|期限と外部取消をリンクし、0/1/2/124/130へ変換。確定後の正常通知は0、通知失敗は1|
|Cli/ResultPresenter|JSON/text/tableの結果だけをstdoutまたは新規メタデータファイルへ出力。メタデータも一時ファイルから非上書き移動|
|Cli/Program|CLIが唯一のServiceProvider所有者。ログ初期化、Ctrl+C接続、既存Service呼出、最終ログ・Flush・Dispose|
|examples|明示選択用のFake設定、ログ設定、SQL。既存運用ファイルを上書きしないよう自動配置は行わない|
|tests/TemplateApp.Tests/Cli|既存43件に設定/DI/引数/期限/通知/保護の29件を追加|
|tools/test-cli-process.py|別プロセス起動でhelp、失敗、Fake、JSON、ログ、既存ファイル保護を13条件検査|

Core/Infrastructureのソース変更は0件。SQLの読み込みとCSVはIssue #22の実装を利用する。Fakeの固定結果（Id=1、Name=Sample）はBootstrapの登録点だけに置いた。機能追加時は業務Service・専用登録・CLIコマンドを追加し、共通実行器に業務分岐を入れない。

V03で新設した本体はBootstrapとCliの2件。Guiは後続範囲。参照はBootstrap→Core/Infrastructure、Cli→Core/Bootstrap。既存の参照検査の許可表とテスト入口・slnだけを拡張した。

## 設定・入力の具体化

- 既定設定はAppContext.BaseDirectory/application.json。明示 --config と --sql/--csv/--output はCWDから絶対パスへ正規化する。
- DOTNETAPPBASE_PROFILE 未指定はProduction。JSONのEnvironmentと一致させ、FakeはDevelopment/Testだけで許可する。SqlServer・未知モードは起動時に拒否する。
- 接続先はASCII英字開始の英数字/underscore。重複は大文字小文字を区別せず拒否。環境変数はJSONに宣言した論理名のConnectionStringだけを上書きする。Fakeでは接続に使わない。SqlClient書式検証は実DB対応時の残課題。
- DataLimitsの4値をDatabase.MaxRows/MaxColumns/MaxCellCharacters/MaxTotalCharactersとして必須指定する。Issue #22の承認済み方針を反映し、旧設定例のMaxRows既定案を暗黙採用しない。
- 設定キーは記載どおりの大小文字で要求し、未知・重複・大小文字違いを拒否する。設定内容を例外に含めない。
- Execution.TimeoutSecondsは60、範囲1〜2147483。--timeoutが上書きする。接続/コマンド期限も設計値域を検査するがFakeには影響しない。
- CLIは --name value 形式。非対話を既定とし、--non-interactive/--no-colorを受理する。引数なしは2、helpは0。対話メニューは未実装。
- --quiet/--verboseは排他。Fakeの識別はquietでもstderrに出す。verboseは安全な段階名だけを出し、JSONへ混入させない。
- Windowsの別名・リンクを含むパス競合、ファイル移動の実挙動は未検証。既存ファイルへの出力は実I/Oで保護する方針。

## ApplicationLogging PR #50 と採用境界

確認時の PR #50 は OPEN/Draft、head 0e5c961f36237b15486be2dfdf23cfb79e45e611。製品コードの基点は 831617e4c0355cd065f6b77c9bc8fce4639198eb。製品API・TFM・依存の変更を伴うPRではない。

|項目|確認状態と今回の扱い|
|---|---|
|既存API|AddApplicationLoggingFromJson、ApplicationLoggingConfiguration.LoadFromJson、ApplicationLoggingLifecycle.Flush をソース・DLLで確認し利用|
|終了順序|PR #50の macOS net8/net10で正常/取消/例外×4順序の検証報告。投入停止→最終ログ→Flush→ホスト所有provider.Disposeを今回の暫定順序とした|
|net48|PR #50はクロスビルドのみ。今回もWindowsの実行・最終行・ロック解除・binding redirectは未検証|
|DLL消費|今回は製品をコピー実装せずReference/HintPathで直接消費。DLLとtargetsはGitへ同梱しない|
|ログ障害|起動前に設定とログディレクトリの作成・一時プローブ書込を確認。非同期ログの途中書込障害・全レコード到達検出は未確定|
|UDP|先行実装ではNetwork.Enabled=trueを拒否。検証環境・採用判定の追加が必要|
|許諾|上流ApplicationLogging/CLIテンプレートの再配布条件は未確認。CLI契約は必要部分を独立実装し上流ソースを取り込んでいない|
|正式採用|Windows検証、依存版、許諾・配布条件、ログ障害の検出/継続方針の人の判断が必要|

今回のログはstdoutへ書かず、OperationId Scopeと開始/終了コードだけをJSONLに出す。SQL、パラメーター値、接続文字列、外部例外全文は出さない。ログ設定は上流契約に従う。上流が受理する未知キー等の扱いまで業務JSONの厳密検証と同一とは保証しない。

## 依存とビルド

SDKは既存の10.0.405。BootstrapはMicrosoft.Extensions.DependencyInjection.Abstractions 8.0.0とSystem.Text.Json 8.0.5を使用。CliはMicrosoft.Extensions.DependencyInjection/Logging 8.0.0、NLog 6.2.1、NLog.Extensions.Logging 6.2.0、NLog.Targets.Network 6.1.5と外部ApplicationLogging net48 DLLを使用する。V01/上流のnet48候補版に合わせた。CLIはAutoGenerateBindingRedirectsを有効化したが、Windowsでの実ロードは未確認。

ApplicationLoggingAssemblyPathは絶対パスで指定する。省略時の全体ビルドはエラーにして、未確認の代替DLLへ切り替えない。既存Core/Infrastructureだけは従来どおりビルドできる。

Windows PowerShell の再現例（参照DLLの取得・許諾確認は利用者が行う）。

```powershell
Set-Location templates/net48
$loggingDll = "C:\validation\ApplicationLogging\bin\Release\net48\ApplicationLogging.dll"
dotnet build TemplateApp.sln "-p:ApplicationLoggingAssemblyPath=$loggingDll"
& ./tests/TemplateApp.Tests/bin/Debug/net48/TemplateApp.Tests.exe
python tools/test-cli-process.py src/TemplateApp.Cli/bin/Debug/net48/TemplateApp.Cli.exe
python tools/check-references.py dotnet
```

手動Fake例（設定の上限値は検証用例で、運用の既定値ではない）。

```powershell
Copy-Item examples/applicationlogging.example.json src/TemplateApp.Cli/bin/Debug/net48/applicationlogging.json
$env:DOTNETAPPBASE_PROFILE = "Development"
& ./src/TemplateApp.Cli/bin/Debug/net48/TemplateApp.Cli.exe sql-export --db MainDb --sql examples/sample.sql --csv ./result.csv --config examples/application.Development.example.json --format json --non-interactive
```

Linux補助検証はsrc/testsをリポジトリ外へコピーしてTargetFrameworkをnet10.0へ変更し、CLIのMicrosoft.Extensions.Logging/DependencyInjectionだけ10.0.0に合わせ、ApplicationLogging net8.0 DLLを明示した。上流PR #50と同様にホストTFMによる依存選択の差を扱うための検証専用変更である。

```sh
dotnet run --project tests/TemplateApp.Tests -p:ApplicationLoggingAssemblyPath=/absolute/net8.0/ApplicationLogging.dll
python /repo/templates/net48/tools/test-cli-process.py /isolated/src/TemplateApp.Cli/bin/Debug/net10.0/TemplateApp.Cli.dll --dotnet /sdk/dotnet
```

## 結果と未達条件

Debian 13.7 x64 / SDK 10.0.405。

|対象|実績|判定|
|---|---|---|
|net48本体4件＋テストの最終ビルド|警告0、エラー0|クロスビルド合格|
|Linux補助・72件|初回72成功。取消帰属判定追加後は71成功・1失敗|不合格を保持|
|Linux実プロセス13条件|help、不足/矛盾/パス衝突、設定欠落、Production、未知キー、正常JSON/CSV/最終JSONL、既存CSV、確定後通知失敗、書込先不正|13件合格|
|A01/A02/A04/A05|評価済み参照4件が許可表内。BootstrapにBuildServiceProviderなし、既存Serviceの利用を確認|静的確認合格|
|Windows net48の実行|0件|未実施|

不合格は既存 T06 実並行競合。2参加者がBarrierを通過した後の File.Move で、成功数の期待1に対し実績2となった。Linux補助環境の同時確定で再現し、先行修正の同期検査を弱める変更は行っていない。既存Infrastructureのソース差分は0件。Windows実機でCSVおよびメタデータの同時確定と非上書きを必須確認する。Linux向け保証には別途原因調査と対策が必要。

T08/T09の124/130・無関係な取消=1・確定後通知は注入試験で検証。Ctrl+Cの実プロセス配送とWindows期限競合は未実施。C01〜C05はFake/CLIの範囲で検証し、実接続文字列のProvider検証は対象外。C07は起動失敗・ディレクトリ不正・JSONL最終行をLinuxで検証したが、途中の非同期ログ障害・UDP・Windowsの資源終了は未完了。T10〜T13/T16の実プロセス結果はLinux補助結果として扱う。

## 変更ファイルと次の判断

追加はBootstrapのcsprojと設定・登録・例外・AssemblyInfo、CliのcsprojとProgram/引数/実行器/結果通知/AssemblyInfo、examplesの3ファイル、Cli/CliTests.cs、tools/test-cli-process.py、この報告書。更新はsln、テスト入口・csproj、参照検査の登録表。既存業務Core/Infrastructureの改修は0件。

人によるレビュー対象は設定スキーマの必須上限4値、非対話の先行CLI、外部DLLの取得・採用条件、ログ終了順序、Windows必須試験、Linux補助競合不合格の扱い。Issue #23は通常の関連付けで提出し、完了/リリース可能とはしない。

> Issue #33 では CSV 出力を OmniFileAccess の動的 API へ移行する。移行後の責務・例外契約・検証状況は [統合記録](issue-33-omnifileaccess-integration.md)を参照。ここに記す独自 CSV 実装とその試験実績は移行前の記録である。

## Issue #33 後の残課題（net48版の完成判定まで）

上記のWindows未実施とLinux補助結果はIssue #23先行実装時点の記録である。Issue #33のWindows net48試験では終了コード124/130の分類を単体試験で確認したが、CLI実プロセスの取消・期限試験は未実施のままである。net48版の完成判定までに、Ctrl+Cによるキャンセル、実プロセスでのタイムアウト、キャンセル時の資源解放、CSV確定前後の完成物と一時ファイル、終了コード124/130とstdout/stderrの分離をWindowsで検証する。確定境界への故障注入はOmniFileAccess側の責務とし、CLIから観測できる契約を確認する。今回のIssue #33フォローアップではこれらの実プロセス試験を追加しない。
