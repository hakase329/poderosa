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

using NUnit.Framework;

namespace Poderosa.Document {

    [TestFixture]
    class GraphemeClusterTest {

        private const string TECHNOLOGIST = "\U0001F9D1\u200D\U0001F4BB";   // person + ZWJ + laptop
        private const string RED_HEART = "\u2764\uFE0F";

        private static UnicodeChar Wide(uint codePoint) {
            return new UnicodeChar(codePoint, UnicodeCharFlags.WideWidth);
        }

        private static UnicodeChar Narrow(uint codePoint) {
            return new UnicodeChar(codePoint, UnicodeCharFlags.None);
        }

        private static GLineManipulator CreateManipulator(int length) {
            GLineManipulator manipulator = new GLineManipulator(new GLineZOrder.Manager());
            manipulator.Reset(length);
            return manipulator;
        }

        private static string GetText(GLineManipulator manipulator) {
            return manipulator.Export().ToNormalString();
        }

        [Test]
        public void TestTableReturnsTheSameId() {
            int id1 = GraphemeClusterTable.Register(TECHNOLOGIST);
            int id2 = GraphemeClusterTable.Register(TECHNOLOGIST);
            int id3 = GraphemeClusterTable.Register(RED_HEART);
            Assert.That(id1, Is.GreaterThan(0));
            Assert.AreEqual(id1, id2);
            Assert.AreNotEqual(id1, id3);
            Assert.AreEqual(TECHNOLOGIST, GraphemeClusterTable.Get(id1));
            Assert.AreEqual(RED_HEART, GraphemeClusterTable.Get(id3));
        }

        [Test]
        public void TestTableInvalidValues() {
            Assert.AreEqual(0, GraphemeClusterTable.Register(""));
            Assert.AreEqual(0, GraphemeClusterTable.Register(null));
            Assert.IsNull(GraphemeClusterTable.Get(0));
            Assert.IsNull(GraphemeClusterTable.Get(-1));
            Assert.IsNull(GraphemeClusterTable.Get(GraphemeClusterTable.MAX_ID));
        }

        [Test]
        public void TestWideCluster() {
            GLineManipulator m = CreateManipulator(10);
            int next = m.PutChar(0, Wide(0x1F9D1u), TextDecoration.Default);
            Assert.AreEqual(2, next);
            Assert.IsTrue(m.SetCluster(0, TECHNOLOGIST, false));
            m.PutChar(next, Narrow('a'), TextDecoration.Default);

            // the whole sequence is copied
            Assert.AreEqual(TECHNOLOGIST + "a", GetText(m));

            // only the first character is displayed in the left half
            UnicodeChar ch;
            bool isRightHalf;
            Assert.IsTrue(m.GetChar(0, out ch, out isRightHalf));
            Assert.AreEqual(0x1F9D1u, ch.CodePoint);
            Assert.IsTrue(ch.IsWideWidth);
            Assert.IsFalse(isRightHalf);
            Assert.IsTrue(m.GetChar(1, out ch, out isRightHalf));
            Assert.IsTrue(isRightHalf);
            Assert.IsTrue(m.GetChar(2, out ch, out isRightHalf));
            Assert.AreEqual((uint)'a', ch.CodePoint);
        }

        [Test]
        public void TestWidenNarrowCharacter() {
            GLineManipulator m = CreateManipulator(10);
            m.PutChar(0, Narrow(0x2764u), TextDecoration.Default);
            m.PutChar(1, Narrow('x'), TextDecoration.Default);   // overwritten by the right half
            m.PutChar(2, Narrow('b'), TextDecoration.Default);
            Assert.IsTrue(m.SetCluster(0, RED_HEART, true));

            Assert.AreEqual(RED_HEART + "b", GetText(m));

            UnicodeChar ch;
            bool isRightHalf;
            m.GetChar(0, out ch, out isRightHalf);
            Assert.IsTrue(ch.IsWideWidth);
            m.GetChar(1, out ch, out isRightHalf);
            Assert.IsTrue(isRightHalf);
        }

        [Test]
        public void TestNarrowCharacterIsNotWidened() {
            GLineManipulator m = CreateManipulator(10);
            m.PutChar(0, Narrow(0x2764u), TextDecoration.Default);
            Assert.IsFalse(m.SetCluster(0, RED_HEART, false));
            Assert.AreEqual("\u2764", GetText(m));
        }

        [Test]
        public void TestWidenBreaksTheNextWideCharacter() {
            GLineManipulator m = CreateManipulator(10);
            m.PutChar(0, Narrow(0x2764u), TextDecoration.Default);
            m.PutChar(1, Wide(0x3042u), TextDecoration.Default);  // HIRAGANA LETTER A (column 1-2)
            m.PutChar(3, Narrow('c'), TextDecoration.Default);
            Assert.IsTrue(m.SetCluster(0, RED_HEART, true));
            // the orphan right half of U+3042 is cleared
            Assert.AreEqual(RED_HEART + " c", GetText(m));
        }

        [Test]
        public void TestOverwriteCluster() {
            GLineManipulator m = CreateManipulator(10);
            m.PutChar(0, Wide(0x1F9D1u), TextDecoration.Default);
            m.SetCluster(0, TECHNOLOGIST, false);
            m.PutChar(0, Narrow('a'), TextDecoration.Default);
            m.PutChar(2, Narrow('b'), TextDecoration.Default);
            // the orphan right half is cleared, and the sequence is not copied
            Assert.AreEqual("a b", GetText(m));
        }

        [Test]
        public void TestSetClusterAtRightHalf() {
            GLineManipulator m = CreateManipulator(10);
            m.PutChar(0, Wide(0x1F9D1u), TextDecoration.Default);
            Assert.IsFalse(m.SetCluster(1, TECHNOLOGIST, true));
            Assert.AreEqual("\U0001F9D1", GetText(m));
        }
    }
}
