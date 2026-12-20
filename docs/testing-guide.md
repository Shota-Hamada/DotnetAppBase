# テストガイド

対象: [Issue #6](https://github.com/Shota-Hamada/DotnetAppBase/issues/6)  
状態: 設計レビュー案（テストコード・スクリプト・CI未実装、全項目未実行）

[コンポーネント設計](component-design.md)、[設定ガイド](configuration-guide.md)、[テンプレート設計](template-design.md)、[開発ガイド](development-guide.md)で定義した契約・前提を検証対象とする。テストは業務の成否だけでなく、共通基盤の変更範囲、CLI/GUI同一契約、外部I/O置換、両TFMの差を確認する。

## 1. 検証レベルと実行環境

| レベル | 対象・目的 | 実行条件 |
| --- | --- | --- |
| 単体 | Service、DTO、入力検証、Fake、Command/Presenter、ViewModel、設定検証 | 外部DB・ネットワークなし。固定入力・一時ディレクトリ |
| 結合（Fake） | Bootstrapの設定・DI選択、CLI/GUI→同一Service→Fake→実ファイル、エラー/取消 | Windows、実DB不要。依存DLL/SDKを準備 |
| 参照境界 | プロジェクト参照、禁止型/API、コンテナ所有、業務重複 | 各TFMの評価済みcsprojとソース/成果物 |
| ホスト・生成 | 実CLIプロセス、WPF起動・テーマ・バインディング、生成前後の名称・参照 | Windows対応SDK/実行環境。実デスクトップ操作が必要な場合は手動検証 |
| 実環境結合 | SQL Server、配布先OS、旧環境、ログ・オフライン、権限・性能 | 明示承認された隔離検証環境。業務DBや本番への自動接続禁止 |

Fakeによる成功は実DBの権限・SQL・タイムアウト・データ量・外部DLL互換性を確認したことにはならない。WPFのViewModel単体テストも画面起動・描画・XAML動作確認の代わりにはならない。

### 1.1 テストプロジェクト構成の候補

選択したテンプレートのルートから:

```text
tests/
├── TemplateApp.Core.Tests/           # Coreのみ参照、テスト用Portの代替
├── TemplateApp.Infrastructure.Tests/ # Core、Infrastructure
├── TemplateApp.Cli.Tests/            # CLIと必要なCore/Bootstrap
├── TemplateApp.Gui.Tests/            # GUIと必要なCore/Bootstrap
├── TemplateApp.IntegrationTests/     # 対象に応じて参照、既定はFake/実ローカルファイル
└── TemplateApp.ExternalTests/        # 実DB等、明示実行のみ（必要時）
```

すべてを空プロジェクトとして先に作らない。初期はCore.Testsから着手し、最小縦断実装の進行に合わせ対象別に追加する。テストからの参照はテスト対象に限定し、本体からテストへの参照は禁止する。実環境テストは既定のソリューションのテスト対象外にする（別プロジェクトを明示指定）。実DBへの接続は実行フラグと許可された接続情報の両方が揃った場合のみ許可する。不足時は未実施とし、実行・成功した扱いにしない。

net48のテストは原則net48、net10のCore・非WPFテストはnet10.0、WPFを参照するテストはnet10.0-windows候補。IntegrationTestsのTFMも参照先に適合させる。GUI起動/Dispatcher・STAが必要なテストは対応するテスト実行方法かWindows実機の手順で検証する。

テストフレームワークはMSTestを初期候補とする（公式資料上.NET Framework 4.6.2以降および.NET 8以降に対応）。両TFMに適合するパッケージ版・SDK・VSTest等の実行方式を固定する。MSTestの特定バージョンのGUI/STA機能、テストSDKおよび依存ライブラリの組み合わせは未検証。実装時に最小テストの発見・実行を確認して採否を決める。

## 2. 単体テスト設計

- Arrange（入力とFake準備）、Act（対象実行）、Assert（結果・期待副作用）を分け、テスト名から目的・条件・期待結果が分かるようにする。具体的な業務値、件数、順序、エラー種別、呼出しの有無を検証する。
- Core.TestsはCoreのみを参照し、外部Portのテスト用Fake/Stubをテストプロジェクト内に用意する。配布用FakeはInfrastructureで別に契約テストする。複雑なモックフレームワークの導入を強制しない。
- 現在時刻、乱数、カレントディレクトリ、環境変数、Culture、既存ファイル等へ暗黙依存しない。必要時だけ差し替え可能にする。プロセス共通状態の変更は隔離・復元し、並列実行で競合させない。
- 非同期テストはTaskを返してawaitする。取消・競合はテスト用の制御可能な待機点、TaskCompletionSource等で同期し、固定Sleepだけに依存しない。無限待機を防ぐ検証期限と終了処理を設ける。
- 一時ディレクトリはテスト毎に固有、失敗時にも後始末する。既存ファイル保護を検証するための事前配置ファイルはテスト用領域内だけで作成する。
- 正常系だけでなく境界、失敗箇所ごとの後続処理抑止、取消時の確定状態、資源解放を確認する。例外は型と意味を検証し、ローカライズされたメッセージ文字列だけに依存しない。

### 2.1 機材検索の例（追加容易性評価用・未実装）

[開発ガイド](development-guide.md)の固定データ011=ポンプA、012=ポンプB、021=バルブAを使用する。

| ID | 条件 | 期待結果 |
| --- | --- | --- |
| S01 | MainDb、prefix=01 | 011・012の順、2件、先頭ゼロ維持 |
| S02 | prefix=99 | 0件の正常結果 |
| S03 | 空欄・1桁・非数字、未登録DB論理名 | InvalidRequest相当。外部I/O未呼出し |
| S04 | Portが外部I/Oエラーを返す | エラー伝搬。空結果・Fakeへの変更なし |
| S05 | 実行前/Port待機中の取消 | 取消を通知、後続処理停止 |
| S06 | 同一入力をCLI/GUIに与える | 同一Service契約に到達、業務結果一致（表示形式の差は許容） |

機材検索は実装後の追加機能評価用。現時点でサンプルの実ファイルやテストがあるという意味ではない。

## 3. 最小縦断サンプルの検証マトリクス

初期のSQL→CSVについて、以下を両TFMで実行する計画とする。U=単体、F=Fake結合、H=ホスト確認、E=実環境。各テストは対象・手順・データ・結果・実行方式（自動/手動）を実装Issueで記録する。

| ID | レベル | 検証条件 | 合格条件 |
| --- | --- | --- | --- |
| T01 | U/F | 正常なSQL・固定Fake結果 | SQL取得→問い合わせ→CSV出力の順、Resultの行数・パス、CSV内容一致 |
| T02 | U/F | DB名/入力パス不正、未登録名、入力と出力の衝突 | 入力エラー、不要な外部I/O・書込みなし |
| T03 | U/F | SQL読込、問い合わせ、出力それぞれで障害 | 適切な失敗分類、後続Port未実行、完成ファイルなし（確定前） |
| T04 | U/F | 0行、列順、null/空文字、カンマ・引用符・CR/LF、Unicode、日時・decimal | #5のCSV仕様、ヘッダー、UTF-8 BOMなし、CRLF、InvariantCultureをバイト/再読込で確認 |
| T05 | U/F | 最大行数ちょうど・1行超過、行幅不正、重複/空列名、未対応型 | 上限内のみ成功、超過・不正結果は拒否、切り捨てなし |
| T06 | U/F | 既存出力、権限不足、他処理との同名競合、移動/書込失敗 | 既存ファイル保持、部分出力を完成扱いしない。一時ファイル処理・残存時の診断 |
| T07 | U/F | 開始前、SQL読込中、DB待機中、CSV書込中、確定直前の取消 | トークン伝搬、後始末を待つ、完成ファイルなし、CLI 130 |
| T08 | U/F | 操作期限、両トークン発火、紐づかない取消例外、通常失敗後の取消 | 期限124、双方の取消なら外部優先130、その他の異常1。失敗を後発取消で隠さない |
| T09 | U/F/H | CSV確定後の取消・メタデータ通知失敗 | 完成CSV保持、通知成功時0、通知失敗時1で確定済みを明示 |
| T10 | F/H | Fake接続先で上下流を起動、設定不正・実装選択 | CLI/GUIから同一Serviceを解決、Fake明示、ProductionのFake拒否、実DB障害でFakeへ落ちない |
| T11 | F/H | DI登録、終了・例外・取消 | 各ホストのコンテナのみ使用、必要なLogger/Service解決、資源の破棄・Flush一回 |
| T12 | H | help、解析エラー、--non-interactive、非端末、quiet/verbose/色 | help 0・初期化不要、不正2・入力待機なし、警告/エラー保持、ANSI混入なし |
| T13 | H | CLI Table/Text/JSON、--output と --csv の分離 | JSONが構文上有効で結果1件、diagnosticsはstderr、既存ファイル保持、終了コードを実プロセスで取得 |
| T14 | U/H | GUIの入力、実行、進捗、二重操作、取消、閉鎖 | UI状態が期待通り、再実行防止、取消後の実処理完了待ち、遅着進捗無視、例外未観測なし |
| T15 | H | GUIのPrism解決、起動、画面遷移、テーマ・XAML、出力 | Windows実デスクトップで表示・操作、CLIの同一入力と業務結果/CSV比較 |
| T16 | F/H | 設定C01〜C05、ログ設定C07、パス・秘密情報 | 優先順位、不正値拒否、エラー・ログに秘密が出ない、stdout分離 |
| T17 | E | SQL ServerのSQL認証/Windows認証、複数論理DB、パラメータ、権限 | 許可された読み取りのみ、型付き値で期待データ取得、DB論理名の選択一致 |
| T18 | E | 接続/コマンド期限、取消、接続失敗、複数結果セット、権限制限 | #5の分類、実クライアントの挙動、資源解放、未対応形式拒否を確認 |
| T19 | E | ローカルログ、UDP（有効時）、書込権限、終了・Flush | 仕様に沿った内容・保持・障害通知、実際の受信/保存を確認 |
| T20 | E | オフラインWindows、配布先での起動・ユーザー権限 | ローカル復元・ビルド・起動・Fake実行、必要なDLL・設定・SQL同梱、秘密なし |

T04のCSVは機械処理用であり、引用符だけでは表計算ソフトの数式解釈を防げないという#5の制約を保持する。実際の表計算用安全出力を提供する場合は別契約とテストを追加する。

T01〜T20に加え、[設定ガイド](configuration-guide.md)のC01〜C08と[テンプレート設計](template-design.md)のG01〜G12を追跡する。重複する検証は同一結果を参照可能とするが、IDごとの合否・未実施理由を残す。

## 4. アーキテクチャ検証

### 4.1 直接参照の許可表

| 参照元 | 許可される本体プロジェクト |
| --- | --- |
| Core | なし |
| Infrastructure | Core |
| Bootstrap | Core、Infrastructure |
| CLI | Core、Bootstrap |
| GUI | Core、Bootstrap |

図と許可表は[基本アーキテクチャ](architecture.md)を正とする。許可は強制ではなく、不要な参照は追加しない。本体→テストは禁止。禁止参照・循環を両TFMで確認する。

| ID | 確認方法の候補 | 合格条件 |
| --- | --- | --- |
| A01 | 各csprojのProjectReference、条件付き参照・props/targets・明示DLL参照をMSBuild評価結果も含め検査 | 許可表以外の内部直接参照なし。全構成で確認 |
| A02 | 本体の参照グラフで循環検出、テスト参照の有無 | 循環、本体→テストなし |
| A03 | コンパイル済みアセンブリ参照・型使用（IL等の解析候補）、ソース/XAMLの型・呼出しレビュー | CoreがUI/外部I/O/DI型等を使用しない。CLI/GUIが推移参照経由のInfrastructure具象型を直接使わない。Bootstrap公開契約に具象Adapter/UI型が露出しない |
| A04 | 起動コードのレビュー＋DI起動テスト | GUIの追加Microsoft DIコンテナなし、Bootstrapはコンテナ所有なし、Service Locatorの業務利用なし |
| A05 | Service/Command/ViewModelのコードレビュー＋同一Requestのテスト | 業務仕様・検証/判定をCLI/GUIへ重複実装しない |

ソースのusing検索だけでは別名・完全修飾・反射・XAML参照等を見落とし得る。静的検査とレビュー・実行を組み合わせる。最初は表に基づく簡単な自動チェック（PowerShellまたはテスト）を実装候補とし、必要性に応じて解析ツールを検討する。実装方法・誤検知・例外一覧をレビューし、意図的に禁止参照を入れたテスト用fixtureで検査が失敗することも確認する。実際の検査スクリプトは未作成。

## 5. 両TFMと生成テスト

| 検証対象 | net48 | net10 |
| --- | --- | --- |
| ソース/生成元 | Windows + 対応MSBuild/WPF・4.8 Developer Pack | Windows + 対応.NET 10 SDK/WPF |
| 生成アプリ | .NET Framework 4.8環境でCLI/WPF実行 | .NET 10/Windows Desktop Runtime環境でCLI/WPF実行 |
| 手順 | ローカル復元→ビルド→テスト→Fake実行 | 同左 |
| 入力と期待 | 共通の契約テストデータ | 同じ意味の契約テストデータ |

両版を同一ブランチで変更した場合はDebug/Releaseの必要な構成を確認し、少なくとも配布対象Releaseで全既定テストを実施する。変更が片方のみでも、共通契約への影響があれば他方の回帰テストを行う。生成元だけではなくG01〜G12に従い、各版で別の2名称を生成し、置換の完全性・ビルド・名前空間・WPFリソース・外部DLLハッシュ・生成後の独立性を確認する。

### 5.1 実装後のローカル実行例（未実装・未実行）

下記はSDK形式csproj・VSTest方式が採用された場合の候補。SDK固定・テンプレート構成・NuGet.Config・全必要パッケージを確認済みで、Windows PowerShellでリポジトリルートから実行する前提。実際のコマンドは最小実装時に固定し、従来MSBuild形式が必要な場合は対応手順へ変更する。

```powershell
# 将来の実行例。現在のDotnetAppBaseでは未実行。
foreach ($tfm in @('net48', 'net10')) {
    $root = Join-Path 'templates' $tfm
    Push-Location -LiteralPath $root -ErrorAction Stop
    try {
        # 選択版のglobal.jsonが有効になる作業ディレクトリで実行。
        $sln = 'TemplateApp.sln'
        dotnet restore $sln
        if ($LASTEXITCODE -ne 0) { throw "復元失敗: $tfm" }
        dotnet build $sln -c Release --no-restore
        if ($LASTEXITCODE -ne 0) { throw "ビルド失敗: $tfm" }
        dotnet test $sln -c Release --no-build --no-restore
        if ($LASTEXITCODE -ne 0) { throw "テスト失敗: $tfm" }
    }
    finally { Pop-Location }
}
```

ExternalTestsプロジェクトは既定slnに含めず、上記が実DBに接続しないことを確認する。テストの実行数・失敗・未実施数を記録し、テストが発見されない状態を合格としない。オフライン試験では承認済みローカルフィード/キャッシュを用い、外部ネットワークを遮断して検証する。手順・CI・成果物保持期間は#9で確定する。

## 6. 実環境テストの条件

- Windows実デスクトップ環境でWPFの起動、描画、画面遷移、入力、終了、取消、設定とログを確認。Headless環境では実行できなかった項目を未実施と記録する。
- 実DBは承認されたテスト用SQL Server・専用テストデータ・最小権限を使用し、接続情報は管理者が安全に提供する。実際の本番DB・本番ログ・個人データを使わない。
- SQL認証/Windows認証、複数DB、期限、取消の実効性、接続失敗、証明書/暗号化、読み取り専用制約を確認する。実際のSqlClientの版と設定を記録する。
- 低CPU数/メモリ制限/必要に応じネットワーク共有等の想定環境で、業務が応答可能か、資源・競合・出力確定の意味を確認。最大処理量・性能基準は実利用要件に応じて別Issueで定める。現時点では性能値を保証しない。
- ApplicationLoggingの初期化・Flush、OmniFileAccessの任意列CSV対応可否、Prismの登録・破棄と両TFMの既存DLL互換は、実際の版・ビルド・実行で検証する。要件に適合しなければ上流改修・専用Adapterなどを別Issueで検討する。

## 7. 結果報告・完了判定

| 項目 | 記録内容 |
| --- | --- |
| 対象 | Issue、コミットSHA、TFM、SDK/MSBuild、OS、検証対象DLL/版、Fake/実モード |
| 手順 | テストID、テストデータ（秘密なし）、コマンドまたは手動手順 |
| 実績 | 期待値、実際の結果、終了コード、合格/不合格/未実施、実行件数 |
| 証跡 | 秘密を除去したテストログ・結果ファイル・画面確認記録、必要時ハッシュ |
| 残課題 | 未実施理由、制約、失敗時の再現手順、再検証先Issue |

テストのスキップ、実行環境不足、依存取得失敗は成功に数えない。必須テストが失敗・未実施なら実装完了を宣言せず、設計段階のPRや未検証の実装であることを明記する。回帰テストを追加する際には失敗再現または検出できることを確認してから修正を行う。リリースの可否は実環境必須項目と人の承認に従う。

本Issueでの検証は文書上の契約整合・記載のみ。テストフレームワーク版、CI、アーキテクチャ検査方法、実際のWPF・DB・DLL・オフライン・性能は未検証。#9で運用と実環境を具体化、#10で実装着手前の横断レビューを行う。実装・テストの自動化はCodex等を使用し、Windowsや外部DBが必要な場合は実行環境を準備して明示的に試験する。

参考:
- [Microsoft Learn: MSTest概要](https://learn.microsoft.com/ja-jp/dotnet/core/testing/unit-testing-mstest-intro)
- [Microsoft Learn: dotnet test](https://learn.microsoft.com/ja-jp/dotnet/core/tools/dotnet-test)
- [Microsoft Learn: WPFスレッドモデル](https://learn.microsoft.com/ja-jp/dotnet/desktop/wpf/advanced/threading-model)
