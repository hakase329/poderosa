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
#if UNITTEST
using System.Text;

using NUnit.Framework;

using Poderosa.ConnectionParam;

namespace Poderosa.Terminal {

    [TestFixture]
    public class ShiftJISDecoderTest {

        // decodes bytes in the same way as CharDecoder
        private static string Decode(params byte[] bytes) {
            EncodingProfile.Decoder decoder = EncodingProfile.Create(EncodingType.SHIFT_JIS).CreateDecoder();
            StringBuilder sb = new StringBuilder();
            char[] buff = new char[2];
            foreach (byte b in bytes) {
                if (b >= 0x20 && decoder.IsInterestingByte(b)) {
                    int len = decoder.PutByte(b, buff);
                    sb.Append(buff, 0, len);
                }
                else {
                    sb.Append((char)b); // processed as a single byte
                }
            }
            return sb.ToString();
        }

        [TestCase(new byte[] { 0x82, 0xA0 }, "あ")]  // HIRAGANA A
        [TestCase(new byte[] { 0xB1 }, "ｱ")]  // HALFWIDTH KATAKANA A
        [TestCase(new byte[] { 0xEA, 0xA4 }, "熙")]  // the last character of JIS X 0208
        [TestCase(new byte[] { 0xED, 0x40 }, "纊")]  // NEC-selected IBM extended character
        [TestCase(new byte[] { 0xFA, 0x40 }, "ⅰ")]  // IBM extended character : SMALL ROMAN NUMERAL ONE
        [TestCase(new byte[] { 0xFA, 0xB1 }, "﨑")]  // IBM extended character : "Saki" (tatsu-saki)
        [TestCase(new byte[] { 0xFB, 0xFC }, "髙")]  // IBM extended character : "Taka" (hashigo-daka)
        [TestCase(new byte[] { 0x41, 0xFB, 0xFC, 0x42 }, "A髙B")]
        public void TestDoubleByteCharacter(byte[] bytes, string expected) {
            Assert.AreEqual(expected, Decode(bytes));
        }

        [Test]
        public void TestUserDefinedCharacterIsProcessedAsSingleBytes() {
            // user-defined characters (0xF0 - 0xF9) are processed byte by byte as before
            Assert.AreEqual("ð@", Decode(0xF0, 0x40));
        }
    }
}
#endif
