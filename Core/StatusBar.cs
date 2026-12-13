// Copyright 2004-2017 The Poderosa Project.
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
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;

namespace Poderosa.Forms {
    internal class PoderosaStatusBar : StatusStrip, IPoderosaStatusBar {
        private const int ICON_DISPLAY_MSEC = 800;
        private const int MESSAGE_DISPLAY_MSEC = 10000;

        private Timer _timer;   // clears the icon
        private Timer _messageTimer;    // clears the message

        //TODO この構成はExtPからもってこないと
        private ToolStripStatusLabel _message;
        private ToolStripStatusLabel _bell;
        private int _defaultHeight;

        public PoderosaStatusBar() {
            _message = CreateMessagePane();
            _bell = CreateIconPane();
            _defaultHeight = this.Height;

            this.Dock = DockStyle.Bottom;
            this.Items.Add(_message);
            this.Items.Add(_bell);

            _timer = new Timer();
            _timer.Interval = ICON_DISPLAY_MSEC;
            _timer.Tick += new EventHandler(OnTimer);

            _messageTimer = new Timer();
            _messageTimer.Interval = MESSAGE_DISPLAY_MSEC;
            _messageTimer.Tick += new EventHandler(OnMessageTimer);
        }

        private ToolStripStatusLabel CreateIconPane() {
            ToolStripStatusLabel l = CreateDefaultStipStatusLabel();
            l.DisplayStyle = ToolStripItemDisplayStyle.Image;
            l.Size = new Size(18, 18);
            return l;
        }

        private ToolStripStatusLabel CreateMessagePane() {
            ToolStripStatusLabel l = new ToolStripStatusLabel();
            l.Spring = true;
            l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        //分離された領域を作成
        private static ToolStripStatusLabel CreateDefaultStipStatusLabel() {
            ToolStripStatusLabel l = new ToolStripStatusLabel();
            l.AutoSize = false;
            l.BorderSides = ToolStripStatusLabelBorderSides.All;
            l.BorderStyle = Border3DStyle.SunkenInner;
            return l;
        }

        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if (disposing) {
                _timer.Dispose();
                _messageTimer.Dispose();
            }
        }

        #region IPoderosaStatusBar

        private delegate void SetMainTextDelegate(string msg);
        private delegate void SetStatusIconDelegate(Image icon);

        public void SetMainText(string msg) {
            if (this.InvokeRequired) {
                this.Invoke(new SetMainTextDelegate(SetMainText), msg);
                return;
            }

            _message.Text = msg;
            _messageTimer.Stop();
            _messageTimer.Start();
        }

        public void SetStatusIcon(Image icon) {
            if (this.InvokeRequired) {
                this.Invoke(new SetStatusIconDelegate(SetStatusIcon), icon);
                return;
            }

            _bell.Image = icon;
            _timer.Stop();
            _timer.Start();
        }
        #endregion

        private void OnTimer(object sender, EventArgs args) {
            Debug.Assert(!this.InvokeRequired);
            _timer.Stop();
            _bell.Image = null;
        }

        private void OnMessageTimer(object sender, EventArgs args) {
            Debug.Assert(!this.InvokeRequired);
            _messageTimer.Stop();
            _message.Text = "";
            this.Height = _defaultHeight; //複数行テキストのときなどで高さが拡大してしまうことがある
        }
    }
}
