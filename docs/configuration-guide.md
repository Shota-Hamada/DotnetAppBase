# 設定ガイド

対象: [Issue #5](https://github.com/Shota-Hamada/DotnetAppBase/issues/5)  
状態: 設計レビュー案（設定ファイル・ローダー・コマンド未実装）

[コンポーネント設計](component-design.md)の起動・実行制御を前提とする。.NET Framework 4.8 / .NET 10で同じ設定の意味と検証契約を保つ。以下の名前、値、構成は初期サンプル向けの提案。

## 1. 設定の責務と配置

| 対象 | 責務 |
| --- | --- |
| Bootstrap | 設定の読込・検証・パス正規化、読み取り専用の設定オブジェクトへの変換 |
| ホスト（CLI/GUI） | 設定ファイル選択、処理固有入力、起動時エラー通知、設定済みServiceの登録 |
| Infrastructure | 論理DB名から接続設定を選択し、DBクライアントに渡す。秘密情報はここで扱う |
| Core | Request・注入Port・必要な業務上限だけを利用し、設定ファイル/環境変数を直接読まない |

実行時の既定位置は各実行ファイルの `AppContext.BaseDirectory`。カレントディレクトリから暗黙に設定を検索しない。CLIとGUIは別プロセスで、設定やログ資源も独立する。共通の設定スキーマを用いるが、同じファイルを暗黙に共有しない。

```text
<CLIまたはGUIの実行ディレクトリ>/
├── EquipmentTool.Cli.exe または EquipmentTool.Gui.exe
├── application.json             # 共通設定スキーマ、実環境の設定
├── applicationlogging.json      # ApplicationLogging設定
└── sql/
    └── sample.sql
```

各ホストのcsprojから必要な設定例・SQLをビルド出力へ配置する。既存の運用設定を更新時に上書きしない。テンプレート側に置くのは秘密を含まないサンプル・設定手順のみ。net48のApp.configは.NET Framework/依存ライブラリの必要設定（binding redirect等）を扱い、業務設定の二重管理には使用しない。

## 2. 読み込み順序

初期は設定の自動再読込・複雑な環境別マージを行わない。次の順序を仕様とする。

1. プロセス起動時の配備プロファイルを決める。環境変数 `DOTNETAPPBASE_PROFILE`（候補）が未指定ならProduction、明示値はProduction/Development/Testのみ。配備時に管理者が設定する。CLIフラグやGUI画面からの変更を提供しない。
2. 設定ファイルを1個選択する。既定は実行ディレクトリのapplication.json。CLIの任意 --config、GUIの起動時の明示設定選択（具体APIは後続検証）で別ファイルを指定可能とする。指定先が読めなければ停止する。別プロファイルのファイルへ自動フォールバックしない。
3. 仕様上の任意項目の既定値を適用し、選択したJSONの値で上書きする。必須項目は既定で補完しない。
4. 許可リストにある環境変数だけを上書きに使用する。初期は論理名ごとの接続文字列のみ。JSONに明示的に宣言された接続先を対象とし、環境変数から新規接続先・Adapterモードを暗黙に作らない。
5. JSONの環境と配備プロファイルの一致、必須設定・値域・Fake制限・パス等を検証し、設定を固定する。エラーを検出したら実処理を開始しない。
6. 操作毎のCLI引数・GUI入力で操作固有の値（例: --timeout）だけを上書きする。必須の業務入力は設定から暗黙補完しない。

優先度:

| 項目 | 低 → 高 |
| --- | --- |
| プロファイル | Production（未指定時） → 管理下の環境変数 |
| 設定ファイル | 既定のapplication.json → 明示選択された1ファイル |
| 操作期限・上限等の設定値 | 型の既定値 → JSON |
| 接続文字列 | JSON（ローカル管理可） → 許可した環境変数 |
| 操作固有の実行期限 | 検証済み設定値 → CLI --timeout / GUIで明示した値 |
| 実装切替 | JSONの必須Adapters.QueryExecutorのみ。任意引数による上書きなし |
| ログ | applicationlogging.jsonの契約を別管理。任意の業務設定から上書きしない |

Microsoft.Extensions.ConfigurationのJSON/環境変数Providerは候補だが、一括EnvironmentVariablesや全CLI引数をそのまま設定へマージしない。上記の許可リストと厳密検証を満たす方法を実装で選ぶ。JSONの項目名・DB名の大文字小文字は仕様として固定し、大文字小文字だけ違う重複や未知項目は拒否する。秘密値を含むためエラー通知に設定内容全体を出さない。

## 3. application.jsonの設計例（未実装）

開発用のFake設定例（`application.Development.example.json` 等として配布する候補）:

```json
{
  "Environment": "Development",
  "Adapters": {
    "QueryExecutor": "Fake"
  },
  "Execution": {
    "TimeoutSeconds": 60
  },
  "Database": {
    "ConnectTimeoutSeconds": 15,
    "CommandTimeoutSeconds": 30,
    "MaxRows": 10000,
    "Connections": {
      "MainDb": {}
    }
  }
}
```

Fakeでも論理接続先の列挙は共通。MainDbは論理名であり、接続文字列を設定しなくてもFakeは実行可能。SQLファイル読込とCSV書込みは実処理を利用する。例えば開発時は `DOTNETAPPBASE_PROFILE=Development` を明示し、必要に応じてサンプルをapplication.jsonとして配置する。通常の配布ではProductionが既定となるため、このFake用ファイルだけをコピーしても本番起動できない。

実DB用のProduction設定例（秘密なし）:

```json
{
  "Environment": "Production",
  "Adapters": {
    "QueryExecutor": "SqlServer"
  },
  "Execution": {
    "TimeoutSeconds": 60
  },
  "Database": {
    "ConnectTimeoutSeconds": 15,
    "CommandTimeoutSeconds": 30,
    "MaxRows": 10000,
    "Connections": {
      "MainDb": {},
      "ArchiveDb": {}
    }
  }
}
```

例のままでは接続文字列がないため実DBモードは起動に失敗する。実際の値は環境変数 `DOTNETAPPBASE__Database__Connections__MainDb__ConnectionString` 等で提供する候補。環境変数名はこの規則と論理名の許可リストから明示的に構成し、Windowsの大文字小文字非区別も考慮する。接続文字列をローカル管理ファイルに置く場合は各Connections要素のConnectionStringへ記載するが、配布テンプレート・Gitへコミットしない。

| 設定項目 | 必須 | 既定・制約（提案） |
| --- | --- | --- |
| Environment | 必須 | Production/Development/Test、配備プロファイルと一致 |
| Adapters.QueryExecutor | 必須 | Fake/SqlServer、曖昧な値は拒否 |
| Execution.TimeoutSeconds | 任意 | 60、整数1〜2147483（上流CLIに合わせる） |
| Database.ConnectTimeoutSeconds | 任意 | 15、整数1〜300 |
| Database.CommandTimeoutSeconds | 任意 | 30、整数1〜2147483 |
| Database.MaxRows | 任意 | 10000、整数1〜10000（初期メモリ保持上限の候補） |
| Database.Connections | 必須 | 1件以上、論理名は英字開始のASCII英数字/underscore、重複拒否 |
| Database.Connections.<論理名>.ConnectionString | SqlServer時必須 | 全宣言接続先の空値・書式を検証。Fake時には接続に使わない |

構文と型に加え値域、未知キー、重複キー、空白のみ、配備条件、Providerの接続文字列書式を検証する。すべての設定を起動時に読み、外部接続の疎通自体は必要なコマンド/処理で行う（helpでは実DBを初期化しない）。接続・コマンド期限が操作期限と異なる場合でも実行トークンを伝搬し、制限の短いものが先に到達し得る。タイムアウト0（無期限）は初期対象外。

## 4. パスと秘密情報

| パス | 相対パス解決規則 |
| --- | --- |
| アプリ設定の既定 | AppContext.BaseDirectory |
| CLIの --config / --sql / --csv / --output | CLI起動時のカレントディレクトリ（スクリプト・バッチで明示可能） |
| GUIでユーザーが選択した入力/出力 | ファイルダイアログで絶対パスを得る。手入力相対パスはAppContext.BaseDirectory |
| 設定ファイル内のアプリ資産パス（将来） | 選択した設定ファイルの親ディレクトリ |
| applicationlogging.jsonのパス | ApplicationLogging側設定の契約に従い、既定はAppContext.BaseDirectory |

パスをホストまたはBootstrapで正規化し、Core Requestには解決済みパスを渡す。パス衝突はWindowsの大文字小文字、同一ファイルの別名・リンク、解決後のパスを考慮し、出力先をSQL入力や既存設定ファイルへ重ねない。書込み先の権限や非上書き移動を実際のI/Oでも確認し、起動時の検査だけを過信しない。運用時は信頼できるSQL配置ディレクトリ・出力ディレクトリにアクセス制御を設定する。既存ファイルを削除しない。

DB接続文字列はCLI引数・GUI表示・ログ・Gitに出さない。Windows認証・SQL認証を想定し、SQL認証の値は管理者がACL等で保護したローカル設定、または配備環境が管理する秘密情報から供給する。環境変数も同一権限プロセス等から参照可能なため秘密保管庫そのものではない。暗号化・証明書検証を既定で無効化しない。DBアカウントは読み取り専用・必要な対象のみ許可し、パスワード・サーバ情報をテンプレートへ埋め込まない。実際の認証方式、証明書配布・SqlClientの既定挙動は対象環境・版で検証する。

## 5. Fake切替

| 配備プロファイル | Fake | SqlServer |
| --- | --- | --- |
| Development / Test | 明示設定で許可 | 有効な接続設定があれば許可 |
| Production（既定） | 不許可・起動失敗 | 有効な接続設定があれば許可 |

設定欠落・接続失敗・未知の実装名からFakeへ落とす処理は実装しない。開発用プロファイルは配備管理でのみ変更し、本番端末の環境・設定ファイルへの書込み権限を制限する（プロファイル名だけではセキュリティ境界にならない）。正常なFake実行はCLIのstderr/GUI上でFakeの明示を行い、JSON等の結果メタデータにもモードをホスト側で付記する候補。業務CSVのデータ形式は実モードと同一に保つ。quietでもFakeの識別は保持し、ログと成功結果の出力を混ぜない。

## 6. ログ設定

ApplicationLoggingの公開READMEにあるapplicationlogging.jsonの契約を利用する。以下は同リポジトリのキーに沿った候補例。所属環境・配布版に適合することを検証する。

```json
{
  "ApplicationLogging": {
    "ApplicationName": "TemplateApp.Cli",
    "File": {
      "Enabled": true,
      "DirectoryPath": "logs",
      "MinimumLevel": "Information",
      "Rotation": {
        "MaxFileSizeMB": 100,
        "Daily": true,
        "RetentionDays": 30,
        "MaxFiles": 30
      }
    },
    "Network": {
      "Enabled": false
    },
    "InternalDiagnostics": {
      "Enabled": false
    }
  }
}
```

GUI側はApplicationNameをTemplateApp.Guiとし、テンプレート生成時に置換される。Fileを初期利用し、UDP送信は運用設計が決まるまで無効。ログ容量・保持期間は上流候補値であり#9で運用要件をレビューする。ApplicationLogging.targetsのImport・設定コピーを各ホスト側で検証する。ログ設定欠落・不正・書込み不可は安全に通知し、初期は実行開始前に失敗とする（障害時の継続可否は#9で判断）。業務処理の途中のログ出力失敗は検出可否も含め検証し、成功を誤報しない。CLI stdoutをログ出力先にしない。

## 7. Bootstrapの利用例（設計候補）

```csharp
// Bootstrapの公開API候補。実装・コンパイル未実施。
public static ValidatedAppSettings LoadSettings(
    string configurationPath, string deploymentProfile);
```

configurationPathとdeploymentProfileはホストが上記規則に従って決定する。LoadSettingsはローダー内で許可された環境変数を適用し、不正な場合は設定例外を返す（例外に秘密を含めない）。テストでは設定・環境変数の読み取りを差し替える必要性に応じて小さな入口を用意する。設定型に公開setterを持たせず、固定された値をDI/ファクトリへ渡す。設定変更時はCLI/GUIを再起動して適用する。

```text
CLI: Program → 設定選択 → LoadSettings → ログ → BootstrapのService生成 → Microsoft DI
GUI: App     → 設定選択 → LoadSettings → ログ → BootstrapのService生成 → Prism
```

ロガー起動前のエラーはCLI stderr・GUI起動用メッセージで通知する。詳細は[コンポーネント設計](component-design.md)の終了コード・起動終了順序を参照。設定不備はCLI 1を提案し、引数の構文不正は2。

## 8. 実装後の検証項目（未実施）

| ID | 検証 |
| --- | --- |
| C01 | 両TFM・CLI/GUIで同じ設定例と入力から同じ実装選択・期限・上限 |
| C02 | 明示設定ファイルの選択・異なるCWD・相対パス・パス衝突・配布先から起動 |
| C03 | 未指定の任意値、JSON上書き、許可環境変数上書き、CLI操作期限上書きの優先度 |
| C04 | 未知キー、重複キー、必須値欠落、形式・範囲・型不正・接続文字列不正 |
| C05 | 本番Fake/開発ファイル・環境不一致の拒否、DBエラーでFakeに落ちない |
| C06 | SQL認証・Windows認証・複数論理DB名、権限、接続・コマンド期限、秘密がログ/出力に出ない |
| C07 | ログ初期化失敗、設定コピー、File/UDPの切替・Flush、stdoutとの分離 |
| C08 | 配布物に秘密がなく、オフライン復元・Windows実機起動・設定変更後再起動 |

Microsoft.Extensions.Configuration等のパッケージ版、Prismへの起動時引数の渡し方、ApplicationLoggingの設定・初期化API、SqlClientの実接続や秘密の保護は未検証。#6でテスト手順、#9で実環境・管理者向け配備と運用、#10で実装着手判定へ引き継ぐ。

## 参考

- [Microsoft Learn: 構成](https://learn.microsoft.com/ja-jp/dotnet/core/extensions/configuration)
- [Microsoft Learn: 構成プロバイダー](https://learn.microsoft.com/ja-jp/dotnet/core/extensions/configuration-providers)
- [ApplicationLogging](https://github.com/Shota-Hamada/ApplicationLogging)
- [移行前設計資料](legacy-design-notes.md)（application.json・Fake切替案）
