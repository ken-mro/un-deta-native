# App Store 審査メモ（App Review Information → Notes）

2026-12-03、Guideline 2.1（Information Needed）で追加情報を求められたため、下の英文を審査メモに入れて再提出する。
画面録画は、オーナーの判断で iOS シミュレータ（iPhone 17・iOS 27.0）で撮ったもの（アプリの起動から、約4分50秒）を「Attachment」に添付する（Apple は実機の録画を求めているため、再度求められる可能性がある）。

```text
Thank you for reviewing Un-deta. Below is the information requested under Guideline 2.1.

1. Screen recording
A screen recording of the app (version 1.0) running on iOS 27.0 (iPhone 17, iOS Simulator) is attached to this App Review Information (Attachment). It starts from the home screen and launching the app and shows the typical flow: recording "Done" / "A little" on the home screen, undoing today's record, editing past days on the monthly calendar, the yearly History heatmap, creating a backup file and restoring it, and the "About this app" screen. The app has no account registration, no login, no user-generated content shared with others, and no paid content.

2. Purpose and target audience
Un-deta is a simple diary for adults (the App Store listing uses 9+; the Google Play listing is 18+) that records the days the user had a bowel movement with a single tap. Many people want to keep track of their regularity but find detailed health apps tedious. This app solves that by reducing input to one button ("Done") or a second button ("A little"), and showing the history on a monthly calendar and a yearly heatmap, plus the number of days since the last record. It is not a medical device and does not provide diagnosis or advice.

3. How to access the main features
No login, account, sample file or setup is required. Launch the app and:
- Home: tap the large "Done" character or the smaller "A little" character to record today. "Undo today's record" removes it.
- Calendar: tap a past day to record or clear it. "Mark several days" lets you tap or drag across days to record them at once.
- History: a yearly heatmap of records (view only).
- Backup: "Create backup" makes a ZIP file and opens the share sheet to save it (e.g. Save to Files). "Restore from backup" reads that ZIP file back. To test restore, first create a backup, then restore the same file.
- About this app: version, Terms of Use and Privacy Policy (bundled HTML shown in the app), and a contact button (opens the mail app).

4. External services
None. The app makes no network connections at all. It uses no third-party SDKs, analytics, advertising, authentication, payment or AI services. All data is stored only on the device (local SQLite database). Links to the privacy policy website open in Safari only when the user taps them.

5. Regional differences
None. The app functions identically in all regions where it is available. The UI is localized in Japanese and English; content and features are the same.

6. Regulated industry / third-party material
Not applicable. The app is a personal diary, is not a medical device, and does not contain protected third-party material. All images and icons were created by the developer.
```
