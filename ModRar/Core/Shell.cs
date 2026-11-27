using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ModRar.Core
{
    /// <summary>
    /// Explorer integration: right-click menus, file associations and "Open with".
    /// Uses plain registry verbs (no DLL loaded into Explorer = nothing locked, nothing to crash, easy to remove).
    /// Everything written here is listed in <see cref="Unregister"/> so uninstalling leaves no trace.
    /// Needs administrator rights (machine-wide keys) – the installer runs elevated.
    /// </summary>
    public static class Shell
    {
        public const string ProgId = "ModRar.Archive";
        const string Classes = @"Software\Classes";
        const string AppKey = @"Software\ModRar";

        static RegistryKey HKLM => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        public static bool IsRegistered
        {
            get
            {
                try { using (var k = HKLM.OpenSubKey(Classes + @"\*\shell\ModRar")) return k != null; }
                catch { return false; }
            }
        }

        public static bool IsAssociated
        {
            get
            {
                try { using (var k = HKLM.OpenSubKey(Classes + @"\" + ProgId)) return k != null; }
                catch { return false; }
            }
        }

        static string Cmd(string exe, string verb) => "\"" + exe + "\" " + verb + " \"%1\"";

        static void Verb(RegistryKey parent, string id, string title, string exe, string arg, string icon = null)
        {
            using (var k = parent.CreateSubKey(id))
            {
                k.SetValue("MUIVerb", title);
                k.SetValue("Icon", icon ?? ("\"" + exe + "\",0"));
                k.SetValue("MultiSelectModel", "Player");
                using (var c = k.CreateSubKey("command")) c.SetValue("", Cmd(exe, arg));
            }
        }

        static void Cascade(RegistryKey root, string path, string title, string exe, Action<RegistryKey> fill)
        {
            using (var k = root.CreateSubKey(path))
            {
                k.SetValue("MUIVerb", title);
                k.SetValue("Icon", "\"" + exe + "\",0");
                k.SetValue("SubCommands", "");
                using (var sh = k.CreateSubKey("shell")) fill(sh);
            }
        }

        /// <summary>Adds the right-click menus (and, if <paramref name="associate"/>, file associations).</summary>
        public static void Register(string exe, bool contextMenu, bool associate)
        {
            using (var hklm = HKLM)
            {
                RemoveMenus(hklm);
                if (contextMenu)
                {
                    // any file / any folder → compress
                    foreach (var target in new[] { @"\*\shell\ModRar", @"\Directory\shell\ModRar" })
                        Cascade(hklm, Classes + target, "ModRar", exe, sh =>
                        {
                            Verb(sh, "01add", Loc.T("ctx.add"), exe, "--compress");
                            Verb(sh, "02add7z", Loc.T("ctx.add7z"), exe, "--add7z");
                            Verb(sh, "03addzip", Loc.T("ctx.addzip"), exe, "--addzip");
                        });
                    // archives → extract
                    foreach (var ext in Fmt.Associate.Concat(new[] { ".iso" }))
                        Cascade(hklm, Classes + @"\SystemFileAssociations\" + ext + @"\shell\ModRar.Extract", Loc.T("ctx.extractMenu"), exe, sh =>
                        {
                            Verb(sh, "01open", Loc.T("ctx.open"), exe, "--open");
                            Verb(sh, "02here", Loc.T("ctx.here"), exe, "--extract-here");
                            Verb(sh, "03folder", Loc.T("ctx.folder"), exe, "--extract-folder");
                            Verb(sh, "04to", Loc.T("ctx.to"), exe, "--extract-to");
                            Verb(sh, "05test", Loc.T("ctx.test"), exe, "--test");
                        });
                }

                // "Open with" + Default apps (always, so ModRar can be chosen)
                using (var app = hklm.CreateSubKey(Classes + @"\Applications\ModRar.exe"))
                {
                    app.SetValue("FriendlyAppName", "ModRar");
                    using (var c = app.CreateSubKey(@"shell\open\command")) c.SetValue("", Cmd(exe, "--open"));
                    using (var st = app.CreateSubKey("SupportedTypes")) foreach (var ext in Fmt.Associate) st.SetValue(ext, "");
                }
                using (var ap = hklm.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\ModRar.exe"))
                {
                    ap.SetValue("", exe);
                    ap.SetValue("Path", Path.GetDirectoryName(exe));
                }

                if (associate)
                {
                    using (var p = hklm.CreateSubKey(Classes + @"\" + ProgId))
                    {
                        p.SetValue("", Loc.T("ctx.progid"));
                        p.SetValue("FriendlyTypeName", Loc.T("ctx.progid"));
                        using (var i = p.CreateSubKey("DefaultIcon")) i.SetValue("", "\"" + exe + "\",0");
                        using (var c = p.CreateSubKey(@"shell\open\command")) c.SetValue("", Cmd(exe, "--open"));
                    }
                    using (var cap = hklm.CreateSubKey(AppKey + @"\Capabilities"))
                    {
                        cap.SetValue("ApplicationName", "ModRar");
                        cap.SetValue("ApplicationDescription", Loc.T("app.desc"));
                        cap.SetValue("ApplicationIcon", "\"" + exe + "\",0");
                        using (var fa = cap.CreateSubKey("FileAssociations")) foreach (var ext in Fmt.Associate) fa.SetValue(ext, ProgId);
                    }
                    using (var ra = hklm.CreateSubKey(@"Software\RegisteredApplications")) ra.SetValue("ModRar", AppKey + @"\Capabilities");

                    var took = new List<string>();
                    foreach (var ext in Fmt.Associate)
                    {
                        using (var e = hklm.CreateSubKey(Classes + @"\" + ext))
                        {
                            using (var ow = e.CreateSubKey("OpenWithProgids")) ow.SetValue(ProgId, new byte[0], RegistryValueKind.None);
                            // no program handles this type yet → ModRar becomes its default (never steals from WinRAR / 7-Zip)
                            var cur = e.GetValue("") as string;
                            if (string.IsNullOrEmpty(cur) || cur == ProgId) { e.SetValue("", ProgId); took.Add(ext); }
                        }
                    }
                    using (var a = hklm.CreateSubKey(AppKey)) a.SetValue("TookOver", took.ToArray(), RegistryValueKind.MultiString);
                }
            }
            Native.NotifyAssocChanged();
        }

        static void RemoveMenus(RegistryKey hklm)
        {
            Del(hklm, Classes + @"\*\shell\ModRar");
            Del(hklm, Classes + @"\Directory\shell\ModRar");
            foreach (var ext in Fmt.Associate.Concat(new[] { ".iso" }))
                Del(hklm, Classes + @"\SystemFileAssociations\" + ext + @"\shell\ModRar.Extract");
        }

        /// <summary>Removes everything <see cref="Register"/> wrote.</summary>
        public static void Unregister()
        {
            try
            {
                using (var hklm = HKLM)
                {
                    RemoveMenus(hklm);
                    string[] took = new string[0];
                    using (var a = hklm.OpenSubKey(AppKey)) if (a?.GetValue("TookOver") is string[] t) took = t;
                    foreach (var ext in Fmt.Associate)
                    {
                        using (var e = hklm.OpenSubKey(Classes + @"\" + ext, true))
                        {
                            if (e == null) continue;
                            using (var ow = e.OpenSubKey("OpenWithProgids", true)) { try { ow?.DeleteValue(ProgId, false); } catch { } }
                            if ((e.GetValue("") as string) == ProgId)
                            {
                                try { e.DeleteValue("", false); } catch { }
                                // we created this key ourselves and nothing else is inside → remove it
                                if (took.Contains(ext) && e.SubKeyCount <= 1 && e.ValueCount == 0)
                                {
                                    bool emptyOw;
                                    using (var ow = e.OpenSubKey("OpenWithProgids")) emptyOw = ow == null || ow.ValueCount == 0;
                                    if (emptyOw) { e.Close(); Del(hklm, Classes + @"\" + ext); }
                                }
                            }
                        }
                    }
                    Del(hklm, Classes + @"\" + ProgId);
                    Del(hklm, Classes + @"\Applications\ModRar.exe");
                    Del(hklm, @"Software\Microsoft\Windows\CurrentVersion\App Paths\ModRar.exe");
                    using (var ra = hklm.OpenSubKey(@"Software\RegisteredApplications", true)) { try { ra?.DeleteValue("ModRar", false); } catch { } }
                    Del(hklm, AppKey);
                }
                // per-user leftovers Explorer creates by itself ("Open with" history)
                using (var hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                {
                    foreach (var ext in Fmt.Associate)
                    {
                        using (var ow = hkcu.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\OpenWithProgids", true))
                            try { ow?.DeleteValue(ProgId, false); } catch { }
                        using (var ol = hkcu.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\OpenWithList", true))
                        {
                            if (ol == null) continue;
                            foreach (var name in ol.GetValueNames())
                                if (string.Equals(ol.GetValue(name) as string, "ModRar.exe", StringComparison.OrdinalIgnoreCase)) try { ol.DeleteValue(name, false); } catch { }
                        }
                    }
                    Del(hkcu, @"Software\Classes\Applications\ModRar.exe");
                    Del(hkcu, @"Software\ModRar");
                }
            }
            catch { }
            Native.NotifyAssocChanged();
        }

        static void Del(RegistryKey root, string path)
        {
            try { root.DeleteSubKeyTree(path, false); } catch { }
        }

        // ------------------------------------------------------------------ Windows 11: classic right-click menu
        const string ClassicMenuKey = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";

        /// <summary>Windows 11 hides app menus under "Show more options". This (per user, reversible) switch shows the full menu directly.</summary>
        public static bool ClassicMenu
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(ClassicMenuKey + @"\InprocServer32")) return k != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    if (value)
                    {
                        using (var k = Registry.CurrentUser.CreateSubKey(ClassicMenuKey + @"\InprocServer32")) k.SetValue("", "");
                        // remember that ModRar switched it on, so uninstalling switches it off again
                        using (var m = Registry.CurrentUser.CreateSubKey(@"Software\ModRar")) m.SetValue("ClassicMenuByModRar", 1, RegistryValueKind.DWord);
                    }
                    else
                    {
                        Registry.CurrentUser.DeleteSubKeyTree(ClassicMenuKey, false);
                        using (var m = Registry.CurrentUser.OpenSubKey(@"Software\ModRar", true)) m?.DeleteValue("ClassicMenuByModRar", false);
                    }
                }
                catch { }
            }
        }
    }

    /// <summary>Creates .lnk shortcuts (Start menu / desktop).</summary>
    public static class ShellLink
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder f, int cch, IntPtr fd, uint flags);
            void GetIDList(out IntPtr ppidl);
            void SetIDList(IntPtr pidl);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder s, int cch);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder s, int cch);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder s, int cch);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short h);
            void SetHotkey(short h);
            void GetShowCmd(out int c);
            void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder s, int cch, out int i);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r);
            void Resolve(IntPtr hwnd, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }

        [ComImport, Guid("0000010b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPersistFile
        {
            void GetClassID(out Guid id);
            [PreserveSig] int IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string f, uint mode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string f, [MarshalAs(UnmanagedType.Bool)] bool remember);
            void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string f);
            void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string f);
        }

        public static void Create(string lnk, string target, string description)
        {
            var link = (IShellLinkW)new CShellLink();
            link.SetPath(target);
            link.SetWorkingDirectory(Path.GetDirectoryName(target));
            link.SetIconLocation(target, 0);
            link.SetDescription(description);
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            ((IPersistFile)link).Save(lnk, true);
            Marshal.FinalReleaseComObject(link);
        }
    }
}
