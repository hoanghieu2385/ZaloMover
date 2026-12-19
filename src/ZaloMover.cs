// ZaloMover.cs — C# 5 / .NET Framework 4.x / Windows 10-11
// Build: build.bat (uses csc.exe bundled with Windows, no SDK needed)
// Chuyen du lieu Zalo sang o khac (copy -> kiem tra -> doi ten -Old -> junction).
// Tinh nang: chon thu muc can chuyen, tao/ sua loi tat (Desktop, Start Menu),
// sau khi Zalo mo duoc tu vi tri moi thi hoi xoa thu muc -Old.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ZaloMover
{
    public class Item
    {
        public string Name;
        public string Dir;
        public string OldPath { get { return Dir + "-Old"; } }
    }

    public static class Shortcuts
    {
        public static string ZaloExe
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Zalo\Zalo.exe"); }
        }
        public static string DesktopLnk
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Zalo.lnk"); }
        }
        public static string StartMenuLnk
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Zalo.lnk"); }
        }

        public static string ReadTarget(string lnk)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic s = sh.CreateShortcut(lnk);
                return (string)s.TargetPath;
            }
            catch { return null; }
        }

        public static bool Write(string lnk, string exe)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(lnk));
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic s = sh.CreateShortcut(lnk);
                s.TargetPath = exe;
                s.WorkingDirectory = Path.GetDirectoryName(exe);
                s.IconLocation = exe + ",0";
                s.Save();
                return true;
            }
            catch { return false; }
        }

        // Loi tat Zalo luon tro ve duong dan goc tren o C (%%LOCALAPPDATA%%\Programs\Zalo\Zalo.exe),
        // vi du lieu da duoc lien ket (junction) nen luon chay duoc du o that nam o dau.
        // Ham nay sua moi loi tat Zalo tro sai (vd: tro D:\Zalo\... sau khi khoi phuc) hoac broken.
        public static int RepairBroken(Action<string> log)
        {
            string exe = ZaloExe;
            if (!File.Exists(exe)) return 0;
            var cand = new List<string>();
            foreach (var dir in new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar")
            })
            {
                if (!Directory.Exists(dir)) continue;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(dir, "*.lnk", SearchOption.AllDirectories))
                        if (Path.GetFileName(f).IndexOf("Zalo", StringComparison.OrdinalIgnoreCase) >= 0) cand.Add(f);
                }
                catch { }
            }
            int repaired = 0;
            foreach (var lnk in cand)
            {
                string tgt = ReadTarget(lnk);
                if (string.Equals(tgt, exe, StringComparison.OrdinalIgnoreCase)) continue;
                if (Write(lnk, exe)) { repaired++; log("Đã sửa lối tắt: " + lnk); }
            }
            return repaired;
        }
    }

    public static class Core
    {
        public static Item[] BuildItems()
        {
            return new[]
            {
                new Item { Name = "ZaloData", Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZaloData") },
                new Item { Name = "Zalo", Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Zalo") },
                new Item { Name = "zalo-updater", Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "zalo-updater") },
                new Item { Name = "ZaloPC", Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZaloPC") },
                new Item { Name = "Zalo Received Files", Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Zalo Received Files") }
            };
        }

        public static bool IsLink(string p)
        {
            try
            {
                var di = new DirectoryInfo(p);
                return di.Exists && (di.Attributes & FileAttributes.ReparsePoint) != 0;
            }
            catch { return false; }
        }

        public static int CountFiles(string p)
        {
            try { return Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Count(); }
            catch { return 0; }
        }

        public static long DirBytes(string p)
        {
            try { return Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Sum(f => { try { return new FileInfo(f).Length; } catch { return 0L; } }); }
            catch { return 0; }
        }

        public static int RunHidden(string file, string args, out string output)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                output = (o + e).Trim();
                return p.ExitCode;
            }
        }

        public static int Robocopy(string src, string dst, out string output)
        {
            return RunHidden("robocopy.exe", "\"" + src + "\" \"" + dst + "\" /E /COPY:DAT /R:1 /W:1 /NFL /NDL /NJH /NJS /NP", out output);
        }

        public static bool RemoveTree(string p)
        {
            if (!Directory.Exists(p)) return true;
            string o;
            RunHidden("cmd.exe", "/c rd /s /q \"" + p + "\"", out o);
            return !Directory.Exists(p);
        }

        public static bool MoveItem(Item it, string root, Action<string> log)
        {
            string dst = Path.Combine(root, it.Name);
            string src = it.Dir;
            string old = it.OldPath;

            if (IsLink(src)) { log("  " + it.Name + ": da la lien ket, bo qua."); return true; }
            if (!Directory.Exists(src)) { log("  " + it.Name + ": khong co, bo qua."); return true; }
            if (Directory.Exists(dst)) { log("  LOI " + it.Name + ": " + dst + " da ton tai."); return false; }
            if (Directory.Exists(old)) { log("  LOI " + it.Name + ": ban cu " + old + " con ton tai."); return false; }

            log("  " + it.Name + ": dang sao chep...");
            string o;
            int rc = Robocopy(src, dst, out o);
            if (rc >= 8) { log("  LOI " + it.Name + ": robocopy ma " + rc + "."); return false; }

            int n1 = CountFiles(src);
            int n2 = CountFiles(dst);
            if (n2 < n1) { log("  LOI " + it.Name + ": " + n1 + " file nguon / " + n2 + " file dich."); return false; }

            try { Directory.Move(src, old); }
            catch (Exception ex) { log("  LOI " + it.Name + ": khong doi ten duoc: " + ex.Message); return false; }

            RunHidden("cmd.exe", "/c mklink /J \"" + src + "\" \"" + dst + "\"", out o);
            if (!IsLink(src))
            {
                log("  LOI " + it.Name + ": khong tao duoc lien ket, tra lai ten cu.");
                try { Directory.Move(old, src); } catch { }
                return false;
            }
            log("  " + it.Name + ": xong (" + n2 + " file).");
            return true;
        }

        public static bool DeleteOld(Item it, Action<string> log)
        {
            string old = it.OldPath;
            if (!Directory.Exists(old)) return true;
            if (!RemoveTree(old)) { log("  LOI: khong xoa duoc " + old); return false; }
            log("  " + it.Name + ": da xoa ban cu.");
            return true;
        }

        public static bool RestoreItem(Item it, string target, Action<string> log)
        {
            string src = it.Dir;
            string old = it.OldPath;
            if (!IsLink(src)) { log("  " + it.Name + ": khong phai lien ket, bo qua."); return true; }

            string o;
            RunHidden("cmd.exe", "/c rmdir \"" + src + "\"", out o);

            if (Directory.Exists(old))
            {
                try { Directory.Move(old, src); log("  " + it.Name + ": da tra ve ban goc."); }
                catch (Exception ex) { log("  LOI " + it.Name + ": " + ex.Message); return false; }
            }
            else if (target != null && Directory.Exists(target))
            {
                log("  " + it.Name + ": chep nguoc tu " + target + "...");
                int rc = Robocopy(target, src, out o);
                if (rc >= 8) { log("  LOI " + it.Name + ": robocopy ma " + rc + "."); return false; }
                if (CountFiles(src) < CountFiles(target)) { log("  LOI " + it.Name + ": chep nguoc thieu file."); return false; }
                log("  " + it.Name + ": da khoi phuc.");
            }
            else
            {
                log("  LOI " + it.Name + ": mat ca dich lan ban cu!");
                return false;
            }

            if (target != null && Directory.Exists(target)) RemoveTree(target);
            return true;
        }

        public static bool ZaloWindowOpen()
        {
            foreach (var p in Process.GetProcessesByName("Zalo"))
            {
                try { if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(p.MainWindowTitle)) return true; }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            return false;
        }

        public static void KillZalo()
        {
            foreach (var p in Process.GetProcessesByName("Zalo"))
            {
                try { p.Kill(); } catch { }
            }
            for (int i = 0; i < 30 && Process.GetProcessesByName("Zalo").Length > 0; i++) Thread.Sleep(200);
        }

        // ------------------------------------------------------------ selftest
        public static int SelfTest()
        {
            string baseDir = Path.Combine(Path.GetTempPath(), "ZaloMoverSelfTest");
            RemoveTree(baseDir);
            string src = Path.Combine(baseDir, @"src\ZaloData");
            string root = Path.Combine(baseDir, "target");
            Directory.CreateDirectory(Path.Combine(src, "sub"));
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(src, "a.txt"), "hello");
            File.WriteAllText(Path.Combine(src, @"sub\b.bin"), "world");
            var it = new Item { Name = "ZaloData", Dir = src };
            Action<string> log = delegate(string m) { Console.WriteLine(m); };

            int fails = 0;
            Action<string, bool> check = delegate(string name, bool ok)
            {
                Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
                if (!ok) fails++;
            };

            check("move ok", MoveItem(it, root, log));
            check("link created", IsLink(src));
            check("old kept", CountFiles(it.OldPath) == 2);
            check("target copied", CountFiles(Path.Combine(root, "ZaloData")) == 2);
            check("delete old", DeleteOld(it, log));
            check("old gone", !Directory.Exists(it.OldPath));
            check("restore", RestoreItem(it, Path.Combine(root, "ZaloData"), log));
            check("real dir back", Directory.Exists(src) && !IsLink(src));
            check("content intact", CountFiles(src) == 2 && File.ReadAllText(Path.Combine(src, "a.txt")) == "hello");
            check("target cleaned", !Directory.Exists(Path.Combine(root, "ZaloData")));

            string lnk = Path.Combine(baseDir, "test.lnk");
            string fakeExe = Path.Combine(baseDir, "fake.exe");
            File.WriteAllText(fakeExe, "x");
            check("shortcut write", Shortcuts.Write(lnk, fakeExe));
            check("shortcut read", string.Equals(Shortcuts.ReadTarget(lnk), fakeExe, StringComparison.OrdinalIgnoreCase));

            RemoveTree(baseDir);
            return fails;
        }
    }

    public class MainForm : Form
    {
        readonly Item[] items = Core.BuildItems();
        CheckBox[] chkItems;
        CheckBox chkDesktop, chkStart;
        ComboBox cmb;
        Button btnMove, btnDelete, btnRestore;
        Label lblInfo, lblHint;
        TextBox log;
        System.Windows.Forms.Timer timer;
        bool zaloSeen;

        public MainForm()
        {
            Text = "Zalo Mover";
            ClientSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 11);

            lblInfo = new Label { Location = new Point(16, 12), Size = new Size(688, 52) };
            Controls.Add(lblInfo);

            var grpItems = new GroupBox { Text = "Thư mục sẽ chuyển", Location = new Point(16, 70), Size = new Size(420, 166) };
            Controls.Add(grpItems);
            chkItems = new CheckBox[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var c = new CheckBox { Location = new Point(16, 26 + i * 27), Size = new Size(392, 26), Text = items[i].Name, Checked = true };
                chkItems[i] = c;
                grpItems.Controls.Add(c);
            }

            var grpShort = new GroupBox { Text = "Tạo lối tắt", Location = new Point(448, 70), Size = new Size(256, 166) };
            Controls.Add(grpShort);
            chkDesktop = new CheckBox { Location = new Point(16, 26), Size = new Size(228, 26), Text = "Desktop", Checked = true };
            chkStart = new CheckBox { Location = new Point(16, 58), Size = new Size(228, 26), Text = "Start Menu", Checked = true };
            grpShort.Controls.Add(chkDesktop);
            grpShort.Controls.Add(chkStart);
            grpShort.Controls.Add(new Label { Location = new Point(16, 96), Size = new Size(228, 60), ForeColor = Color.Gray, Font = new Font("Segoe UI", 9),
                Text = "Lối tắt luôn trỏ về chỗ cũ trên ổ C (qua liên kết), khôi phục không bị hỏng." });

            Controls.Add(new Label { Text = "Ổ đích:", Location = new Point(16, 250), Size = new Size(80, 28) });
            cmb = new ComboBox { Location = new Point(104, 248), Size = new Size(600, 30), DropDownStyle = ComboBoxStyle.DropDownList };
            cmb.SelectedIndexChanged += delegate { UpdateState(); };
            Controls.Add(cmb);

            btnMove = new Button { Text = "Chuyển sang ổ mới", Location = new Point(16, 292), Size = new Size(220, 46), Font = new Font("Segoe UI", 11, FontStyle.Bold) };
            btnMove.Click += delegate { OnMove(); };
            Controls.Add(btnMove);

            btnDelete = new Button { Text = "Xoá bản cũ (-Old)", Location = new Point(248, 292), Size = new Size(220, 46), Font = new Font("Segoe UI", 11, FontStyle.Bold) };
            btnDelete.Click += delegate { OnDeleteOld(); };
            Controls.Add(btnDelete);

            btnRestore = new Button { Text = "Khôi phục về chỗ cũ", Location = new Point(480, 292), Size = new Size(224, 46), Font = new Font("Segoe UI", 11, FontStyle.Bold) };
            btnRestore.Click += delegate { OnRestore(); };
            Controls.Add(btnRestore);

            lblHint = new Label { Location = new Point(16, 348), Size = new Size(688, 44), ForeColor = Color.FromArgb(0, 90, 160) };
            Controls.Add(lblHint);

            log = new TextBox
            {
                Location = new Point(16, 398),
                Size = new Size(688, 106),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(24, 24, 24),
                ForeColor = Color.Gainsboro,
                Font = new Font("Consolas", 9)
            };
            Controls.Add(log);

            timer = new System.Windows.Forms.Timer { Interval = 1000 };
            timer.Tick += delegate { OnTick(); };
            timer.Start();
        }

        void Log(string msg)
        {
            log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + "\r\n");
            log.SelectionStart = log.TextLength;
            log.ScrollToCaret();
            Application.DoEvents();
        }

        Item[] Present() { return items.Where(i => Directory.Exists(i.Dir) || Directory.Exists(i.OldPath)).ToArray(); }
        Item[] Linked() { return items.Where(i => Core.IsLink(i.Dir)).ToArray(); }
        Item[] Olds() { return items.Where(i => Directory.Exists(i.OldPath)).ToArray(); }

        string FindTarget(Item it)
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady) continue;
                    string t = Path.Combine(Path.Combine(d.RootDirectory.FullName, "Zalo"), it.Name);
                    if (Directory.Exists(t) && !Core.IsLink(t)) return t;
                }
                catch { }
            }
            return null;
        }

        void UpdateState()
        {
            var present = Present();
            var linked = Linked();
            var olds = Olds();

            int enabledChecked = 0;
            for (int i = 0; i < items.Length; i++)
            {
                bool exists = Directory.Exists(items[i].Dir) || Directory.Exists(items[i].Dir + "-Old");
                bool isLink = Core.IsLink(items[i].Dir);
                chkItems[i].Visible = exists;
                chkItems[i].Enabled = exists && !isLink;
                chkItems[i].Text = items[i].Name + (isLink ? "  (đang liên kết)" : "");
                if (isLink) chkItems[i].Checked = true;
                if (exists && !isLink && chkItems[i].Checked) enabledChecked++;
            }

            string where = linked.Length > 0 ? FindTarget(linked[0]) : null;
            string whereTxt = where != null ? "Đang lưu tại: " + where : (linked.Length > 0 ? "Đang lưu tại ổ khác." : "Đang lưu tại ổ C (mặc định).");
            lblInfo.Text = "Tìm thấy " + present.Length + "/5 thư mục Zalo: " + string.Join(", ", present.Select(i => i.Name)) + "\r\n" + whereTxt;

            btnMove.Enabled = linked.Length == 0 && enabledChecked > 0 && cmb.SelectedIndex >= 0;
            btnDelete.Enabled = linked.Length > 0 && olds.Length > 0 && zaloSeen;
            btnRestore.Enabled = linked.Length > 0;

            if (linked.Length > 0 && olds.Length > 0 && !zaloSeen)
                lblHint.Text = "Bước 2: mở Zalo, đăng nhập, kiểm tra tin nhắn và file. Khi cửa sổ Zalo hiện lên, tool sẽ hỏi xoá bản cũ.";
            else if (linked.Length > 0 && olds.Length > 0 && zaloSeen)
                lblHint.Text = "Zalo đã chạy được từ vị trí mới. Bấm \"Xoá bản cũ (-Old)\" để giải phóng ổ C.";
            else if (linked.Length > 0 && olds.Length == 0)
                lblHint.Text = "Đã chuyển xong, không còn bản cũ. Nếu cần quay lại ổ C thì bấm \"Khôi phục về chỗ cũ\".";
            else if (olds.Length > 0 && linked.Length == 0)
                lblHint.Text = "Có bản cũ (-Old) sót lại trên ổ C và Zalo chưa có liên kết. Bấm \"Khôi phục về chỗ cũ\" để trả lại.";
            else
                lblHint.Text = "Chọn thư mục và ổ đích rồi bấm \"Chuyển sang ổ mới\". Tool tự tắt Zalo, sao chép, đối chiếu số file rồi mới tạo liên kết.";
        }

        void OnTick()
        {
            if (!zaloSeen && Linked().Length > 0 && Olds().Length > 0 && Core.ZaloWindowOpen())
            {
                zaloSeen = true;
                Log("Zalo đang chạy được từ vị trí mới.");
                UpdateState();
                var r = MessageBox.Show(this,
                    "Zalo đã mở được từ vị trí mới.\n\nXoá các thư mục Zalo cũ (-Old) trên ổ C để giải phóng dung lượng?",
                    "Đã mở được Zalo", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes) DoDeleteOld();
                return;
            }
            UpdateState();
        }

        bool ConfirmZaloClosed()
        {
            if (Process.GetProcessesByName("Zalo").Length == 0) return true;
            var r = MessageBox.Show(this, "Zalo đang chạy. Tool sẽ tắt Zalo để làm việc an toàn. Tiếp tục?",
                "Zalo đang chạy", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return false;
            Core.KillZalo();
            return Process.GetProcessesByName("Zalo").Length == 0;
        }

        void EnsureShortcuts()
        {
            string exe = Shortcuts.ZaloExe;
            if (!File.Exists(exe)) return;
            if (chkDesktop.Checked) Shortcuts.Write(Shortcuts.DesktopLnk, exe);
            if (chkStart.Checked) Shortcuts.Write(Shortcuts.StartMenuLnk, exe);
            Shortcuts.RepairBroken(Log);
        }

        void OnMove()
        {
            try
            {
                if (!ConfirmZaloClosed()) { Log("Huỷ: Zalo vẫn đang chạy."); return; }
                string drive = cmb.SelectedItem.ToString().Substring(0, 1);
                string root = drive + ":\\Zalo";
                var work = new List<Item>();
                for (int i = 0; i < items.Length; i++)
                    if (chkItems[i].Checked && chkItems[i].Enabled) work.Add(items[i]);

                long need = work.Sum(i => Core.DirBytes(i.Dir));
                long free = new DriveInfo(drive).AvailableFreeSpace;
                if (free < (long)(need * 1.1))
                {
                    Log("LỖI: ổ " + drive + ": còn " + (free / 1024.0 / 1024 / 1024).ToString("0.0") + " GB, cần ít nhất " + (need * 1.1 / 1024.0 / 1024 / 1024).ToString("0.0") + " GB.");
                    return;
                }
                Directory.CreateDirectory(root);
                Log("Bắt đầu chuyển sang " + root + " ...");
                bool allOk = true;
                foreach (var it in work)
                {
                    if (!Core.MoveItem(it, root, Log))
                    {
                        allOk = false;
                        Log("Dừng: có lỗi. Thư mục đã xong vẫn giữ liên kết, bản -Old còn để dự phòng.");
                        break;
                    }
                }
                EnsureShortcuts();
                zaloSeen = false;
                UpdateState();
                if (allOk)
                {
                    Log("Đã chuyển xong. Mở Zalo kiểm tra.");
                    MessageBox.Show(this,
                        "Đã chuyển xong dữ liệu Zalo!\n\nBây giờ mở Zalo kiểm tra tin nhắn và file. Khi Zalo chạy được, tool sẽ hỏi bạn có xoá bản cũ (-Old) không.",
                        "Đã chuyển xong", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex) { Log("LỖI: " + ex.Message); }
            UpdateState();
        }

        void DoDeleteOld()
        {
            var olds = Olds();
            if (olds.Length == 0) return;
            Log("Đang xoá bản cũ (-Old) ...");
            foreach (var it in olds) Core.DeleteOld(it, Log);
            Log("Xong.");
            UpdateState();
        }

        void OnDeleteOld()
        {
            var olds = Olds();
            if (olds.Length == 0) return;
            var r = MessageBox.Show(this,
                "Xoá vĩnh viễn " + olds.Length + " thư mục -Old trên ổ C?\nChỉ làm khi Zalo đã mở và dùng bình thường.",
                "Xoá bản cũ", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r == DialogResult.Yes) DoDeleteOld();
        }

        void OnRestore()
        {
            try
            {
                if (!ConfirmZaloClosed()) { Log("Huỷ: Zalo vẫn đang chạy."); return; }
                var linked = Linked();
                var r = MessageBox.Show(this,
                    "Khôi phục Zalo về ổ C (gỡ liên kết, trả dữ liệu về chỗ cũ)?\nBản sao trên ổ kia sẽ bị xoá sau khi khôi phục xong.",
                    "Khôi phục", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;
                Log("Đang khôi phục ...");
                foreach (var it in linked) Core.RestoreItem(it, FindTarget(it), Log);
                Shortcuts.RepairBroken(Log);
                Log("Đã khôi phục. Mở Zalo thử.");
            }
            catch (Exception ex) { Log("LỖI: " + ex.Message); }
            UpdateState();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            string sys = Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 1);
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                    if (d.Name.Substring(0, 1) == sys) continue;
                    if (d.AvailableFreeSpace < 1024L * 1024 * 1024) continue;
                    cmb.Items.Add(d.Name.Substring(0, 1) + ":  (trống " + (d.AvailableFreeSpace / 1024.0 / 1024 / 1024).ToString("0.0") + " GB)");
                }
                catch { }
            }
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
            Shortcuts.RepairBroken(Log);
            Log("Sẵn sàng.");
            UpdateState();
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return Core.SelfTest();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
