# 設計整備ロードマップ

対象: DotnetAppBase 第1段階 / [Issue #1](https://github.com/Shota-Hamada/DotnetAppBase/issues/1)
調査日: 2026-12-17（日本時間）

## 1. 目的と状態

CLI・GUIから同一の業務ロジックを利用できる、net48 / net10向けの保守しやすい業務アプリ開発基盤を整備する。今回は既存資料の棚卸しと計画のみを行う。以下の「目標」はレビュー対象の設計案であり、実装済み・動作確認済みを意味しない。

基本方針は One Logic, Multiple Interfaces、KISS、再利用優先、必要時のみ抽象化、機能追加時の共通基盤改修原則ゼロ（目標であり未計測）。業務機能はCoreのApplication Serviceへ集約し、CLI/GUIは入力変換と表示を担当する。

## 2. 調査根拠

以下は各リポジトリのmain上で取得したファイルとGit blob SHA（コミットSHAではない）。参照先は可変のため、後続の取り込み時にはコミットSHAおよび依存バージョンを固定する。

| リポジトリ | 参照ファイル | blob SHA |
| --- | --- | --- |
| DotnetAppBase | [README](https://github.com/Shota-Hamada/DotnetAppBase/blob/main/README.md) | `7805c7ab33e6d97b9b9194b4800be33bb15afe55` |
| dotnet-cli-template | [README](https://github.com/Shota-Hamada/dotnet-cli-template/blob/main/README.md) | `2879b577cdcdd6ef8b9d1b74fe7c5a72df6be9e5` |
| dotnet-cli-template | [API設計](https://github.com/Shota-Hamada/dotnet-cli-template/blob/main/docs/api-design.md) | `74426945d41a97f64ed3573063971e43bedaf0ac` |
| dotnet-cli-template | [CLI csproj](https://github.com/Shota-Hamada/dotnet-cli-template/blob/main/src/Template.Cli/Template.Cli.csproj) | `a5f37eaa126e3665ae7f96625faf1927174d7178` |
| wpf-material-prism-template | [README](https://github.com/Shota-Hamada/wpf-material-prism-template/blob/main/README.md) | `cfc804545462990de80b38c7bec667285e8b3d55` |
| wpf-material-prism-template | [App.xaml.cs](https://github.com/Shota-Hamada/wpf-material-prism-template/blob/main/src/WpfMaterialPrismTemplate/App.xaml.cs) | `c2f99e82df3984163061f5bec6737b087f73774d` |
| wpf-material-prism-template | [csproj](https://github.com/Shota-Hamada/wpf-material-prism-template/blob/main/src/WpfMaterialPrismTemplate/WpfMaterialPrismTemplate.csproj) | `31fb84f8cbcf580fa559ee42ac915c1c19014018` |
| ApplicationLogging | [README](https://github.com/Shota-Hamada/ApplicationLogging/blob/main/README.md) | `712add29f90046629813197020a0c84cd4229162` |
| OmniFileAccess | [README](https://github.com/Shota-Hamada/OmniFileAccess/blob/main/README.md) | `fd67abf50f5731c10ea1efb0d8301ab651bd7cd2` |

調査範囲は上記ファイルに限定。全ソース、テスト結果、配布DLL、ライセンス・依存関係の詳細は未確認。関連4リポジトリは読み取りのみ。

## 3. 既存READMEと目標の差分

| 観点 | 現状 | 目標・判断案 | 後続 |
| --- | --- | --- | --- |
| プロジェクト構成 | READMEはCore / Infrastructure / Bootstrap / CLI / GUIの5構成を定義済み（構想） | 5構成を維持。テストは別枠。CLI共通機能は初期はCLI内に配置 | #2, #3 |
| 依存関係 | 図に参照方向と実行経路が混在 | コンパイル時参照と実行時経路を別図化。Coreから外側への依存禁止 | #3 |
| CLI終了コード | README暫定案は0/1/2/3（キャンセル）。上流API設計は0/1/2/124/130 | 上流の契約を優先する案。0成功、1失敗、2引数不正、124タイムアウト、130キャンセル。設定不正の分類と実装整合は別途確認 | #5 |
| Prism DI | READMEは二重コンテナを避ける方針。上流はRegisterTypesで直接登録、CreateShellでResolve | GUIはPrism、CLIはCLI側のComposition Root。Bootstrapは共通設定・実装選択・生成処理を提供しコンテナを所有しない。具体的な登録APIと破棄は未決 | #3, #5 |
| 生成方式 | READMEはコピー方式を初期目標としdotnet newは必要時。CLI上流もdotnet newは後続 | 独立した2テンプレートのdotnet new方式を設計。v1.0での提供を提案し、実現性・SDK・生成テストをレビューする | #4 |
| 名前空間 | READMEはDotnetAppBase.*、CLI上流はTemplate.Cli.*、WPF上流はWpfMaterialPrismTemplate | 生成元はTemplateApp.*、生成後は指定アプリ名へ統一する案。csproj、sln、XAML、Pack URIも対象。外部ライブラリ名は維持 | #4 |
| AIの役割 | READMEは開発者自身による実装・コミットを原則としAIは支援 | 明示依頼に基づきAI/CodexがIssue単位で変更・PR作成可。人が設計判断・レビュー・マージを管理。日本語のIssue/PR/報告を必須とし、無断main変更禁止 | #2, #7, #8 |
| 実装順 | READMEはnet48の最小実装から着手 | 先に設計Issue #1〜#10をレビューし、実装着手を承認してから最小縦断機能へ | #10 |

## 4. 関連リポジトリの再利用評価

| 対象 | 現行仕様（確認範囲） | DotnetAppBaseでの利用 | 改修・検証判断 |
| --- | --- | --- | --- |
| dotnet-cli-template | net48/net10.0（CLI csproj確認）、System.CommandLine 2.0.0 / Spectre.Console 0.49.1（README）。3プロジェクト、共通引数、Runner、出力、Prompt/Presenter。READMEでは両環境ビルド未検証 | ソース取り込み。Template.ApplicationはCoreへ統合、Template.Cli.Core相当はCLI内に配置する案 | 上流を直ちに改修する必要はない。終了コード、stdout/stderr、非対話実行、キャンセル、部分ファイル残存とSQL出力の一時ファイル方針の差を検証。CSV・進捗は上流で後続 |
| wpf-material-prism-template | net48/net8.0-windows、Prism.Unity 8.1.97 / MaterialDesignThemes 5.3.2（csproj確認）、AppのRegisterTypes、CreateShell、MVVM | 起動・テーマ・ViewModelLocator等をソース取り込み。業務サービスをCoreへ接続 | net10.0-windowsへの適合性、XAML・名前空間・DI寿命を確認。上流変更は共通不具合等が判明した時のみ別Issue |
| ApplicationLogging | README上net48/net8.0。ILogger、NLog、JSONL、UDP、targets、applicationlogging.json、FlushAndShutdown | DLL/targetsと依存DLLを参照。Coreは必要時ILogger抽象のみ。ホストが初期化・終了を管理 | net10での互換性、オフライン復元、Flush、ログと標準出力の分離を確認。互換性不足時は上流で対応する案 |
| OmniFileAccess | README上の配布TFMはnet48/net8.0-windows。型付きCSV/JSON、リトライ、逐次CSV書き込み、任意Excel Extensions | DLLと依存DLLを利用。Infrastructureのファイル/CSV Adapter内に閉じ込める | 任意列・0行ヘッダー・キャンセル・文字コード等の公開APIをソースとテストで確認。不足時は上流拡張または専用Adapterを比較。DB処理を上流へ移さない |

ソース取り込みのライセンス確認、バイナリ再配布条件、依存バージョン・取得元コミットの記録は実装前の条件。net8向けDLLがnet10で利用できるかはTFM表記だけで断定しない。Windows固有依存のためCLI非Windows動作も未保証。

## 5. 設計段階の優先順位・レビュー順序

原則として順番に1 Issue / 1 PRで進め、先行する判断を承認してから依存する設計を確定する。P0は基本設計、P1は開発・運用設計、P2は横断判定を示す（省略可能という意味ではない）。

| 順序 | 優先度 | Issue | 成果物候補 | レビュー観点 |
| --- | --- | --- | --- | --- |
| 1 | P0 | [#1](https://github.com/Shota-Hamada/DotnetAppBase/issues/1) 棚卸し | docs/roadmap.md | 差分・範囲・順序 |
| 2 | P0 | [#2](https://github.com/Shota-Hamada/DotnetAppBase/issues/2) 目的と設計思想 | README.md、docs/vision.md | 実装と構想の区別 |
| 3 | P0 | [#3](https://github.com/Shota-Hamada/DotnetAppBase/issues/3) アーキテクチャ | docs/architecture.md、docs/decisions/ | 責務・依存方向・DI境界 |
| 4 | P0 | [#4](https://github.com/Shota-Hamada/DotnetAppBase/issues/4) テンプレート生成 | docs/template-design.md | 命名・生成・独立管理 |
| 5 | P0 | [#5](https://github.com/Shota-Hamada/DotnetAppBase/issues/5) 契約・DI | docs/component-design.md、docs/configuration-guide.md | 公開API・終了コード・設定・所有権 |
| 6 | P1 | [#6](https://github.com/Shota-Hamada/DotnetAppBase/issues/6) 開発・テスト | docs/development-guide.md、docs/coding-standards.md、docs/testing-guide.md | 機能追加とテスト容易性 |
| 7 | P1 | [#7](https://github.com/Shota-Hamada/DotnetAppBase/issues/7) Git管理 | CONTRIBUTING.md、GitHub/GitLabテンプレート等 | 日本語・承認・変更範囲 |
| 8 | P1 | [#8](https://github.com/Shota-Hamada/DotnetAppBase/issues/8) AI開発ルール | AGENTS.md、.agents/skills/ | AIの作業範囲・人の承認 |
| 9 | P1 | [#9](https://github.com/Shota-Hamada/DotnetAppBase/issues/9) 運用・配布 | docs/operation-guide.md、docs/deployment-guide.md、docs/ci-cd-guide.md | 両TFM・オフライン・CIコスト |
| 10 | P2 | [#10](https://github.com/Shota-Hamada/DotnetAppBase/issues/10) 横断レビュー | docs/design-review.md | 矛盾・残課題・実装着手判定 |

## 6. v1.0の対象案（設計承認前）

- net48 / net10の独立した5プロジェクト構成、Windows上のCLI/WPF GUI、同一Application Serviceを用いる縦断サンプル。
- CLI共通引数・非対話実行・終了コード・結果と診断の分離、GUIのMVVM・進捗・キャンセル。
- 設定、ホストごとのDI、Fake/本物の切替、ログ、SQL Serverの読み取り専用SQL実行と単一結果セットのCSV出力。
- 両TFMのビルド・テスト、生成・配布・オフライン利用手順、日本語の開発管理文書。
- dotnet new生成は採用候補。生成方式の検証結果とレビューで確定する。

対象外（必要時に後続Issue化）: Worker常駐基盤、IPC/TCP汎用基盤、独自並列実行フレームワーク、EF6/EF Core必須化、複数DB製品の汎用化、更新系SQL、GO/sqlcmd構文、複数結果セット、大規模ストリーミング、非Windows CLIの動作保証、独自DI・独自フレームワーク、CQRS/大規模DDDの強制、共通基盤のNuGetサービス化、独自生成ツール。通常の非同期処理・キャンセルは対象内。

## 7. 実装段階の仮計画

#10承認後に実装Issueを作成する。最初にnet48の最小縦断機能（Core、Fake、CLI、テスト）を実装し、Infrastructure/Bootstrapと実DB、WPF GUI、net10の順で統合する。net10の主要依存互換性は早期に確認して手戻りを抑える。最後に生成、オフライン配布、両TFMでの実機確認を行う。順序は設計レビュー結果に応じて変更する。

## 8. 未決・未検証事項と完了判定

- #4: 生成方式、名前空間置換、SDK要件の確定。
- #5: CLI終了コードの実装整合、設定不正の分類、Prism/CLI DI登録と所有権、タイムアウトと出力失敗の契約。
- #5/#9: OmniFileAccessの動的CSV契約、ApplicationLoggingと依存DLLのnet10互換性、ライセンス・配布条件、取り込み元コミット固定。
- #6/#9: Windows上の両TFMビルド、テスト、実DB、オフライン復元、CIの費用と保持期間。
- #10: v1.0範囲と上記未決事項の解消または明示的な延期承認。

本Issueでは設計資料の差分と計画を記録する。READMEの改訂は#2以降に委ねる。ソース・CI・上流リポジトリを変更せず、ビルドや実機テストは実施しない。人によるPRレビューと承認をもって設計判断を確定する。Issue、PR/MR、レビュー、作業計画・報告は日本語を使用し、技術識別子・エラー原文は例外とする。
