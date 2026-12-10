// SPDX-License-Identifier: AGPL-3.0-only
// Native Listary V6 FileAppPlugin for Arke (unofficial modification of Koimsurai/Arke, 2026-12-10).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Listary.FileAppPlugin;
using Microsoft.Extensions.Logging;

namespace Listary.FileAppPlugin.Arke
{
    public sealed class ArkePlugin : IFileAppPlugin, IOpenFolder, IOpenFolderAndSelectFile
    {
        private IFileAppPluginHost _host;

        public bool IsOpenedFolderProvider
        {
            get { return true; }
        }

        public bool IsQuickSwitchTarget
        {
            get { return true; }
        }

        public bool IsSharedAcrossApplications
        {
            get { return false; }
        }

        public SearchBarType SearchBarType
        {
            get { return SearchBarType.Floating; }
        }

        public Task<bool> Initialize(IFileAppPluginHost host)
        {
            _host = host;
            return Task.FromResult(true);
        }

        public IFileWindow BindFileWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
            {
                return null;
            }
            string className = ArkeIpc.GetWindowClassName(hWnd);
            if (!string.Equals(className, "ArkeWindow", StringComparison.Ordinal))
            {
                return null;
            }
            return new ArkeWindow(hWnd, _host);
        }

        public Task<bool> OpenFolder(string path)
        {
            IntPtr hWnd = ArkeIpc.FindArkeWindow();
            if (hWnd == IntPtr.Zero)
            {
                return Task.FromResult(false);
            }
            return Task.FromResult(ArkeIpc.OpenFolder(hWnd, path));
        }

        public Task<bool> OpenFolderAndSelectFile(string path)
        {
            IntPtr hWnd = ArkeIpc.FindArkeWindow();
            if (hWnd == IntPtr.Zero)
            {
                return Task.FromResult(false);
            }
            return Task.FromResult(ArkeIpc.OpenFolderAndSelectFile(hWnd, path));
        }
    }

    public sealed class ArkeWindow : IFileWindow, IGetFileTabs, IOpenFolder, IOpenFolderAndSelectFile
    {
        private readonly IntPtr _hWnd;
        private readonly IFileAppPluginHost _host;

        public ArkeWindow(IntPtr hWnd, IFileAppPluginHost host)
        {
            _hWnd = hWnd;
            _host = host;
        }

        public IntPtr Handle
        {
            get { return _hWnd; }
        }

        public Task<IFileTab> GetCurrentTab()
        {
            try
            {
                string folder = ArkeIpc.QueryActiveFolder(_hWnd);
                // Always return a tab handle for a live ArkeWindow so OpenFolder still works from
                // non-folder pages such as Home or Settings.
                return Task.FromResult<IFileTab>(new ArkeTab(_hWnd, folder, _host));
            }
            catch (Exception ex)
            {
                LogWarning("GetCurrentTab failed", ex);
                return Task.FromResult<IFileTab>(null);
            }
        }

        public Task<IEnumerable<IFileTab>> GetTabs()
        {
            try
            {
                List<string> folders = ArkeIpc.QueryAllFolders(_hWnd);
                List<IFileTab> tabs = new List<IFileTab>(folders.Count);
                for (int i = 0; i < folders.Count; i++)
                {
                    tabs.Add(new ArkeTab(_hWnd, folders[i], _host));
                }
                return Task.FromResult<IEnumerable<IFileTab>>(tabs);
            }
            catch (Exception ex)
            {
                LogWarning("GetTabs failed", ex);
                return Task.FromResult<IEnumerable<IFileTab>>(new IFileTab[0]);
            }
        }

        private void LogWarning(string message, Exception ex)
        {
            if (_host != null && _host.Logger != null)
            {
                _host.Logger.LogWarning(ex, message);
            }
        }

        public Task<bool> OpenFolder(string path)
        {
            return Task.FromResult(ArkeIpc.OpenFolder(_hWnd, path));
        }

        public Task<bool> OpenFolderAndSelectFile(string path)
        {
            return Task.FromResult(ArkeIpc.OpenFolderAndSelectFile(_hWnd, path));
        }
    }

    public sealed class ArkeTab : IFileTab, IGetFolder, IOpenFolder, IOpenFolderAndSelectFile, IOpenFile
    {
        private readonly IntPtr _hWnd;
        private readonly string _folder;
        private readonly IFileAppPluginHost _host;

        public ArkeTab(IntPtr hWnd, string folder, IFileAppPluginHost host)
        {
            _hWnd = hWnd;
            _folder = folder;
            _host = host;
        }

        public Task<string> GetCurrentFolder()
        {
            return Task.FromResult(_folder);
        }

        public Task<bool> OpenFolder(string path)
        {
            return Task.FromResult(ArkeIpc.OpenFolder(_hWnd, path));
        }

        public Task<bool> OpenFolderAndSelectFile(string path)
        {
            return Task.FromResult(ArkeIpc.OpenFolderAndSelectFile(_hWnd, path));
        }

        public Task<bool> OpenFile(string path)
        {
            return Task.FromResult(ArkeIpc.OpenFolderAndSelectFile(_hWnd, path));
        }

        private void LogWarning(string message, Exception ex)
        {
            if (_host != null && _host.Logger != null)
            {
                _host.Logger.LogWarning(ex, message);
            }
        }
    }

    internal static class ArkeIpc
    {
        private const int WM_COPYDATA = 0x004A;
        private const uint MSGFLT_ALLOW = 1;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const uint TIMEOUT_MS = 1000;
        private static readonly IntPtr COPYDATA_MAGIC = new IntPtr(0x454B5241); // "ARKE"
        private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        [StructLayout(LayoutKind.Sequential)]
        private struct COPYDATASTRUCT
        {
            public IntPtr dwData;
            public int cbData;
            public IntPtr lpData;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilterEx(
            IntPtr hWnd,
            uint msg,
            uint action,
            IntPtr changeInfo);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindWindowW(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeoutW(
            IntPtr hWnd,
            uint msg,
            IntPtr wParam,
            ref COPYDATASTRUCT lParam,
            uint fuFlags,
            uint uTimeout,
            out IntPtr lpdwResult);

        internal static IntPtr FindArkeWindow()
        {
            return FindWindowW("ArkeWindow", null);
        }

        internal static bool OpenFolder(IntPtr hWnd, string path)
        {
            if (hWnd == IntPtr.Zero || string.IsNullOrEmpty(path))
            {
                return false;
            }
            Dictionary<string, object> req = new Dictionary<string, object>();
            req["v"] = 1;
            req["cmd"] = "open";
            req["path"] = path;
            return SendOkCommand(hWnd, req);
        }

        internal static bool OpenFolderAndSelectFile(IntPtr hWnd, string path)
        {
            if (hWnd == IntPtr.Zero || string.IsNullOrEmpty(path))
            {
                return false;
            }
            string dir = Path.GetDirectoryName(path);
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(name))
            {
                return OpenFolder(hWnd, path);
            }
            Dictionary<string, object> req = new Dictionary<string, object>();
            req["v"] = 1;
            req["cmd"] = "open";
            req["path"] = dir;
            req["select"] = new string[] { name };
            return SendOkCommand(hWnd, req);
        }

        internal static string GetWindowClassName(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(128);
            int len = GetClassNameW(hWnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString(0, len) : string.Empty;
        }

        internal static string QueryActiveFolder(IntPtr hWnd)
        {
            Dictionary<string, object> windowObj = QueryWindowState(hWnd);
            if (windowObj == null)
            {
                return null;
            }
            ArrayList tabs = GetArray(windowObj, "tabs");
            if (tabs == null)
            {
                return null;
            }
            for (int i = 0; i < tabs.Count; i++)
            {
                Dictionary<string, object> tab = tabs[i] as Dictionary<string, object>;
                if (tab != null && GetBool(tab, "active"))
                {
                    return ActivePaneFolder(tab);
                }
            }
            return null;
        }

        internal static List<string> QueryAllFolders(IntPtr hWnd)
        {
            List<string> result = new List<string>();
            Dictionary<string, object> windowObj = QueryWindowState(hWnd);
            if (windowObj == null)
            {
                return result;
            }
            ArrayList tabs = GetArray(windowObj, "tabs");
            if (tabs == null)
            {
                return result;
            }
            for (int i = 0; i < tabs.Count; i++)
            {
                Dictionary<string, object> tab = tabs[i] as Dictionary<string, object>;
                if (tab == null)
                {
                    continue;
                }
                string folder = ActivePaneFolder(tab);
                if (!string.IsNullOrEmpty(folder))
                {
                    result.Add(folder);
                }
            }
            return result;
        }

        internal static bool SendOkCommand(IntPtr hWnd, Dictionary<string, object> request)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string reply = Ask(hWnd, serializer.Serialize(request));
            if (string.IsNullOrEmpty(reply))
            {
                return false;
            }
            Dictionary<string, object> obj = serializer.DeserializeObject(reply) as Dictionary<string, object>;
            return obj != null && GetBool(obj, "ok");
        }

        private static Dictionary<string, object> QueryWindowState(IntPtr hWnd)
        {
            string reply = Ask(hWnd, "{\"v\":1,\"cmd\":\"state\",\"selection\":false}");
            if (string.IsNullOrEmpty(reply))
            {
                return null;
            }
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = serializer.DeserializeObject(reply) as Dictionary<string, object>;
            if (root == null)
            {
                return null;
            }
            ArrayList windows = GetArray(root, "windows");
            if (windows == null)
            {
                return null;
            }
            long target = hWnd.ToInt64();
            for (int i = 0; i < windows.Count; i++)
            {
                Dictionary<string, object> win = windows[i] as Dictionary<string, object>;
                if (win == null)
                {
                    continue;
                }
                long parsed;
                if (TryParseHexHwnd(GetString(win, "hwnd"), out parsed) && parsed == target)
                {
                    return win;
                }
            }
            return null;
        }

        private static string ActivePaneFolder(Dictionary<string, object> tab)
        {
            ArrayList panes = GetArray(tab, "panes");
            if (panes == null)
            {
                return null;
            }
            for (int i = 0; i < panes.Count; i++)
            {
                Dictionary<string, object> pane = panes[i] as Dictionary<string, object>;
                if (pane == null || !GetBool(pane, "active"))
                {
                    continue;
                }
                Dictionary<string, object> loc = GetDict(pane, "location");
                if (loc != null && string.Equals(GetString(loc, "kind"), "folder", StringComparison.Ordinal))
                {
                    string path = GetString(loc, "path");
                    return string.IsNullOrEmpty(path) ? null : path;
                }
            }
            return null;
        }

        internal static string Ask(IntPtr targetHwnd, string requestJson)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(requestJson);
            ReplyReceiver receiver = new ReplyReceiver();
            GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                COPYDATASTRUCT cds = new COPYDATASTRUCT();
                cds.dwData = COPYDATA_MAGIC;
                cds.cbData = bytes.Length;
                cds.lpData = handle.AddrOfPinnedObject();

                // Must NOT pass SMTO_BLOCK: Arke sends the reply WM_COPYDATA synchronously back to
                // receiver.Handle before returning, so this thread must dispatch incoming sent messages.
                IntPtr result;
                IntPtr ok = SendMessageTimeoutW(
                    targetHwnd,
                    WM_COPYDATA,
                    receiver.Handle,
                    ref cds,
                    SMTO_ABORTIFHUNG,
                    TIMEOUT_MS,
                    out result);
                if (ok == IntPtr.Zero)
                {
                    return null;
                }
                return receiver.Reply;
            }
            finally
            {
                handle.Free();
                receiver.DestroyHandle();
            }
        }

        private static bool TryParseHexHwnd(string text, out long value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            string hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? text.Substring(2)
                : text;
            return long.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        private static Dictionary<string, object> GetDict(Dictionary<string, object> map, string key)
        {
            object val;
            if (map != null && map.TryGetValue(key, out val))
            {
                return val as Dictionary<string, object>;
            }
            return null;
        }

        private static ArrayList GetArray(Dictionary<string, object> map, string key)
        {
            object val;
            if (map != null && map.TryGetValue(key, out val))
            {
                object[] arr = val as object[];
                if (arr != null)
                {
                    return new ArrayList(arr);
                }
                return val as ArrayList;
            }
            return null;
        }

        private static string GetString(Dictionary<string, object> map, string key)
        {
            object val;
            if (map != null && map.TryGetValue(key, out val))
            {
                return val as string;
            }
            return null;
        }

        private static bool GetBool(Dictionary<string, object> map, string key)
        {
            object val;
            if (map != null && map.TryGetValue(key, out val) && val is bool)
            {
                return (bool)val;
            }
            return false;
        }

        private sealed class ReplyReceiver : NativeWindow
        {
            public string Reply;

            public ReplyReceiver()
            {
                CreateParams cp = new CreateParams();
                cp.Parent = HWND_MESSAGE;
                CreateHandle(cp);
                // Allow replies from a non-elevated Arke window even if Listary runs elevated.
                ChangeWindowMessageFilterEx(Handle, (uint)WM_COPYDATA, MSGFLT_ALLOW, IntPtr.Zero);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_COPYDATA && m.LParam != IntPtr.Zero)
                {
                    COPYDATASTRUCT cds = (COPYDATASTRUCT)Marshal.PtrToStructure(m.LParam, typeof(COPYDATASTRUCT));
                    if (cds.dwData == COPYDATA_MAGIC && cds.cbData > 0 && cds.lpData != IntPtr.Zero)
                    {
                        byte[] buf = new byte[cds.cbData];
                        Marshal.Copy(cds.lpData, buf, 0, cds.cbData);
                        Reply = Encoding.UTF8.GetString(buf);
                        m.Result = new IntPtr(1);
                        return;
                    }
                }
                base.WndProc(ref m);
            }
        }
    }
}
