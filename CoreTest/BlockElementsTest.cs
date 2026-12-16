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
using System.Linq;

using NUnit.Framework;

namespace Poderosa.Document {

    [TestFixture]
    class BlockElementsTest {

        // cell of 8 x 17 pixels at (10, 20)
        private static readonly Rectangle Cell = new Rectangle(10, 20, 8, 17);

        private static Rectangle[] GetRects(uint codePoint, out float shade) {
            Rectangle[] rects;
            Assert.IsTrue(BlockElements.GetRectangles(codePoint, Cell, out rects, out shade));
            return rects;
        }

        private static Rectangle[] GetRects(uint codePoint) {
            float shade;
            Rectangle[] rects = GetRects(codePoint, out shade);
            Assert.AreEqual(1.0f, shade);
            return rects;
        }

        [Test]
        public void TestNotBlockElement() {
            Rectangle[] rects;
            float shade;
            Assert.IsFalse(BlockElements.IsBlockElement(0x257Fu));
            Assert.IsFalse(BlockElements.IsBlockElement(0x25A0u));
            Assert.IsFalse(BlockElements.GetRectangles(0x41u, Cell, out rects, out shade));
            Assert.IsNull(rects);
        }

        [Test]
        public void TestAllBlockElementsAreInsideTheCell() {
            for (uint c = BlockElements.FIRST; c <= BlockElements.LAST; c++) {
                Assert.IsTrue(BlockElements.IsBlockElement(c));
                float shade;
                Rectangle[] rects = GetRects(c, out shade);
                Assert.IsTrue(rects.Length >= 1, "U+{0:X4}", c);
                foreach (Rectangle r in rects) {
                    Assert.IsTrue(r.Width > 0 && r.Height > 0, "U+{0:X4} {1}", c, r);
                    Assert.IsTrue(Cell.Contains(r), "U+{0:X4} {1}", c, r);
                }
            }
        }

        [Test]
        public void TestFullBlockFillsTheCell() {
            CollectionAssert.AreEqual(new[] { Cell }, GetRects(0x2588u));
        }

        [Test]
        public void TestHalfBlocks() {
            // upper + lower = whole cell without gaps
            Rectangle upper = GetRects(0x2580u).Single();
            Rectangle lower = GetRects(0x2584u).Single();
            Assert.AreEqual(Cell.Top, upper.Top);
            Assert.AreEqual(upper.Bottom, lower.Top);
            Assert.AreEqual(Cell.Bottom, lower.Bottom);
            Assert.AreEqual(Cell.Width, upper.Width);

            // left + right = whole cell without gaps
            Rectangle left = GetRects(0x258Cu).Single();
            Rectangle right = GetRects(0x2590u).Single();
            Assert.AreEqual(Cell.Left, left.Left);
            Assert.AreEqual(left.Right, right.Left);
            Assert.AreEqual(Cell.Right, right.Right);
            Assert.AreEqual(14, left.Right);
        }

        [Test]
        public void TestEighths() {
            Assert.AreEqual(Rectangle.FromLTRB(10, 35, 18, 37), GetRects(0x2581u).Single());   // lower 1/8
            Assert.AreEqual(Rectangle.FromLTRB(10, 22, 18, 37), GetRects(0x2587u).Single());   // lower 7/8
            Assert.AreEqual(Rectangle.FromLTRB(10, 20, 11, 37), GetRects(0x258Fu).Single());   // left 1/8
            Assert.AreEqual(Rectangle.FromLTRB(10, 20, 17, 37), GetRects(0x2589u).Single());   // left 7/8
            Assert.AreEqual(Rectangle.FromLTRB(10, 20, 18, 22), GetRects(0x2594u).Single());   // upper 1/8
            Assert.AreEqual(Rectangle.FromLTRB(17, 20, 18, 37), GetRects(0x2595u).Single());   // right 1/8
        }

        [Test]
        public void TestQuadrants() {
            Rectangle ul = Rectangle.FromLTRB(10, 20, 14, 29);
            Rectangle ur = Rectangle.FromLTRB(14, 20, 18, 29);
            Rectangle ll = Rectangle.FromLTRB(10, 29, 14, 37);
            Rectangle lr = Rectangle.FromLTRB(14, 29, 18, 37);
            CollectionAssert.AreEquivalent(new[] { ll }, GetRects(0x2596u));
            CollectionAssert.AreEquivalent(new[] { lr }, GetRects(0x2597u));
            CollectionAssert.AreEquivalent(new[] { ul }, GetRects(0x2598u));
            CollectionAssert.AreEquivalent(new[] { ul, ll, lr }, GetRects(0x2599u));
            CollectionAssert.AreEquivalent(new[] { ul, lr }, GetRects(0x259Au));
            CollectionAssert.AreEquivalent(new[] { ul, ur, ll }, GetRects(0x259Bu));
            CollectionAssert.AreEquivalent(new[] { ul, ur, lr }, GetRects(0x259Cu));
            CollectionAssert.AreEquivalent(new[] { ur }, GetRects(0x259Du));
            CollectionAssert.AreEquivalent(new[] { ur, ll }, GetRects(0x259Eu));
            CollectionAssert.AreEquivalent(new[] { ur, ll, lr }, GetRects(0x259Fu));
        }

        [Test]
        public void TestShades() {
            float shade;
            CollectionAssert.AreEqual(new[] { Cell }, GetRects(0x2591u, out shade));
            Assert.AreEqual(0.25f, shade);
            GetRects(0x2592u, out shade);
            Assert.AreEqual(0.5f, shade);
            GetRects(0x2593u, out shade);
            Assert.AreEqual(0.75f, shade);
        }

        [Test]
        public void TestBlend() {
            Color fore = Color.FromArgb(200, 100, 0);
            Color back = Color.FromArgb(0, 100, 200);
            Assert.AreEqual(fore.ToArgb(), BlockElements.Blend(fore, back, 1.0f).ToArgb());
            Assert.AreEqual(Color.FromArgb(100, 100, 100).ToArgb(), BlockElements.Blend(fore, back, 0.5f).ToArgb());
            Assert.AreEqual(Color.FromArgb(50, 100, 150).ToArgb(), BlockElements.Blend(fore, back, 0.25f).ToArgb());
        }

        [Test]
        public void TestWideCell() {
            // wide cell (e.g. ambiguous width in CJK mode)
            Rectangle wide = new Rectangle(0, 0, 16, 16);
            Rectangle[] rects;
            float shade;
            Assert.IsTrue(BlockElements.GetRectangles(0x258Cu, wide, out rects, out shade));
            Assert.AreEqual(Rectangle.FromLTRB(0, 0, 8, 16), rects.Single());
        }
    }
}
