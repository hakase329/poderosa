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
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using Microsoft.Win32;

using Poderosa.Commands;
using Poderosa.ConnectionParam;
using Poderosa.Forms;
using Poderosa.Plugins;
using Poderosa.Protocols;
using Poderosa.Serializing;
using Poderosa.Terminal;
using Poderosa.View;

[assembly: PluginDeclaration(typeof(Poderosa.Sessions.GitBashPlugin))]

namespace Poderosa.Sessions {

    /// <summary>
    /// Plugin that opens Git Bash (Git for Windows) on the Windows pseudo console (ConPTY).
    /// </summary>
    [PluginInfo(ID = GitBashPlugin.PLUGIN_ID, Version = VersionInfo.PODEROSA_VERSION, Author = VersionInfo.PROJECT_NAME,
        Dependencies = "org.poderosa.terminalsessions;org.poderosa.cygwin;org.poderosa.core.serializing")]
    internal class GitBashPlugin : PluginBase {

        public const string PLUGIN_ID = "org.poderosa.gitbash";

        private static GitBashPlugin _instance;

        private OpenGitBashCommand _command;
        private ISerializeService _serializeService;
        private Image _icon;

        public static GitBashPlugin Instance {
            get {
                return _instance;
            }
        }

        public ISerializeService SerializeService {
            get {
                return _serializeService;
            }
        }

        /// <summary>
        /// Icon of the Git Bash session
        /// </summary>
        public Image Icon {
            get {
                return _icon;
            }
        }

        public override void InitializePlugin(IPoderosaWorld poderosa) {
            base.InitializePlugin(poderosa);
            _instance = this;

            _icon = CreateIcon();

            IPluginManager pm = poderosa.PluginManager;
            ICoreServices cs = (ICoreServices)poderosa.GetAdapter(typeof(ICoreServices));
            _serializeService = (ISerializeService)pm.FindPlugin("org.poderosa.core.serializing", typeof(ISerializeService));

            _command = new OpenGitBashCommand();
            cs.CommandManager.Register(_command);

            ICygwinPlugin cygwin = (ICygwinPlugin)pm.FindPlugin("org.poderosa.cygwin", typeof(ICygwinPlugin));

            if (CygwinPlugin.Instance != null) {
                // just below "New Cygwin Connection"
                CygwinPlugin.Instance.AddMenuItem(new GitBashMenuItem(_command));
            }
            else {
                pm.FindExtensionPoint("org.poderosa.menu.file")
                    .RegisterExtension(new GitBashMenuGroup(_command, null));
            }
            pm.FindExtensionPoint("org.poderosa.core.window.toolbar")
                .RegisterExtension(new GitBashToolBarComponent(_command, _icon, cygwin != null ? cygwin.CygwinToolBarComponentTemp : null));

            cs.SerializerExtensionPoint.RegisterExtension(new GitBashTerminalParameterSerializer());
            pm.FindExtensionPoint(TerminalSessionsPlugin.TERMINAL_CONNECTION_FACTORY_ID).RegisterExtension(new GitBashConnectionFactory());
        }

        /// <summary>
        /// Creates the default terminal settings for Git Bash.
        /// </summary>
        public ITerminalSettings CreateDefaultTerminalSettings() {
            ITerminalSettings settings = TerminalSessionsPlugin.Instance.TerminalEmulatorService.CreateDefaultTerminalSettings("Git Bash", _icon);
            settings.BeginUpdate();
            settings.Encoding = EncodingType.UTF8_Latin;    // the pseudo console uses UTF-8
            settings.TerminalType = TerminalType.XTerm256Color;
            settings.EndUpdate();
            return settings;
        }

        // simple icon of a command prompt. (the logo of Git is not used)
        private static Image CreateIcon() {
            Bitmap bmp = new Bitmap(16, 16, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = new GraphicsPath()) {
                    // rounded rectangle
                    const float r = 3f;
                    RectangleF rect = new RectangleF(0.5f, 1.5f, 15f, 13f);
                    path.AddArc(rect.Left, rect.Top, r * 2, r * 2, 180, 90);
                    path.AddArc(rect.Right - r * 2, rect.Top, r * 2, r * 2, 270, 90);
                    path.AddArc(rect.Right - r * 2, rect.Bottom - r * 2, r * 2, r * 2, 0, 90);
                    path.AddArc(rect.Left, rect.Bottom - r * 2, r * 2, r * 2, 90, 90);
                    path.CloseFigure();
                    using (Brush b = new SolidBrush(Color.FromArgb(0x33, 0x33, 0x33))) {
                        g.FillPath(b, path);
                    }
                }
                using (Pen p = new Pen(Color.FromArgb(0x7F, 0xD4, 0x6A), 1.6f)) {
                    // ">"
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawLines(p, new PointF[] { new PointF(3.5f, 5f), new PointF(6.5f, 8f), new PointF(3.5f, 11f) });
                }
                using (Pen p = new Pen(Color.White, 1.6f)) {
                    // "_"
                    g.DrawLine(p, 8f, 11.2f, 12.5f, 11.2f);
                }
            }
            return bmp;
        }
    }

    /// <summary>
    /// Utilities for Git Bash
    /// </summary>
    internal static class GitBashUtil {

        /// <summary>
        /// Finds bash.exe of Git for Windows.
        /// </summary>
        /// <returns>full path of bash.exe, or null if not found.</returns>
        public static string FindBashPath() {
            // registry : HKLM or HKCU \SOFTWARE\GitForWindows : InstallPath
            foreach (RegistryHive hive in new RegistryHive[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser }) {
                foreach (RegistryView view in new RegistryView[] { RegistryView.Registry64, RegistryView.Registry32 }) {
                    try {
                        using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                        using (RegistryKey key = baseKey.OpenSubKey(@"SOFTWARE\GitForWindows")) {
                            if (key != null) {
                                string bash = GetBashPath(key.GetValue("InstallPath") as string);
                                if (bash != null) {
                                    return bash;
                                }
                            }
                        }
                    }
                    catch (Exception e) {
                        Debug.WriteLine(e.Message);
                    }
                }
            }

            // default install locations
            foreach (string baseDir in new string[] {
                        Environment.GetEnvironmentVariable("ProgramW6432"),
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                    }) {
                if (!String.IsNullOrEmpty(baseDir)) {
                    string bash = GetBashPath(Path.Combine(baseDir, "Git"));
                    if (bash != null) {
                        return bash;
                    }
                }
            }

            return null;
        }

        private static string GetBashPath(string installDir) {
            if (String.IsNullOrEmpty(installDir)) {
                return null;
            }
            try {
                string bash = Path.Combine(installDir, "bin", "bash.exe");
                return File.Exists(bash) ? bash : null;
            }
            catch (ArgumentException) {
                return null;
            }
        }

        /// <summary>
        /// Starts Git Bash and returns a new connection.
        /// </summary>
        /// <param name="window">main window (may be null)</param>
        /// <param name="param">terminal parameter</param>
        /// <param name="settings">terminal settings</param>
        /// <returns>new connection, or null if failed. (the message is shown in this method)</returns>
        public static ITerminalConnection Open(IPoderosaMainWindow window, GitBashTerminalParameter param, ITerminalSettings settings) {
            if (!ConPtyProcess.IsSupported) {
                ShowWarning(window, TEnv.Strings.GetString("Message.GitBash.ConPtyNotSupported"));
                return null;
            }

            string bashPath = GitBashUtil.FindBashPath();
            if (bashPath == null) {
                ShowWarning(window, TEnv.Strings.GetString("Message.GitBash.GitNotFound"));
                return null;
            }

            string termName = settings.TerminalType.ToTermValue();
            param.SetTerminalName(termName);

            Dictionary<string, string> env = new Dictionary<string, string>();
            env["TERM"] = termName;

            string commandLine = "\"" + bashPath + "\" --login -i";
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            ConPtyProcess process;
            try {
                process = ConPtyProcess.Start(commandLine, Directory.Exists(home) ? home : null, env, param.InitialWidth, param.InitialHeight);
            }
            catch (Win32Exception e) {
                ShowWarning(window, String.Format(TEnv.Strings.GetString("Message.GitBash.FailedToStart"), bashPath, e.Message));
                return null;
            }

            return new GitBashTerminalConnection(param, process);
        }

        private static void ShowWarning(IPoderosaMainWindow window, string message) {
            if (window != null) {
                window.Warning(message);
            }
            else {
                MessageBox.Show(message, "Poderosa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    /// <summary>
    /// Terminal parameter for Git Bash
    /// </summary>
    internal class GitBashTerminalParameter : ITerminalParameter {

        private string _terminalType = "xterm-256color";
        private int _initialWidth = 80;
        private int _initialHeight = 25;

        public int InitialWidth {
            get {
                return _initialWidth;
            }
        }

        public int InitialHeight {
            get {
                return _initialHeight;
            }
        }

        public string TerminalType {
            get {
                return _terminalType;
            }
        }

        public void SetTerminalName(string terminaltype) {
            _terminalType = terminaltype;
        }

        public void SetTerminalSize(int width, int height) {
            _initialWidth = width;
            _initialHeight = height;
        }

        public bool UIEquals(ITerminalParameter t) {
            return t is GitBashTerminalParameter;
        }

        public IAdaptable GetAdapter(Type adapter) {
            return GitBashPlugin.Instance.PoderosaWorld.AdapterManager.GetAdapter(this, adapter);
        }

        public object Clone() {
            return MemberwiseClone();
        }
    }

    /// <summary>
    /// Serializer for <see cref="GitBashTerminalParameter"/>.
    /// It is used for the shortcut file (.gts) and the MRU list.
    /// </summary>
    internal class GitBashTerminalParameterSerializer : ISerializeServiceElement {

        public Type ConcreteType {
            get {
                return typeof(GitBashTerminalParameter);
            }
        }

        public StructuredText Serialize(object obj, SerializationOptions options) {
            GitBashTerminalParameter tp = (GitBashTerminalParameter)obj;
            StructuredText node = new StructuredText(ConcreteType.FullName);
            if (tp.TerminalType != null) {
                node.Set("terminal-type", tp.TerminalType);
            }
            return node;
        }

        public object Deserialize(StructuredText node) {
            GitBashTerminalParameter tp = new GitBashTerminalParameter();
            tp.SetTerminalName(node.Get("terminal-type", "xterm-256color"));
            return tp;
        }
    }

    /// <summary>
    /// Connection factory. It is used to open the session from the shortcut file (.gts) or the MRU list.
    /// </summary>
    internal class GitBashConnectionFactory : ITerminalConnectionFactory {

        public bool IsSupporting(ITerminalParameter param, ITerminalSettings settings) {
            return param is GitBashTerminalParameter;
        }

        public ITerminalConnection EstablishConnection(IPoderosaMainWindow window, ITerminalParameter param, ITerminalSettings settings) {
            if (settings.Icon == null) {
                settings.BeginUpdate();
                settings.Icon = GitBashPlugin.Instance.Icon;
                settings.EndUpdate();
            }
            return GitBashUtil.Open(window, (GitBashTerminalParameter)param, settings);
        }
    }

    /// <summary>
    /// Connection to Git Bash running on the pseudo console
    /// </summary>
    internal class GitBashTerminalConnection : ITerminalConnection {

        private readonly GitBashTerminalParameter _param;
        private readonly ConPtySocket _socket;

        public GitBashTerminalConnection(GitBashTerminalParameter param, ConPtyProcess process) {
            _param = param;
            _socket = new ConPtySocket(process, "Git Bash", param.InitialWidth, param.InitialHeight);
        }

        public ITerminalParameter Destination {
            get {
                return _param;
            }
        }

        public ITerminalOutput TerminalOutput {
            get {
                return _socket;
            }
        }

        public IPoderosaSocket Socket {
            get {
                return _socket;
            }
        }

        public bool IsClosed {
            get {
                return _socket.IsClosed;
            }
        }

        public void Close() {
            _socket.Close();
        }

        public IAdaptable GetAdapter(Type adapter) {
            return GitBashPlugin.Instance.PoderosaWorld.AdapterManager.GetAdapter(this, adapter);
        }
    }

    /// <summary>
    /// Socket for the process running on the pseudo console
    /// </summary>
    internal class ConPtySocket : IPoderosaSocket, ITerminalOutput {

        private readonly ConPtyProcess _process;
        private readonly string _remote;
        private readonly object _sync = new object();
        private readonly object _transmitSync = new object();
        private Thread _readThread;
        private volatile bool _closed = false;
        private int _width;
        private int _height;

        public ConPtySocket(ConPtyProcess process, string remote, int width, int height) {
            _process = process;
            _remote = remote;
            _width = width;
            _height = height;
            // the pseudo console doesn't close its output when the process exited.
            // close it to finish the reading.
            _process.Exited += (s, e) => _process.ClosePseudoConsole();
        }

        public bool IsClosed {
            get {
                return _closed;
            }
        }

        #region IPoderosaSocket

        public string Remote {
            get {
                return _remote;
            }
        }

        public bool Available {
            get {
                return false;
            }
        }

        public void RepeatAsyncRead(IByteAsyncInputStream receiver) {
            lock (_sync) {
                if (_readThread != null) {
                    throw new InvalidOperationException("duplicated RepeatAsyncRead() is attempted");
                }
                _readThread = new Thread(() => ReadThread(receiver));
                _readThread.Name = "Poderosa.ConPtySocket.ReadThread";
                _readThread.IsBackground = true;
                _readThread.Start();
            }
        }

        private void ReadThread(IByteAsyncInputStream receiver) {
            byte[] buff = new byte[4096];
            ByteDataFragment fragment = new ByteDataFragment();
            string error = null;
            try {
                while (true) {
                    int len = _process.Output.Read(buff, 0, buff.Length);
                    if (len <= 0) {
                        break;  // the pseudo console was closed
                    }
                    if (!_closed) {
                        fragment.Set(buff, 0, len);
                        receiver.OnReception(fragment);
                    }
                    // Note: the output is still read after Close() was called,
                    //       because ClosePseudoConsole() waits until the output is read.
                }
            }
            catch (Exception e) {
                if (!_closed) {
                    RuntimeUtil.SilentReportException(e);
                    error = e.Message;
                }
            }

            bool closedByUser;
            lock (_sync) {
                closedByUser = _closed;
                _closed = true;
            }
            if (closedByUser) {
                return;
            }

            _process.Dispose();
            if (error == null) {
                receiver.OnNormalTermination();
            }
            else {
                receiver.OnAbnormalTermination(error);
            }
        }

        public void ForceDisposed() {
            Close();
        }

        #endregion

        #region IByteOutputStream

        public void Transmit(ByteDataFragment data) {
            Transmit(data.Buffer, data.Offset, data.Length);
        }

        public void Transmit(byte[] data, int offset, int length) {
            if (_closed) {
                return;
            }
            lock (_transmitSync) {
                try {
                    _process.Input.Write(data, offset, length);
                    _process.Input.Flush();
                }
                catch (IOException e) {
                    // the process may have exited
                    Debug.WriteLine(e.Message);
                }
                catch (ObjectDisposedException e) {
                    Debug.WriteLine(e.Message);
                }
            }
        }

        public void Close() {
            lock (_sync) {
                if (_closed) {
                    return;
                }
                _closed = true;
            }

            // ClosePseudoConsole() may block until the output is read.
            // it is done on another thread to avoid blocking the UI thread.
            Thread readThread = _readThread;
            Task.Run(() => {
                try {
                    _process.ClosePseudoConsole();
                    if (readThread != null) {
                        readThread.Join(5000);
                    }
                }
                finally {
                    _process.Dispose();
                }
            });
        }

        #endregion

        #region ITerminalOutput

        public void SendBreak() {
            // not supported
        }

        public void SendKeepAliveData() {
            // not needed
        }

        public void AreYouThere() {
            // not supported
        }

        public void Resize(int width, int height) {
            if (_closed) {
                return;
            }
            // Note: Git Bash may drop the first key input after the pseudo console was resized.
            //       avoid resizing if the size is not changed.
            lock (_sync) {
                if (width == _width && height == _height) {
                    return;
                }
                _width = width;
                _height = height;
            }
            _process.Resize(width, height);
        }

        #endregion
    }

    /// <summary>
    /// Command that opens Git Bash
    /// </summary>
    internal class OpenGitBashCommand : IGeneralCommand {

        public CommandResult InternalExecute(ICommandTarget target, params IAdaptable[] args) {
            IPoderosaMainWindow window = (IPoderosaMainWindow)target.GetAdapter(typeof(IPoderosaMainWindow));
            if (window == null) {
                return CommandResult.Ignored;
            }

            GitBashTerminalParameter param = new GitBashTerminalParameter();
            ITerminalSettings settings = GitBashPlugin.Instance.CreateDefaultTerminalSettings();
            SetInitialSize(window, target, param, settings);
            ITerminalConnection connection = GitBashUtil.Open(window, param, settings);
            if (connection == null) {
                return CommandResult.Failed;
            }

            ITerminalSession session = TerminalSessionsPlugin.Instance.TerminalSessionStartCommand.StartTerminalSession(target, connection, settings);
            if (session == null) {
                connection.Close();
                return CommandResult.Failed;
            }
            return CommandResult.Succeeded;
        }

        // Creates the pseudo console in the size of the view.
        // Git Bash may drop the first key input after the pseudo console was resized,
        // so resizing just after the start should be avoided.
        private static void SetInitialSize(IPoderosaMainWindow window, ICommandTarget target, GitBashTerminalParameter param, ITerminalSettings settings) {
            try {
                IContentReplaceableView rv = (IContentReplaceableView)target.GetAdapter(typeof(IContentReplaceableView));
                if (rv == null) {
                    rv = (IContentReplaceableView)window.ViewManager.GetCandidateViewForNewDocument().GetAdapter(typeof(IContentReplaceableView));
                }
                if (rv == null) {
                    return;
                }
                IPoderosaView content = rv.GetCurrentContent();
                TerminalControl tc = (content != null) ? (TerminalControl)content.GetAdapter(typeof(TerminalControl)) : null;
                if (tc == null) {
                    return;
                }
                RenderProfile rp = settings.UsingDefaultRenderProfile
                    ? TerminalSessionsPlugin.Instance.TerminalEmulatorService.TerminalEmulatorOptions.CreateRenderProfile()
                    : settings.RenderProfile;
                System.Drawing.Size sz = tc.CalcTerminalSize(rp);
                if (sz.Width > 0 && sz.Height > 0) {
                    param.SetTerminalSize(sz.Width, sz.Height);
                }
            }
            catch (Exception e) {
                // the default size is used
                RuntimeUtil.SilentReportException(e);
            }
        }

        public string CommandID {
            get {
                return "org.poderosa.session.gitbash";
            }
        }

        public string Description {
            get {
                return TEnv.Strings.GetString("Command.GitBash");
            }
        }

        public Keys DefaultShortcutKey {
            get {
                return Keys.None;
            }
        }

        public ICommandCategory CommandCategory {
            get {
                return ConnectCommandCategory._instance;
            }
        }

        public bool CanExecute(ICommandTarget target) {
            return true;
        }

        public IAdaptable GetAdapter(Type adapter) {
            return GitBashPlugin.Instance.PoderosaWorld.AdapterManager.GetAdapter(this, adapter);
        }
    }

    /// <summary>
    /// Menu group in the File menu (next to Cygwin)
    /// </summary>
    internal class GitBashMenuGroup : IPoderosaMenuGroup, IPositionDesignation {

        private readonly IPoderosaMenu[] _menus;
        private readonly IAdaptable _designationTarget;

        public GitBashMenuGroup(IPoderosaCommand command, IAdaptable designationTarget) {
            _menus = new IPoderosaMenu[] { new GitBashMenuItem(command) };
            _designationTarget = designationTarget;
        }

        public IPoderosaMenu[] ChildMenus {
            get {
                return _menus;
            }
        }

        public bool IsVolatileContent {
            get {
                return false;
            }
        }

        public bool ShowSeparator {
            get {
                return false;   // in the same group as Telnet/SSH and Cygwin
            }
        }

        public IAdaptable DesignationTarget {
            get {
                return _designationTarget;
            }
        }

        public PositionType DesignationPosition {
            get {
                return (_designationTarget != null) ? PositionType.NextTo : PositionType.DontCare;
            }
        }

        public IAdaptable GetAdapter(Type adapter) {
            return GitBashPlugin.Instance.PoderosaWorld.AdapterManager.GetAdapter(this, adapter);
        }
    }

    internal class GitBashMenuItem : IPoderosaMenuItem {

        private readonly IPoderosaCommand _command;

        public GitBashMenuItem(IPoderosaCommand command) {
            _command = command;
        }

        public IPoderosaCommand AssociatedCommand {
            get {
                return _command;
            }
        }

        public string Text {
            get {
                return TEnv.Strings.GetString("Menu.GitBashNewConnection");
            }
        }

        public bool IsEnabled(ICommandTarget target) {
            return true;
        }

        public bool IsChecked(ICommandTarget target) {
            return false;
        }

        public IAdaptable GetAdapter(Type adapter) {
            return GitBashPlugin.Instance.PoderosaWorld.AdapterManager.GetAdapter(this, adapter);
        }
    }

    /// <summary>
    /// Toolbar button (next to Cygwin)
    /// </summary>
    internal class GitBashToolBarComponent : IToolBarComponent, IPositionDesignation {

        private readonly IToolBarElement[] _elements;
        private readonly IAdaptable _designationTarget;

        public GitBashToolBarComponent(IPoderosaCommand command, Image icon, IAdaptable designationTarget) {
            _elements = new IToolBarElement[] { new ToolBarCommandButtonImpl(command, icon) };
            _designationTarget = designationTarget;
        }

        public IAdaptable DesignationTarget {
            get {
                return _designationTarget;
            }
        }

        public PositionType DesignationPosition {
            get {
                return (_designationTarget != null) ? PositionType.NextTo : PositionType.DontCare;
            }
        }

        public bool ShowSeparator {
            get {
                return false;   // in the same group as Cygwin
            }
        }

        public IToolBarElement[] ToolBarElements {
            get {
                return _elements;
            }
        }

        public IAdaptable GetAdapter(Type adapter) {
            return GitBashPlugin.Instance.PoderosaWorld.AdapterManager.GetAdapter(this, adapter);
        }
    }
}
