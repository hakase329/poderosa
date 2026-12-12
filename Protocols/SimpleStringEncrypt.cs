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

using Poderosa;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Poderosa.Protocols {

    /// <summary>
    /// Password protection using DPAPI (Data Protection API) of Windows.
    /// </summary>
    /// <remarks>
    /// The protected data can be decrypted only by the same user on the same computer.
    /// </remarks>
    internal static class UserPasswordProtector {

        // additional entropy to distinguish data protected by this class from other applications' data
        private static readonly byte[] ENTROPY = Encoding.UTF8.GetBytes("Poderosa.ShortcutFile.Password");

        /// <summary>
        /// Protect string.
        /// </summary>
        /// <param name="text">Text to protect</param>
        /// <returns>Base64-encoded protected data or null if failed</returns>
        public static string Protect(string text) {
            if (text == null)
                return null;

            try {
                byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(text), ENTROPY, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(data);
            }
            catch (Exception exception) {
                RuntimeUtil.SilentReportException(exception);
                return null;
            }
        }

        /// <summary>
        /// Unprotect string.
        /// </summary>
        /// <param name="s">Base64-encoded protected data</param>
        /// <returns>decrypted text or null if failed (e.g. protected by another user or on another computer)</returns>
        public static string Unprotect(string s) {
            if (String.IsNullOrEmpty(s))
                return null;

            try {
                byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(s), ENTROPY, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(data);
            }
            catch (FormatException exception) { // broken base64 data
                System.Diagnostics.Debug.WriteLine(exception.Message);
                return null;
            }
            catch (CryptographicException exception) { // protected by another user or on another computer
                System.Diagnostics.Debug.WriteLine(exception.Message);
                return null;
            }
        }
    }


    /// <summary>
    /// Simple string encyption with constant key.
    /// </summary>
    /// <remarks>
    /// This is not secure because the key is constant.
    /// This class is used only for reading old shortcut files.
    /// Use <see cref="UserPasswordProtector"/> for saving passwords.
    /// </remarks>
    internal class SimpleStringEncrypt {

        // Method : DES
        //   Mode : CBC
        //     IV : 91 7c 0b f1 7e 3e 7e 33
        //    Key : 15 b1 84 59 15 60 29 32

        private const string CIV = "kXwL8X4+fjM=";
        private const string CKEY = "FbGEWRVgKTI=";

        private SymmetricAlgorithm mCSP = new DESCryptoServiceProvider();

        /// <summary>
        /// Decrypt string.
        /// </summary>
        /// <param name="s">Base64-encoded encrypted data</param>
        /// <returns>decrypted text or null if failed</returns>
        public string DecryptString(string s) {
            if (s == null)
                return null;
            if (s.Length == 0)
                return null;

            using (ICryptoTransform transform = this.mCSP.CreateDecryptor(Convert.FromBase64String(CKEY), Convert.FromBase64String(CIV))) {
                try {
                    byte[] buffer = Convert.FromBase64String(s);
                    using (MemoryStream stream = new MemoryStream()) {
                        using (CryptoStream stream2 = new CryptoStream(stream, transform, CryptoStreamMode.Write)) {
                            stream2.Write(buffer, 0, buffer.Length);
                            stream2.FlushFinalBlock();
                            stream2.Close();
                            return Encoding.UTF8.GetString(stream.ToArray());
                        }
                    }
                }
                catch (Exception exception) {
                    RuntimeUtil.SilentReportException(exception);
                    return null;
                }
            }
        }

        /// <summary>
        /// Encrypt string.
        /// </summary>
        /// <param name="text">Text to encrypt</param>
        /// <returns>Base64-encoded encrypted data or null if failed</returns>
        public string EncryptString(string text) {
            if (text == null)
                return null;

            try {
                using (ICryptoTransform transform = this.mCSP.CreateEncryptor(Convert.FromBase64String(CKEY), Convert.FromBase64String(CIV))) {
                    byte[] bytes = Encoding.UTF8.GetBytes(text);
                    using (MemoryStream stream = new MemoryStream()) {
                        using (CryptoStream stream2 = new CryptoStream(stream, transform, CryptoStreamMode.Write)) {
                            stream2.Write(bytes, 0, bytes.Length);
                            stream2.FlushFinalBlock();
                            stream2.Close();
                            return Convert.ToBase64String(stream.ToArray());
                        }
                    }
                }
            }
            catch (Exception exception) {
                RuntimeUtil.SilentReportException(exception);
                return null;
            }
        }
    }
}
