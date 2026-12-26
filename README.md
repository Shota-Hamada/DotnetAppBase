# DotnetAppBase

**One Logic, Multiple Interfaces — 一つの業務ロジックを、CLIとGUIから利用する。**

.NET Framework 4.8 / .NET 10向けの業務アプリケーション開発用ソーステンプレート。CLI・GUI・ビジネスロジック・外部I/O・共通初期化の開発基盤を一体として提供することを目指します。

> **開発状況: 設計・初期開発段階。** 本文は目標構成です。テンプレートの生成、サンプルの実行、両TFMのビルド、既存DLLの互換性を確認済みとはしていません。設計レビュー完了後に実装へ進みます。

## 目的

- GUIによる手動操作とCLIによるバッチ・PowerShell・AIエージェントからの自動実行を、同じ業務処理で実現する。
- 設定、ログ、DI、テスト、画面・コマンドの共通基盤を再利用し、新規アプリの開発負担を減らす。
- 外部環境がない場合もFakeで開発・テストでき、他の開発者が理解・改修・運用しやすい構成とする。

## 設計思想

One Logic, Multiple Interfaces、KISS、再利用優先、追加中心の拡張、必要時のみ抽象化を基本とします。

**機能追加時の共通基盤改修原則0** を目標とします。新規業務ファイルの追加や所定のDI・コマンド・画面登録は許容し、既存共通実装の変更を原則不要にします。工数・ファイル数・削減効果は未実測です。詳細は[目的と設計思想](docs/vision.md)を参照してください。

## 対象環境（目標）

| | .NET Framework 4.8 | .NET 10 |
| --- | --- | --- |
| Core / CLI | net48 | net10.0 |
| GUI | WPF / net48 | WPF / net10.0-windows |
| 初期検証OS | Windows | Windows |

両テンプレートは独立して管理し、公開契約を可能な範囲で揃えます。GUIはPrism / Material Designを候補とし、非Windows CLIは初期動作保証の対象外です。

## アーキテクチャ概要（構想）

```mermaid
flowchart LR
    GUI["GUI / WPF"] --> Core["Core / Application Service"]
    CLI["CLI / サブコマンド"] --> Core
    GUI --> Bootstrap
    CLI --> Bootstrap
    Bootstrap --> Core
    Bootstrap --> Infrastructure
    Infrastructure --> Core
```

矢印は内部プロジェクトの参照方向です。実行時にはCoreがPortを介してInfrastructureの実装を利用します。

| プロジェクト | 責務 |
| --- | --- |
| Core | 共通業務ロジック、入出力契約、Port |
| Infrastructure | 外部I/O、Adapter、Fake |
| Bootstrap | 共通設定・DI登録支援・実装切替 |
| CLI | 引数解析・対話入力・結果表示・終了コード |
| GUI | 画面・ViewModel・進捗・結果表示 |

テストは別プロジェクトとし、各TFMに5プロジェクトの構成を用意する方針です。Coreは外側の内部プロジェクトに依存せず、CLIとGUIは相互参照しません。

## 既存資産の再利用（予定）

| リポジトリ | 利用方針 |
| --- | --- |
| [dotnet-cli-template](https://github.com/Shota-Hamada/dotnet-cli-template) | CLI共通機能をソース取り込み |
| [wpf-material-prism-template](https://github.com/Shota-Hamada/wpf-material-prism-template) | WPF開発基盤をソース取り込み |
| [ApplicationLogging](https://github.com/Shota-Hamada/ApplicationLogging) | 検証済みDLL / targets参照 |
| [OmniFileAccess](https://github.com/Shota-Hamada/OmniFileAccess) | 検証済みDLL参照 |

## ドキュメント

| 文書 | 内容 |
| --- | --- |
| [目的と設計思想](docs/vision.md) | 設計原則、変更範囲、運用・技術継承 |
| [OmniFileAccess統合](docs/issue-33-omnifileaccess-integration.md) | net48 CSV Adapter、確定状態、DLL配布と検証状況 |
| [基本アーキテクチャ](docs/architecture.md) | 5プロジェクトの責務、参照方向・実行時経路、DI境界、拡張方針 |
| [テンプレート設計](docs/template-design.md) | net48/net10の独立構成、命名・生成方式、生成後の管理、生成テスト計画 |
| [コンポーネント設計](docs/component-design.md) | Service/Port/Adapter、CLI/GUI公開契約、DI、進捗・取消・終了コード、SQL/CSV |
| [設定ガイド](docs/configuration-guide.md) | 設定優先順位、接続情報、Fake切替、パス・ログ設定 |
| [開発ガイド](docs/development-guide.md) | 機能追加手順、変更ファイル、共通基盤改修の評価 |
| [コーディング規約](docs/coding-standards.md) | 日本語コメント、責務・再利用、非同期・取消、両TFM制約 |
| [テストガイド](docs/testing-guide.md) | 単体・結合・依存境界・生成・Windows実環境の検証方針 |
| [Git運用ガイド](docs/git-workflow.md) | 日本語・Issue/PR/MR・ブランチ・承認・生成アプリへの継承 |
| [レビューガイド](docs/review-guide.md) | レビュー基準・判定・作業計画と報告書式 |
| [AIエージェント運用・Skillsガイド](docs/agent-guide.md) | 本体・生成アプリの指示、4種のSkill、適用範囲・検証計画 |
| [運用ガイド](docs/operation-guide.md) | ログ・設定・障害調査・復旧 |
| [配布ガイド](docs/deployment-guide.md) | Windows・オフライン依存・ビルド・版更新と切り戻し |
| [CI/CDガイド](docs/ci-cd-guide.md) | ローカル検証優先、GitHub Actions・GitLab CI、費用・成果物管理 |
| [設計横断レビュー・実装着手判定](docs/design-review.md) | 設計整合、残課題、承認条件、Codexへの引継ぎ |
| [ロードマップ](docs/roadmap.md) | 初期調査、v1.0候補、優先順位と未決事項 |
| [移行前設計資料](docs/legacy-design-notes.md) | 旧READMEの詳細案（正式仕様への移管待ち） |

テンプレート生成方式は設計案（未実装・未検証）です。公開契約と設定も設計案です。開発・テスト手順も実装前の方針です。運用・配布・CIも実装前の方針です。横断レビューの結果と実装着手条件は[設計横断レビュー](docs/design-review.md)を参照してください。設計文書のレビュー完了と実装・リリースの完了は別です。人の承認後、技術検証から実装へ進みます。未作成文書や未実装コマンドを利用可能とは扱いません。

## 開発への参加

原則1 Issue・1 PRとし、AI/Codexも明示依頼の範囲で作業できます。人が設計判断・レビュー・マージを管理し、無断でmainへ直接pushまたはマージしません。Issue、PR/MR、Milestone、レビュー、作業計画・報告は日本語を使用します（技術識別子・エラー原文等は例外）。詳細は[開発への参加ガイド](CONTRIBUTING.md)を参照してください。AI/Codex向けのリポジトリ指示は[AGENTS.md](AGENTS.md)と[Skillsガイド](docs/agent-guide.md)に記載します（エージェントでの実行・生成組込みは未検証）。
