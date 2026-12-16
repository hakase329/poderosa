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

namespace Poderosa.Document {

    /// <summary>
    /// Shapes of the block elements (U+2580 - U+259F).
    /// </summary>
    /// <remarks>
    /// <para>The glyphs of the block elements in most fonts don't fill the whole cell,
    /// so gaps appear between the lines of a block-character art.
    /// The block elements are drawn as rectangles that fill the cell, like other terminals do.</para>
    /// </remarks>
    internal static class BlockElements {

        public const uint FIRST = 0x2580u;
        public const uint LAST = 0x259Fu;

        // quadrants
        private const int UL = 1;   // upper left
        private const int UR = 2;   // upper right
        private const int LL = 4;   // lower left
        private const int LR = 8;   // lower right

        /// <summary>
        /// Whether the character is a block element.
        /// </summary>
        public static bool IsBlockElement(uint codePoint) {
            return codePoint >= FIRST && codePoint <= LAST;
        }

        /// <summary>
        /// Gets the rectangles to fill.
        /// </summary>
        /// <param name="codePoint">code point of the block element</param>
        /// <param name="cell">area of the character cell</param>
        /// <param name="rects">rectangles to fill with the shade color. (1 to 3 rectangles)</param>
        /// <param name="shade">opacity of the foreground color (0.25, 0.5, 0.75 or 1.0)</param>
        /// <returns>false if the character is not a block element</returns>
        public static bool GetRectangles(uint codePoint, Rectangle cell, out Rectangle[] rects, out float shade) {
            shade = 1.0f;
            if (!IsBlockElement(codePoint) || cell.Width <= 0 || cell.Height <= 0) {
                rects = null;
                return false;
            }

            switch (codePoint) {
                case 0x2580u: // UPPER HALF BLOCK
                    rects = new[] { Upper(cell, 4) };
                    return true;
                case 0x2581u: // LOWER ONE EIGHTH BLOCK
                case 0x2582u: // LOWER ONE QUARTER BLOCK
                case 0x2583u: // LOWER THREE EIGHTHS BLOCK
                case 0x2584u: // LOWER HALF BLOCK
                case 0x2585u: // LOWER FIVE EIGHTHS BLOCK
                case 0x2586u: // LOWER THREE QUARTERS BLOCK
                case 0x2587u: // LOWER SEVEN EIGHTHS BLOCK
                    rects = new[] { Lower(cell, (int)(codePoint - 0x2580u)) };
                    return true;
                case 0x2588u: // FULL BLOCK
                    rects = new[] { cell };
                    return true;
                case 0x2589u: // LEFT SEVEN EIGHTHS BLOCK
                case 0x258Au: // LEFT THREE QUARTERS BLOCK
                case 0x258Bu: // LEFT FIVE EIGHTHS BLOCK
                case 0x258Cu: // LEFT HALF BLOCK
                case 0x258Du: // LEFT THREE EIGHTHS BLOCK
                case 0x258Eu: // LEFT ONE QUARTER BLOCK
                case 0x258Fu: // LEFT ONE EIGHTH BLOCK
                    rects = new[] { Left(cell, (int)(0x2590u - codePoint)) };
                    return true;
                case 0x2590u: // RIGHT HALF BLOCK
                    rects = new[] { Right(cell, 4) };
                    return true;
                case 0x2591u: // LIGHT SHADE
                    rects = new[] { cell };
                    shade = 0.25f;
                    return true;
                case 0x2592u: // MEDIUM SHADE
                    rects = new[] { cell };
                    shade = 0.5f;
                    return true;
                case 0x2593u: // DARK SHADE
                    rects = new[] { cell };
                    shade = 0.75f;
                    return true;
                case 0x2594u: // UPPER ONE EIGHTH BLOCK
                    rects = new[] { Upper(cell, 1) };
                    return true;
                case 0x2595u: // RIGHT ONE EIGHTH BLOCK
                    rects = new[] { Right(cell, 1) };
                    return true;
                case 0x2596u: // QUADRANT LOWER LEFT
                    rects = Quadrants(cell, LL);
                    return true;
                case 0x2597u: // QUADRANT LOWER RIGHT
                    rects = Quadrants(cell, LR);
                    return true;
                case 0x2598u: // QUADRANT UPPER LEFT
                    rects = Quadrants(cell, UL);
                    return true;
                case 0x2599u: // QUADRANT UPPER LEFT AND LOWER LEFT AND LOWER RIGHT
                    rects = Quadrants(cell, UL | LL | LR);
                    return true;
                case 0x259Au: // QUADRANT UPPER LEFT AND LOWER RIGHT
                    rects = Quadrants(cell, UL | LR);
                    return true;
                case 0x259Bu: // QUADRANT UPPER LEFT AND UPPER RIGHT AND LOWER LEFT
                    rects = Quadrants(cell, UL | UR | LL);
                    return true;
                case 0x259Cu: // QUADRANT UPPER LEFT AND UPPER RIGHT AND LOWER RIGHT
                    rects = Quadrants(cell, UL | UR | LR);
                    return true;
                case 0x259Du: // QUADRANT UPPER RIGHT
                    rects = Quadrants(cell, UR);
                    return true;
                case 0x259Eu: // QUADRANT UPPER RIGHT AND LOWER LEFT
                    rects = Quadrants(cell, UR | LL);
                    return true;
                case 0x259Fu: // QUADRANT UPPER RIGHT AND LOWER LEFT AND LOWER RIGHT
                    rects = Quadrants(cell, UR | LL | LR);
                    return true;
                default:
                    rects = null;
                    return false;
            }
        }

        // position of n/8 from the start. the same value is used for the adjacent shapes so that they meet without gaps.
        private static int Eighth(int start, int length, int n) {
            return start + (length * n + 4) / 8;
        }

        private static Rectangle Upper(Rectangle cell, int eighths) {
            int bottom = Eighth(cell.Top, cell.Height, eighths);
            return Rectangle.FromLTRB(cell.Left, cell.Top, cell.Right, Math.Max(bottom, cell.Top + 1));
        }

        private static Rectangle Lower(Rectangle cell, int eighths) {
            int top = Eighth(cell.Top, cell.Height, 8 - eighths);
            return Rectangle.FromLTRB(cell.Left, Math.Min(top, cell.Bottom - 1), cell.Right, cell.Bottom);
        }

        private static Rectangle Left(Rectangle cell, int eighths) {
            int right = Eighth(cell.Left, cell.Width, eighths);
            return Rectangle.FromLTRB(cell.Left, cell.Top, Math.Max(right, cell.Left + 1), cell.Bottom);
        }

        private static Rectangle Right(Rectangle cell, int eighths) {
            int left = Eighth(cell.Left, cell.Width, 8 - eighths);
            return Rectangle.FromLTRB(Math.Min(left, cell.Right - 1), cell.Top, cell.Right, cell.Bottom);
        }

        private static Rectangle[] Quadrants(Rectangle cell, int quadrants) {
            int midX = Eighth(cell.Left, cell.Width, 4);
            int midY = Eighth(cell.Top, cell.Height, 4);
            Rectangle[] buf = new Rectangle[4];
            int count = 0;
            if ((quadrants & UL) != 0) {
                buf[count++] = Rectangle.FromLTRB(cell.Left, cell.Top, midX, midY);
            }
            if ((quadrants & UR) != 0) {
                buf[count++] = Rectangle.FromLTRB(midX, cell.Top, cell.Right, midY);
            }
            if ((quadrants & LL) != 0) {
                buf[count++] = Rectangle.FromLTRB(cell.Left, midY, midX, cell.Bottom);
            }
            if ((quadrants & LR) != 0) {
                buf[count++] = Rectangle.FromLTRB(midX, midY, cell.Right, cell.Bottom);
            }
            Rectangle[] rects = new Rectangle[count];
            Array.Copy(buf, rects, count);
            return rects;
        }

        /// <summary>
        /// Blends the foreground color with the background color.
        /// </summary>
        public static Color Blend(Color fore, Color back, float shade) {
            if (shade >= 1.0f) {
                return fore;
            }
            return Color.FromArgb(
                (int)Math.Round(back.R + (fore.R - back.R) * shade),
                (int)Math.Round(back.G + (fore.G - back.G) * shade),
                (int)Math.Round(back.B + (fore.B - back.B) * shade));
        }
    }
}
