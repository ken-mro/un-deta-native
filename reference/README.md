# reference/ — 移植元の資料（読むだけ）

アプリには含めない。エージェントは変更しない。

- `pwa/SPEC-pwa.md` … PWA 版の仕様（記録のルール・文言の参考）
- `pwa/src/lib/*.js` … PWA 版のロジック（日付・記録・前回からの日数・月のカレンダー・ヒートマップ・統合・催促・バックアップ文字列の形式）。C# へ移植するときの振る舞いの基準
- `pwa/backup-string-vectors.json` … PWA 版のバックアップ文字列のテストベクタ（PWA 版の `encodeBackup` / `decodeBackup` で生成）
  - `cases[]`: `encoded` をデコードすると `records` になる
  - `invalid[]`: `input` をデコードすると `error` のエラーになる（EMPTY / MALFORMED / UNKNOWN_VERSION / CHECKSUM）
  - `legacy[]`: 旧「出てない」(2) を含む文字列。正規化後は `expectedAfterNormalize` になる
- `pwa/index.html` … ボタンのうんちキャラクターの SVG（`#btn-done` の大きい方、`ちょっと出た` の小さい方）と画面の文言
- `pwa/styles.css` … 配色（ライト／ダーク）
- `pwa/icons/icon.svg`、`icon-maskable.svg` … アプリアイコン
