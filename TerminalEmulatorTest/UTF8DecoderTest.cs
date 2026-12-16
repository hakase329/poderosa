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
    public class UTF8DecoderTest {

        // decodes bytes in the same way as CharDecoder
        private static string Decode(EncodingType encodingType, string text) {
            EncodingProfile.Decoder decoder = EncodingProfile.Create(encodingType).CreateDecoder();
            StringBuilder sb = new StringBuilder();
            char[] buff = new char[2];
            foreach (byte b in Encoding.UTF8.GetBytes(text)) {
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

        [TestCase(EncodingType.UTF8)]
        [TestCase(EncodingType.UTF8_Latin)]
        public void TestEmojiPresentationSelectorIsPassed(EncodingType encodingType) {
            // U+FE0F is used for treating the emoji as a wide-width character
            Assert.AreEqual("\u2764\uFE0F|", Decode(encodingType, "\u2764\uFE0F|"));
        }

        [TestCase(EncodingType.UTF8)]
        [TestCase(EncodingType.UTF8_Latin)]
        public void TestOtherVariationSelectorsAreIgnored(EncodingType encodingType) {
            Assert.AreEqual("\u2764|", Decode(encodingType, "\u2764\uFE0E|"));
            Assert.AreEqual("\u845B|", Decode(encodingType, "\u845B\uDB40\uDD00|"));  // ideographic variation sequence
        }

        [TestCase(EncodingType.UTF8)]
        [TestCase(EncodingType.UTF8_Latin)]
        public void TestZeroWidthJoinerIsPassed(EncodingType encodingType) {
            const string TECHNOLOGIST = "\U0001F9D1\u200D\U0001F4BB";
            Assert.AreEqual(TECHNOLOGIST, Decode(encodingType, TECHNOLOGIST));
        }
    }
}
#endif
