// ZaloMover.cs — C# 5 / .NET Framework 4.x / Windows 10-11
// Build: build.bat (uses csc.exe bundled with Windows, no SDK needed)
// Chuyen du lieu Zalo sang o khac (copy -> kiem tra -> doi ten -Old -> junction).
// Sau khi Zalo mo duoc tu vi tri moi, hoi xoa thu muc -Old de giai phong o C.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ZaloMover
{
    public class Item
    {
        public string Name;
        public string Dir;
        public string OldPath { get { return Dir + "-Old"; } }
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

        // target = duong dan tren o moi (null neu khong biet)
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
            for (int i = 0; i < 30 && Process.GetProcessesByName("Zalo").Length > 0; i++) System.Threading.Thread.Sleep(200);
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

            RemoveTree(baseDir);
            return fails;
        }
    }

    public class MainForm : Form
    {
        readonly Item[] items = Core.BuildItems();
        ComboBox cmb;
        Button btnMove, btnDelete, btnRestore;
        Label lblInfo, lblHint;
        TextBox log;
        Timer timer;
        bool zaloSeen;

        public MainForm()
        {
            Text = "Zalo Mover";
            ClientSize = new Size(660, 560);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 9);

            lblInfo = new Label { Location = new Point(14, 10), Size = new Size(632, 46) };
            Controls.Add(lblInfo);

            Controls.Add(new Label { Text = "Chọn ổ đích:", Location = new Point(14, 66), Size = new Size(80, 22) });

            cmb = new ComboBox { Location = new Point(100, 64), Size = new Size(546, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            cmb.SelectedIndexChanged += delegate { UpdateState(); };
            Controls.Add(cmb);

            btnMove = new Button { Text = "Chuyển sang ổ mới", Location = new Point(14, 100), Size = new Size(200, 34) };
            btnMove.Click += delegate { OnMove(); };
            Controls.Add(btnMove);

            btnDelete = new Button { Text = "Xoá bản cũ (-Old)", Location = new Point(224, 100), Size = new Size(200, 34) };
            btnDelete.Click += delegate { OnDeleteOld(); };
            Controls.Add(btnDelete);

            btnRestore = new Button { Text = "Khôi phục về chỗ cũ", Location = new Point(434, 100), Size = new Size(212, 34) };
            btnRestore.Click += delegate { OnRestore(); };
            Controls.Add(btnRestore);

            lblHint = new Label { Location = new Point(14, 144), Size = new Size(632, 40), ForeColor = Color.FromArgb(0, 90, 160) };
            Controls.Add(lblHint);

            log = new TextBox
            {
                Location = new Point(14, 190),
                Size = new Size(632, 356),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(24, 24, 24),
                ForeColor = Color.Gainsboro,
                Font = new Font("Consolas", 9)
            };
            Controls.Add(log);

            timer = new Timer { Interval = 1000 };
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

            string where = linked.Length > 0 ? FindTarget(linked[0]) : null;
            string whereTxt = where != null ? "Đang lưu tại: " + where : (linked.Length > 0 ? "Đang lưu tại ổ khác." : "Đang lưu tại ổ C (mặc định).");
            lblInfo.Text = "Tìm thấy " + present.Length + "/5 thư mục Zalo: " + string.Join(", ", present.Select(i => i.Name)) + "\r\n" + whereTxt;

            btnMove.Enabled = present.Length > 0 && linked.Length == 0 && cmb.SelectedIndex >= 0;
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
                lblHint.Text = "Chọn ổ đích rồi bấm \"Chuyển sang ổ mới\". Tool tự tắt Zalo, sao chép, đối chiếu số file rồi mới tạo liên kết.";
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

        void OnMove()
        {
            try
            {
                if (!ConfirmZaloClosed()) { Log("Huỷ: Zalo vẫn đang chạy."); return; }
                string drive = cmb.SelectedItem.ToString().Substring(0, 1);
                string root = drive + ":\\Zalo";
                var work = Present().Where(i => !Core.IsLink(i.Dir)).ToArray();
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
