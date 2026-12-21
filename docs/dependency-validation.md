# Issue #21　既存4資産の取り込み判定（V01）

**判断案：採用と再配布は保留する。** 両版の最小構成は Core を UI 非依存のまま維持できる。CLI・WPF はソース取り込み候補、ログは実 DLL 参照候補。OmniFileAccess は現行の任意列 CSV の要件を単独では満たさない。とくに net10.0 の復元成功だけを互換性の証拠にすると、意図しない net48 資産を選んでしまう。

## 作業計画と取得元

設計レビュー #10（PR #20、基点 06e348e）、roadmap §4、template-design、component-design §§6–8、configuration-guide、testing-guide、deployment-guide と Issue #21 を基準に、(1) 上流の固定、(2) ソースと復元グラフの照合、(3) 隔離コピーでのビルド・最小ホスト試験、(4) 配布と実装の着手条件の判定の順で調査した。以下のリンク先は検証したコミット。表のパスは各リポジトリのルート基準。

|資産・取得コミット|公開契約を確認した場所|直接依存と版|
|---|---|---|
|[dotnet-cli-template（920de7e）](https://github.com/Shota-Hamada/dotnet-cli-template/tree/920de7e2f62987fb3abb56d9e974bcf7130eccae)|src/Template.Cli.Core の Commands/CommonOptions.cs、Execution/CommandRunner.cs、Output/ConsoleOutput.cs、src/Template.Cli の Program.cs と Commands|Cli → Application と Cli.Core。Cli.Core → System.CommandLine 2.0.0、Spectre.Console 0.49.1、net48 のみ System.Text.Json 8.0.6。net48 参照アセンブリ 1.0.3|
|[wpf-material-prism-template（104ded0）](https://github.com/Shota-Hamada/wpf-material-prism-template/tree/104ded00f31328e1b218d732d7f140d3d66d622e)|src/WpfMaterialPrismTemplate/App.xaml と App.xaml.cs|Prism.Unity 8.1.97、MaterialDesignThemes 5.3.2、net48 参照アセンブリ 1.0.3|
|[ApplicationLogging（831617e）](https://github.com/Shota-Hamada/ApplicationLogging/tree/831617e4c0355cd065f6b77c9bc8fce4639198eb)|src/ApplicationLogging の ApplicationLoggingBuilderExtensions、ApplicationLoggingConfigurationExtensions、ApplicationLoggingLifecycle、integration/ApplicationLogging.targets|Microsoft.Extensions.Logging 8.0.0、NLog 6.2.1、NLog.Extensions.Logging 6.2.0、NLog.Targets.Network 6.1.5、System.Text.Json 8.0.5、net48 参照アセンブリ 1.0.3|
|[OmniFileAccess（b550ca6）](https://github.com/Shota-Hamada/OmniFileAccess/tree/b550ca628859f0e0f4c0e6da11407fe0aedc835b)|OmniFileAccess/OmniFile.cs、Storategies/Csv/CsvFileWriter.cs と CsvFileReader.cs|本体は net48 のみ System.Text.Json 8.0.5 と参照アセンブリ 1.0.3。任意の Extensions → 本体と ClosedXML 0.102.2。CSV に Excel は不要、Extensions の復元・実行は対象外|

4件とも固定ツリーに LICENSE/COPYING、配布 DLL が見つからず、各リポジトリの `gh release list` は空だった。GitHub での閲覧や自前ビルドを再配布許諾と扱わない。CLI/WPF はソースの改変・再配布、他2件は DLL と関連ファイルの再配布について権利者の明示条件を取得する。依存パッケージの許諾は別に確認する。今回の成果物に第三者ソース・バイナリは含めない。

## 環境・再現手順

Debian 13.7 x86_64。隔離配置の SDK 10.0.405（MSBuild 18.9.25、NuGet 7.9.1-rc.57119）と 8.0.425（17.11.48、6.11.2.1）を使用。Windows Developer Pack、Windows Desktop Runtime、PowerShell、Mono は利用していない。上流テストの Microsoft.NET.Test.Sdk は WPF 17.12.0、ログ 17.11.1、Omni 17.9.0。CLI にテストプロジェクトはない。

各固定コミットを別ディレクトリに取得し、各ルートから表のコマンドを実行する。全件 SDK 形式。旧形式 MSBuild の検証対象はなかった。CLI は global.json なしで SDK 10、残りは 8.0.425 を rollForward=disable で指定する。R01 の再現では各ルートでまず `dotnet --version` を記録する。WPF の移植試験だけは固定を維持したままルート外から SDK 10 で実行した。

|対象|コマンド（dotnet の引数）|期待値と実績|
|---|---|---|
|CLI|build src/Template.Cli -c Release|net48 exe と net10.0 dll を生成、終了0|
|WPF|build src/WpfMaterialPrismTemplate -c Release|net48 と net8.0-windows の XAML を含めコンパイル、終了0|
|WPF 移植候補|build ＜WPFルート＞/src/WpfMaterialPrismTemplate -c Release -p:TargetFrameworks=net10.0-windows|SDK 10 でビルド合格、終了0。画面起動は未実施|
|ログ|build src/ApplicationLogging -c Release、test tests/ApplicationLogging.Tests -f net8.0|net48/net8.0 とも生成、終了0。net48 は CS8604 が1件。テスト6/6合格|
|Omni|build OmniFileAccess -c Release、test OmniFileAccessTest.Test -f net8.0-windows|net48/net8.0-windows とも生成、終了0。Linux 上でテスト14/14合格|

オンラインの nuget.org と専用 NUGET_PACKAGES から復元した。net48 は NuGet 参照アセンブリを使ったクロスビルド。オフラインの再現には固定 SDK、Windows デスクトップのターゲティングパック、各テストを含む nupkg と参照アセンブリ、許可済み DLL/targets を備え、空のキャッシュでローカルフィードだけを使い restore → build --no-restore → 実行する必要がある。クリーンオフライン復元は未実施。

## 契約ごとの実績と差分

**CLI・確定境界（R07）。** CommonOptions.Register/Read が format、output、quiet、verbose、non-interactive、no-color、timeout を扱う。引数なしのメニューは端末判定とリダイレクトで抑止される。ConsoleOutput は結果を stdout、診断を stderr に分離し、ファイル指定は CreateNew。net10.0 で標準入力を閉じて `dotnet Template.Cli.dll info --format json --non-interactive` は JSON・終了0、`info --quiet --verbose` は診断・2、`info --format text --output ＜既存ファイル＞` は診断・1。CommandRunner.RunAsync の action に期限1秒の Task.Delay(-1, token) と取消済み token を個別に渡し、124 と130を実測した（OS の Ctrl+C 配送は未検証）。

Runner は action 呼出前に取消を確認し、正常復帰後には再確認しない。一方 SearchCommand は Service の復帰直後、WriteResult より前で取消を確認する。CSV 確定済みの Service をこの形で呼ぶと通知を飛ばして130/124を返し得る。V03 では同一ディレクトリ内の非上書き移動の成否を確定境界にし、移動前の取消、移動直後の取消、通知先の書込失敗を個別に注入する。期待値は未確定なら130/124・一時物削除、確定後はファイル保持・通知成功0／失敗1。この競合・実通知試験は未実施。

**WPF・所有権（R06）。** App.RegisterTypes(IContainerRegistry) は IGreetingService を RegisterSingleton、CreateShell は既存 Container.Resolve<MainWindow>()。App.xaml は BundledTheme と MaterialDesignThemes.Wpf の Themes/MaterialDesign2.Defaults.xaml を pack URI で読む。ビルド合格だけではテーマ読込・インスタンス寿命・破棄回数は判定できない。V05 の Windows デスクトップ試験では両 TFM の exe を起動し、Shell 表示、テーマ解決、2回 Resolve したサービスの同一性、ウィンドウ終了後の Dispose 呼出回数を記録する。

**ログ（R05/R06）。** AddApplicationLogging と AddApplicationLoggingFromJson は ILoggingBuilder 用で、利用側の抽象は ILogger<T>。targets は設定 JSON のコピーと欠落警告であり、依存 DLL の解決機能はない。LogManager はプロセス共有、Flush の既定は5秒。FlushAndShutdown、さらに provider の ShutdownOnDispose/AutoShutdown がある。CLI の単一 ServiceProvider でファイルの絶対パスを設定し UDP 無効、ILogger でマーカー出力、FlushAndShutdown 後に JSONL を読み取り、provider を破棄する試験に合格。相対パスで作業ディレクトリを読んだ初回は失敗し、実ファイルは実行 DLL 側に生成された。ファイル・UDP ターゲットに console はない。無効設定の例外と非同期書込み障害は別で、void の Flush は各レコードの到達成否を返さない。書込不可ディレクトリで内部診断を有効にして通知・継続方針を決める必要がある。Prism 内での単一コンテナ統合・終了順序は未検証。第二 ServiceProvider を追加する前提を置かず、ホストが生成したロガーの所有者を一つにする。

**CSV（R08）。** OmniFile.WriteCsv<T> は既定で読み書き可能な公開プロパティ名からヘッダーを作る。CsvFileWriter.Write<T> は Header 文字列をそのまま書き、データ値は invariant 変換し、区切り・引用符・改行を引用する。実 DLL で A,B の2プロパティを持つ型の空配列を渡してヘッダーのみ、同じパスに A がカンマ・引用符・改行を含み B が null の1行を書き、引用符の二重化・空セルを確認した。FileMode.Create は既存を置換する。列順を別に渡す API、辞書キーの展開、CSV 用 CancellationToken、非上書き確定はない。任意列を型付き DTO に押し込む案は不採用候補。V02/V04 は列定義順・ヘッダーのエスケープ・セル/全体上限を扱う専用 CSV Adapter と一時ファイル確定の設計を先に承認する。汎用対応を上流に求めるなら別 Issue とする。

## ホスト側の参照試験と次の判断（R04）

1. net10.0 と net10.0-windows の隔離した SDK 形式コンソールから、OmniFileAccess 本体、ApplicationLogging、Template.Cli.Core を ProjectReference。Logging 8.0.0 のままでは両方の build/run が復元で失敗（NU1605）。ホスト TFM で選択される NLog.Extensions.Logging 6.2.0 が Microsoft.Extensions.Logging ≥10.0.0 を要求する。ライブラリ単体の net8.0 ビルドでは発見できない。
2. **検証ホストだけ**に Microsoft.Extensions.Logging 10.0.0 を明示すると、net10.0 の build は終了0だが NU1702。OmniFileAccess は net8.0-windows ではなく net48 へフォールバックした（obj/project.assets.json でも確認）。この組合せは採用不可。net10.0-windows では意図した DLL が選べる。
3. 配布形態に近い試験として、Release のログ net8.0 DLL と Omni net8.0-windows DLL を Reference/HintPath で指定。net10.0-windows ホストには上表の NLog 3パッケージと Microsoft.Extensions.Logging 10.0.0 を明示し、Runner のみ ProjectReference とした。dotnet run は終了0。標準出力は順にヘッダー一致 True、CSV値一致 True、124、130、JSONLマーカー一致 True。診断は標準エラー。WindowsDesktop を要求しないコンソールの Linux 実測であり Windows 実機結果は未取得。同じホストを net48、Logging 8.0.0、両 DLL の net48 版に切り替えた build も終了0。exe の実行は未実施。
4. 最小構成の第一候補は **Core/CLI/Bootstrap を非 Windows 専用のまま保ち、任意列 CSV を専用 Adapter に閉じる**こと。Infrastructure に Windows 限定 DLL を直接残せば、Adapter クラスを増やすだけでは TFM 制約は消えない。Omni を必須とするなら Infrastructure・Bootstrap・CLI を net10.0-windows に揃える案（配布先を狭める）、上流に汎用 TFM・列契約を依頼する案（別 Issue の成果待ち）を比較する。Gui は net10.0-windows。内部参照は Infrastructure→Core、Bootstrap→Core/Infrastructure、各ホスト→Core/Bootstrap に限定する。

**承認待ち。** V02/V04 は CSV の責務・許諾、V03 はログ依存の版合わせと確定後通知、V05 は Prism ホストの所有権、V06 は TFM 方針と両版の Windows 実測を着手条件とする。Windows x64 で net48 ランタイムと .NET 10 Desktop Runtime を用意し、上記ビルドと CLI 試験を反復し、GUI を開閉しながら JSONL の最終行・破棄回数・ファイルロック解除を確認する。違うランタイムでの成功を流用しない。

## 資産照合（R05）

以下は固定コミットからの今回の Release ビルドまたは追跡済み targets の SHA-256（sha256sum）。上流の配布版・署名・配布ハッシュは未確認。

|ファイル（上流ルート相対）|SHA-256|
|---|---|
|`src/Template.Cli/bin/Release/net10.0/Template.Cli.dll`|`51ffb9230944968247982525e5ba314424cadff8bc1bf6ce601e8daa4700f8a2`|
|`src/Template.Cli/bin/Release/net48/Template.Cli.exe`|`960dc97442c6b14e3fdddd888fc527ca90e691130d7c7e69f0ee720e7c139319`|
|`src/WpfMaterialPrismTemplate/bin/Release/net10.0-windows/WpfMaterialPrismTemplate.dll`|`8263dde41b25d6b73c02a1469d226a65f019787fe6fdf28d94d13dde51c57a0a`|
|`src/WpfMaterialPrismTemplate/bin/Release/net8.0-windows/WpfMaterialPrismTemplate.dll`|`9f5dc7bf531c5186e09272db68d81902fd25c9990a0ab04000cac36ce4cd278b`|
|`src/WpfMaterialPrismTemplate/bin/Release/net48/WpfMaterialPrismTemplate.exe`|`1614a074af4906e1cd67779e399884ac91cc466a3cab10f13fda5776a1e393eb`|
|`src/ApplicationLogging/bin/Release/net48/ApplicationLogging.dll`|`78cc34774964306fd8332a676be45bd2fe6e75109f20eaaf6206f7ce9eb5f473`|
|`src/ApplicationLogging/bin/Release/net8.0/ApplicationLogging.dll`|`9c842f3a0d71824a51b730904a790e96db5e8369bea54de07bfcc9edf661bd9a`|
|`integration/ApplicationLogging.targets`|`a0f9ede483f4bd15e57f1510e38ac384ba14bfae4c606e9e6bbba310a4853b7d`|
|`OmniFileAccess/bin/Release/net48/OmniFileAccess.dll`|`e69290860f1628bc751d4dd4f7344aec38b0aca5862f8bf0e478071125f0aa87`|
|`OmniFileAccess/bin/Release/net8.0-windows/OmniFileAccess.dll`|`96713d1ef34fd56d26ad7346a597261a89989e47477610762bc89198b3a1e370`|

### 復元済み依存の内訳

各製品プロジェクトの obj/project.assets.json の targets から取得。直接依存は冒頭の表に示した。以下は各 TFM のパッケージ解決結果（推移・ビルド専用を含む）。テスト用依存は配布対象外。

- **Template.Cli / net48**　Microsoft.Bcl.AsyncInterfaces/8.0.0、Microsoft.NETFramework.ReferenceAssemblies/1.0.3、Microsoft.NETFramework.ReferenceAssemblies.net48/1.0.3、Spectre.Console/0.49.1、System.Buffers/4.5.1、System.CommandLine/2.0.0、System.Memory/4.5.5、System.Numerics.Vectors/4.5.0、System.Runtime.CompilerServices.Unsafe/6.0.0、System.Text.Encodings.Web/8.0.0、System.Text.Json/8.0.6、System.Threading.Tasks.Extensions/4.5.4、System.ValueTuple/4.5.0
- **Template.Cli / net10.0**　Spectre.Console/0.49.1、System.CommandLine/2.0.0
- **WpfMaterialPrismTemplate / .NETFramework,Version=v4.8**　MaterialDesignColors/5.3.2、MaterialDesignThemes/5.3.2、Microsoft.NETFramework.ReferenceAssemblies/1.0.3、Microsoft.NETFramework.ReferenceAssemblies.net48/1.0.3、Microsoft.Xaml.Behaviors.Wpf/1.1.77、Prism.Core/8.1.97、Prism.Unity/8.1.97、Prism.Wpf/8.1.97、System.Runtime.CompilerServices.Unsafe/4.5.2、System.Threading.Tasks.Extensions/4.5.2、Unity.Abstractions/5.11.7、Unity.Container/5.11.11
- **WpfMaterialPrismTemplate / net8.0-windows7.0**　MaterialDesignColors/5.3.2、MaterialDesignThemes/5.3.2、Microsoft.Xaml.Behaviors.Wpf/1.1.77、Prism.Core/8.1.97、Prism.Unity/8.1.97、Prism.Wpf/8.1.97、System.Runtime.CompilerServices.Unsafe/4.5.2、System.Threading.Tasks.Extensions/4.5.2、Unity.Abstractions/5.11.7、Unity.Container/5.11.11
- **ApplicationLogging / net48**　Microsoft.Bcl.AsyncInterfaces/8.0.0、Microsoft.Extensions.Configuration.Abstractions/8.0.0、Microsoft.Extensions.DependencyInjection/8.0.0、Microsoft.Extensions.DependencyInjection.Abstractions/8.0.0、Microsoft.Extensions.Logging/8.0.0、Microsoft.Extensions.Logging.Abstractions/8.0.0、Microsoft.Extensions.Options/8.0.0、Microsoft.Extensions.Primitives/8.0.0、Microsoft.NETFramework.ReferenceAssemblies/1.0.3、Microsoft.NETFramework.ReferenceAssemblies.net48/1.0.3、NLog/6.2.1、NLog.Extensions.Logging/6.2.0、NLog.Targets.Network/6.1.5、System.Buffers/4.5.1、System.Diagnostics.DiagnosticSource/8.0.0、System.Memory/4.5.5、System.Numerics.Vectors/4.5.0、System.Runtime.CompilerServices.Unsafe/6.0.0、System.Text.Encodings.Web/8.0.0、System.Text.Json/8.0.5、System.Threading.Tasks.Extensions/4.5.4、System.ValueTuple/4.5.0
- **ApplicationLogging / net8.0**　Microsoft.Extensions.Configuration.Abstractions/8.0.0、Microsoft.Extensions.DependencyInjection/8.0.0、Microsoft.Extensions.DependencyInjection.Abstractions/8.0.0、Microsoft.Extensions.Logging/8.0.0、Microsoft.Extensions.Logging.Abstractions/8.0.0、Microsoft.Extensions.Options/8.0.0、Microsoft.Extensions.Primitives/8.0.0、NLog/6.2.1、NLog.Extensions.Logging/6.2.0、NLog.Targets.Network/6.1.5、System.Text.Json/8.0.5
- **OmniFileAccess / .NETFramework,Version=v4.8**　Microsoft.Bcl.AsyncInterfaces/8.0.0、Microsoft.NETFramework.ReferenceAssemblies/1.0.3、Microsoft.NETFramework.ReferenceAssemblies.net48/1.0.3、System.Buffers/4.5.1、System.Memory/4.5.5、System.Numerics.Vectors/4.5.0、System.Runtime.CompilerServices.Unsafe/6.0.0、System.Text.Encodings.Web/8.0.0、System.Text.Json/8.0.5、System.Threading.Tasks.Extensions/4.5.4、System.ValueTuple/4.5.0
- **OmniFileAccess / net8.0-windows7.0**　追加パッケージなし

### 依存パッケージの許諾情報

復元した版の nuspec の license 表示を集計した。ファイル指定はパッケージ内の名称。配布時には版ごとの本文、著作権表示・同梱条件を照合する。Prism.Unity 8.1.97 の LICENSE 本文は MIT。上流4資産自体の許諾は別途必要。

- **BSD-2-Clause**　NLog.Extensions.Logging
- **BSD-3-Clause**　NLog、NLog.Targets.Network
- **LICENSE**　Prism.Core、Prism.Unity、Prism.Wpf
- **MIT**　MaterialDesignColors、MaterialDesignThemes、Microsoft.Bcl.AsyncInterfaces、Microsoft.Extensions.Configuration.Abstractions、Microsoft.Extensions.DependencyInjection、Microsoft.Extensions.DependencyInjection.Abstractions、Microsoft.Extensions.Logging、Microsoft.Extensions.Logging.Abstractions、Microsoft.Extensions.Options、Microsoft.Extensions.Primitives、Microsoft.Xaml.Behaviors.Wpf、Spectre.Console、System.CommandLine、System.Diagnostics.DiagnosticSource、System.Runtime.CompilerServices.Unsafe、System.Text.Encodings.Web、System.Text.Json
- **個別確認**　Microsoft.NETFramework.ReferenceAssemblies、Microsoft.NETFramework.ReferenceAssemblies.net48、System.Buffers、System.Memory、System.Numerics.Vectors、System.Runtime.CompilerServices.Unsafe、System.Threading.Tasks.Extensions、System.ValueTuple、Unity.Abstractions、Unity.Container

## 採否レビューと後続 Issue の条件

5プロジェクト（Core、Infrastructure、Bootstrap、Cli、Gui）の構成を維持する案とする。Core は UI 非依存、Bootstrap は登録を共有し、CLI は MS DI、GUI は Prism の各コンテナを所有する。採用案は人のレビュー対象である。

|資産|採用候補|採用条件|代替案|残課題・引継ぎ|
|---|---|---|---|---|
|CLI|共通オプション・Runner・出力分離をソース利用|改変・配布許諾と net48 実機での終了契約|許諾を得られなければ既存設計の必要な CLI 契約だけを独立実装する案を審査|確定と通知の間の取消、失敗時の終了コード（#23、#26）|
|WPF|Prism.Unity と Material Design の既存登録・テーマを利用|上流ソース許諾、両版の Windows 実画面・破棄の検証|同じ Gui 内で必要な登録・画面のみを独立構成する案を審査|Prism 単一コンテナ、ログ所有権、Pack URI（#25〜#27）|
|ApplicationLogging|ホストで初期化・終了する DLL/targets|再配布許諾、TFM ごとの依存固定、Prism 統合と一度だけの資源解放|版調整で成立しない場合は採用保留、互換版を上流の別 Issue で相談|書込障害、net48 の実行、net10 の版合わせ、オフライン配布（#23、#25、#26、#28）|
|OmniFileAccess|型付き固定列用途に限定。今回の任意列 CSV は Infrastructure 内の専用 Adapter が第一候補|DLL 利用時は許諾・対応 TFM、どの方式でも列順・上限・取消・非上書き確定の実証|上流の別 Issue で任意列・汎用 TFM 対応を相談。Windows 限定化だけでは CSV 契約は解決しない|Fake と実 DB の出力一致、競合、TFM フォールバック排除（#22〜#24、#26）|

下表は V01 から引き継ぐ判定と各 Issue の受入条件を要約したもの。着手には先行結果の人によるレビューと明示依頼が必要。未実施の必須試験は未達として記録する。

|対象|実装着手条件|完了条件・必要な証跡|
|---|---|---|
|[#22 net48 業務最小縦断](https://github.com/Shota-Hamada/DotnetAppBase/issues/22)|#21 の構成、利用許諾、専用 CSV Adapter と上限を承認|UI 非依存の Service を Fake で実行。列順・0行・引用・null・BOMなし/CRLF、取消・競合時の非上書きと一時物削除を確認|
|[#23 Bootstrap・CLI](https://github.com/Shota-Hamada/DotnetAppBase/issues/23)|#22 の契約、CLI 利用条件とログ依存候補を確認|net48 で設定・Fake・非対話・出力分離、0/1/2/124/130、確定後の通知失敗とファイル保持を実測。CLI 所有のロガーの最終行・終了・障害処理を確認|
|[#24 SQL Server Adapter](https://github.com/Shota-Hamada/DotnetAppBase/issues/24)|#23、SqlClient の版と許諾、隔離した読取専用 DB・権限の明示承認|型付きパラメータ・実結果と CSV の一致、期限・取消・上限・失敗時の資源解放、Fake への暗黙切替がないことを実測|
|[#25 net48 GUI](https://github.com/Shota-Hamada/DotnetAppBase/issues/25)|#23・#24、WPF 許諾、Windows 実デスクトップを確保。順序変更は人が判断|Shell・テーマと単一 Prism コンテナを実機確認。CLI と同じ Fake 結果、実行中の閉鎖・取消・遅着通知、ログの最終行と破棄回数を記録|
|[#26 net10 と両版回帰](https://github.com/Shota-Hamada/DotnetAppBase/issues/26)|#21〜#25、ホスト TFM・ログの依存版と所有者を確定|独立した5プロジェクトで参照境界を検査。意図しない net48 解決を排除し、両版で同一入力の CLI/GUI・CSV・ログ・実 Adapter の結果を個別記録|
|[#27 テンプレート生成](https://github.com/Shota-Hamada/DotnetAppBase/issues/27)|#26、配布可能な資産・版・正式名を確定|各版2名称で生成・復元・ビルド・Fake CLI/WPF 起動。XAML/Pack URI、DLL/targets、AGENTS.md・Skills の継承と無許諾資産の除外を確認|
|[#28 運用・配布判定](https://github.com/Shota-Hamada/DotnetAppBase/issues/28)|#27、許諾済み DLL・nupkg・ハッシュ・クリーン Windows と許可済み検証先を用意|ネットワーク遮断・空キャッシュで復元から起動まで実証し、更新・切戻し・追加容易性を測定。合否・未実施・合意済み対象外を区別して人がリリース判定|

## 最小ホストの再現と診断証跡

[プロジェクト設定](../validation/issue-21/Probe.csproj) と [検証コード](../validation/issue-21/Program.cs) を検証専用に保存した。初回の試験をもとに、再実行時は毎回別の出力先を作り、期待値に合わなければ終了1とする。CSV のレコード末尾は実行 OS の改行と比較するため、この試験は製品要件の CRLF 保証には使えない。成果物・上流のコピーは本体のビルド・配布対象外。

### 準備（Bash、Linux x64）

空の作業ディレクトリに、この PR の DotnetAppBase を同名で配置する。SDK 8.0.425 と 10.0.405 を用意し、次の SDK8 / SDK10 は各 dotnet 実行ファイルの絶対パスに合わせる。初回は NuGet のオンライン復元が必要。

```bash
SDK8=/path/to/sdk8/dotnet
SDK10=/path/to/sdk10/dotnet
export DOTNET_CLI_HOME="$PWD/scratch/home" NUGET_PACKAGES="$PWD/scratch/packages"

while read -r repo sha; do
  git clone "https://github.com/Shota-Hamada/$repo.git" "$repo" || exit 1
  git -C "$repo" checkout --detach "$sha" || exit 1
done <<'REVISIONS'
dotnet-cli-template 920de7e2f62987fb3abb56d9e974bcf7130eccae
wpf-material-prism-template 104ded00f31328e1b218d732d7f140d3d66d622e
ApplicationLogging 831617e4c0355cd065f6b77c9bc8fce4639198eb
OmniFileAccess b550ca628859f0e0f4c0e6da11407fe0aedc835b
REVISIONS

(cd ApplicationLogging && "$SDK8" build src/ApplicationLogging -c Release)
(cd OmniFileAccess && "$SDK8" build OmniFileAccess -c Release)
mkdir -p scratch/probe
cp DotnetAppBase/validation/issue-21/{Probe.csproj,Program.cs} scratch/probe/
cd scratch/probe
```

### ホスト6条件の再実行

上記ディレクトリから次の順で実行する。各行の先頭は `"$SDK10"`。次の restore が obj/project.assets.json を更新するため、各コマンドの直後に終了コードを記録し、必要に応じて同ファイルを別名で保存する。

|条件|引数|期待値|再実行の実績|
|---|---|---|---|
|プロジェクト参照・汎用 TFM|build -p:ProbeMode=Project -p:HostTfm=net10.0|版衝突|終了1、NU1605|
|プロジェクト参照・Windows TFM|build -p:ProbeMode=Project|版衝突|終了1、NU1605|
|ログ版調整・汎用 TFM|build -p:ProbeMode=Project -p:AlignLogging=true -p:HostTfm=net10.0|ログ衝突解消、Omni フォールバック|終了0、NU1702。互換性の判定は不適合|
|ログ版調整・Windows TFM|build -p:ProbeMode=Project -p:AlignLogging=true|意図した両ライブラリを選択|終了0、警告0、ログ net8.0／Omni net8.0-windows|
|DLL 参照・Windows TFM|run|CSV 2条件、Runner の期限・取消、JSONL を確認|Linux 上で終了0。stdout は下記の1行。stderr に期限と取消の診断各1行|
|DLL 参照・net48|build -p:HostTfm=net48|net48 DLL から exe を生成|終了0、警告0。Windows での実行は未検証|

```text
header=True values=True timeout=124 cancelled=130 logged=True
```

**NU1605。** 先頭2条件のエラー抜粋。失敗時の assets の targets には NLog.Extensions.Logging/6.2.0 の lib/net10.0 と Microsoft.Extensions.Logging/8.0.0 の lib/net8.0 が記録された。後者が前者の下限を満たさず復元が終了1となる。検証ホストで Logging 10.0.0 を直接指定すると lib/net10.0/Microsoft.Extensions.Logging.dll に変わる。この指定を製品に採用するにはホストごとの追加検証を要する。

```text
error NU1605: Warning As Error: Detected package downgrade: Microsoft.Extensions.Logging from 10.0.0 to 8.0.0.
Probe -> ApplicationLogging -> NLog.Extensions.Logging 6.2.0 -> Microsoft.Extensions.Logging (>= 10.0.0)
Probe -> ApplicationLogging -> Microsoft.Extensions.Logging (>= 8.0.0)
```

**NU1702。** 3番目の build の抜粋（パスは省略）。targets.net10.0 の OmniFileAccess/1.0.0.framework は `.NETFramework,Version=v4.8`、ApplicationLogging/1.0.0.framework は `.NETCoreApp,Version=v8.0`。ビルドログでも Omni の出力先は bin/Debug/net48。4番目では bin/Debug/net8.0-windows に変わった。

```text
warning NU1702: ProjectReference '…/OmniFileAccess.csproj' was resolved using '.NETFramework,Version=v4.8' instead of the project target framework '.NETCoreApp,Version=v10.0'. This project may not be fully compatible with your project.
```

### WPF 移植試験の参照先

上記 scratch/probe から SDK 10 を使う。Windows 向けプロジェクトの global.json とソースを維持したまま TFM をコマンドラインで指定する。

```bash
wpf=../../wpf-material-prism-template/src/WpfMaterialPrismTemplate
"$SDK10" restore "$wpf" -p:TargetFrameworks=net10.0-windows
"$SDK10" build "$wpf" -c Release -p:TargetFrameworks=net10.0-windows --no-restore
```

再実行は restore/build とも終了0、ビルド警告0。以下は obj/project.assets.json の targets → net10.0-windows → compile の実測。XAML のコンパイルまでを確認した。

|区分|パッケージ・版|選択されたコンパイル資産（lib/ 以下）|
|---|---|---|
|直接|MaterialDesignThemes 5.3.2|net10.0-windows7.0/MaterialDesignThemes.Wpf.dll|
|直接|Prism.Unity 8.1.97|net5.0-windows7.0/Prism.Unity.Wpf.dll|
|推移|MaterialDesignColors 5.3.2|net10.0-windows7.0/MaterialDesignColors.dll|
|推移|Microsoft.Xaml.Behaviors.Wpf 1.1.77|net6.0-windows7.0/Microsoft.Xaml.Behaviors.dll|
|推移|Prism.Wpf 8.1.97|net5.0-windows7.0/Prism.Wpf.dll|
|推移|Prism.Core 8.1.97|net5.0/Prism.dll|
|推移|Unity.Container 5.11.11|netcoreapp3.0/Unity.Container.dll|
|推移|Unity.Abstractions 5.11.7|netcoreapp3.0/Unity.Abstractions.dll|
