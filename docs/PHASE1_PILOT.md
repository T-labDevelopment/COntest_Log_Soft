# Phase 1 / Pilot 0.1
2026-11-29 ソース初版。実ビルド・実機未検証。

従来型Windows画面、交信入力・Enter登録・Esc取消・Tab移動、バンド/モード・RST/NR・自局/OP・備考、SQLite即時保存、セッション分離、一覧、訂正、論理削除と復元、変更履歴、同一バンド・モードの暫定重複候補、ローカルログから前方一致、手動DBバックアップを実装対象とした。
点数・マルチ・大会規約・既存キー互換・無線機・クラウドは未実装。起動時設定復元、自動バックアップ、日時の事後入力、専用UNDOは未実装。UTC保存・PCローカル時刻表示。DBファイルをクラウドで直接共有しない。

.NET SDK 10.0.404、Microsoft.Data.Sqlite 10.0.15（2026-11-10 公開）、win-x64 self-contained。
https://dotnet.microsoft.com/en-us/download/dotnet/10.0
https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.15

WindowsでSDK導入後、リポジトリルートで
```powershell
powershell -ExecutionPolicy Bypass -File .\tools\build-pilot.ps1
```
CoreSmoke成功時のみpublish。dist/ContestLogger/全体を書き込み可能なローカルフォルダへコピーして起動する。依存ロックファイルは初回復元時に生成し確認後Git登録（現在未生成）。実ログ・生成物はコミットしない。

テスト対象: 登録・再オープン・訂正・削除復元・重複保持・別セッション・バックアップ・履歴・競合拒否。SDK取得不能のため現時点で未実行。UI・キーボード・障害復旧もWindowsで要検証。機能台帳を検証済み扱いにはしない。
