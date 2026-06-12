#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;

namespace MyStartupLauncher
{
    // --- データモデル ---
    public class LauncherItem
    {
        public string name { get; set; } = "";
        public string path { get; set; } = "";
        public string type { get; set; } = "file"; // "file" または "command"
        public bool enabled { get; set; } = false;
        public int x { get; set; } = 100;
        public int y { get; set; } = 100;
        public string bg { get; set; } = "#ffffff";

        [System.Text.Json.Serialization.JsonIgnore]
        internal int _tmp_x;
        [System.Text.Json.Serialization.JsonIgnore]
        internal int _tmp_y;
    }

    public partial class AppLauncherForm : Form
    {
        private static readonly string AppId = "mycompany.launcher.rocket.3.0";
        private string ConfigFile;
        private string LinksDir; // 自動追跡用ショートカット保存フォルダ
        private List<LauncherItem> items = new List<LauncherItem>();
        private HashSet<int> selectedIndices = new HashSet<int>();
        private Dictionary<int, Panel> itemWidgets = new Dictionary<int, Panel>();

        private Panel topPanel;
        private Panel workspace;
        private Panel bottomPanel;
        private Rectangle lassoRect = Rectangle.Empty;
        private Point lassoStart = Point.Empty;

        private int dragItemIndex = -1;
        private Point dragStartPos = Point.Empty;
        private bool isMoved = false;

        [DllImport("shell32.dll", SetLastError = true)]
        private static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);

        public AppLauncherForm()
        {
            try { SetCurrentProcessExplicitAppUserModelID(AppId); } catch { }

            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string baseName = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
            ConfigFile = Path.Combine(exeDir, $"{baseName}_config.json");
            LinksDir = Path.Combine(exeDir, ".links"); // 隠しフォルダとして定義

            InitializeComponentManual();
            LoadConfig();
            RefreshWorkspace();
        }

        private void InitializeComponentManual()
        {
            this.Text = $"マイ・スタートアップ・ランチャー ({Path.GetFileNameWithoutExtension(ConfigFile).Replace("_config", "")})";

            // --- アイコンの設定 ---
            try
            {
                string iconPath = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "ﾛｹｯﾄ.ico");
                if (File.Exists(iconPath)) this.Icon = new Icon(iconPath);
            }
            catch { }

            this.Size = new Size(1200, 900);
            this.WindowState = FormWindowState.Maximized;
            this.BackColor = Color.White;

            // --- 上部パネル ---
            topPanel = new Panel { Dock = DockStyle.Top, Height = 65, BackColor = Color.FromArgb(245, 245, 245) };

            var btnLaunch = new Button
            {
                Text = "🚀 チェック項目を一括起動",
                Size = new Size(320, 45),
                Location = new Point((this.ClientSize.Width - 320) / 2, 10),
                BackColor = ColorTranslator.FromHtml("#d0f0c0"),
                Font = new Font("Meiryo", 11, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Top
            };
            btnLaunch.Click += (s, e) => LaunchAll();

            var btnAdd = new Button
            {
                Text = "＋ 新規追加",
                Size = new Size(100, 30),
                Location = new Point(this.ClientSize.Width - 120, 15),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnAdd.Click += (s, e) => OpenItemDialog();

            var lblHint = new Label
            {
                Text = "※名前クリックで起動 / ドラッグで移動 / 余白ドラッグで範囲選択 / 右クリックで編集\n(ファイル移動時もWindowsが自動追跡します)",
                Font = new Font("Meiryo", 8),
                ForeColor = Color.FromArgb(136, 136, 136),
                AutoSize = true,
                Location = new Point(20, 15)
            };

            topPanel.Controls.Add(btnLaunch);
            topPanel.Controls.Add(btnAdd);
            topPanel.Controls.Add(lblHint);

            // --- メインワークスペース ---
            workspace = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, AutoScroll = true };
            workspace.MouseDown += OnWorkspaceMouseDown;
            workspace.MouseMove += OnWorkspaceMouseMove;
            workspace.MouseUp += OnWorkspaceMouseUp;
            workspace.Paint += (s, e) =>
            {
                if (lassoRect != Rectangle.Empty)
                    using (Pen pen = new Pen(Color.FromArgb(74, 144, 226)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                        e.Graphics.DrawRectangle(pen, lassoRect);
            };

            // --- 下部パネル ---
            bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 35, BackColor = Color.FromArgb(245, 245, 245) };
            var btnReset = new Button { Text = "設定リセット", Font = new Font("Meiryo", 8), Size = new Size(100, 25), Location = new Point(10, 5) };
            btnReset.Click += (s, e) => ResetConfig();

            var lblConfig = new Label
            {
                Text = $"Data: {Path.GetFileName(ConfigFile)}",
                Font = new Font("Meiryo", 7),
                ForeColor = Color.Gray,
                AutoSize = true,
                Location = new Point(this.ClientSize.Width - 250, 10),
                Anchor = AnchorStyles.Right
            };

            bottomPanel.Controls.Add(btnReset);
            bottomPanel.Controls.Add(lblConfig);

            this.Controls.Add(workspace);
            this.Controls.Add(topPanel);
            this.Controls.Add(bottomPanel);
        }

        private void CreateItemWidget(int index, LauncherItem item)
        {
            Color bgColor = ColorTranslator.FromHtml(item.bg ?? "#ffffff");
            Panel panel = new Panel
            {
                Location = new Point(item.x, item.y),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = bgColor,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(2),
                Tag = index
            };

            CheckBox chk = new CheckBox { Checked = item.enabled, AutoSize = true, Dock = DockStyle.Left, BackColor = bgColor };
            chk.CheckedChanged += (s, e) =>
            {
                item.enabled = chk.Checked;
                if (selectedIndices.Contains(index)) foreach (var idx in selectedIndices) items[idx].enabled = chk.Checked;
                SaveConfig();
            };

            Label lbl = new Label
            {
                Text = item.name,
                Font = new Font("Meiryo", 10),
                AutoSize = true,
                Dock = DockStyle.Fill,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(5, 0, 5, 0),
                BackColor = bgColor
            };

            // 各コントロールにイベント紐付け
            Control[] interactiveControls = { panel, lbl };
            foreach (var c in interactiveControls)
            {
                c.MouseDown += (s, e) => OnItemMouseDown(index, e);
                c.MouseMove += (s, e) => OnItemMouseMove(index, e);
                c.MouseUp += (s, e) => OnItemMouseUp(index, e);
                c.MouseClick += (s, e) => { if (e.Button == MouseButtons.Right) ShowContextMenu(index, Cursor.Position); };
            }

            panel.Controls.Add(lbl);
            panel.Controls.Add(chk);
            workspace.Controls.Add(panel);
            itemWidgets[index] = panel;
        }

        private void LaunchSingle(int index)
        {
            try
            {
                var item = items[index];
                string lnkPath = Path.Combine(LinksDir, $"{index}.lnk");

                // ファイル形式かつショートカットが存在すればそれを利用（自動追跡）
                if (item.type == "file" && File.Exists(lnkPath))
                {
                    Process.Start(new ProcessStartInfo(lnkPath) { UseShellExecute = true });
                }
                else if (item.type == "file")
                {
                    Process.Start(new ProcessStartInfo(item.path) { UseShellExecute = true });
                }
                else // command
                {
                    Process.Start(new ProcessStartInfo("cmd", $"/c {item.path}") { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
                }
            }
            catch (Exception ex) { MessageBox.Show($"起動エラー: {ex.Message}"); }
        }

        private void LaunchAll() { for (int i = 0; i < items.Count; i++) if (items[i].enabled) LaunchSingle(i); }

        private void SaveConfig()
        {
            try
            {
                // 1. 設定保存
                File.WriteAllText(ConfigFile, JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true }));

                // 2. 自動追跡用ショートカットの更新
                if (!Directory.Exists(LinksDir))
                {
                    var di = Directory.CreateDirectory(LinksDir);
                    di.Attributes = FileAttributes.Directory | FileAttributes.Hidden;
                }

                // 既存のリンクファイルを一旦クリア（インデックス整合性のため）
                foreach (var file in Directory.GetFiles(LinksDir, "*.lnk")) File.Delete(file);

                // ショートカット作成 (WScript.Shellを使用)
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);

                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].type == "file" && (File.Exists(items[i].path) || Directory.Exists(items[i].path)))
                    {
                        string lnkPath = Path.Combine(LinksDir, $"{i}.lnk");
                        var shortcut = shell.CreateShortcut(lnkPath);
                        shortcut.TargetPath = items[i].path;
                        shortcut.Save();
                    }
                }
            }
            catch { }
        }

        private void LoadConfig()
        {
            if (File.Exists(ConfigFile))
            {
                try { items = JsonSerializer.Deserialize<List<LauncherItem>>(File.ReadAllText(ConfigFile)); }
                catch { items = GetDefaultData(); }
            }
            else items = GetDefaultData();
        }

        private List<LauncherItem> GetDefaultData()
        {
            return new List<LauncherItem> {
                new LauncherItem { name = "計画フォルダ", path = @"C:\Users", type = "file", enabled = true, x = 24, y = 18, bg = "#fff3b8" },
                new LauncherItem { name = "Microsoft Edge", path = "start msedge", type = "command", enabled = true, x = 198, y = 18, bg = "#a8eaff" }
            };
        }

        private void RefreshWorkspace()
        {
            workspace.Controls.Clear();
            itemWidgets.Clear();
            selectedIndices.Clear();
            for (int i = 0; i < items.Count; i++) CreateItemWidget(i, items[i]);
            UpdateSelectionVisuals();
        }

        private void UpdateSelectionVisuals()
        {
            foreach (var kv in itemWidgets) kv.Value.BorderStyle = selectedIndices.Contains(kv.Key) ? BorderStyle.Fixed3D : BorderStyle.FixedSingle;
        }

        // --- マウス操作系 ---
        private void OnWorkspaceMouseDown(object sender, MouseEventArgs e)
        {
            selectedIndices.Clear(); UpdateSelectionVisuals();
            lassoStart = e.Location; lassoRect = Rectangle.Empty;
        }

        private void OnWorkspaceMouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && dragItemIndex == -1)
            {
                int x = Math.Min(lassoStart.X, e.X), y = Math.Min(lassoStart.Y, e.Y);
                int w = Math.Abs(lassoStart.X - e.X), h = Math.Abs(lassoStart.Y - e.Y);
                lassoRect = new Rectangle(x, y, w, h);
                selectedIndices.Clear();
                foreach (var kv in itemWidgets) if (lassoRect.IntersectsWith(kv.Value.Bounds)) selectedIndices.Add(kv.Key);
                UpdateSelectionVisuals(); workspace.Invalidate();
            }
        }

        private void OnWorkspaceMouseUp(object sender, MouseEventArgs e) { lassoRect = Rectangle.Empty; workspace.Invalidate(); }

        private void OnItemMouseDown(int index, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (!selectedIndices.Contains(index)) { selectedIndices.Clear(); selectedIndices.Add(index); }
            UpdateSelectionVisuals(); dragItemIndex = index; dragStartPos = Cursor.Position; isMoved = false;
            foreach (int idx in selectedIndices) { items[idx]._tmp_x = items[idx].x; items[idx]._tmp_y = items[idx].y; }
        }

        private void OnItemMouseMove(int index, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || dragItemIndex == -1) return;
            Point currentPos = Cursor.Position;
            int dx = currentPos.X - dragStartPos.X;
            int dy = currentPos.Y - dragStartPos.Y;

            if (Math.Sqrt(dx * dx + dy * dy) > 5)
            {
                isMoved = true;
                int targetX = items[dragItemIndex]._tmp_x + dx;
                int targetY = items[dragItemIndex]._tmp_y + dy;
                int snapX = targetX, snapY = targetY, threshold = 15, gridY = 50;

                foreach (var other in items.Select((val, idx) => new { val, idx }))
                {
                    if (other.idx == dragItemIndex || selectedIndices.Contains(other.idx)) continue;
                    if (Math.Abs(targetX - other.val.x) < threshold) snapX = other.val.x;
                    if (Math.Abs(targetY - other.val.y) < threshold) snapY = other.val.y;
                    if (Math.Abs(targetX - other.val.x) < threshold * 2)
                    {
                        if (Math.Abs(targetY - (other.val.y + gridY)) < threshold) snapY = other.val.y + gridY;
                        else if (Math.Abs(targetY - (other.val.y - gridY)) < threshold) snapY = other.val.y - gridY;
                    }
                }

                int finalDx = snapX - items[dragItemIndex]._tmp_x;
                int finalDy = snapY - items[dragItemIndex]._tmp_y;
                foreach (int idx in selectedIndices)
                {
                    items[idx].x = items[idx]._tmp_x + finalDx;
                    items[idx].y = items[idx]._tmp_y + finalDy;
                    itemWidgets[idx].Location = new Point(items[idx].x, items[idx].y);
                }
            }
        }

        private void OnItemMouseUp(int index, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (!isMoved && dragItemIndex != -1) LaunchSingle(dragItemIndex);
            else if (isMoved) SaveConfig();
            dragItemIndex = -1; isMoved = false;
        }

        // --- 編集・削除 ---
        private void ShowContextMenu(int index, Point pos)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("📝 編集・色変更", null, (s, e) => OpenItemDialog(index));
            menu.Items.Add("🗑️ 削除", null, (s, e) => DeleteItem(index));
            menu.Show(pos);
        }

        private void DeleteItem(int index)
        {
            if (MessageBox.Show($"「{items[index].name}」を削除しますか？", "確認", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                items.RemoveAt(index); SaveConfig(); RefreshWorkspace();
            }
        }

        private void ResetConfig()
        {
            if (MessageBox.Show("設定をリセットしますか？", "確認", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                if (File.Exists(ConfigFile)) File.Delete(ConfigFile);
                if (Directory.Exists(LinksDir)) Directory.Delete(LinksDir, true);
                items = GetDefaultData(); RefreshWorkspace();
            }
        }

        private void OpenItemDialog(int? index = null)
        {
            bool isEdit = index.HasValue;
            LauncherItem curr = isEdit ? items[index.Value] : new LauncherItem { x = 100, y = 100, bg = "#ffffff" };
            Form diag = new Form { Text = isEdit ? "編集" : "追加", Size = new Size(450, 480), StartPosition = FormStartPosition.CenterParent, TopMost = true, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false };

            TextBox txtName = new TextBox { Text = curr.name, Location = new Point(20, 40), Width = 380 };
            TextBox txtPath = new TextBox { Text = curr.path, Location = new Point(20, 100), Width = 380 };
            TextBox txtColor = new TextBox { Text = curr.bg, Location = new Point(20, 200), Width = 100 };

            Button btnSave = new Button { Text = "保存", Location = new Point(120, 350), Size = new Size(180, 40), BackColor = ColorTranslator.FromHtml("#d0f0c0"), Font = new Font("Meiryo", 10, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            btnSave.Click += (s, e) => {
                var newItem = new LauncherItem
                {
                    name = txtName.Text,
                    path = txtPath.Text,
                    bg = txtColor.Text,
                    x = curr.x,
                    y = curr.y,
                    enabled = curr.enabled,
                    type = (txtPath.Text.StartsWith("start ") || txtPath.Text.Contains(" /")) ? "command" : "file"
                };
                if (isEdit) items[index.Value] = newItem; else items.Add(newItem);
                SaveConfig(); RefreshWorkspace(); diag.Close();
            };

            diag.Controls.AddRange(new Control[] {
                new Label { Text = "表示名", Location = new Point(20, 20) }, txtName,
                new Label { Text = "パス (ファイル/フォルダ) またはコマンド", Location = new Point(20, 80) }, txtPath,
                new Label { Text = "背景色 (#RRGGBB)", Location = new Point(20, 180) }, txtColor,
                btnSave
            });
            diag.ShowDialog();
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new AppLauncherForm());
        }
    }
}