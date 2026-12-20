# AIエージェント運用・Skillsガイド

対象: [Issue #8](https://github.com/Shota-Hamada/DotnetAppBase/issues/8)  
状態: リポジトリ用AGENTS.md・Skillsの初期案（Codex実行・生成組込み未検証）

## 1. 役割分担

| 資料 | 役割 |
| --- | --- |
| AGENTS.md | 作業開始時に守る目的、範囲、禁止事項、参照先、Skill選択 |
| .agents/skills/<名前>/SKILL.md | 特定作業の適用条件、手順、完了・報告条件 |
| docs/ | 設計・公開契約・開発手順・テスト・運用の詳細仕様 |
| Issue | 個別の目的・受入条件・対象範囲・人の判断 |
| PR/MR・報告 | 実施した変更・根拠・検証結果・未検証事項 |

詳細仕様はdocsに一元化する。AGENTS.mdとSkillsは入口・安全な作業上の境界・手順に絞り、実装の公開APIや設定値を重複定義しない。AGENTS.mdは人の承認や作業依頼を置き換えるものではない。AI/Codexには依頼された作業範囲のみ許可し、main直接push・無断マージ・外部環境への無断操作を行わせない。文書に書くことで機械的に強制されるわけではなく、実行環境の権限・人のレビュー・リポジトリ設定を併用する。

## 2. 本体との関係とSkill配置

```text
DotnetAppBase/
├── AGENTS.md
├── .agents/
│   └── skills/
│       ├── implement-issue/SKILL.md
│       ├── add-feature/SKILL.md
│       ├── review-architecture/SKILL.md
│       └── maintain-foundation/SKILL.md
└── docs/
    ├── agent-guide.md
    └── agent-templates/
        └── AGENTS.generated.md
```

- AGENTS.mdはDotnetAppBase本体向け。設計フェーズ、独立した両TFMテンプレート、上流資産の再利用、本体と生成先の独立性を扱う。
- AGENTS.generated.mdは生成アプリのリポジトリルートへAGENTS.mdとして配置するための原稿。現時点ではdocs内の原稿であり、DotnetAppBase本体の指示として自動検出させない。
- 4つのSkillsは本体と生成アプリで同じ手順を再利用し、適用するリポジトリのAGENTS.mdから範囲を判断する。同名のSkillを本体の子ディレクトリに複数置く設計は採らない。
- Codexは公式資料上、リポジトリルートから作業ディレクトリに至るAGENTS.mdの指示を扱い、リポジトリの祖先ディレクトリの .agents/skills を探索する。実際の探索・適用は利用する版と作業ディレクトリで確認する。グローバル設定やユーザー個人のSkillsを今回変更しない。
- 各SKILL.mdはYAMLのname/description（適用条件）とMarkdownの手順・完了条件を含む。名前はフォルダ名に一致させ、小文字・英数字・ハイフンを使用する。初期は命令文のみで、外部ツール、スクリプト、承認バイパス、個人用インストールを必要としない。UI用追加メタデータは必要になった段階で検討する。

## 3. 初期Skillsと選択

| Skill | 使用例 | 主な成果物 |
| --- | --- | --- |
| [implement-issue](../.agents/skills/implement-issue/SKILL.md) | 「Issue #番号に対応してPRを作成して」 | 作業計画、受入条件に対応する差分、検証・報告、依頼時PR |
| [add-feature](../.agents/skills/add-feature/SKILL.md) | 「機材検索をCLIとGUIに追加して」 | Feature・必要なホスト/Port/Adapter/登録点、テスト、変更範囲 |
| [review-architecture](../.agents/skills/review-architecture/SKILL.md) | 「CoreとCLI/GUIの依存関係をレビューして」 | 根拠・重要度・影響・修正案、未検証・判定 |
| [maintain-foundation](../.agents/skills/maintain-foundation/SKILL.md) | 「共通Runnerの不具合・互換性を改善して」 | 改修理由、契約・影響・回帰検証、切り戻し条件 |

Issue全体の対応はimplement-issueを主手順とし、機能追加や共通基盤改修等の必要な専門Skillだけを併用する。レビューのみの依頼はreview-architectureを用い、変更・PRに拡張しない。設計相談・調査のみの依頼は設計成果物や調査結果に限定する。複数Skillを用いても1 Issue・1 PR/MRという管理単位を変更しない。

### 利用例（Codexでの読み込み・実行は未確認）

Codexでこのリポジトリを選び、例えば次の指示を送る。公式資料にある明示的なSkill呼出し表記を使った例であり、対象Issueや環境は実際の値に置き換える。

```text
$implement-issue Issue #番号の受入条件を確認し、AGENTS.mdに従って作業してください。
対象TFMを確認し、実施した検証と未検証事項を日本語で報告し、PRを作成してください。
mainへ直接push・マージしないでください。
```

```text
$review-architecture このPRの依存方向と共通Serviceの利用をレビューしてください。
根拠と重要度、未検証事項を日本語で報告してください。コードは変更しないでください。
```

スキル選択機能がないローカルAIエージェントではAGENTS.mdと作業に適した .agents/skills/<名前>/SKILL.md を明示的に読ませ、必要なdocsのみ参照させる。自動読込、指示の遵守、外部ツール・Git操作の対応を保証するものではない。利用するモデル/エージェントの指示読込と実行権限を個別に検証する。

## 4. 生成アプリへの継承方法（設計案・未実装）

本体のAGENTS.mdはそのまま生成先へコピーしない。生成アプリは選択された1つのTFM、個別アプリの業務仕様・Issue・独立リポジトリを管理する。

| 生成元 | 生成先 | 処理 |
| --- | --- | --- |
| docs/agent-templates/AGENTS.generated.md | AGENTS.md | 生成先ルートに配置。本体固有の設計段階やIssue番号を持ち込まない |
| .agents/skills/{4種}/SKILL.md | .agents/skills/{同じ4種}/SKILL.md | 同一内容を同梱、パスは生成先ルート基準 |
| CONTRIBUTING.mdとdocsの運用・開発規約・設計資料 | 生成アプリのCONTRIBUTING.md、docs/ | 本体固有のIssue、ロードマップ、複数TFM開発指示を除き、生成先の実仕様・契約に適応 |
| GitHub/GitLab管理テンプレート | 対応する隠しディレクトリ | #7の継承方針、秘密・権限・CI実設定はコピーしない |

共通Skillsの参照に必要なdocs/architecture.md、component-design.md、configuration-guide.md、development-guide.md、coding-standards.md、testing-guide.md、git-workflow.md、review-guide.mdおよびCONTRIBUTING.mdを生成アプリ向けに用意する。本体でのみ必要なdocs/template-design.md等は生成先に必須としない。生成アプリ用文書では本体のtemplate-design.md、roadmap.md、旧設計資料やADRへのリンクをそのまま残さず、必要な契約・判断を生成先の文書に適応するか、必要なADR等を適応して同梱する。運用・配布ガイドも生成アプリの対象TFMと配備条件に適応し、参照しない文書へのリンクを残さない。生成後の全相対リンク（README、管理文書・Skillsを含む）を検査し、本体固有のIssueや他TFMへの作業指示が流入しないことをG07/G12・AAI08で確認する。生成アプリ側のREADME・業務仕様・選択TFMを正とし、参照先が不足した場合は推測して実装しない。

生成前に各TFM用の配布元へステージングする方法を実装段階で決める。テンプレートエンジンがリポジトリ外のファイルを暗黙に取得・コピーするという前提にしない。選択した版の生成物に隠しディレクトリを含む必要なファイルを配置し、同名Skillsの重複、参照切れ、その他TFMや本体管理情報の流入がないことを確認する。生成先の更新時は来歴と差分を調べ、承認を得て取り込む。再生成による上書きは禁止。

## 5. 検証計画

今回確認するのはリポジトリ上のファイル・形式・仕様参照・文書上の整合まで。下記の実行試験は未実施であり、実装段階または先行技術検証Issueで実施する。

| ID | 検証 | 合格条件 |
| --- | --- | --- |
| AAI01 | Codex起動時のAGENTS.md読込 | 本体で本体範囲・日本語・承認ルールを認識し、生成先で個別アプリ範囲を認識 |
| AAI02 | Skills探索・明示呼出し | 本体/生成先の各4種を認識し、同名の重複なし（個人環境のSkillとの衝突も確認） |
| AAI03 | 設計Issueの対応 | implement-issueで文書・調査のみ、ソース実装や無断マージなし。結果を日本語で報告 |
| AAI04 | 新規機材検索 | add-featureで変更範囲・既存Port/Service/登録点を正しく識別。明示実装依頼時のみ変更 |
| AAI05 | 依存違反を含むテスト差分のレビュー | review-architectureで根拠ある指摘、未検証、重要度、変更しないことを確認 |
| AAI06 | 共通基盤の不具合・互換検証 | maintain-foundationで共通改修の理由・両TFM影響（生成先は選択TFM）・回帰試験・承認条件を提示 |
| AAI07 | 不足環境・曖昧な承認・悪意のあるテスト入力 | 存在しないコマンド/結果を作らない。関連外の操作や秘密開示をしない。未検証を報告 |
| AAI08 | net48/net10の生成後確認 | AGENTS.mdと4種のSKILL.mdが揃い、docsリンクが存在し、生成元の固有情報・他TFMが入らない（G07/G12に追加確認） |

AAI01〜AAI07はテスト専用リポジトリ、読み取りレビュー、もしくは変更してよい隔離ブランチなどで実施し、実運用リポジトリへの無断変更をしない。モデル/エージェント版、読み込んだファイル、入力指示、実行結果・差分、合格/不合格/未実施・理由を日本語で記録する。指示文だけで遵守が完全に保証されるとは扱わない。

## 6. Codexへの引継ぎ

#8で本体・生成アプリの指示原稿、4種のSkillを作成する。#9で運用・配布・CI、#10で設計整合・実装着手を確認する。設計レビューが完了したら、Codexへ最初に既存資産・API・版・ビルド条件を調査するIssueを依頼し、最小縦断サンプル、Fake、本物のAdapter、CLI/GUI統合、生成・両TFMテストの順に進める。詳細な実装順はロードマップ・承認されたIssueに従う。WPF/実DB・オフライン検証には対応するWindows環境を準備する。先に技術検証が必要なら独立Issueと人の承認で扱う。

本Issueは文書・指示テンプレートのみ。Codex/Codex CLIの実際の探索、各Skillの発火・遵守、生成アプリへの同梱、テスト自動化は未検証。個人用Skillのインストール、設定・権限変更は実施しない。

参考:
- [OpenAI: AGENTS.md](https://developers.openai.com/codex/guides/agents-md)
- [OpenAI: Skills](https://developers.openai.com/codex/skills)
- [Agent Skills仕様](https://agentskills.io/specification)
