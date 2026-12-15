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
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Microsoft.Win32.SafeHandles;

namespace Poderosa.Sessions {

    /// <summary>
    /// A process running on the Windows pseudo console (ConPTY).
    /// </summary>
    /// <remarks>
    /// <para>ConPTY is available on Windows 10 version 1809 or later.</para>
    /// <para>The pseudo console receives the input as UTF-8 text including VT sequences,
    /// and outputs UTF-8 text including VT sequences.</para>
    /// </remarks>
    internal sealed class ConPtyProcess : IDisposable {

        #region Win32

        [StructLayout(LayoutKind.Sequential)]
        private struct COORD {
            public short X;
            public short Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct STARTUPINFO {
            public int cb;
            public IntPtr lpReserved;
            public IntPtr lpDesktop;
            public IntPtr lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct STARTUPINFOEX {
            public STARTUPINFO StartupInfo;
            public IntPtr lpAttributeList;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        private const int STARTF_USESTDHANDLES = 0x00000100;
        private const uint EXTENDED_STARTUPINFO_PRESENT = 0x00080000;
        private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;
        private static readonly IntPtr PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE = new IntPtr(0x00020016);
        private const uint INFINITE = 0xFFFFFFFF;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern int CreatePseudoConsole(COORD size, SafeFileHandle hInput, SafeFileHandle hOutput, uint dwFlags, out IntPtr phPC);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern int ResizePseudoConsole(IntPtr hPC, COORD size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern void ClosePseudoConsole(IntPtr hPC);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CreatePipe(out SafeFileHandle hReadPipe, out SafeFileHandle hWritePipe, IntPtr lpPipeAttributes, int nSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool InitializeProcThreadAttributeList(IntPtr lpAttributeList, int dwAttributeCount, int dwFlags, ref IntPtr lpSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool UpdateProcThreadAttribute(IntPtr lpAttributeList, uint dwFlags, IntPtr attribute, IntPtr lpValue, IntPtr cbSize, IntPtr lpPreviousValue, IntPtr lpReturnSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcess(
            string lpApplicationName,
            StringBuilder lpCommandLine,
            IntPtr lpProcessAttributes,
            IntPtr lpThreadAttributes,
            bool bInheritHandles,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string lpCurrentDirectory,
            ref STARTUPINFOEX lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, BestFitMapping = false)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        #endregion

        private readonly object _sync = new object();
        private IntPtr _hPC;        // pseudo console. protected by _sync
        private IntPtr _hProcess;   // process handle. closed by the thread waiting for the exit. protected by _sync
        private readonly FileStream _input;     // writes to the pseudo console
        private readonly FileStream _output;    // reads from the pseudo console
        private bool _disposed = false;

        /// <summary>
        /// Raised when the process exited. (raised on a worker thread)
        /// </summary>
        public event EventHandler Exited;

        /// <summary>
        /// Stream to write the input to the pseudo console.
        /// </summary>
        public Stream Input {
            get {
                return _input;
            }
        }

        /// <summary>
        /// Stream to read the output from the pseudo console.
        /// </summary>
        public Stream Output {
            get {
                return _output;
            }
        }

        /// <summary>
        /// Whether ConPTY is available on this system.
        /// </summary>
        public static bool IsSupported {
            get {
                IntPtr kernel32 = GetModuleHandle("kernel32.dll");
                return kernel32 != IntPtr.Zero && GetProcAddress(kernel32, "CreatePseudoConsole") != IntPtr.Zero;
            }
        }

        private ConPtyProcess(IntPtr hPC, IntPtr hProcess, FileStream input, FileStream output) {
            _hPC = hPC;
            _hProcess = hProcess;
            _input = input;
            _output = output;
        }

        /// <summary>
        /// Starts a new process on a new pseudo console.
        /// </summary>
        /// <param name="commandLine">command line</param>
        /// <param name="workingDirectory">working directory (null for the current directory)</param>
        /// <param name="environmentVariables">environment variables to add or override (may be null)</param>
        /// <param name="width">width of the console</param>
        /// <param name="height">height of the console</param>
        /// <returns>new instance</returns>
        /// <exception cref="Win32Exception">failed to start the process</exception>
        public static ConPtyProcess Start(string commandLine, string workingDirectory, IDictionary<string, string> environmentVariables, int width, int height) {
            SafeFileHandle inputRead = null;    // used by the pseudo console
            SafeFileHandle inputWrite = null;   // used by us
            SafeFileHandle outputRead = null;   // used by us
            SafeFileHandle outputWrite = null;  // used by the pseudo console
            IntPtr hPC = IntPtr.Zero;
            IntPtr attributeList = IntPtr.Zero;
            IntPtr environment = IntPtr.Zero;
            bool attributeListInitialized = false;
            bool succeeded = false;
            PROCESS_INFORMATION pi = new PROCESS_INFORMATION();

            try {
                if (!CreatePipe(out inputRead, out inputWrite, IntPtr.Zero, 0)) {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                if (!CreatePipe(out outputRead, out outputWrite, IntPtr.Zero, 0)) {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                int hr = CreatePseudoConsole(ToCoord(width, height), inputRead, outputWrite, 0, out hPC);
                if (hr != 0) {
                    throw new Win32Exception(hr);
                }

                // attribute list for the pseudo console
                IntPtr size = IntPtr.Zero;
                InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size); // gets the size
                attributeList = Marshal.AllocHGlobal(size);
                if (!InitializeProcThreadAttributeList(attributeList, 1, 0, ref size)) {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                attributeListInitialized = true;
                if (!UpdateProcThreadAttribute(attributeList, 0, PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE, hPC, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero)) {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                STARTUPINFOEX si = new STARTUPINFOEX();
                si.StartupInfo.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
                // Note: the standard handles must not be inherited from Poderosa.
                //       the process uses the pseudo console as its console.
                si.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
                si.lpAttributeList = attributeList;

                environment = Marshal.StringToHGlobalUni(CreateEnvironmentBlock(environmentVariables));

                if (!CreateProcess(
                        null,
                        new StringBuilder(commandLine),
                        IntPtr.Zero,
                        IntPtr.Zero,
                        false,
                        EXTENDED_STARTUPINFO_PRESENT | CREATE_UNICODE_ENVIRONMENT,
                        environment,
                        workingDirectory,
                        ref si,
                        out pi)) {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                CloseHandle(pi.hThread);
                pi.hThread = IntPtr.Zero;

                ConPtyProcess process = new ConPtyProcess(
                    hPC,
                    pi.hProcess,
                    new FileStream(inputWrite, FileAccess.Write, 1, false),
                    new FileStream(outputRead, FileAccess.Read, 4096, false));
                process.StartWaitingForExit();
                succeeded = true;
                return process;
            }
            finally {
                // the pseudo console has its own copies of these handles
                if (inputRead != null) {
                    inputRead.Dispose();
                }
                if (outputWrite != null) {
                    outputWrite.Dispose();
                }

                if (attributeListInitialized) {
                    DeleteProcThreadAttributeList(attributeList);
                }
                if (attributeList != IntPtr.Zero) {
                    Marshal.FreeHGlobal(attributeList);
                }
                if (environment != IntPtr.Zero) {
                    Marshal.FreeHGlobal(environment);
                }

                if (!succeeded) {
                    if (pi.hProcess != IntPtr.Zero) {
                        CloseHandle(pi.hProcess);
                    }
                    if (hPC != IntPtr.Zero) {
                        ClosePseudoConsole(hPC);
                    }
                    if (inputWrite != null) {
                        inputWrite.Dispose();
                    }
                    if (outputRead != null) {
                        outputRead.Dispose();
                    }
                }
            }
        }

        // Unicode environment block : "name=value\0name=value\0...\0"
        private static string CreateEnvironmentBlock(IDictionary<string, string> environmentVariables) {
            SortedDictionary<string, string> env = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry e in Environment.GetEnvironmentVariables()) {
                env[(string)e.Key] = (string)e.Value;
            }
            if (environmentVariables != null) {
                foreach (KeyValuePair<string, string> e in environmentVariables) {
                    env[e.Key] = e.Value;
                }
            }

            StringBuilder block = new StringBuilder();
            foreach (KeyValuePair<string, string> e in env) {
                block.Append(e.Key).Append('=').Append(e.Value).Append('\0');
            }
            block.Append('\0');
            return block.ToString();
        }

        private static COORD ToCoord(int width, int height) {
            return new COORD() {
                X = (short)Math.Max(1, Math.Min(width, Int16.MaxValue)),
                Y = (short)Math.Max(1, Math.Min(height, Int16.MaxValue)),
            };
        }

        private void StartWaitingForExit() {
            IntPtr hProcess = _hProcess;
            Thread thread = new Thread(() => {
                WaitForSingleObject(hProcess, INFINITE);
                // this thread owns the process handle
                lock (_sync) {
                    _hProcess = IntPtr.Zero;
                }
                CloseHandle(hProcess);

                EventHandler handler = Exited;
                if (handler != null) {
                    handler(this, EventArgs.Empty);
                }
            });
            thread.Name = "Poderosa.ConPtyProcess.WaitForExit";
            thread.IsBackground = true;
            thread.Start();
        }

        /// <summary>
        /// Changes the size of the pseudo console.
        /// </summary>
        public void Resize(int width, int height) {
            lock (_sync) {
                if (_hPC != IntPtr.Zero) {
                    ResizePseudoConsole(_hPC, ToCoord(width, height));
                }
            }
        }

        /// <summary>
        /// Closes the pseudo console.
        /// </summary>
        /// <remarks>
        /// <para>The processes attached to the pseudo console are terminated,
        /// and the output stream reaches the end.</para>
        /// <para>This method may block until the output is read, so it must not be called
        /// on the thread that reads the output.</para>
        /// </remarks>
        public void ClosePseudoConsole() {
            IntPtr hPC;
            lock (_sync) {
                hPC = _hPC;
                _hPC = IntPtr.Zero;
            }
            if (hPC != IntPtr.Zero) {
                ClosePseudoConsole(hPC);
            }
        }

        /// <summary>
        /// Releases all resources.
        /// </summary>
        public void Dispose() {
            lock (_sync) {
                if (_disposed) {
                    return;
                }
                _disposed = true;
            }

            ClosePseudoConsole();

            try {
                _input.Dispose();
            }
            catch (Exception) {
            }
            try {
                _output.Dispose();
            }
            catch (Exception) {
            }

            // Note: the process handle is closed by the thread waiting for the exit.
            //       the pseudo console was closed, so the process will exit soon.
        }
    }
}
