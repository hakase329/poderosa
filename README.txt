Poderosa (Claude Code friendly fork)

This is an UNOFFICIAL fork of Poderosa, based on Poderosa 4.8.1.
It fixes some points that are needed to use Claude Code comfortably.

  Fork version : 4.8.1-cc.7
  Repository   : https://github.com/hakase329/poderosa
  Original     : https://github.com/poderosaproject/poderosa

Please do not report problems of this fork to the original Poderosa project.

--------------------------------------------------------------------------
[日本語]

Poderosa 4.8.1 をもとにした非公式の fork 版です。
Claude Code を快適に使うために、足りなかった機能を追加しています。
追加した機能はすべてオプションで有効・無効を切り替えられ、
初期状態では本家 4.8.1 と同じ動作になります
（Shift を押しながらのマウス操作、ショートカットキーの初期値、
 OSC 8 のハイパーリンクと画面の同期更新への対応、セキュリティの強化を除く）。

この fork 版の不具合は、本家 Poderosa プロジェクトには報告しないでください。

追加・変更した内容:

 - Shift+Tab で ESC [ Z (Back Tab) を送信する設定
     オプション > 操作 > キーボード
     「Shift+TabキーでESC [ Zを送信」

 - Shift+Enter で ESC + CR を送信する設定
     オプション > 操作 > キーボード
     「Shift+EnterキーでESC + CRを送信」
     (Enter キーだけを押したときの動作は変わりません)

 - OSC 52 による、クリップボードへの書き込み
     オプション > ターミナル > コピーとペースト
     「OSC 52によるクリップボードへの書き込みを許可」
     (クリップボードの読み取り要求には、安全のため対応していません)

 - Shift を押しながらのマウス操作で、アプリのマウス操作を回避して
   Poderosa 本来の文字選択を行う (xterm と同じ動作)

 - 選択中のフォントにグリフが無い文字を、
   Segoe UI Symbol -> Segoe UI Emoji の順で代わりのフォントで表示する設定
     オプション > 表示 > フォント選択
     「グリフが無い文字を代替フォントで表示」

 - OSC 8 によるハイパーリンクに対応
     リンクにマウスを乗せると下線が出て、ステータスバーに URL を表示します。
     Ctrl を押しながらクリックすると開きます (http と https のみ)。
     通常のクリックやドラッグは、これまでどおり文字の選択になります。

 - ブロック文字 (U+2580〜U+259F の「█」「▀」「▐」「▛」「░」など) を、
   フォントの文字ではなく文字の枠いっぱいの四角形で描画
     ブロック文字で描いた絵 (Claude Code のロゴなど) が、
     行の間にすき間なく表示されます。

 - 結合された絵文字 (🧑‍💻 などの ZWJ シーケンス、肌の色の指定、
   U+FE0F 付きの ❤️ など) を全角1文字として扱う (初期状態で有効)
     オプション > 表示
     「結合された絵文字 (ZWJ シーケンスなど) を全角1文字として扱う」
     Windows Terminal や Claude Code と同じ幅になります。画面には先頭の
     絵文字だけを表示しますが、コピーすると元の絵文字になります。
     bash や vim などでこれらの絵文字を編集したときにカーソルの位置が
     ずれる場合は、オフにしてください。

 - 画面の同期更新 (DEC プライベートモード 2026) に対応
     ESC [ ? 2026 h から ESC [ ? 2026 l までの間は画面の再描画を保留し、
     まとめて描画します (200ms を過ぎたら強制的に描画します)

 - 押し間違いを防ぐため、次のコマンドのショートカットキーの初期値を「なし」に変更
     閉じる (本家: Alt+W)、上下に分割 (本家: Alt+H)、左右に分割 (本家: Alt+J)
     必要な場合は オプション > コマンド > ウィンドウ で設定できます。

 - 改行を含む文字列を貼り付けるとき、貼り付ける内容を確認・編集できる設定 (Tera Term と同様)
     オプション > ターミナル > コピーとペースト
     「改行を含む貼り付けの確認」で「確認しない」「警告のみ」「貼り付ける内容を確認」から選択
     (確認画面では Enter で貼り付け (編集中は Ctrl+Enter)、Esc でキャンセル。
      誤って書き換えないよう最初は編集できない状態で、「編集する」をチェックすると編集できます)
     Shift_JIS などの文字コードで送れない文字 (「〜」「–」など) が含まれるときは、
     改行が無くても確認画面を出して警告します (「?」に置き換えて送られるため)。

 - Git Bash (Git for Windows) を開く機能
     ファイル > 「Git Bash を開く」、またはツールバーの Cygwin の隣のボタン
     (Windows 10 バージョン 1809 以降の疑似コンソール (ConPTY) を使います。
      文字コードは UTF-8 です。Windows 10 では OSC 8 のリンクは使えません)

 - セキュリティの強化
     - プログラムやマクロを実行するショートカットファイル (.gts) を開くときに確認する
     - ショートカットファイルと SOCKS のパスワードを Windows の DPAPI で暗号化して保存する
     - 貼り付けた文字から制御文字 (タブと改行以外) を取り除く
     - 画面の読み取り (DECRQCRA) とタイトルの報告 (CSI 20t / 21t) を初期状態で無効にする
     - SSH ホスト鍵の指紋を SHA256 で表示し、鍵が変わったときは強く警告する
     - エスケープシーケンスなどによるメモリの使用量に上限を付ける

 - 高 DPI (画面の拡大/縮小 125%、150% など) に対応
     拡大表示の画面でも、文字がぼやけずにくっきり表示されます。
     Google 日本語入力などで、変換候補ウィンドウが入力位置からずれて
     表示される問題も直ります。
     (拡大率はサインインしたときの値を使います。複数のモニタで拡大率が
      違う場合、2台目以降では Windows が引き伸ばして表示します)

 - 不具合の修正
     - SSH でサーバの受信ウィンドウを超えてデータを送っていた問題
     - SSH や Telnet が異常に切断されたとき、理由が表示されなかった問題
     - Shift_JIS で「髙」「﨑」などの IBM 拡張文字が文字化けしていた問題
     - Ctrl+End など、修飾キーと組み合わせた Home・End・Insert・Delete・
       PageUp・PageDown が、修飾キーなしのキーとして送られていた問題

詳しくは ChangeLog.txt をご覧ください。

--------------------------------------------------------------------------
[English]

Changes from Poderosa 4.8.1:

 - Option to send ESC [ Z (Back Tab) by Shift+Tab key
     Options > Operation > Keyboard

 - Option to send ESC + CR by Shift+Enter key
     Options > Operation > Keyboard

 - Writing to the clipboard by OSC 52
     Options > Terminal > Copy and Paste
     (Reading the clipboard is not supported for security reasons.)

 - Holding Shift key bypasses the mouse tracking,
   so that the native text selection can be used (as xterm does).

 - Option to draw characters missing in the selected font with
   fallback fonts (Segoe UI Symbol, then Segoe UI Emoji)
     Options > Display > Font

 - Hyperlinks by OSC 8
     The link is underlined and its URL is shown in the status bar
     on mouse hover. Ctrl+click opens it (http and https only).

 - Block elements (U+2580 - U+259F) are drawn as rectangles that fill
   the character cell, so block-character art is displayed without gaps.

 - Combined emoji (ZWJ sequences, skin tones, emoji with U+FE0F) are
   treated as one wide character, like Windows Terminal and Claude Code
     Options > Display (on by default)
     Only the first emoji is displayed, but the whole sequence is copied.

 - Synchronized output (DEC private mode 2026)
     Redrawing is suspended while the mode is set (up to 200 ms).

 - Option to confirm (and edit) the text to paste when it contains
   a new-line character (like Tera Term)
     Options > Terminal > Copy and Paste
     The dialog also warns about characters that cannot be sent in the
     current encoding (e.g. Shift_JIS), even if the text has no new-line.

 - Opening Git Bash (Git for Windows)
     File > Open Git Bash, or the toolbar button next to Cygwin
     (It uses the pseudo console (ConPTY) of Windows 10 version 1809 or
      later. The encoding is UTF-8. Hyperlinks (OSC 8) are not available
      on Windows 10.)

 - Security hardening
     - Confirmation before a shortcut file (.gts) runs a program or a macro
     - Passwords in shortcut files and the SOCKS password are protected by DPAPI
     - Control characters (except TAB and line breaks) are removed from pasted text
     - DECRQCRA and the window title report (CSI 20t / 21t) are disabled by default
     - SHA256 fingerprint of the SSH host key, and a strong warning when it changed
     - Limits of the memory usage by escape sequences

 - DPI awareness (system DPI aware)
     Text is drawn clearly on a scaled display (125%, 150% etc.), and the
     candidate window of IMEs such as Google Japanese Input is shown at
     the right position.

 - Bug fixes
     - SSH2 data was sent beyond the window size of the server
     - The reason was not shown when an SSH or Telnet connection was closed abnormally
     - IBM extended characters of Shift_JIS were displayed incorrectly
     - Home, End, Insert, Delete, PageUp and PageDown with Ctrl, Shift or Alt
       (e.g. Ctrl+End) were sent as the unmodified keys

 - No default shortcut key is assigned to "Close" (original: Alt+W),
   "Make a horizontal split" (original: Alt+H) and
   "Make a vertical split" (original: Alt+J) to avoid executing them
   by mistake. They can be assigned in Options > Command > Window.

All of the new options are off by default, except the combined emoji.
Hyperlinks (OSC 8) and the synchronized output are always supported.
See ChangeLog.txt for details.

==========================================================================
Original README of Poderosa
==========================================================================

Poderosa

A terminal emulator for windows.

Supports:
 - SSH
   - Agent forwarding
   - X11 forwarding
   - Port forwarding (provided as a standalone tool)
 - SFTP, SCP
 - Telnet
 - XModem, ZModem
 - Serial port
 - Pipe (named pipe or a process)

Home page:
http://poderosa.sourceforge.net/

Download:
https://sourceforge.net/projects/poderosa/files/

License:
Apache License Version 2.0
