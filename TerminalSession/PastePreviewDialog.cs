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
using System.Drawing;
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
        private static Size _lastSize = new Size(640, 420);

        private readonly Label _messageLabel;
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
        /// <returns>the text to paste (may be edited by the user), or null if cancelled.</returns>
        public static string Show(IWin32Window owner, string text) {
            using (PastePreviewDialog dlg = new PastePreviewDialog(text)) {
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

        private PastePreviewDialog(string text) {
            StringResource sr = TEnv.Strings;

            this.SuspendLayout();

            this.Text = sr.GetString("Form.PastePreviewDialog.Caption");
            this.StartPosition = FormStartPosition.CenterParent;
            this.ShowInTaskbar = false;
            this.MinimizeBox = false;
            this.MaximizeBox = true;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.AutoScaleMode = AutoScaleMode.Font;
            this.MinimumSize = new Size(360, 240);
            this.Size = _lastSize;
            this.KeyPreview = true;

            _messageLabel = new Label();
            _messageLabel.AutoSize = false;
            _messageLabel.Dock = DockStyle.Top;
            _messageLabel.Height = 28;
            _messageLabel.Padding = new Padding(8, 8, 8, 0);
            _messageLabel.Text = sr.GetString("Form.PastePreviewDialog.Message");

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
            textPanel.Padding = new Padding(8, 4, 8, 4);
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
            _infoLabel.Size = new Size(300, 20);
            _infoLabel.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;

            _pasteButton = new Button();
            _pasteButton.Text = sr.GetString("Form.PastePreviewDialog._pasteButton");
            _pasteButton.Size = new Size(96, 26);
            _pasteButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _pasteButton.DialogResult = DialogResult.OK;

            _cancelButton = new Button();
            _cancelButton.Text = sr.GetString("Common.Cancel");
            _cancelButton.Size = new Size(96, 26);
            _cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _cancelButton.DialogResult = DialogResult.Cancel;

            Panel buttonPanel = new Panel();
            buttonPanel.Dock = DockStyle.Bottom;
            buttonPanel.Height = 40;
            buttonPanel.Controls.Add(_editCheckBox);
            buttonPanel.Controls.Add(_infoLabel);
            buttonPanel.Controls.Add(_pasteButton);
            buttonPanel.Controls.Add(_cancelButton);
            buttonPanel.Layout += (s, e) => {
                int right = buttonPanel.ClientSize.Width - 8;
                _cancelButton.Location = new Point(right - _cancelButton.Width, 6);
                _pasteButton.Location = new Point(_cancelButton.Left - 8 - _pasteButton.Width, 6);
                _editCheckBox.Location = new Point(8, (buttonPanel.ClientSize.Height - _editCheckBox.Height) / 2);
                _infoLabel.Location = new Point(_editCheckBox.Right + 12, _editCheckBox.Top + 3);
                _infoLabel.Width = Math.Max(_pasteButton.Left - 8 - _infoLabel.Left, 0);
            };

            // the order of adding is important for docking
            this.Controls.Add(textPanel);
            this.Controls.Add(buttonPanel);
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
