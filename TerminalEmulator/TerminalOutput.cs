// Copyright 2004-2025 The Poderosa Project.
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
using System.Resources;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

using Poderosa.Protocols;
using Poderosa.Forms;

namespace Poderosa.Terminal {
    //もとTerminalControlとAbstractTerminalにごちゃごちゃしていた送信機能を抜き出し
    /// <summary>
    /// <ja>
    /// ターミナルへと送信する機能を提供します。
    /// </ja>
    /// <en>
    /// Offer the function to transmit to the terminal.
    /// </en>
    /// </summary>
    public class TerminalTransmission {
        private readonly AbstractTerminal _host;
        private readonly ITerminalSettings _settings;
        private ITerminalConnection _connection;
        private readonly ByteDataFragment _dataForLocalEcho;
        private readonly object _transmitSync = new object();

        private readonly CacheByEncodingType<EncodingProfile.Encoder> _encoderCache =
            new CacheByEncodingType<EncodingProfile.Encoder>((encodingProfile) => encodingProfile.CreateEncoder());

        /// <summary>
        /// 
        /// </summary>
        /// <param name="host"></param>
        /// <param name="settings"></param>
        /// <param name="connection"></param>
        /// <exclude/>
        public TerminalTransmission(AbstractTerminal host, ITerminalSettings settings, ITerminalConnection connection) {
            _host = host;
            _settings = settings;
            _connection = connection;
            _dataForLocalEcho = new ByteDataFragment();
        }

        /// <summary>
        /// <ja>
        /// ターミナルのコネクションを示します。
        /// </ja>
        /// <en>
        /// Show the connection of terminal.
        /// </en>
        /// </summary>
        public ITerminalConnection Connection {
            get {
                return _connection;
            }
        }

        //改行は入っていない前提で
        /// <summary>
        /// <ja>
        /// Char型の配列を送信します。
        /// </ja>
        /// <en>
        /// Send a array of Char type.
        /// </en>
        /// </summary>
        /// <param name="chars"><ja>送信する文字配列</ja><en>String array to send</en></param>
        /// <remarks>
        /// <ja>
        /// 文字は現在のエンコード設定によりエンコードされてから送信されます。
        /// </ja>
        /// <en>
        /// After it is encoded by a present encode setting, the character is transmitted. 
        /// </en>
        /// </remarks>
        public void SendString(char[] chars) {
            byte[] data;
            if (_encoderCache.Get(_settings.Encoding).GetBytes(chars, out data)) {
                Transmit(data);
            }
        }
        /// <summary>
        /// <ja>
        /// 改行を送信します。
        /// </ja>
        /// <en>
        /// Transmit line feed.
        /// </en>
        /// </summary>
        /// <remarks>
        /// <ja>
        /// 実際に送るデータは改行設定により、「CR」「LF」「CR+LF」のいずれかになります。
        /// </ja>
        /// <en>
        /// The data actually sent becomes either of "CR" "LF" "CR+LF" by the changing line setting. 
        /// </en>
        /// </remarks>
        public void SendLineBreak() {
            byte[] t = TerminalUtil.NewLineBytes(_settings.TransmitNL);
            Transmit(t);
        }
        /// <summary>
        /// <ja>
        /// ターミナルのサイズを変更します。
        /// </ja>
        /// <en>
        /// Change terminal size.
        /// </en>
        /// </summary>
        /// <param name="width"><ja>ターミナルの幅</ja><en>Width of terminal.</en></param>
        /// <param name="height"><ja>ターミナルの高さ</ja><en>Height of terminal</en></param>
        public void Resize(int width, int height) {
            ITerminalOutput output = _connection.TerminalOutput;
            if (output == null) //keyboard-interactive認証中など、サイズ変更できない局面もある
                return;

            // Note:
            //  We don't lock _transmitSync here, because TransmitInternal() may wait for the UI thread
            //  (showing a message box) while holding the lock, and this method is called on the UI thread.
            try {
                output.Resize(width, height);
            }
            catch (Exception ex) {
                // The connection may be closed at the same time.
                // Failure of the resize notification is not fatal, so we don't close the connection here.
                // If the connection is broken, it will be detected by the reception or the next transmission.
                if (!_connection.IsClosed) {
                    RuntimeUtil.SilentReportException(ex);
                }
            }
        }

        /// <summary>
        /// <ja>
        /// バイト配列を送信します。
        /// </ja>
        /// <en>
        /// Send array of byte.
        /// </en>
        /// </summary>
        /// <param name="data"><ja>送信するデータが格納されたバイト配列</ja><en>Byte array that contains data to send.</en></param>
        public void Transmit(byte[] data) {
            TransmitInternal(data, 0, data.Length, true);
        }

        /// <summary>
        /// Sends bytes. Data may be repeated as local echo.
        /// </summary>
        /// <param name="data">Byte array that contains data to send.</param>
        /// <param name="offset">Offset in data</param>
        /// <param name="length">Length of bytes to transmit</param>
        internal void Transmit(byte[] data, int offset, int length) {
            TransmitInternal(data, offset, length, true);
        }

        /// <summary>
        /// Sends bytes without local echo.
        /// </summary>
        /// <param name="data">Byte array that contains data to send.</param>
        /// <param name="offset">Offset in data</param>
        /// <param name="length">Length of bytes to transmit</param>
        internal void TransmitDirect(byte[] data, int offset, int length) {
            TransmitInternal(data, offset, length, false);
        }

        /// <summary>
        /// Sends bytes.
        /// </summary>
        /// <param name="data">Byte array that contains data to send.</param>
        /// <param name="offset">Offset in data</param>
        /// <param name="length">Length of bytes to transmit</param>
        /// <param name="localEcho">Whether bytes can be repeated as local echo</param>
        private void TransmitInternal(byte[] data, int offset, int length, bool localEcho) {
            // Note:
            //  This method may be called from multiple threads.
            //  One is UI thread which is processing key events, and another is communication thread
            //  which is going to send back something.
            //
            //  Some IPoderosaSocket implementations have thread-safe Transmit() method, but not all.
            //  So we transmit data exclusively.
            lock (_transmitSync) {
                try {
                    if (localEcho && _settings.LocalEcho) {
                        _dataForLocalEcho.Set(data, 0, data.Length);
                        _host.OnReception(_dataForLocalEcho);
                    }
                    _connection.Socket.Transmit(data, offset, length);
                }
                catch (Exception) {
                    try {
                        _connection.Close();
                    }
                    catch (Exception ex) {
                        RuntimeUtil.ReportException(ex);
                    }

                    _host.TerminalHost.OwnerWindow.Warning(GEnv.Strings.GetString("Message.TerminalControl.FailedToSend"));
                }
            }
        }

        /// <summary>
        /// Removes control characters from the pasted text, except TAB.
        /// </summary>
        /// <remarks>
        /// Pasted text may contain "ESC [ 2 0 1 ~" that terminates the bracketed paste mode,
        /// and the following text would be executed by the shell. (paste injection)
        /// C0 controls (except TAB) and C1 controls are removed as xterm does by default.
        /// CR and LF are not contained in <paramref name="line"/>.
        /// </remarks>
        internal static string RemovePasteControlChars(string line) {
            int i = 0;
            while (i < line.Length && !IsPasteControlChar(line[i])) {
                i++;
            }
            if (i == line.Length) {
                return line;    // most cases
            }

            StringBuilder sb = new StringBuilder(line.Length);
            sb.Append(line, 0, i);
            for (; i < line.Length; i++) {
                char ch = line[i];
                if (!IsPasteControlChar(ch)) {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        private static bool IsPasteControlChar(char ch) {
            return (ch < 0x20 && ch != '\t') || (ch >= 0x80 && ch <= 0x9f);
        }

        /// <summary>
        /// Finds characters that cannot be converted to the current encoding.
        /// </summary>
        /// <remarks>
        /// Such characters are replaced with a substitute character (e.g. "?") when they are sent.
        /// </remarks>
        /// <param name="text">text to check</param>
        /// <returns>list of the characters (a surrogate pair is returned as one string). empty list if there is no such character.</returns>
        public IList<string> FindUnencodableChars(string text) {
            List<string> result = new List<string>();
            if (String.IsNullOrEmpty(text)) {
                return result;
            }

            Encoding baseEncoding = EncodingProfile.Create(_settings.Encoding).Encoding;
            Encoding encoding = Encoding.GetEncoding(baseEncoding.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ReplacementFallback);

            HashSet<string> checkedChars = new HashSet<string>();
            for (int i = 0; i < text.Length; i++) {
                string ch;
                if (Char.IsHighSurrogate(text[i]) && i + 1 < text.Length && Char.IsLowSurrogate(text[i + 1])) {
                    ch = text.Substring(i, 2);
                    i++;
                }
                else {
                    ch = text.Substring(i, 1);
                }

                if (ch[0] < 0x80 || !checkedChars.Add(ch)) {
                    continue;   // ASCII, or already checked
                }

                try {
                    encoding.GetBytes(ch);
                }
                catch (EncoderFallbackException) {
                    result.Add(ch);
                }
            }
            return result;
        }

        //主にPaste用複数行送信。終了後クローズ
        /// <summary>
        /// <ja>
        /// TextStreamから読み取ったデータを送信します。
        /// </ja>
        /// <en>
        /// Transmit the data read from TextStream.
        /// </en>
        /// </summary>
        /// <param name="reader"><ja>読み取るTextStream</ja><en>Read TextStream</en></param>
        /// <param name="send_linebreak_last"><ja>最後に改行を付けるかどうかを指定するフラグ。trueのとき、最後に改行が付与されます。</ja><en>Flag that specifies whether to put changing line at the end. Line feed is given at the end at true. </en></param>
        /// <param name="paste"><ja>貼り付け動作を示すフラグ。</ja><en>Flag that indicates the "paste" action.</en></param>
        /// <remarks>
        /// <para>
        /// <ja>データは現在のエンコード設定により、エンコードされてから送信されます。</ja><en>After it is encoded by a present encode setting, data is transmitted. </en>
        /// </para>
        /// <para>
        /// <ja><paramref name="reader"/>はデータの送信後に閉じられます（Closeメソッドが呼び出されます）。</ja><en>After data is transmitted, <paramref name="reader"/> is closed (The Close method is called). </en>
        /// </para>
        /// </remarks>
        public void SendTextStream(TextReader reader, bool send_linebreak_last, bool paste) {
            if (paste) {
                byte[] leadingBytes = _host.GetPasteLeadingBytes();
                if (leadingBytes != null && leadingBytes.Length > 0) {
                    Transmit(leadingBytes);
                }
            }

            string line = reader.ReadLine();
            while (line != null) {
                if (paste) {
                    line = RemovePasteControlChars(line);
                }
                SendString(line.ToCharArray());

                //つづきの行があるならば、改行は必ず送る。最終行であるならば、それが改行文字で終わっている場合のみ改行を送る。
                //送る改行はクリップボードの内容に関わらずターミナルの設定に基づくことに注意
                bool last = reader.Peek() == -1;
                bool linebreak = last ? send_linebreak_last : true;
                if (linebreak)
                    SendLineBreak();

                line = reader.ReadLine();
            }
            reader.Close();

            if (paste) {
                byte[] trailingBytes = _host.GetPasteTrailingBytes();
                if (trailingBytes != null && trailingBytes.Length > 0) {
                    Transmit(trailingBytes);
                }
            }
        }

        //復活
        /// <exclude/>
        public void Revive(ITerminalConnection connection, int terminal_width, int terminal_height) {
            _connection = connection;
            Resize(terminal_width, terminal_height);
        }

    }

}
