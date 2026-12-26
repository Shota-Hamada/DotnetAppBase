# Issue #22 実装報告（V02）

## 前提と計画

PR #29 は 2026-12-21T15:48:01Z にマージ済み。main の 4f9878b を基点に、Core の入力・結果契約、Port の処理順序、Infrastructure の実ファイル入出力、単体/Fake結合試験の順に実装した。AGENTS.md、implement-issue、add-feature と指定の設計資料を適用した。

人の回答に基づき、上限は必須指定の不変 DataLimits とし、許可値は string、Int32、Int64、decimal、bool、DateTime、DateTimeOffset と null。上限の既定値は設けない。日時は O 形式を採用した。

5プロジェクトの責務を維持し、V02 で必要な Core と Infrastructure を作成した。Bootstrap/Cli/Gui の配置は後続 Issue の責務で、今回のソリューションは本体2件とテスト1件を含む。

## 構成・公開API・責務

すべて templates/net48 以下。公開型は Core と Infrastructure の各同名ファイルに配置した。

|配置・型|公開契約と責務|
|---|---|
|src/TemplateApp.Core/ExportQueryService|コンストラクタで3 Port と DataLimits を受け取る。ExecuteAsync(request, progress, cancellationToken) が入力検証→SQL→問い合わせ→結果検証→CSV確定の順に実行|
|ExportQueryRequest|DatabaseName、SqlPath、CsvPath、Parameters。パラメーターをコピーし、Service が絶対パス・パス競合・名前重複を検証|
|ExportQueryResult|CsvPath、RowCount。CSV確定後だけ Service が生成|
|QueryParameter / QueryParameterKind|Name、Kind、Value。名前・許可型を検査し、null の型も保持|
|QueryResult|Columns、Rows。入力の順序を保ちながらコピー。列名・行幅・許可型・サイズ上限を検査。Validate(limits, token) で Service の上限を再適用|
|DataLimits|MaxRows、MaxColumns、MaxCellCharacters、MaxTotalCharacters。正の値を必須指定|
|CellValue.Format|数値・日時の機械処理表現。サイズ計測とCSVが同じ表現を利用|
|OperationProgress|Stage、Completed、Total。総数不明は null|
|ISqlSource.ReadAsync|SQL取得と取消|
|IQueryExecutor.ExecuteAsync|論理DB名、SQL、型付きパラメーター、取消から QueryResult を返す|
|ICsvExporter.WriteAsync|正常復帰が非上書き確定完了を示す|
|InvalidRequestException|利用者が訂正できる入力エラー|
|OperationFailedException|Stage、Code、InnerException を保持。原因例外は診断専用|
|src/TemplateApp.Infrastructure/SqlFileSource|UTF-8の実ファイルを非同期読込。ストリームは呼出し内で解放|
|FakeQueryExecutor|明示した論理名・不変結果だけを使う。実DB接続なし|
|CsvFileExporter|動的ヘッダー・値をUTF-8 BOMなし、CRLFで書込み。同一ディレクトリの固有一時ファイルを File.Move で非上書き確定|
|tests/TemplateApp.Tests|Core単体、Infrastructure単体、実SQLファイル＋Fake＋実CSVの結合試験をまとめた実行形式|
|tools/check-references.py|MSBuild評価済み参照を検査。禁止参照の負例も確認|

本体の直接参照は Infrastructure→Core のみ。Core の Path 利用はパス構文の検証で、ファイルへのアクセスは Infrastructure が担当する。実行用の外部依存は追加していない。ビルド専用に V01 で使用した Microsoft.NETFramework.ReferenceAssemblies.net48 1.0.3 を PrivateAssets=all で復元する。SDK は 10.0.405 に固定。

テストは追加ライブラリなしの net48 exe。docs/testing-guide.md の MSTest は候補段階であるため、今回は例外・件数・終了コードを返す小さいテスト実行器を採用した。実行は dotnet test ではなく生成した exe を使う。

## 設計判断と境界

- サイズは UTF-16 コード単位で計測。列名もセル・合計制限に含む。数値・日時は CSV と同じ文字列表現の長さ。CSV の引用エスケープ・区切りのバイト数と実メモリ量は含まない。列数・行数も別途制限する。
- 列名・パラメーター名・Fake論理名は OrdinalIgnoreCase で比較する。列順・行順は入力のまま維持する。
- Request の Parameters と QueryResult の列・各行は読み取り専用コピー。許可型は不変値に限定し、元配列の変更を遮断する。
- SQL読込、問い合わせ、CSV出力前に進捗を通知する。CSV確定後の通知例外で確定結果を失わせないため、Service は確定後の progress.Report を行わず結果を返す。ホストの最終表示は #23/#25 の責務。
- CSV は書込・Flush・Close が完了した後で取消を最終確認する。File.Move 成功と最終確認の間に取消が競合した場合、実際の移動成功を基準とする。確定後は取消を再検査せず、完成CSVを保持する。
- 一時ファイルは CreateNew に成功した呼出しだけが所有する。失敗時に削除し、削除も失敗した場合は元の例外と削除例外を AggregateException に残して CleanupFailed とする。
- テストの確定直前・直後・レコード開始フックは internal。テストアセンブリだけに公開し、業務向けのファイルシステム抽象や公開APIを追加しない。
- SQLファイルサイズ制限は今回承認された「結果データの上限」の対象外。巨大な信頼済みSQLファイルの読込量制御は残課題。

## 再現コマンド

Windows に SDK 10.0.405、.NET Framework 4.8 ランタイムを用意する。リポジトリルートから PowerShell で実行する。

```powershell
Set-Location templates/net48
dotnet --version
dotnet restore TemplateApp.sln
dotnet build TemplateApp.sln --no-restore
& ./tests/TemplateApp.Tests/bin/Debug/net48/TemplateApp.Tests.exe
if ($LASTEXITCODE -ne 0) { throw "テスト失敗" }
python tools/check-references.py dotnet
```

Linux補助試験は templates/net48 の src と tests をリポジトリ外の隔離先へコピーし、その直下の Directory.Build.props の TargetFramework だけを net10.0 にする（LangVersion=12.0、Nullable/ImplicitUsings=enable）。その場所から SDK 10.0.405 で以下を実行する。

```sh
dotnet run --project tests/TemplateApp.Tests
```

本体の net48 ソースはコピー元を維持する。結果の互換性評価にはWindows実機で同じ43件を実行する必要がある。

## 実行結果と対応表

Debian 13.7 x64、SDK 10.0.405。net48 Debug の本体・テストをビルドして警告0、エラー0。Linux隔離コピーの net10.0 補助試験は43件成功、失敗0。Windows net48 の実行件数は0件（未実施）。

|計画|今回の試験|結果と制約|
|---|---|---|
|T01|Port順序・進捗、Request/Resultスナップショット、Fake縦断の複数行と結果パス|Linux補助試験で合格|
|T02|空論理名、相対パス、SQLとCSV同一、重複パラメーター、型不一致、未登録名|合格。Windows固有パスの実機評価は未実施|
|T03|各Port障害、SQL不存在、後続Port未実行|合格|
|T04|0行・列順、特殊文字・Unicode・null・日時・decimal・bool・Int64、非英語CultureでCSVバイト一致|合格|
|T05|行境界、列/セル/合計上限、空/重複列、行幅、未対応型、Service上限再検査|合格。実メモリ使用量の上限を保証する試験ではない|
|T06|既存先、直前競合、2処理の実並行確定、UTF-8書込失敗、一時物削除|合格。OS権限不足・後始末自体の失敗・ネットワーク共有は未実施|
|T07|開始前、各Port内の協調取消、CSVレコード開始・確定直前・確定直後|合格。SQLの実I/O待機中の取消遅延とWindows上のファイル挙動は未実施。CLI終了コードは#23|
|A01/A02|MSBuild評価済みProjectReference/明示Reference、禁止参照の負例|本体2件の参照が許可表内。Core参照なし、Infrastructure→Coreのみで循環/本体→テストなし|
|A03|Coreアセンブリ参照の補助試験とソースレビュー|UI・DI・DB型への依存なし。全ILを走査する汎用検査は未実装|

## 変更ファイルと残課題

追加は templates/net48 の global.json、Directory.Build.props、.gitignore、TemplateApp.sln、src の各公開型と AssemblyInfo.cs・2 csproj、tests の Program.cs・csproj と Core/Infrastructure/Integration/Support の試験ファイル、tools/check-references.py、およびこの報告書。既存共通基盤の改修件数は0。

Windowsでの未実施項目は上記の再現手順と権限・ファイル競合条件を用いて確認する。#23 以降では各ホストの設定値から上限を注入し、確定済み結果の通知失敗を区別する。SDK固定版、テスト実行器の採否、文字数計測の単位とヘッダー算入、名前の比較規則はレビュー対象。Issue #22 の実装とクラウド検証を提出し、Windows必須試験の完了判定を人に求める。

## PR #30 レビュー対応

### CSV と競合同期の回帰

1列の null または空文字は `""\r\n` を出力する。空行を無視する読込側でも1列1行を識別できる。複数列の空セルは従来のカンマ区切りを維持する。追加試験は null・空文字それぞれの正確なUTF-8バイトと再読込結果（ヘッダー＋空セル＋後続行）、1列0行のヘッダーのみを確認する。再読込器は当該fixtureの範囲だけを扱い、汎用CSV読込実装を本体に追加しない。

並行試験は Barrier.SignalAndWait の false を TimeoutException に変換する。例外は出力競合を扱う OperationFailedException の捕捉範囲外へ伝搬するため、同期できなければ試験全体が失敗する。両参加者の完了後は CurrentPhaseNumber=1 も確認する。片方しか到着しない Barrier を使い、タイムアウトを成功扱いしない負例を追加した。

旧39件をすべて維持し、追加4件で43件とした。net48 Debug は警告0・エラー0、Linux net10.0 隔離コピーの43件が成功。Windows net48 の実行は引き続き0件（未実施）。上記 Windows コマンドをそのまま使って再実行する。

### テストの配置と実行器

Program.cs は登録と実行結果の集計のみ。Core は入力・結果・Service、Infrastructure は実ファイルとCSV回帰、Integration は実SQL＋Fake＋CSVの縦断、Support はアサート・一時ディレクトリ・Portスタブ・同期支援を担当する。同一 partial クラスをファイルで分割し、テスト間の共通状態・ヘルパーを必要以上に公開しない。

|方式|利点|制約と採否|
|---|---|---|
|MSTest|標準的なテスト発見・フィルター・IDE連携・結果形式を利用できる|Test SDK、Adapter、Framework の版固定と net48 発見・実行検証が必要。今回の依存追加制約とWindows未検証のため保留|
|現行exe|追加パッケージなしで既存試験を維持でき、終了コード・成功失敗件数を明示できる|dotnet test による発見・TRX等の標準出力はない。今回継続採用。件数や失敗の見落としを防ぐ負例を持つ|

### Issue #24 への取消契約の引継ぎ

QueryResult のコンストラクタは同期処理で CancellationToken を受け取らず、列・行の列挙とコピー中に取消を確認しない。再検査 Validate は各行の開始で確認するが、列名・同一行のセル間では確認しない。Service は問い合わせ復帰後にも確認するため取消は伝搬するものの、生成・検査の途中で直ちに停止する保証はない。

#24 のSQL Server Adapter設計時に次を確認する。

- Reader の ReadAsync と各行・大きな値の取得時に取消を確認し、上限超過前に読み込みを止める。Reader/接続は必ず解放する。
- 列・行を取得後に QueryResult へコピーする間の取消遅延と二重保持を測定する。行数上限だけで大きなセルの負荷を制御したとみなさない。
- 必要なら生成/再検査に token を渡す契約変更案をレビューする。既存呼出しとスナップショットの不変性を保持する。
- 取消済みでの生成開始、大量行生成の途中、広い1行の検査中の取消を決定的に注入する試験を設計し、CSV出力へ進まないことを確認する。
- Windows net48 と許可済みDBで取消遅延・資源解放を実測する。今回のスタブ試験から実DBの取消応答性を推定しない。

この節は引継ぎ事項の記録であり、QueryResult の公開契約変更や #24 の実装着手は別依頼で行う。

回帰試験の検出力も隔離コピーで確認した。空セル引用とタイムアウト戻り値の検査だけを修正前へ戻すと、43件中40件成功・3件失敗となり、null・空文字・同期タイムアウト拒否の3試験が意図どおり不具合を検出した。PRのコードは修正後の状態を保持する。

> Issue #33 では CSV 出力を OmniFileAccess の動的 API へ移行する。移行後の責務・例外契約・検証状況は [統合記録](issue-33-omnifileaccess-integration.md)を参照。ここに記す独自 CSV 実装とその試験実績は移行前の記録である。
