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

namespace Poderosa.View {

    /// <summary>
    /// Determines whether a font has a glyph for the character, using the "cmap" table of the font.
    /// </summary>
    /// <remarks>
    /// Supports the cmap subtable of format 4 (BMP) and format 12 (full Unicode range).
    /// If the cmap table could not be read, every character is treated as available
    /// so that the rendering falls back to the original behavior.
    /// </remarks>
    internal class FontGlyphCoverage {

        private const uint CMAP_TAG = 0x70616d63; // "cmap" (little-endian representation of the tag)

        private readonly byte[] _data;
        private readonly int _subtableOffset;
        private readonly int _format;    // 4, 12, or 0 (unknown: treated as all characters available)

        private FontGlyphCoverage(byte[] data, int subtableOffset, int format) {
            _data = data;
            _subtableOffset = subtableOffset;
            _format = format;
        }

        /// <summary>
        /// Loads the cmap table of the font that is currently selected in the device context.
        /// </summary>
        /// <param name="hdc">device context</param>
        /// <returns>new instance</returns>
        public static FontGlyphCoverage Load(IntPtr hdc) {
            try {
                uint size = Win32.GetFontData(hdc, CMAP_TAG, 0, null, 0);
                if (size == Win32.GDI_ERROR || size < 4 || size > 16 * 1024 * 1024) {
                    return new FontGlyphCoverage(null, 0, 0);
                }

                byte[] data = new byte[size];
                if (Win32.GetFontData(hdc, CMAP_TAG, 0, data, size) != size) {
                    return new FontGlyphCoverage(null, 0, 0);
                }

                int format4Offset = -1;
                int format12Offset = -1;
                int numTables = ReadUInt16(data, 2);
                for (int i = 0; i < numTables; i++) {
                    int rec = 4 + i * 8;
                    if (rec + 8 > data.Length) {
                        break;
                    }
                    int platformId = ReadUInt16(data, rec);
                    int encodingId = ReadUInt16(data, rec + 2);
                    int offset = (int)ReadUInt32(data, rec + 4);
                    if (offset < 0 || offset + 4 > data.Length) {
                        continue;
                    }
                    bool isUnicode = (platformId == 0) || (platformId == 3 && (encodingId == 1 || encodingId == 10));
                    if (!isUnicode) {
                        continue;   // e.g. symbol encoding (3,0)
                    }
                    int format = ReadUInt16(data, offset);
                    if (format == 12 && format12Offset < 0) {
                        format12Offset = offset;
                    }
                    else if (format == 4 && format4Offset < 0) {
                        format4Offset = offset;
                    }
                }

                if (format12Offset >= 0) {
                    return new FontGlyphCoverage(data, format12Offset, 12);
                }
                if (format4Offset >= 0) {
                    return new FontGlyphCoverage(data, format4Offset, 4);
                }
                return new FontGlyphCoverage(null, 0, 0);
            }
            catch (Exception) {
                return new FontGlyphCoverage(null, 0, 0);
            }
        }

        /// <summary>
        /// Whether the font has a glyph for the character.
        /// </summary>
        /// <param name="codePoint">Unicode code point</param>
        /// <returns>true if the font has a glyph</returns>
        public bool HasGlyph(int codePoint) {
            try {
                switch (_format) {
                    case 12:
                        return HasGlyphFormat12(codePoint);
                    case 4:
                        return HasGlyphFormat4(codePoint);
                    default:
                        return true;
                }
            }
            catch (IndexOutOfRangeException) {
                return true;    // broken table
            }
        }

        private bool HasGlyphFormat12(int codePoint) {
            // format(16) reserved(16) length(32) language(32) numGroups(32) groups[numGroups]{startCharCode(32) endCharCode(32) startGlyphID(32)}
            int numGroups = (int)ReadUInt32(_data, _subtableOffset + 12);
            int groupsOffset = _subtableOffset + 16;
            int lo = 0;
            int hi = numGroups - 1;
            while (lo <= hi) {
                int mid = (lo + hi) >> 1;
                int g = groupsOffset + mid * 12;
                uint start = ReadUInt32(_data, g);
                uint end = ReadUInt32(_data, g + 4);
                if ((uint)codePoint < start) {
                    hi = mid - 1;
                }
                else if ((uint)codePoint > end) {
                    lo = mid + 1;
                }
                else {
                    uint glyph = ReadUInt32(_data, g + 8) + ((uint)codePoint - start);
                    return glyph != 0;
                }
            }
            return false;
        }

        private bool HasGlyphFormat4(int codePoint) {
            if (codePoint > 0xffff) {
                return false;
            }
            // format(16) length(16) language(16) segCountX2(16) searchRange(16) entrySelector(16) rangeShift(16)
            // endCode[segCount] reservedPad(16) startCode[segCount] idDelta[segCount] idRangeOffset[segCount] glyphIdArray[]
            int segCount = ReadUInt16(_data, _subtableOffset + 6) / 2;
            int endCodeOffset = _subtableOffset + 14;
            int startCodeOffset = endCodeOffset + segCount * 2 + 2;
            int idDeltaOffset = startCodeOffset + segCount * 2;
            int idRangeOffsetOffset = idDeltaOffset + segCount * 2;

            // find the first segment whose endCode >= codePoint
            int lo = 0;
            int hi = segCount - 1;
            int seg = -1;
            while (lo <= hi) {
                int mid = (lo + hi) >> 1;
                int end = ReadUInt16(_data, endCodeOffset + mid * 2);
                if (end >= codePoint) {
                    seg = mid;
                    hi = mid - 1;
                }
                else {
                    lo = mid + 1;
                }
            }
            if (seg < 0) {
                return false;
            }

            int startCode = ReadUInt16(_data, startCodeOffset + seg * 2);
            if (codePoint < startCode) {
                return false;
            }

            int idDelta = ReadUInt16(_data, idDeltaOffset + seg * 2);
            int idRangeOffsetPos = idRangeOffsetOffset + seg * 2;
            int idRangeOffset = ReadUInt16(_data, idRangeOffsetPos);
            int glyph;
            if (idRangeOffset == 0) {
                glyph = (codePoint + idDelta) & 0xffff;
            }
            else {
                int glyphIndexPos = idRangeOffsetPos + idRangeOffset + (codePoint - startCode) * 2;
                glyph = ReadUInt16(_data, glyphIndexPos);
                if (glyph != 0) {
                    glyph = (glyph + idDelta) & 0xffff;
                }
            }
            return glyph != 0;
        }

        private static int ReadUInt16(byte[] data, int offset) {
            return (data[offset] << 8) | data[offset + 1];
        }

        private static uint ReadUInt32(byte[] data, int offset) {
            return ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];
        }
    }
}
