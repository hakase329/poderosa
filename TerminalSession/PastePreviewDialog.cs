// Copyright 2026 The Poderosa Project.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

using Poderosa.Sessions;

namespace Poderosa.Commands {

    /// <summary>
    /// Dialog that shows the text to paste. The user can edit the text before pasting.
    /// </summary>
    internal class PastePreviewDialog : Form {

        private static readonly Regex NEWLINE = new Regex("\r\n|\r|\n");

        // the size is kept while Poderosa is running
        // scale factor of the display (1.0 at 96 DPI)
        // Note: this must be initialized before _lastSize
        private static readonly float _dpiScale = GetDpiScale();

        private static Size _lastSize = Scale(new Size(640, 420));

        private static float GetDpiScale() {
            try {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) {
                    return g.DpiX / 96f;
                }
            }
            catch (Exception) {
                return 1f;
            }
        }

        // converts the size at 96 DPI to the size at the current DPI
        private static int Scale(int value) {
            return (int)Math.Round(value * _dpiScale);
        }

        private static Size Scale(Size size) {
            return new Size(Scale(size.Width), Scale(size.Height));
        }

        private static Padding Scale(Padding p) {
            return new Padding(Scale(p.Left), Scale(p.Top), Scale(p.Right), Scale(p.Bottom));
        }

        // max number of the characters shown in the warning
        private const int MAX_UNENCODABLE_CHARS_TO_SHOW = 10;

        private readonly Func<string, IList<string>> _findUnencodableChars;

        private readonly Label _messageLabel;
        private readonly Label _warningLabel;
        private readonly EofMarkTextBox _textBox;
        private readonly CheckBox _editCheckBox;
        private readonly Label _infoLabel;
        private readonly Button _pasteButton;
        private readonly Button _cancelButton;

        /// <summary>
        /// Shows the dialog.
        /// </summary>
        /// <param name="owner">owner window</param>
        /// <param name="text">text to paste</param>
        /// <param name="findUnencodableChars">function to find characters that cannot be sent in the current encoding. (may be null)</param>
        /// <returns>the text to paste (may be edited by the user), or null if cancelled.</returns>
        public static string Show(IWin32Window owner, string text, Func<string, IList<string>> findUnencodableChars) {
            using (PastePreviewDialog dlg = new PastePreviewDialog(text, findUnencodableChars)) {
                // use the same icon as the Poderosa window
                Form ownerForm = owner as Form;
                if (ownerForm != null && ownerForm.Icon != null) {
                    dlg.Icon = ownerForm.Icon;
                }
                else {
                    dlg.ShowIcon = false;
                }
                DialogResult result = dlg.ShowDialog(owner);
                _lastSize = dlg.Size;
                if (result != DialogResult.OK) {
                    return null;
                }
                return dlg._textBox.Text;
            }
        }

        private PastePreviewDialog(string text, Func<string, IList<string>> findUnencodableChars) {
            StringResource sr = TEnv.Strings;
            _findUnencodableChars = findUnencodableChars;

            this.SuspendLayout();

            this.Text = sr.GetString("Form.PastePreviewDialog.Caption");
            this.StartPosition = FormStartPosition.CenterParent;
            this.ShowInTaskbar = false;
            this.MinimizeBox = false;
            this.MaximizeBox = true;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.AutoScaleMode = AutoScaleMode.Font;
            this.MinimumSize = Scale(new Size(360, 240));
            this.Size = _lastSize;
            this.KeyPreview = true;

            _messageLabel = new Label();
            _messageLabel.AutoSize = false;
            _messageLabel.Dock = DockStyle.Top;
            _messageLabel.Height = Scale(28);
            _messageLabel.Padding = Scale(new Padding(8, 8, 8, 0));
            _messageLabel.Text = sr.GetString("Form.PastePreviewDialog.Message");

            // warning about the characters that cannot be sent in the current encoding
            _warningLabel = new Label();
            _warningLabel.AutoSize = false;
            _warningLabel.AutoEllipsis = true;
            _warningLabel.Dock = DockStyle.Top;
            _warningLabel.Height = Scale(40);
            _warningLabel.Padding = Scale(new Padding(8, 4, 8, 0));
            _warningLabel.ForeColor = Color.Firebrick;
            _warningLabel.Visible = false;

            _textBox = new EofMarkTextBox();
            _textBox.Multiline = true;
            // locked by default to avoid unintended changes. the user can unlock it by the check box.
            _textBox.ReadOnly = true;
            // while the text is locked, Enter pastes the text (AcceptButton) and Tab moves the focus.
            _textBox.AcceptsReturn = false;
            _textBox.AcceptsTab = false;
            _textBox.WordWrap = false;
            _textBox.ScrollBars = ScrollBars.Both;
            _textBox.MaxLength = 0; // no limit
            _textBox.Dock = DockStyle.Fill;
            _textBox.Font = new Font("Consolas", 10f);
            // TextBox requires CRLF as a line break
            _textBox.Text = NEWLINE.Replace(text, "\r\n");
            _textBox.TextChanged += (s, e) => UpdateInfo();

            Panel textPanel = new Panel();
            textPanel.Dock = DockStyle.Fill;
            textPanel.Padding = Scale(new Padding(8, 4, 8, 4));
            textPanel.Controls.Add(_textBox);

            _editCheckBox = new CheckBox();
            _editCheckBox.AutoSize = true;
            _editCheckBox.Location = new Point(8, 10);
            _editCheckBox.Text = sr.GetString("Form.PastePreviewDialog._editCheckBox");
            _editCheckBox.Checked = false;
            _editCheckBox.CheckedChanged += (s, e) => {
                bool editable = _editCheckBox.Checked;
                _textBox.ReadOnly = !editable;
                // while editing, Enter and Tab are used in the text box. Ctrl+Enter pastes the text.
                _textBox.AcceptsReturn = editable;
                _textBox.AcceptsTab = editable;
                if (editable) {
                    _textBox.Focus();
                }
                UpdateInfo();
            };

            _infoLabel = new Label();
            _infoLabel.AutoSize = false;
            _infoLabel.Location = new Point(8, 10);
            _infoLabel.Size = Scale(new Size(300, 20));
            _infoLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;

            _pasteButton = new Button();
            _pasteButton.Text = sr.GetString("Form.PastePreviewDialog._pasteButton");
            _pasteButton.Size = Scale(new Size(96, 26));
            _pasteButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _pasteButton.DialogResult = DialogResult.OK;

            _cancelButton = new Button();
            _cancelButton.Text = sr.GetString("Common.Cancel");
            _cancelButton.Size = Scale(new Size(96, 26));
            _cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _cancelButton.DialogResult = DialogResult.Cancel;

            Panel buttonPanel = new Panel();
            buttonPanel.Dock = DockStyle.Bottom;
            buttonPanel.Height = Scale(40);
            buttonPanel.Controls.Add(_editCheckBox);
            buttonPanel.Controls.Add(_infoLabel);
            buttonPanel.Controls.Add(_pasteButton);
            buttonPanel.Controls.Add(_cancelButton);
            buttonPanel.Layout += (s, e) => {
                int right = buttonPanel.ClientSize.Width - Scale(8);
                int buttonTop = (buttonPanel.ClientSize.Height - _cancelButton.Height) / 2;
                _cancelButton.Location = new Point(right - _cancelButton.Width, buttonTop);
                _pasteButton.Location = new Point(_cancelButton.Left - Scale(8) - _pasteButton.Width, buttonTop);
                _editCheckBox.Location = new Point(Scale(8), (buttonPanel.ClientSize.Height - _editCheckBox.Height) / 2);
                _infoLabel.Location = new Point(_editCheckBox.Right + Scale(12), (buttonPanel.ClientSize.Height - _infoLabel.Height) / 2);
                _infoLabel.Width = Math.Max(_pasteButton.Left - Scale(8) - _infoLabel.Left, 0);
            };

            // the order of adding is important for docking
            this.Controls.Add(textPanel);
            this.Controls.Add(buttonPanel);
            this.Controls.Add(_warningLabel);
            this.Controls.Add(_messageLabel);

            // Enter pastes the text, except while editing. (Ctrl+Enter always pastes the text.)
            this.AcceptButton = _pasteButton;
            this.CancelButton = _cancelButton;

            this.ResumeLayout(false);
            this.PerformLayout();

            UpdateInfo();
        }

        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            // show the top of the text without selection
            _textBox.Select(0, 0);
            _textBox.ScrollToCaret();
            // the paste button has the focus so that Enter pastes the text. (like Tera Term)
            _pasteButton.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == (Keys.Control | Keys.Enter)) {
                this.DialogResult = DialogResult.OK;
                this.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void UpdateInfo() {
            string text = _textBox.Text;
            int lines = (text.Length == 0) ? 0 : NEWLINE.Matches(text).Count + (text.EndsWith("\n") ? 0 : 1);
            int chars = NEWLINE.Replace(text, "").Length;
            string pasteKey = (_editCheckBox != null && _editCheckBox.Checked) ? "Ctrl+Enter" : "Enter";
            _infoLabel.Text = String.Format(TEnv.Strings.GetString("Form.PastePreviewDialog.Info"), lines, chars, pasteKey);
            _pasteButton.Enabled = text.Length > 0;
            UpdateWarning(text);
        }

        private void UpdateWarning(string text) {
            IList<string> unencodableChars = (_findUnencodableChars != null) ? _findUnencodableChars(text) : null;
            if (unencodableChars == null || unencodableChars.Count == 0) {
                _warningLabel.Visible = false;
                return;
            }

            string charList = String.Join("  ", unencodableChars.Take(MAX_UNENCODABLE_CHARS_TO_SHOW).Select(DescribeChar));
            if (unencodableChars.Count > MAX_UNENCODABLE_CHARS_TO_SHOW) {
                charList += "  ...";
            }
            _warningLabel.Text = String.Format(TEnv.Strings.GetString("Form.PastePreviewDialog.UnencodableChars"), charList);
            _warningLabel.Visible = true;
        }

        // shows a character with its code point. e.g. "〜(U+301C)"
        private static string DescribeChar(string ch) {
            // Note: a lone surrogate cannot be converted by Char.ConvertToUtf32()
            int codePoint = (ch.Length == 2) ? Char.ConvertToUtf32(ch[0], ch[1]) : (int)ch[0];
            string code = "U+" + codePoint.ToString("X4");
            // invisible characters (e.g. NO-BREAK SPACE) are shown only by the code point
            if (ch.Length == 1 && (Char.IsWhiteSpace(ch[0]) || Char.IsControl(ch[0]) || Char.IsSurrogate(ch[0]) || Char.GetUnicodeCategory(ch[0]) == System.Globalization.UnicodeCategory.Format)) {
                return code;
            }
            return ch + "(" + code + ")";
        }

        /// <summary>
        /// TextBox that draws a faint "[EOF]" mark at the end of the text.
        /// </summary>
        /// <remarks>
        /// The mark is only drawn, and is not a part of the text.
        /// </remarks>
        private class EofMarkTextBox : TextBox {

            private const string EOF_MARK = "[EOF]";

            private const int WM_PAINT = 0x000f;
            private const int WM_HSCROLL = 0x0114;
            private const int WM_VSCROLL = 0x0115;
            private const int WM_MOUSEWHEEL = 0x020a;
            private const int WM_MOUSEHWHEEL = 0x020e;
            private const int WM_KEYDOWN = 0x0100;

            private static readonly TextFormatFlags DRAW_FLAGS = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            protected override void OnTextChanged(EventArgs e) {
                base.OnTextChanged(e);
                Invalidate();
            }

            protected override void WndProc(ref Message m) {
                base.WndProc(ref m);

                switch (m.Msg) {
                    case WM_PAINT:
                        DrawEofMark();
                        break;
                    case WM_HSCROLL:
                    case WM_VSCROLL:
                    case WM_MOUSEWHEEL:
                    case WM_MOUSEHWHEEL:
                    case WM_KEYDOWN:    // the view may be scrolled by moving the caret
                        // scrolling copies the old mark. redraw all.
                        Invalidate();
                        break;
                }
            }

            private void DrawEofMark() {
                Point pos;
                if (!TryGetEndPosition(out pos)) {
                    return;
                }
                if (pos.X >= ClientSize.Width || pos.Y >= ClientSize.Height || pos.Y + Font.Height <= 0) {
                    return;
                }
                using (Graphics g = CreateGraphics()) {
                    TextRenderer.DrawText(g, EOF_MARK, Font, pos, SystemColors.GrayText, DRAW_FLAGS);
                }
            }

            /// <summary>
            /// Gets the position just after the last character.
            /// </summary>
            private bool TryGetEndPosition(out Point pos) {
                string text = Text;
                int len = text.Length;
                if (len == 0) {
                    pos = new Point(1, 1);
                    return true;
                }

                // Note: GetPositionFromCharIndex() doesn't return the position of the end of the text.
                char last = text[len - 1];
                if (last == '\n' || last == '\r') {
                    // the mark is drawn at the beginning of the next line
                    Point lastPos = GetPositionFromCharIndex(len - 1);
                    Point firstPos = GetPositionFromCharIndex(GetFirstCharIndexFromLine(GetLineFromCharIndex(len - 1)));
                    pos = new Point(firstPos.X, lastPos.Y + Font.Height);
                    return true;
                }

                int lastIndex = len - 1;
                if (Char.IsLowSurrogate(last) && len >= 2 && Char.IsHighSurrogate(text[len - 2])) {
                    lastIndex = len - 2;
                }
                Point charPos = GetPositionFromCharIndex(lastIndex);
                using (Graphics g = CreateGraphics()) {
                    Size size = TextRenderer.MeasureText(g, text.Substring(lastIndex), Font, Size.Empty, DRAW_FLAGS);
                    // a small gap between the text and the mark
                    pos = new Point(charPos.X + size.Width + 2, charPos.Y);
                }
                return true;
            }
        }
    }
}
