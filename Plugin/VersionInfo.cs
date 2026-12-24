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
using System.Collections.Generic;
using System.Text;

namespace Poderosa {
    /// <summary>
    /// <ja>
    /// バージョン情報を返します。
    /// </ja>
    /// <en>
    /// Return the version information.
    /// </en>
    /// </summary>
    /// <exclude/>
    public class VersionInfo {
        /// <summary>
        /// <ja>
        /// コピーライトの年部分。
        /// </ja>
        /// <en>
        /// Year part of the copyright notice.
        /// </en>
        /// </summary>
        public const string COPYRIGHT_YEARS = "2005-2025";
        /// <summary>
        /// <ja>
        /// バージョン番号です。
        /// </ja>
        /// <en>
        /// Version number.
        /// </en>
        /// </summary>
        public const string PODEROSA_VERSION = "4.8.1";
        /// <summary>
        /// <ja>
        /// fork版の識別子と改版番号です。
        /// </ja>
        /// <en>
        /// Identifier and revision of this fork.
        /// </en>
        /// </summary>
        public const string FORK_SUFFIX = "cc.8";
        /// <summary>
        /// <ja>
        /// 表示用のバージョン番号です（fork版の識別子を含みます）。
        /// </ja>
        /// <en>
        /// Version number for display (including the fork identifier).
        /// </en>
        /// </summary>
        public const string DISPLAY_VERSION = PODEROSA_VERSION + "-" + FORK_SUFFIX;
        /// <summary>
        /// <ja>
        /// fork版のリポジトリです。
        /// </ja>
        /// <en>
        /// Repository of this fork.
        /// </en>
        /// </summary>
        public const string FORK_URL = "https://github.com/hakase329/poderosa";
        /// <summary>
        /// <ja>
        /// プロジェクト名です。
        /// </ja>
        /// <en>
        /// Project name.
        /// </en>
        /// </summary>
        public const string PROJECT_NAME = "Poderosa Project";
    }
}
