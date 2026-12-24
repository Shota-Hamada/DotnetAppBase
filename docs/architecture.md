# 基本アーキテクチャ

対象: [Issue #3](https://github.com/Shota-Hamada/DotnetAppBase/issues/3)  
状態: 設計レビュー案（未実装・未検証）

[目的と設計思想](vision.md)と[ロードマップ](roadmap.md)を前提とする。詳細なフォルダ・命名・生成方式は#4、公開API・DI登録・ライフサイクルの詳細は#5で確定する。

## 1. 全体像

Coreをビジネスロジックのクラスライブラリとし、CLIとGUIは同一の業務APIを参照する。Ports & Adaptersの考え方を取り入れ、UI技術と外部I/O技術をCoreから分離する。

net48とnet10のテンプレートは独立して構築する。それぞれCore、Infrastructure、Bootstrap、CLI、GUIの5プロジェクト（テストは別枠）を持つ。異なるTFMのソース・バイナリを無条件に共有するのではなく、公開契約や基本動作を揃え、依存ライブラリの互換性は個別に検証する。WPFはWindowsのみ、CLIも初期検証はWindowsを対象とする。

### 1.1 概念上の境界

Coreが内側、UI・Infrastructure・Bootstrapが外側である。Infrastructureは技術的な詳細を扱う外側の実装であり、Coreをその上に積み重ねる基底層ではない。Bootstrapは業務処理の通過点ではなく、起動時のComposition Rootを支援する。次の図は配置の概念であり、プロジェクト参照や実行時の矢印を表さない。

```mermaid
flowchart TB
    subgraph Outer["外側：技術・ホスト・組み立て"]
        direction TB
        CLI["CLI 開発基盤"]
        GUI["GUI 開発基盤"]
        Bootstrap["Bootstrap"]
        Infra["Infrastructure / Adapters"]
        subgraph Inner["内側：Core（ビジネスロジック）"]
            S["Application Services"]
            M["Models / Request / Result"]
            P["Ports"]
        end
    end
```

## 2. プロジェクトの責務

| プロジェクト | 責務・含めるもの | 含めないもの |
| --- | --- | --- |
| Core | 業務ルール、Application Service、Request/Result、業務モデル、外部I/OのPort | 画面、引数解析、コンテナ、SQLクライアント型やDB接続、ファイル実装 |
| Infrastructure | CoreのPortを実装するAdapter、Fake、DB・ファイル・外部API・ログ実装の統合 | UI制御、コマンド、業務の実行順序・判定 |
| Bootstrap | 設定の共通読み込み・検証、実装の選択、各ホストの登録・生成支援 | 業務ルール、UI、独自DIコンテナ、ホストをまたぐ実行状態 |
| CLI | Program、Commands、CommonOptions、CommandRunner、Prompt、Presenter、標準出力・標準エラー・終了コード | ビジネスロジックの再実装、WPF、直接DBアクセス |
| GUI | App、View、ViewModel、Prism起動・登録、Material Design、画面入力・状態、進捗表示 | ビジネスロジックの再実装、CLI起動による機能代用、直接DBアクセス |

CLI/GUIは単なる薄い起動口ではなく、それぞれのUI開発に必要な共通機能も保持する。ただし、共通化のためだけに第6の本体ライブラリを先に追加しない。Coreは必要時にILoggerなどログの抽象への参照を認めるが、NLogやApplicationLoggingの実装には依存しない。

## 3. コンパイル時の依存関係

内部プロジェクト間の矢印 A → B は直接の ProjectReference を表す。Infrastructure → OmniFileAccess は net48 DLL の明示参照を表す。実行時呼び出しは含めない。

```mermaid
flowchart TD
    CLI["CLI"] --> Core["Core"]
    GUI["GUI"] --> Core
    CLI --> Bootstrap["Bootstrap"]
    GUI --> Bootstrap
    Bootstrap --> Core
    Bootstrap --> Infrastructure["Infrastructure"]
    Infrastructure --> Core
    Infrastructure --> Omni["OmniFileAccess net48 DLL"]
```

### 3.1 直接参照の許可表

行が参照元、列が参照先。○は許可、×は禁止、—は自分自身。○は設計上許可される参照であり、不要な場合に強制するものではない。図は○の7本と一致する。

| 参照元 / 参照先 | Core | Infrastructure | Bootstrap | CLI | GUI |
| --- | --- | --- | --- | --- | --- |
| Core | — | × | × | × | × |
| Infrastructure | ○ | — | × | × | × |
| Bootstrap | ○ | ○ | — | × | × |
| CLI | ○ | × | ○ | — | × |
| GUI | ○ | × | ○ | × | — |

- Coreは他の本体プロジェクトを参照しない。循環依存を禁止する。
- CLIとGUIの相互参照は禁止。UIに外部I/Oの具象型を持ち込まない。Bootstrapの推移的参照によってInfrastructureの型にアクセスできる場合も、通常のUIコードから使用しない（直接参照だけの検査では不十分）。
- Bootstrapの公開契約はホストの登録に必要な最小限に保つ。CLI/GUIにInfrastructureの具象型を公開・直接生成させない。
- テストプロジェクトは対象に応じてCore、Infrastructure、Bootstrap、CLIまたはGUIを参照できる。本体からテストへの参照は禁止する。テスト構成と検査方法は#6で決める。

## 4. 実行時の業務処理経路

CLIとGUIは同じ業務APIを呼び出す。CoreのApplication ServiceがPort経由でDIされたAdapterの処理を呼び出すため、実行時にはCoreから外側の実装に処理が渡る。これはCoreからInfrastructureへのコンパイル時参照を意味しない。

```mermaid
flowchart LR
    A["PowerShell / バッチ / AI"] --> C["CLI Command"]
    U["利用者"] --> V["GUI View / ViewModel"]
    C --> S["Core: Application Service"]
    V --> S
    S --> P["Core: Port"]
    P -->|"実行時に注入された実装"| R["Infrastructure: 実Adapter"]
    P -->|"開発・テスト時の代替"| F["Infrastructure: Fake"]
    R --> E["DB / File / API"]
```

実AdapterとFakeは設定に基づき対象Portごとに選択する。図は選択肢を示すもので、同じ要求で両方を必ず実行する意味ではない。結果は呼び出し元に返り、CLIは機械処理可能な出力・終了コード、GUIは画面表示へ変換する。Bootstrapを業務呼び出し経路に介在させない。

### 4.1 SQLファイル実行・CSV出力の例（設計上の例）

```mermaid
flowchart LR
    C["CLI: SQL出力コマンド"] --> S["Core: ExportQueryService"]
    V["GUI: SQL出力ViewModel"] --> S
    S --> P1["ISqlSource"]
    S --> P2["IQueryExecutor"]
    S --> P3["ICsvExporter"]
    P1 --> A1["SQLファイルAdapter"]
    P2 --> A2["ADO.NET Adapter"]
    P2 --> F2["FakeQueryExecutor"]
    P3 --> A3["CSV Adapter"]
    A2 --> DB[("SQL Server")]
    A3 --> File["CSVファイル"]
```

矢印は実行時の呼び出し候補を示す。ServiceがSQL取得→問い合わせ→結果出力の順序を管理する。接続先は論理名で選び、複数接続先を設定で扱う。初期は信頼できる読み取り専用SQL・単一結果セット、小規模データを対象とする。パラメータはDBパラメータで設定する。DB固有型をCoreへ公開しない。CSVの列仕様・失敗時の一時ファイル処理等は#5へ引き継ぐ。EF6/EF Coreは用途に応じた任意のAdapter候補であり必須ではない。

## 5. 起動時の組み立て（DI）

各実行ファイルは別プロセスであり、CLIとGUIはそれぞれ自身のComposition Root（依存関係を構築する起動地点）を持つ。CLIはProgram、GUIはPrism Appが責任を持つ。Bootstrapは共通設定・実装選択・登録支援を共有するが、コンテナを生成・所有・破棄する責務は持たない。

```mermaid
flowchart TD
    C["CLI: Program"] -->|"設定・登録支援を利用"| B["Bootstrap"]
    G["GUI: Prism App"] -->|"設定・登録支援を利用"| B
    C -->|"所有・終了時管理"| M["CLI側 DI コンテナ（Microsoft DI候補）"]
    G -->|"Prismの起動・終了"| P["GUI側 Prism コンテナ"]
    B --> X["設定検証・実装選択・登録情報"]
    M -->|"解決"| SC["CLI用 Service / Adapter"]
    P -->|"解決"| SG["GUI用 Service / Adapter"]
```

図のBootstrapは共有ライブラリの責務を表す。各プロセスで独立して利用され、コンテナやServiceインスタンスをプロセス間で共有しない。

- CLI: Programが設定を読み、CLI用コンテナに登録し、コマンドを実行して終了処理を行う。
- GUI: PrismのRegisterTypes等の起動拡張点で共通設定・登録支援を利用し、Prism側でViewModelやServiceを解決する。GUI内に追加のMicrosoft DIコンテナを構築しない方針。
- 設定・実装選択のロジックをBootstrapに集め、登録方法がコンテナ固有であればホスト側に最小限の変換・登録を置く。BootstrapからUI型を参照しない。独自の汎用DIラッパーは先回りして作らない。
- ライフタイムはSingletonを無条件に選択せず、処理単位のDB接続等は適切な範囲で確実に解放する。外部生成オブジェクトの所有権を明示し、二重Disposeや破棄漏れを防ぐ。
- Fake選択を暗黙のフォールバックにしない。本番誤使用防止、不正設定時の停止・ログの扱いは#5/#9で定義する。

Prism/Microsoft DIの具体的な登録API・スコープ・ライフタイム・ログ初期化と終了順序は未検証。候補と検証条件は[設計判断記録](decisions/0002-host-composition-root.md)を参照。

## 6. 機能追加時の改修範囲

機材検索機能を追加する設計例。緑は新規の業務固有要素、黄は必要時の追加・登録更新、灰色は通常変更しない共通実装。追加対象を分かりやすく示すため、実行時関係と登録関係を分け、点線は登録支援の関係とする。

```mermaid
flowchart TD
    CP["CLI: SearchCommand / Prompt / Presenter"]:::add --> S["Core: SearchService / Request / Result"]:::add
    GP["GUI: SearchView / ViewModel"]:::add --> S
    S --> P["Core: Port（必要時）"]:::conditional
    P --> A["Infrastructure: Adapter / Fake（必要時）"]:::conditional
    CR["CLI: 共通Runner / 入出力"]:::keep --> CP
    GR["GUI: Prism起動基盤・共通画面処理"]:::keep --> GP
    B["Bootstrap: 共通設定・登録支援"]:::keep -.-> R["各ホストの登録・実装選択の更新"]:::conditional
    R -.-> S
    R -.-> A
    classDef add fill:#d1fae5,stroke:#047857,color:#064e3b
    classDef conditional fill:#fef3c7,stroke:#b45309,color:#78350f
    classDef keep fill:#e5e7eb,stroke:#6b7280,color:#1f2937
```

| 変更ケース | 主な追加・更新 | 原則変更しない箇所 |
| --- | --- | --- |
| 新規業務機能 | CoreのService・入出力契約、必要なCLI/GUI、テスト、登録点 | 共通Runner、ログ・設定機構、共通起動処理 |
| 既存Serviceに別UIを追加 | Command/PresenterまたはView/ViewModel、必要な登録・テスト | 既存Service、既存Adapter |
| 外部I/Oの差し替え | InfrastructureのAdapter、選択・登録、結合テスト | Coreの既存Portが要件を満たす場合の業務ルール、UI |
| 新規外部I/O | Coreの必要なPort、InfrastructureのAdapter/Fake、登録・テスト | 無関係な業務Service・UI、共通実行基盤 |

既存Port/Adapterで満たせる場合は再利用する。共通基盤改修原則0は目標であって未実測。共通機能の欠陥・新たな共通要件には例外を認め、影響をレビューする。具体的なファイル名・追加手順は#4/#6で確定する。

## 7. 将来拡張の境界

| 拡張要件 | 追加先の候補 | 判断条件 |
| --- | --- | --- |
| 常駐処理・定期実行 | Workerを別ホストとして追加しCoreとBootstrapを参照 | CLIの外部スケジューラ運用では満たせない要件が生じたとき |
| IPC・プロセス間通信 | 外部通信が業務要件ならCoreのPortとInfrastructure Adapter。実際に受信して業務を開始する別プロセスは必要時に新ホスト | GUI/CLIの同時起動だけを理由にIPCを導入しない |
| TCP通信 | CoreのPort、InfrastructureのTCP Adapter。受信イベントで業務を開始する場合はホスト側が受信入口を管理 | 通信方向、再接続、停止、タイムアウト、認証等の要求が明確になったとき |
| 非同期・並列処理 | Application Serviceで業務上の順序・並列可否、AdapterでI/O、各ホストで起動・キャンセル・UIスレッド制御 | 通常の非同期・キャンセルはv1.0対象。独自スケジューラ・汎用並列フレームワークは実測上必要になったとき |

並列処理を導入する場合は共有状態、同時実行上限、接続・ファイルの競合、キャンセル・例外集約、CPU数の少ないVMを考慮する。ThreadPool設定の一律変更や無制限のTask生成を基盤の既定値にしない。CLIとGUIのプロセス間で同期が必要なら別途契約と排他制御を設計する。

いずれも汎用基盤としての先行実装はv1.0対象外。[ロードマップ](roadmap.md)の範囲を変更しない。

## 8. レビュー・検証項目

- 図の7本の直接参照と許可表の整合、循環・禁止参照なし。
- CLIとGUIが同一の業務APIを使い、業務処理を重複して持たない。
- CoreからInfrastructureへの直接参照はなく、Portを置換可能。
- Bootstrapはコンテナを所有せず、各ホストが起動・終了責務を持つ。
- 既存Adapterの再利用・拡張点の登録更新と共通実装の変更を区別する。
- net48/net10で同一の設計境界を守る。実装後はcsprojの直接参照検査に加え、推移的に見える禁止型の利用、公開契約、DI解決、正常・異常・キャンセルを検証する（#6）。
- Windows実機、PrismとMicrosoft DIの互換性、既存DLLの再利用、SQL/CSV契約、ビルド・運用は未検証。

## 9. 未決事項と引継ぎ

| 内容 | 担当Issue・判断記録 |
| --- | --- |
| 5プロジェクトの参照境界と再利用 | [ADR-0001（提案）](decisions/0001-project-boundaries.md) / 本Issue |
| DI所有権・登録方式 | [ADR-0002（提案）](decisions/0002-host-composition-root.md) / #5 |
| TemplateApp命名、dotnet new、プロジェクト内フォルダの配置 | #4（ADR候補） |
| CLI終了コード、進捗、キャンセル、設定優先順位、SQL/CSV・ログの公開契約 | #5（ADR候補） |
| 禁止参照の検査、Fake/実環境テスト | #6 |
| DLL互換性、オフライン配布、ライセンス | #9 |
| 最終整合・実装着手承認 | #10 |

本書は移行前READMEの基本構成・責務・参照関係を引き継ぎ、参照方向と実行時経路を分離した。旧資料の細部は[移行前設計資料](legacy-design-notes.md)を参照し、後続Issueで正式文書へ移管する。本書の提案は人によるレビューを経て確定する。
