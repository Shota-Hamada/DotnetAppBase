---
name: add-feature
description: "DotnetAppBase本体または生成アプリに新規業務機能、既存Application Serviceを使う別CLI/GUI、必要な外部I/Oを追加する場合に使用する。既存共通基盤の保守のみや読み取りレビューは対象外。実装は明示依頼・着手承認の範囲に限る。"
---

# 機能追加

## 開始前
AGENTS.mdと、docs/development-guide.md、docs/architecture.md、docs/component-design.md、docs/coding-standards.md、docs/testing-guide.mdを読む。設定の追加が必要ならdocs/configuration-guide.mdも参照する。対象Issue、既存プロジェクトと公開API、同等機能、既存Port/Adapterを調査する。設計相談のみなら作業計画・候補を提示するに留める。

## 手順
1. 利用者、入力/結果、正常・異常・取消の期待、必要なUI、対象TFMを確認する。新規機能・既存Serviceへの別UI・Adapter再利用・新規外部I/Oのケースを選び、追加/変更/非変更ファイルを整理する。
2. 既存Service/Portで満たせる部分を再利用し、必要な場合のみCoreのFeatureと契約を追加する。業務ルールをCommand/ViewModelに複製しない。新規外部I/Oは必要なPortとAdapter/Fakeを分け、既存の実装切替・設定ルールを守る。
3. CLIのCommand/Presenter（必要時Prompt）、GUIのView/ViewModel、Bootstrapの構築支援、各ホストの登録点を更新する。共通Runner等を機能固有に変更しない。共通基盤改修が避けられなければ理由と影響を示し、承認を求める。
4. 単体・Fake結合・依存境界、対象CLI/GUIの同一入力・実行結果、正常/異常/取消等を検証する。テンプレート本体は両TFMへの影響を確認、生成アプリは選択TFMを確認。実機未検証を明記する。
5. 追加/変更ファイルを業務固有、登録点、共通基盤、テスト・文書に分け、改修件数を実測時のみ報告する。

## 完了条件
受入条件に対応する機能・必要なテスト・文書が揃い、依存境界と同一業務APIを確認したこと。受入条件別の実績・日本語の報告・共通基盤変更の例外理由・未検証事項を残す。Issue管理やPR作成はimplement-issueまたはAGENTS.mdの運用に沿い、依頼範囲を超えない。
