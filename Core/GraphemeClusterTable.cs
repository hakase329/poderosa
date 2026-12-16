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
using System.Collections.Generic;

namespace Poderosa.Document {

    /// <summary>
    /// Table of the combined character sequences (e.g. emoji ZWJ sequences).
    /// </summary>
    /// <remarks>
    /// <para>A combined character sequence is displayed as one wide-width character.
    /// The cell of the left half keeps the first character of the sequence (it is drawn on the screen),
    /// and the cell of the right half keeps the ID of the whole sequence in this table
    /// (it is used when the text is copied).</para>
    /// <para>The same sequence gets the same ID, so the table doesn't grow by the repeated sequences.</para>
    /// </remarks>
    internal static class GraphemeClusterTable {

        /// <summary>
        /// Maximum ID (the ID is stored in the code point field of <see cref="GChar"/>)
        /// </summary>
        public const int MAX_ID = 0x1fffff;

        private static readonly object _sync = new object();
        private static readonly Dictionary<string, int> _idMap = new Dictionary<string, int>();
        private static readonly List<string> _clusters = new List<string>() { null }; // ID 0 is not used

        /// <summary>
        /// Registers the sequence and returns its ID.
        /// </summary>
        /// <param name="cluster">whole sequence</param>
        /// <returns>ID (1 or more), or 0 if the table is full.</returns>
        public static int Register(string cluster) {
            if (String.IsNullOrEmpty(cluster)) {
                return 0;
            }
            lock (_sync) {
                int id;
                if (_idMap.TryGetValue(cluster, out id)) {
                    return id;
                }
                id = _clusters.Count;
                if (id > MAX_ID) {
                    return 0;
                }
                _clusters.Add(cluster);
                _idMap.Add(cluster, id);
                return id;
            }
        }

        /// <summary>
        /// Gets the sequence.
        /// </summary>
        /// <param name="id">ID</param>
        /// <returns>sequence, or null if the ID is not valid.</returns>
        public static string Get(int id) {
            lock (_sync) {
                return (id > 0 && id < _clusters.Count) ? _clusters[id] : null;
            }
        }
    }
}
