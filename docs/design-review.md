# 設計横断レビュー・実装着手判定

対象: [Issue #10](https://github.com/Shota-Hamada/DotnetAppBase/issues/10) / 2026-12-20（日本時間）  
判定: **設計レビュー成果物の承認を推奨。実装着手は人の明示承認後、技術検証から条件付きで可。v1.0リリースは未判定。**

## 1. 目的・確認範囲

CLIとWPF GUIから同一の業務ロジックを利用できる独立したnet48/net10ソーステンプレートを、保守容易・追加中心・既存資産再利用の方針で実現する。設計整備#1〜#9はすべてクローズ済み（#9のPR #19はマージ済み）。本レビューはmain上の文書を対象とし、業務アプリのソース、実機、上流リポジトリの全API・バイナリ、権限・CI/課金設定の検証は行っていない。

確認対象:
- README.md、CONTRIBUTING.md、AGENTS.md
- docs/vision.md、roadmap.md、architecture.md、template-design.md、component-design.md、configuration-guide.md、development-guide.md、coding-standards.md、testing-guide.md、git-workflow.md、review-guide.md、agent-guide.md、operation-guide.md、deployment-guide.md、ci-cd-guide.md、legacy-design-notes.md
- docs/decisions/0001-project-boundaries.md、0002-host-composition-root.md、docs/agent-templates/AGENTS.generated.md
- .agents/skills/ の4種（implement-issue、add-feature、review-architecture、maintain-foundation）
- GitHub/GitLabのIssueテンプレート各5種、PR/MRテンプレート各1種（#7で追加された12ファイル）

合計38ファイル（設計・管理資料）。本体の相対Markdownファイルリンク24種の存在を確認。GitHub/GitLabの5組のIssue本文（GitHubのfront matterを除く）は一致。PR/MRテンプレートも同じ契約を保持する。管理画面での認識・エージェントによる自動読み込みは未検証。本書の対象は設計整合であり、テストケースの実行・合格を意味しない。

## 2. 横断評価

| 観点・主な根拠 | 評価・判断 |
| --- | --- |
| 目的・v1.0（vision、roadmap、README） | One Logic, Multiple InterfacesとKISS。5構成・両TFM・Windows・Fake・SQL→CSVの最小縦断は整合。旧資料は履歴として保存し、終了コード3などは最新契約に従う。 |
| プロジェクト境界（architecture、ADR、component、AGENTS、testing） | 直接参照7本の意味は整合。Coreに業務処理、InfrastructureにI/O、Bootstrapに起動支援。UI同士の参照や推移参照経由の具象型利用は禁止。実際の参照検査A01〜A05は未実施。 |
| DI（ADR-0002、component §6、configuration、operation） | 各ホストがコンテナを所有。Bootstrapは設定・小さな構築メソッドのみ。GUIに第二コンテナを作らない。実API・寿命は技術検証へ。 |
| 命名・生成（template、agent、git、deployment） | TemplateAppを生成名に置換し、独立した1版を生成。dotnet new候補。生成物への管理・参照文書継承は実装前に条件を明確化した。 |
| 公開契約（component §2〜7、configuration、development、testing） | Task、CancellationToken、IProgress、機能固有のDTO/Portを優先。CLIの0/1/2/124/130、stdout・stderr、確定したCSVの保護は整合。実装で上流契約との差を検証する。 |
| Fake・安全性（configuration、component、operation、CI） | Production既定、プロファイル一致、明示選択、暗黙フォールバックなし。設定名だけを権限境界にしない。実DBは許可済み読み取り専用の検証環境のみ。秘密非出力。 |
| 開発容易性（vision、development、coding、skills） | 既存共通実装の改修原則0は目標。機能固有ファイルや所定の登録点更新は許容し、実装後にS01〜S06および変更量で評価。 |
| 検証・運用（testing、operation、deployment、CI） | Fake/実DB/実画面/オフラインの結果を区別。ローカルWindows優先、CI追加課金回避、クラウド自動化は別承認。SDK選択例を修正した。 |
| 管理・AI（CONTRIBUTING、AGENTS、skills、git、review、agent） | 日本語・1 Issue/1 PR・人の承認・無断main変更禁止は整合。生成先は選択TFMと独立Issue。画面・自動認識・強制設定は未検証。 |

## 3. 指摘・対応結果・残課題

優先度P0=該当する実装の開始前の障害、P1=該当機能の完了前の障害、P2=改善・表記。設計承認と実装完了の判定は別に行う。

| ID・優先度・区分 | 根拠・影響 | 本PRの対応 / 残課題 |
| --- | --- | --- |
| R01 P1 必須修正 | testing-guide §5.1の例はリポジトリルートでdotnetを実行する一方、deployment-guide §1.1は各版のルートからglobal.jsonを選択。 | テスト例を各版の作業ディレクトリに移動してから実行し、finallyで戻す案に修正。実行は未検証。V01で採否確認。 |
| R02 P2 軽微 | configuration-guide §3のConnectionString表記でDatabase階層が省略され、JSON例・環境変数と不一致。 | 完全なキー表記に修正。設定の意味は変えない。 |
| R03 P1 必須修正 | agent-guide §4は生成先に本体専用資料を要求しないが、コピー元のarchitecture/component等は本体ADRや他文書を参照する。素朴なコピーでは参照切れ・他TFM指示流入の恐れ。 | 生成先の実仕様への適応、必要ADRの適応・同梱、相対リンク検査を追記。実際のステージングはV07で検証。 |
| R04 P0 確認 | roadmap §4、template §2、component §8: OmniFileAccessは旧調査でnet8.0-windows、WPF上流もnet8.0-windows。CLIをnet10.0のままWindows限定依存へ接続できるか未検証。 | V01で両TFMの互換性/依存グラフを実測。CoreはUI非依存のまま維持し、CLI/Bootstrap/Infrastructureの必要なTFM変更または適合Adapterを別途承認。表記だけで互換保証しない。 |
| R05 P0 確認 | roadmap §4、deployment §2: 4資産の版・取得コミット、ライセンス/配布許諾、DLL/targetsと全推移依存未確定。 | V01で一覧、許諾、SHA-256、再現方法を記録。未許諾資産を取り込まない。上流改修が必要なら別Issue。 |
| R06 P1 確認 | component §6、ADR-0002、operation §3: PrismとMS DIの登録/破棄、ApplicationLoggingの初期化/Flushとエラー検出未確認。 | V01で最小起動試験。V03/V05で各ホストを検証。独自DIラッパーやGUI内の第二コンテナは導入しない。ログ障害時の継続可否は実際の検出能力を確認して判断。 |
| R07 P1 確認 | component §7.3、testing T07〜T09: CSV確定前後と上流Runnerの取消チェックに差がある。確定済みCSVが失敗と誤認される恐れ。 | V01で上流Runnerの実APIを調査しV03で最小変更。確定直前のトークン確認と移動の間に取消が競合する場合も、実際の移動成否を基準に扱い、確定済みCSVを消さない。通知失敗は1、正常通知は0。未確定時の取消のみ130/124。競合テストを実施する。設計契約は維持。 |
| R08 P1 確認 | component §3: OmniFileAccessの任意列・0行ヘッダー・引用・null・取消・非上書き確定契約は未確認。行数上限だけではメモリ使用量は制限しきれない。 | V01/V02/V04で実API・値の型・列数/セル/全体上限を確認。合わなければ専用Adapterまたは上流改修を比較。大規模ストリーミングは対象外。 |
| R09 P1 確認 | configuration §2〜5: 厳密な未知/重複キー拒否、プロファイル照合、接続文字列秘匿、パス衝突が単純な設定Providerの呼出しだけで実現できるか未検証。 | V03で両TFMの検証方法を確定。設定中DB論理名と入力誤りの区別、help時の初期化なし、ログ不正時の停止を試す。過剰な設定フレームワークは作らない。 |
| R10 P1 確認 | testing T17〜T19、deployment: 実DB・WPF画面・対象Windows/SDK・オフライン・実配布物の実績なし。 | V04〜V08で実環境別に記録、未実施は不合格と混同せずリリース判定を保留。 |
| R11 P2 提案 | CIの時間・保持期間・容量は初期案。実アカウントの利用枠は未確認。 | ローカル必須検証を優先。クラウド導入はv1.0の必須条件にしない提案。導入時は利用枠・停止設定・保管量・Runnerを別承認し、CI01〜CI07を実施。 |
| R12 P2 軽微 | READMEの横断レビュー導線が設計Issueへの案内のまま。roadmapには#1時点の判断・未決事項が記載される。 | READMEから本書への導線を作成し、承認前の状態を明確化。過去のroadmap・旧資料・ADRは履歴/判断案として残し、本書と最新の詳細設計を参照する。 |

R01〜R03、R12の文書変更を除き、新しい業務機能・アーキテクチャの変更・確定済みパッケージ版の指定は行わない。R04〜R10は実装を推測で進めないための技術検証・受入条件であり、検証を省略する承認ではない。

## 4. v1.0の対象と非対象（承認案）

初期は以下を1つの縦断経路で実現し、基盤の量を増やしすぎない。

- 独立したnet48/net10の5プロジェクト（Core、Infrastructure、Bootstrap、Cli、Gui）と必要なテスト。Windows CLI/WPF、同じExportQueryService。
- 読み取り専用SQL Server・SQLファイル・単一結果セット・型付きパラメータ契約・CSV。Fakeは実CSV出力を含み、DB接続なしで縦断試験可能。
- CLIの共通引数、非対話・結果出力と診断分離、終了コード。GUIのMVVM・進捗・取消。共通設定とログ、各ホストのDI、ProductionのFake拒否。
- 検証済み既存資産、名前置換と生成、両版の実行・テスト、日本語の管理文書、生成元来歴、Windows/オフライン配布・復旧手順。
- 機材検索は追加容易性の評価用。製品機能を先回りして複数作るのではなく、隔離された評価用追加でS01〜S06と共通基盤変更件数を確認する。恒久同梱は別判断。

非対象: 常駐Worker、IPC/TCP汎用基盤、独自並列フレームワーク、EF6/EF Coreの必須化、複数DB製品、更新系SQL、複数結果セット、大規模データ処理、任意SQL受付、独自DI、Mediator/CQRS/DDDの強制、第6の共通本体ライブラリの先行導入、独自生成エンジン、自動アップデート・自動配備、非Windows動作保証、費用を伴うクラウドCIの自動導入。将来要求・実測に基づいて別途判断。

## 5. 実装フェーズの分割案（承認前、Issue未起票）

V01〜V08は計画内IDでありGitHubのIssue番号ではない。承認後に原則1 Issue/1 PRに分割する。必要に応じ検証と実装はさらに分け、対象TFMと完了条件を個別に設定する。

| ID / 優先 | 作業・依存 | 最低限の受入条件 |
| --- | --- | --- |
| V01 P0 | 技術検証・既存資産棚卸し（最初、両TFM） | SDK/OS/ビルド形式、上流固定SHA・ライセンス/配布許諾・ハッシュ、各依存/API、CLI出力・Prism DI・Logger破棄・OmniFileAccess列契約の根拠。Windowsの小さな検証でビルド/起動を確認できた範囲と制約、互換性不足時の代替案を報告。R04〜R08。 |
| V02 P0 | net48の最小業務縦断（V01） | Core契約・Service、必要最小限のPort、テスト用Stub、Infrastructureの配布用Fake、SQL読込/CSV Adapter。T01〜T07の該当項目、A01〜A03、固定入力のCSVと例外。 |
| V03 P0 | net48のBootstrap・CLI・設定・ログ（V02） | 各設定検証、Host DI、Fake、本番拒否、終了コード、確定後取消/通知、stdout/stderr。T08〜T13、T16、C01〜C05/C07、A04/A05の該当項目。 |
| V04 P1 | SQL Server Adapter（V03） | 読み取り権限、型付きパラメータ、複数論理名、上限・取消・期限、T17/T18/C06。実DBは許可環境。Fakeへ落とさない。 |
| V05 P1 | net48 WPF/Prism GUI統合（V03、V04後に実DB統合） | 同一Service・Fake、単一Prismコンテナ・所有権、WPF実デスクトップ、T10/T11/T14/T15とCLIとのCSV/行数比較。 |
| V06 P1 | net10への独立実装・契約回帰（V01〜V05） | V01で先行互換性検証済みの構成。Core/CLI/GUI/実Adapterの契約意味一致、対応TFMでのT/C/A再実行。片方の合格を他方へ流用しない。 |
| V07 P1 | 生成・管理文書/Skills付き配布（V06） | 各版の2名称生成、名前/XAML/参照置換・外部資産保護・独立性、G01〜G12、AAI08、管理文書リンクと他TFM情報の除外。SDK確定、独自エンジンなし。AAI01〜AAI07を隔離環境で検証（実施不能時は制約を明記）。 |
| V08 P1 | 運用・オフライン・追加容易性評価・リリース判定（V07） | 両版の必須T/C/A/G、O01〜O07とD01〜D07、S01〜S06評価、配布版・ハッシュ・権限/更新/復旧、実機結果。適用しない条件は人と合意し理由を記録。クラウドCIは別承認。 |

必要なテストを早いIssueに置き、最後のV08だけで初めて検証する進め方は避ける。V04とV05は条件が揃えば順序の見直し可。ただし並行作業・スコープ拡大は人の判断。V01の調査結果で公開契約や依存方向の変更が必要なら先に設計変更をレビューする。

## 6. 実装着手・完了・リリースの判断

| ゲート | 条件 | 現時点 |
| --- | --- | --- |
| 設計完了 | #10の指摘・修正・未検証の記録、v1.0範囲・残リスク・V01開始を人が承認、PRマージ | レビュー待ち |
| 技術検証着手 | 上記承認、対象リポジトリ/TFM、利用可能な環境・アクセス許可、費用制約確認 | 承認待ち |
| 機能実装着手 | V01の該当依存・公開API・構成・許諾確認と人の判断、実装Issueの明示依頼 | 未実施 |
| 機能・テンプレート完成 | 各Issueの検証とレビュー、両版に必要な回帰、生成・関連資料の整合 | 未実施 |
| v1.0リリース | 必須試験合格、未実施/対象外の明示的な扱い、実機・依存・配布許諾・復旧確認と人の承認。未合格必須項目を隠さない | 未判定 |

Windows実機や外部依存が不足する場合、Codexは可能な読み取り・コード静的確認・対象に適合したローカル検証を行い、Windowsが必要な項目を人に引き継ぐ。Mac/Linuxでの限定ビルドをWindows動作保証の根拠にしない。CI・予算・権限変更、実DB操作、上流改修は別承認。設計承認があっても本番操作・追加支出の許可にはならない。

## 7. Codexへの引継ぎ

初回依頼案（承認・V01のIssue起票後、実際の番号に置換）:

> DotnetAppBase本体のAGENTS.mdと .agents/skills/implement-issue/SKILL.md を読み、承認された技術検証Issueに対応してください。docs/design-review.md のV01、roadmap §4、template-design、component-design、configuration-guide、testing-guide、deployment-guideを参照。対象はnet48とnet10、Windows検証条件を明示し、既存4資産の固定版・API・依存・再利用/許諾・実ビルド条件の根拠を調査してください。小さな検証は隔離した環境で行い、未確認APIや実行結果を捏造しないでください。設計変更・実DB・CI課金設定・上流への変更は承認なしに行わず、最初から全体実装を開始しないでください。日本語の確認結果、判断案、コマンド・SDK/OS・合否・未実施・残課題を記録して、Issue単位のPRを作成してください。mainへの直接push・無断マージは禁止です。

本PRは設計・文書のみの変更。Source、依存DLL、CI、管理設定は変更しない。技術検証・機能実装のIssue起票はユーザーの承認後に進める。

## 8. 参照の優先順位

詳細契約は[基本アーキテクチャ](architecture.md)、[テンプレート設計](template-design.md)、[コンポーネント設計](component-design.md)、[設定ガイド](configuration-guide.md)。検証は[テストガイド](testing-guide.md)、運用・配布・CIは[運用ガイド](operation-guide.md)・[配布ガイド](deployment-guide.md)・[CI/CDガイド](ci-cd-guide.md)。作業・承認は[AGENTS.md](../AGENTS.md)、[Git運用ガイド](git-workflow.md)、[AIエージェント運用ガイド](agent-guide.md)を参照する。[ロードマップ](roadmap.md)・[旧設計資料](legacy-design-notes.md)は作成時点の根拠/履歴として扱い、最新の契約と相違する場合は最新の詳細文書と本レビューを優先して人に確認する。
