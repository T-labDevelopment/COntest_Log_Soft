# Phase 2A / Pilot 0.2 — rules preview
Based on Phase 1 verified build 4456c811c462d330c3e7a6809bacf9d22858f2fa; original SQLite store and Phase 1 test preserved.

## Usage
コンテスト→定義ファイル読込（試算）。CFGの場合は指定DATを選ぶ。MDは通常版・点数付きを利用者が明示選択。UTF-8（BOM可）、UTF-16 BOM、CP932。読み込んだバイト列の長さ付き連結SHA-256を表示する。セッション単位のメモリ上の試算に限り、再起動で解除される。正式な規約固定・クラウド配布・データ更新・提出は未実装。元ファイルは変更・再配布しない。

## Subset
- CFG: PT/XPT/EXPT, DEFAULTPT, DAT, MODE, ALLPHONE, COUNTMULTIONCE, NOMULTI, CUT, TAIL, JARL/CUTTAILABT, UNDEFMULTI, UNLISTEDMULTI. DAT: 単純な1行コード+名称。未確認コマンドは試算拒否。明示点数表のないバンド/モードは要確認。1.9→既存UIの1.8帯、10G→10000等の暫定対応。零点、部門・係数・期間・電力・WARCの完全解釈は未確立。
- MD: 2要素または3要素組、末尾?/*/%、特殊局$、未登録* *、%M/%K/%D、通常版%Pの一部、点数付き% M/K/D。独立した|行などの例外書式、&、#、特殊バンド、重複パターン等は未対応または要確認。規約ファイルの文法を自動推測しない。
- 共通: バンド別または全バンドマルチ、重複条件、JST日付境界、得点×マルチ×係数の試算（NOMULTIは得点×係数）。不明/曖昧なマルチは要確認。ゼロ点の取扱い、デジタル分類、重複優先順、同一マルチ別モード、ワイルドカード境界等は実ファイル比較が必要。入力時のDUPE候補は記録を禁止しない。得点表示は常に試算と明記。
- 公式大会の得点保証ではない。JARL4大会の部門別実装・比較、データセット更新、永続的な定義バインドは後工程。

## Sources
https://use.zlog.org/manual/CFGファイル仕様.html
https://zlog.org/dl_cfgdat.html
https://ctestwin.echo.jp/CTWHELP/FileUserdef.html
https://ctestwin.echo.jp/CTWHELP/FileUserdefPoint.html
https://github.com/jr8ppg/zLog/blob/master/zlog/resource/ACAG.DAT

## Verification
CoreSmoke と RuleSmoke を Windows CI で実行する。試験は自作の合成データによるもので、実際の配布定義及び既存ソフトとの比較は未実施。依存ロックのGit登録も未実施。
