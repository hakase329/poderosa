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
using System.Windows.Forms;

using NUnit.Framework;

namespace Poderosa.Terminal {

    [TestFixture]
    class ModifiedEditKeyTest {

        [TestCase(Keys.Home, "1;5H")]
        [TestCase(Keys.End, "1;5F")]
        [TestCase(Keys.Insert, "2;5~")]
        [TestCase(Keys.Delete, "3;5~")]
        [TestCase(Keys.PageUp, "5;5~")]
        [TestCase(Keys.PageDown, "6;5~")]
        public void Control(Keys key, string expected) {
            Assert.AreEqual(expected, XTerm.GetModifiedEditKeyParams(Keys.Control, key));
        }

        [TestCase(Keys.Shift, "1;2F")]
        [TestCase(Keys.Alt, "1;3F")]
        [TestCase(Keys.Shift | Keys.Alt, "1;4F")]
        [TestCase(Keys.Control, "1;5F")]
        [TestCase(Keys.Control | Keys.Shift, "1;6F")]
        [TestCase(Keys.Control | Keys.Alt, "1;7F")]
        [TestCase(Keys.Control | Keys.Shift | Keys.Alt, "1;8F")]
        public void Modifiers(Keys modifier, string expected) {
            Assert.AreEqual(expected, XTerm.GetModifiedEditKeyParams(modifier, Keys.End));
        }

        [TestCase(Keys.Home)]
        [TestCase(Keys.End)]
        [TestCase(Keys.Insert)]
        [TestCase(Keys.Delete)]
        [TestCase(Keys.PageUp)]
        [TestCase(Keys.PageDown)]
        public void NoModifier(Keys key) {
            // the sequence for the unmodified key is used
            Assert.IsNull(XTerm.GetModifiedEditKeyParams(Keys.None, key));
        }

        [TestCase(Keys.Up)]
        [TestCase(Keys.F1)]
        [TestCase(Keys.A)]
        public void NotEditKey(Keys key) {
            Assert.IsNull(XTerm.GetModifiedEditKeyParams(Keys.Control, key));
        }
    }
}
#endif
