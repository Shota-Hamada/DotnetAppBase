# 機能追加・開発ガイド

対象: [Issue #6](https://github.com/Shota-Hamada/DotnetAppBase/issues/6)  
状態: 設計レビュー案（説明するファイル・コマンド・機材検索は未実装）

前提: [目的と設計思想](vision.md)、[基本アーキテクチャ](architecture.md)、[テンプレート設計](template-design.md)、[コンポーネント設計](component-design.md)、[設定ガイド](configuration-guide.md)。本書は追加手順と変更範囲を扱い、[コーディング規約](coding-standards.md)と[テストガイド](testing-guide.md)を併用する。

## 1. 作業の流れ

1. Issueで目的・利用者・入力・出力・正常/異常・受入条件、対象TFM、CLI/GUIの必要性を日本語で確認する。既存処理への影響と変更予定のファイルを列挙し、不明確な業務仕様は実装前に確認する。
2. 既存のService、Port、Adapter、共通Runner、UI基盤、設定・ログ機能を調査する。既存契約が満たせる場合は再利用し、無条件に新規抽象を作らない。
3. Coreの業務契約、必要な外部I/Oとテストケースを決める。CLI/GUIの入力・出力の形はホストに閉じ、業務ルールをCoreに置く。
4. Serviceと必要なPort/Adapter/Fakeを追加し、外部環境なしで単体・結合テストできる形にする。Fakeでも実装切替・エラー契約を守る。
5. 該当するCLI Command/Presenter（対話が必要ならPrompt）、GUI View/ViewModelを追加する。Bootstrapの機能固有の生成支援と各ホストの登録点を更新する。
6. 対象の両TFMで依存方向・単体・結合・ホスト・生成テストを実施し、実環境テストの要否を確認する。一方のビルド成功を他方の成功とみなさない。
7. 変更範囲を事前計画と比較し、テスト結果、未検証事項、設計変更理由を報告して日本語のPRを作成する。無断でmainへ直接push・マージしない。管理の詳細は#7、AI作業ルールは#8で整備する。

追加・変更は選択したテンプレート内で完結させる。DotnetAppBase本体への共通機能追加なら、net48/net10の契約・挙動を可能な範囲で揃えて個別に実装する。生成済み業務アプリはそのアプリのTFMのみを対象とし、テンプレート本体へ自動反映しない。

## 2. 変更箇所の判断

| 要求 | 最初に確認すること | 主な変更先 |
| --- | --- | --- |
| 新規業務機能 | 既存Portでデータを取得できるか | CoreのFeature、必要なUI、登録、テスト |
| 既存Serviceに別UIを追加 | 既存の入出力契約で十分か | CLIまたはGUIの機能ファイル、登録、UIテスト |
| 既存Adapterを再利用 | 同一Port・同一意味・寿命・制約を満たすか | 新規Serviceの組み立てのみ。Adapterは変更不要 |
| 新規外部I/O | 外部技術を隠蔽できる既存Portがあるか | 必要なPort、Adapter/Fake、構築・設定契約、テスト |
| 共通基盤の変更 | 複数機能共通の要求か、基盤の不具合か | 影響調査、独立Issue/設計レビュー、回帰テスト |

どのケースもCore→UI/Infrastructure/コンテナ参照は禁止。CLIとGUIの相互参照は禁止。UIはBootstrapの設定・組み立て支援を利用するが、業務実行時にBootstrapを経由しない。

## 3. 具体例: 機材検索（評価用の追加機能案）

v1.0の最小縦断サンプル（SQL実行→CSV）を実装・検証した後、機能追加容易性を評価するための別機能の例である。正式な業務仕様やv1.0必須機能を追加するものではない。

### 3.1 評価用の受入条件

- 入力: 既存の論理DB名（必須）、機材番号の前方一致検索（必須、例: 2桁のASCII数字）。
- 出力: 機材番号（文字列、先頭ゼロを維持）、機材名の一覧。機材番号昇順で表示する。
- 入力不正は外部I/Oを呼ばず拒否、該当なしは0件の正常結果。外部I/O異常、取消は正常結果に変換しない。
- CLIとGUIは同一のSearchEquipmentServiceに接続する。Fakeで同一入力から同一内容の一覧を得る。
- 検索文字列・業務上の並び順はCoreで規定する。DB側へ検索条件を伝え効率化は可能だが、実Adapter/Fakeは結果の意味を揃える。
- 実DBの表名・列・検索対象・件数上限は実装Issueで確定する。SQLパラメータ化、最小権限、読み取り専用を守る。

例: 固定Fakeデータ 011=ポンプA、012=ポンプB、021=バルブA。検索01は011、012の順で返る。99は0件。空欄、1桁、数字以外は入力エラー。DB障害は実行失敗。仕様の意味をテストで固定する。

### 3.2 ケースA: 新規業務機能（既存データ取得を再利用可能な場合）

下表は各テンプレート `templates/net48/` または `templates/net10/` からの相対パス例。生成後ならTemplateAppを実アプリ名に読み替える。既存の型付き `IEquipmentReader` Port、実Adapter/Fakeが既に上記検索条件を満たすと仮定する。最小SQL→CSVサンプルにこのPortが実在するとの意味ではない。未存在ならケースDを併用する。

| 区分 | 追加/変更ファイル（候補） | 意図 |
| --- | --- | --- |
| 追加 | src/TemplateApp.Core/Features/SearchEquipment/SearchEquipmentRequest.cs | UI非依存の入力 |
| 追加 | src/TemplateApp.Core/Features/SearchEquipment/SearchEquipmentResult.cs | 一覧、件数等の業務結果。必要な項目型も同Feature |
| 追加 | src/TemplateApp.Core/Features/SearchEquipment/SearchEquipmentService.cs | 検索・検証・順序。必要時に機能固有ISearchEquipmentService.cs |
| 追加 | src/TemplateApp.Bootstrap/DependencyInjection/SearchEquipmentFactory.cs | 設定済み既存PortからServiceを生成 |
| 追加 | src/TemplateApp.Cli/Commands/SearchEquipmentCommand.cs | 解析済み引数をRequestへ変換 |
| 追加 | src/TemplateApp.Cli/Presenters/SearchEquipmentPresenter.cs | 表/Text表現。JSONは共通処理 |
| 条件付き追加 | src/TemplateApp.Cli/Prompts/SearchEquipmentPrompt.cs | 対話メニュー対応時のみ |
| 追加 | src/TemplateApp.Gui/Views/SearchEquipmentView.xaml、同.xaml.cs（必要時） | 入力・結果表示。業務処理を置かない |
| 追加 | src/TemplateApp.Gui/ViewModels/SearchEquipmentViewModel.cs | 実行、進捗、取消、結果表示 |
| 登録点更新 | src/TemplateApp.Cli/Program.cs（またはコマンド登録ファイル） | Command・Service登録、メニュー項目 |
| 登録点更新 | src/TemplateApp.Gui/App.xaml.cs（またはナビゲーション登録ファイル） | PrismのService・View登録 |
| 条件付き画面更新 | src/TemplateApp.Gui/Views/MainWindow.xaml等 | 新機能へのナビゲーションのみ |
| 追加 | tests/TemplateApp.Core.Tests/Features/SearchEquipment/SearchEquipmentServiceTests.cs | 業務規則・Port呼出し・取消 |
| 追加 | tests/TemplateApp.Cli.Tests/Commands/SearchEquipmentCommandTests.cs、tests/TemplateApp.Gui.Tests/ViewModels/SearchEquipmentViewModelTests.cs | ホストの変換・結果・エラー |
| 追加/更新 | tests/TemplateApp.IntegrationTests/Features/SearchEquipmentTests.cs、README.md | Fake結合・CLI/GUIの利用例 |

SDK形式以外で明示的なCompile/Pageの登録が必要なら、該当csprojに新規ファイルを登録する。テストプロジェクト初回追加時のsln登録も必要。これらは基盤処理の変更とは別に計数する。

原則変更しない: 既存IEquipmentReader/Adapter/Fake、ExportQueryService、共通CommandRunner/CommonOptions/ConsoleOutput、Bootstrapの設定読込・共通起動処理、WPFの共通スタイル/テーマ、ApplicationLogging/OmniFileAccess。

処理例（設計上の利用イメージ、未実装）:

```csharp
// CLI、GUIの双方が同じ入力契約からServiceを呼び出す。
var request = new SearchEquipmentRequest("MainDb", "01");
var result = await service.ExecuteAsync(request, progress, cancellationToken);
```

機材検索は短時間の処理なら進捗を省略できる。CancellationTokenはDB等のI/Oを伴う場合に伝搬する。上記コンストラクタ・メソッドは候補。

```powershell
# 将来の利用例（未実装）
EquipmentTool.Cli.exe search-equipment --db MainDb --prefix 01 --non-interactive --format json
```

GUIは同じDB論理名・検索条件を入力欄から取得してRequestを作り、結果の行を一覧へバインドする。CLIのJSON・表とGUIの一覧は表示形式が異なっても業務結果は同一にする。

### 3.3 ケースB: 既存Serviceに別のUIを追加

例: CLIのみで利用中のSearchEquipmentServiceにGUIを追加する場合。

| 追加・修正 | ファイル候補 |
| --- | --- |
| 追加 | Gui/Views/SearchEquipmentView.xaml（必要時コードビハインド）、Gui/ViewModels/SearchEquipmentViewModel.cs |
| 登録点更新 | Gui/App.xaml.cs またはナビゲーション登録点 |
| 条件付き更新 | Gui/Views/MainWindow.xamlの入口、必要なcsproj登録 |
| テスト追加 | Gui.Tests/ViewModels/SearchEquipmentViewModelTests.cs、IntegrationTestsの同一入力比較 |

上記表のGui等はsrc/TemplateApp.Gui等の略記。既存Service・Request/Result・Port/Adapter・CLIは原則変更しない。GUIの都合で業務契約を変更する場合は、既存CLIへの影響を別途レビューする。CLIを追加する場合も同様にCommand/Presenter・必要時PromptとProgram登録、CLIテストのみを追加する。

### 3.4 ケースC: 既存Adapterを再利用 / 差し替える

既存の型付きIEquipmentReaderの取得・並び・エラー・取消契約が満たせれば、新規Serviceへの注入をBootstrapの機能固有Factoryへ追加するだけでよい。別用途だからという理由で同じDB接続やCSV実装を複製しない。既存のIQueryExecutor/ICsvExporterを他のSQL出力機能へ使う場合も同じ判断とする。

既存Portを満たす別Adapterが必要な場合、Infrastructure/Adapters/EquipmentReaderAdapterV2.cs（仮名）、Bootstrapの該当Factoryの選択処理、必要な設定型・例、Infrastructure.Tests/IntegrationTestsの契約テストを追加・更新する。既存Port・Service・UIは変更不要を目標とする。新旧混在を無条件に許容せず設定値、実装選択、資源寿命、失敗時の意味をレビューする。

### 3.5 ケースD: 新規外部I/Oが必要な場合

型付き機材検索用Portがなければ、ケースAに次を追加する。既存IQueryExecutorが任意列のSQL結果を扱える場合も、型付き機材検索という新契約を必要とするかをまず評価し、外部I/Oを隠す最小限のAdapterだけを実装する。

| 区分 | ファイル候補 |
| --- | --- |
| 追加 | Core/Ports/IEquipmentReader.cs（機能固有ならFeatures/SearchEquipment内でも可） |
| 条件付き追加 | Core/Features/SearchEquipment/EquipmentItem.cs等の外部I/O非依存モデル |
| 追加 | Infrastructure/Adapters/SqlEquipmentReader.cs |
| 追加 | Infrastructure/Fakes/FakeEquipmentReader.cs |
| 追加/更新 | Bootstrap/DependencyInjection/SearchEquipmentFactory.cs（実/Fake選択） |
| 条件付き更新 | Bootstrap/Configurationの該当型・検証、各ホストのapplication.json例（新たな設定が本当に必要な場合のみ） |
| 条件付き追加 | sql/search-equipment.sql（管理済みSQLを採用する場合） |
| 追加 | Infrastructure.Tests/Adapters/SqlEquipmentReaderTests.cs、Infrastructure.Tests/Fakes/FakeEquipmentReaderTests.cs、IntegrationTestsの実装選択・契約テスト |

表ではプロジェクト接頭辞とsrc/testsを省略。既存DB論理名・接続設定・実装切替の意味が十分なら再利用する。新しいPort固有の切替が必要な場合は[設定ガイド](configuration-guide.md)を改訂してから実装し、既定でFakeへ落とさない。汎用設定読込機構の変更は原則避け、設定スキーマ拡張と共通基盤の変更を区別する。

## 4. 追加容易性の評価方法

実装後、SQL→CSVの最小縦断サンプルを比較開始点（コミットSHA）として記録する。機材検索などの次の一機能を実装し、開始点と完了点のGit差分を比較する。net48/net10を別々に集計する。renameも変更種別として記録し、生成物・一時ファイルは除外する。比較開始点や作業範囲を途中で変更した場合は理由を残す。

| 評価軸 | 記録方法 | 目標 |
| --- | --- | --- |
| 新規業務ファイル数 | Feature、機能固有UI/Adapter等の追加数 | 必要な分だけ。固定件数目標なし |
| 既存業務実装の変更数 | 既存Service/Port/Adapter等 | 再利用できる箇所は0 |
| 登録・宣言点の変更数 | DI、Command、画面入口、機能設定、csproj/sln | 必要な変更のみ |
| 既存共通基盤実装の変更数 | Runner、共通引数、ログ・設定機構、起動/テーマ等 | 原則0（例外時は理由・影響・回帰テスト） |
| テスト・文書変更数 | 追加/変更したテスト、docs等 | 必要な受入条件を検証 |
| CLI/GUI間の業務重複 | 同一業務ルールの実装箇所をレビュー | 0、Coreへ一元化 |
| 工数と再現性 | 実作業時間、レビュー/調査/修正内訳、テスト結果 | 実測して比較。削減量は未計測 |

例: Program.csにCommand登録を1行追加するだけなら登録点変更。Program.csの共通実行制御も変更した場合は共通基盤変更としても記録し、登録だけに分類しない。ファイル数は実ファイルの重複を避けて集計し、複数区分にまたがるものは説明を付ける。既存共通基盤を新規ファイルへ移しただけの変更も0とみなさない。数を減らすため責務を不自然に統合しない。

### 作業報告の項目（日本語）

- Issue番号・目的・対象TFM・比較コミットSHA
- 追加/変更/削除ファイルと区分、共通基盤を修正した場合の理由・影響
- CLI/GUIで共有した業務API、既存Adapterと上流資産の再利用可否
- テストID・コマンド・実行環境・期待値と実績、未実施理由
- 作業時間（測定した場合のみ）、残課題、次の作業、PRリンク

## 5. 完了条件・Codexへの引継ぎ

- 受入条件、変更ファイル、依存関係、公開契約、例外・取消、設定・秘密情報、運用上の影響がレビュー可能。
- [コーディング規約](coding-standards.md)と[テストガイド](testing-guide.md)に基づく検証結果を添付する。未検証を成功として報告しない。
- 公開契約や基盤方針を変更する場合は関連設計文書を更新し、人のレビューを受ける。
- 設計フェーズは#7〜#10で管理・AI・運用・横断レビューまで整備する。実装着手承認後は、既存ソースの詳細調査、両TFM統合、最小サンプルの実装・ビルド・テストをCodex等のコード実行環境で行うことを推奨する。WPF、実DB、オフラインは適切なWindows検証環境が必要。技術上の前提検証が先に必要なら、承認を得て小さな検証Issueとして分離する。

このガイドは#2の変更範囲目標、#3の責務・変更ケース、#4の配置・#5の具体契約を作業手順へ落とし込む。実ファイルの名称・登録点・評価用機材検索API、工数・変更件数は未検証であり、実装時に確認する。
