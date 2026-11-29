# ContestLogger（仮称）
設計ベースライン 0.1 / 2026-11-29

zLog令和版・CTESTWINの利用者向け機能を原則網羅し、従来型Windows UIと任意のクラウド同期を提供する独立ソフトウェア。

現時点は仕様・機能台帳のみ。実行可能アプリ、実機試験、クラウド認証、互換試験は未実施。

- [基本仕様](docs/REQUIREMENTS.md)
- [機能互換表](docs/FEATURE_MATRIX.csv)（UTF-8 BOM、Excel対応）
- [画面・操作](docs/UI_SPEC.md)
- [同期](docs/CLOUD_SYNC.md)
- [コンテスト定義](docs/CONTEST_FORMATS.md)
- [検証](docs/TEST_PLAN.md)
- [根拠資料](docs/SOURCES.md)

Git管理: T-labDevelopment/COntest_Log_Soft / design/baseline。mainへの統合未実施。
ローカル正本 b694871cf11536a706c157d4c172ca34d7c26458 の全9ファイルを GitHub コミット a0b99e6935f41b9030cb1ad9462a4b7b9ad989d9 に内容一致で登録。旧ローカルコミット履歴は Git Bundle に保持。

## Phase 1 Pilot 0.1
Windows用ローカルロギングのソース初版を feature/phase1-pilot に追加。[ビルド手順・実装範囲](docs/PHASE1_PILOT.md)。実ビルド・実機検証は未実施。機能台帳では部分実装を実装中として管理する。
