using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Tvxd.Meps
{
    public sealed class PipeRulesPanel041 : System.Windows.Forms.Panel
    {
        private readonly FloorsUi054 host;
        private readonly DataGridView hostGrid;
        private readonly List<PipeRule057> catalogRules;
        private readonly List<PipeRule057> masterRows = new List<PipeRule057>();

        private bool pipeAvailable;
        private bool pipeDirty;
        private bool suppressGridEvents;
        private string activeCategory = "ALL";

        private Label headerCountPill;
        private TextBox searchBox;
        private readonly Dictionary<string, Button> filterButtons = new Dictionary<string, Button>();
        private DataGridView gridView;
        private Button btnAddRow;
        private Button btnDeleteRow;
        private Button btnLoadBdgkl;
        private Button btnSavePipes;
        private Label statusLeftLabel;
        private Label statusRightLabel;

        public static void Attach(FloorsUi054 host, List<PipeRule057> bdgklCatalog)
        {
            if (host == null) return;
            var pipeTab = host.Controls.Find("pipeRules057", true).FirstOrDefault() as TabPage;
            if (pipeTab == null || pipeTab.Controls.Cast<Control>().Any(c => c.Name == "inlinePipeRules041"))
                return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var hostGrid = typeof(FloorsUi054).GetField("pipes", flags).GetValue(host) as DataGridView;
            if (hostGrid == null) return;

            foreach (Control oldCtrl in pipeTab.Controls.Cast<Control>().ToList())
                oldCtrl.Visible = false;
            pipeTab.Controls.Clear();
            pipeTab.Padding = new Padding(0);

            var panel = new PipeRulesPanel041(host, hostGrid, bdgklCatalog)
            {
                Name = "inlinePipeRules041",
                Dock = DockStyle.Fill
            };
            pipeTab.Controls.Add(panel);
        }

        internal PipeRulesPanel041(FloorsUi054 hostForm, DataGridView hostPipesGrid, List<PipeRule057> bdgklCatalog)
        {
            host = hostForm;
            hostGrid = hostPipesGrid;
            catalogRules = bdgklCatalog ?? new List<PipeRule057>();

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var availField = typeof(FloorsUi054).GetField("pipeAvailable", flags);
            pipeAvailable = availField != null && (bool)availField.GetValue(host);
            var dirtyField = typeof(FloorsUi054).GetField("pipeDirty", flags);
            pipeDirty = dirtyField != null && (bool)dirtyField.GetValue(host);

            LoadFromHostGrid();
            BuildLayout();
            RefreshFilterPills();
            RefreshGrid();
            UpdateStatusFromHost();
        }

        private void LoadFromHostGrid()
        {
            masterRows.Clear();
            if (hostGrid == null) return;
            foreach (DataGridViewRow r in hostGrid.Rows)
            {
                string w = Convert.ToString(r.Cells[0].Value) ?? "";
                string p = Convert.ToString(r.Cells[1].Value) ?? "";
                if (string.IsNullOrWhiteSpace(w) && string.IsNullOrWhiteSpace(p)) continue;
                masterRows.Add(new PipeRule057 { wire = w, pipe = p });
            }
        }

        private void SyncToHostGrid(bool markDirty)
        {
            if (host == null || hostGrid == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var loadingField = typeof(FloorsUi054).GetField("pipeLoading", flags);
            var dirtyField = typeof(FloorsUi054).GetField("pipeDirty", flags);

            if (loadingField != null) loadingField.SetValue(host, true);
            try
            {
                hostGrid.EndEdit();
                hostGrid.Rows.Clear();
                foreach (var item in masterRows)
                    hostGrid.Rows.Add(item.wire ?? "", item.pipe ?? "");
            }
            finally
            {
                if (loadingField != null) loadingField.SetValue(host, false);
            }

            if (markDirty)
            {
                pipeDirty = true;
                if (dirtyField != null) dirtyField.SetValue(host, true);
            }
        }

        private void UpdateStatusFromHost()
        {
            string msg = null;
            bool isErr = false;
            if (host != null)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var noticeField = typeof(FloorsUi054).GetField("pipeNotice", flags);
                var noticeLbl = noticeField == null ? null : noticeField.GetValue(host) as Label;
                if (noticeLbl != null && !string.IsNullOrWhiteSpace(noticeLbl.Text))
                {
                    msg = noticeLbl.Text;
                    isErr = noticeLbl.ForeColor == Color.Firebrick;
                }
            }
            if (string.IsNullOrWhiteSpace(msg))
                msg = pipeDirty
                    ? "Chưa lưu mặc định · Bấm ✓ Lưu mặc định để ghi cấu hình."
                    : string.Format("Sẵn sàng · {0} quy cách cấu hình dây → cỡ ống.", masterRows.Count);
            SetStatus(msg, isErr);
        }

        private void SetStatus(string text, bool isError)
        {
            if (statusLeftLabel != null)
            {
                statusLeftLabel.Text = text;
                statusLeftLabel.ForeColor = isError ? FloorsHostBridge034.DangerRed : FloorsHostBridge034.Teal700;
            }
            if (statusRightLabel != null)
                statusRightLabel.Text = string.Format("Tổng: {0} quy cách", masterRows.Count);
            if (headerCountPill != null)
                headerCountPill.Text = string.Format("Phạm vi: {0} quy cách", masterRows.Count);
        }

        private void BuildLayout()
        {
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9f);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            root.Controls.Add(BuildHeaderBar(), 0, 0);
            root.Controls.Add(BuildBody(), 0, 1);
            Controls.Add(root);
        }

        private Control BuildHeaderBar()
        {
            var header = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = FloorsHostBridge034.Navy900,
                Padding = new Padding(16, 8, 16, 8)
            };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(FloorsHostBridge034.Teal600, 3))
                    e.Graphics.DrawLine(pen, 0, header.Height - 2, header.Width, header.Height - 2);
            };

            var title = new Label
            {
                Text = "INPUT BKL  /  Chọn ống & Quy cách dây",
                UseMnemonic = false,
                AutoSize = true,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                Location = new Point(16, 13)
            };

            headerCountPill = new Label
            {
                AutoSize = false,
                Size = new Size(184, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = FloorsHostBridge034.Navy800,
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            headerCountPill.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(FloorsHostBridge034.Slate500, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, headerCountPill.Width - 1, headerCountPill.Height - 1);
            };

            var sourcePill = new Label
            {
                Text = "Chuẩn BDGKL · Cấu hình dây → Cỡ ống",
                AutoSize = false,
                Size = new Size(242, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(19, 78, 74),
                ForeColor = Color.FromArgb(204, 251, 241),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            sourcePill.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(FloorsHostBridge034.Teal500, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, sourcePill.Width - 1, sourcePill.Height - 1);
            };

            Action layoutPills = delegate
            {
                int w = header.ClientSize.Width;
                headerCountPill.Location = new Point(Math.Max(title.Right + 12, w - headerCountPill.Width - 16), 13);
                sourcePill.Location = new Point(Math.Max(title.Right + 12, headerCountPill.Left - sourcePill.Width - 8), 13);
            };
            header.Resize += delegate { layoutPills(); };
            layoutPills();

            header.Controls.Add(title);
            header.Controls.Add(sourcePill);
            header.Controls.Add(headerCountPill);
            return header;
        }

        private Control BuildBody()
        {
            var body = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = FloorsHostBridge034.Slate50,
                Padding = new Padding(14, 10, 14, 10)
            };

            // Filter & Search bar
            var toolbarCard = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 8)
            };
            toolbarCard.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, toolbarCard.Width - 1.5f, toolbarCard.Height - 1.5f), 10f))
                using (var pen = new Pen(FloorsHostBridge034.Slate300, 1f))
                    e.Graphics.DrawPath(pen, path);
            };
            FloorsHostBridge034.RoundControl(toolbarCard, 10);

            var searchLbl = new Label
            {
                Text = "Tìm nhanh:",
                AutoSize = true,
                Location = new Point(12, 14),
                ForeColor = FloorsHostBridge034.Slate700,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            var searchWrap = new System.Windows.Forms.Panel
            {
                Location = new Point(88, 9),
                Size = new Size(250, 28),
                BackColor = FloorsHostBridge034.Slate50,
                Padding = new Padding(8, 5, 8, 3)
            };
            searchWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, searchWrap.Width - 1.5f, searchWrap.Height - 1.5f), 8f))
                using (var pen = new Pen(FloorsHostBridge034.Slate300, 1f))
                    e.Graphics.DrawPath(pen, path);
            };
            FloorsHostBridge034.RoundControl(searchWrap, 8);

            searchBox = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = FloorsHostBridge034.Slate50,
                ForeColor = FloorsHostBridge034.Navy900,
                Font = new Font("Segoe UI", 9f)
            };
            searchBox.TextChanged += delegate { RefreshGrid(); };
            searchWrap.Controls.Add(searchBox);

            var filterFlow = new FlowLayoutPanel
            {
                Location = new Point(352, 8),
                Height = 30,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White
            };
            toolbarCard.Resize += delegate
            {
                filterFlow.Width = Math.Max(200, toolbarCard.ClientSize.Width - filterFlow.Left - 10);
            };

            AddFilterPill(filterFlow, "ALL", "Tất cả", 64);
            AddFilterPill(filterFlow, "PVC", "PVC", 54);
            AddFilterPill(filterFlow, "XLPE", "XLPE / DSTA", 92);
            AddFilterPill(filterFlow, "MV", "Trung thế 24-35kV", 122);
            AddFilterPill(filterFlow, "HDPE", "Ống HDPE", 82);

            toolbarCard.Controls.Add(searchLbl);
            toolbarCard.Controls.Add(searchWrap);
            toolbarCard.Controls.Add(filterFlow);

            // Grid Card
            var gridCard = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(8)
            };
            gridCard.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, gridCard.Width - 1.5f, gridCard.Height - 1.5f), 10f))
                using (var pen = new Pen(FloorsHostBridge034.Slate300, 1f))
                    e.Graphics.DrawPath(pen, path);
            };
            FloorsHostBridge034.RoundControl(gridCard, 10);

            gridView = new DataGridView
            {
                Name = "pipeGridView041",
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ReadOnly = !pipeAvailable
            };
            gridView.ColumnHeadersHeight = 34;
            gridView.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            gridView.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(232, 241, 245);
            gridView.ColumnHeadersDefaultCellStyle.ForeColor = FloorsHostBridge034.Navy900;
            gridView.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            gridView.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            gridView.RowTemplate.Height = 28;
            gridView.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            gridView.GridColor = FloorsHostBridge034.Slate200;
            gridView.AlternatingRowsDefaultCellStyle.BackColor = FloorsHostBridge034.Slate50;
            gridView.DefaultCellStyle.SelectionBackColor = FloorsHostBridge034.Teal50;
            gridView.DefaultCellStyle.SelectionForeColor = FloorsHostBridge034.Navy900;
            gridView.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f);

            var colIdx = new DataGridViewTextBoxColumn
            {
                Name = "colIndex",
                HeaderText = "STT",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 54
            };
            colIdx.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colIdx.DefaultCellStyle.ForeColor = FloorsHostBridge034.Slate500;

            var colWire = new DataGridViewTextBoxColumn
            {
                Name = "colWire",
                HeaderText = "CẤU HÌNH DÂY (MM²)",
                FillWeight = 260
            };
            colWire.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            colWire.DefaultCellStyle.Padding = new Padding(10, 0, 8, 0);
            colWire.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Regular);

            var colPipe = new DataGridViewTextBoxColumn
            {
                Name = "colPipe",
                HeaderText = "CỠ ỐNG",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 170
            };
            colPipe.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colPipe.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            colPipe.DefaultCellStyle.ForeColor = FloorsHostBridge034.Teal700;

            gridView.Columns.AddRange(new DataGridViewColumn[] { colIdx, colWire, colPipe });
            foreach (DataGridViewColumn c in gridView.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            gridView.CellValueChanged += HandleCellValueChanged;
            gridView.DataError += delegate(object s, DataGridViewDataErrorEventArgs e)
            {
                e.ThrowException = false;
                SetStatus("Kiểm tra nội dung vừa nhập.", true);
            };

            gridCard.Controls.Add(gridView);

            var spacer = new System.Windows.Forms.Panel { Dock = DockStyle.Top, Height = 8, BackColor = FloorsHostBridge034.Slate50 };

            // Action Bar
            var actionBar = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Bottom,
                Height = 42,
                Padding = new Padding(0, 8, 0, 0),
                BackColor = FloorsHostBridge034.Slate50
            };

            btnAddRow = MakeSecondaryButton("+ Thêm dòng", 98, 0);
            btnAddRow.Enabled = pipeAvailable;
            btnAddRow.Click += delegate { AddNewRow(); };

            btnDeleteRow = MakeSecondaryButton("Xóa dòng", 84, 104);
            btnDeleteRow.ForeColor = FloorsHostBridge034.DangerRed;
            btnDeleteRow.Enabled = pipeAvailable;
            btnDeleteRow.Click += delegate { DeleteSelectedRow(); };

            btnLoadBdgkl = MakeSecondaryButton("Nạp quy cách BDGKL", 148, 194);
            btnLoadBdgkl.Name = "btnLoadBdgklPipes037";
            btnLoadBdgkl.Enabled = pipeAvailable && catalogRules.Count > 0;
            btnLoadBdgkl.Click += delegate { MergeBdgklCatalog(); };

            btnSavePipes = new Button
            {
                Name = "btnSavePipes041",
                Text = "✓ Lưu mặc định",
                Size = new Size(138, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(actionBar.Width - 138, 8),
                FlatStyle = FlatStyle.Flat,
                BackColor = FloorsHostBridge034.Teal600,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = pipeAvailable
            };
            btnSavePipes.FlatAppearance.BorderSize = 0;
            btnSavePipes.Click += delegate { SaveToHost(); };

            actionBar.Controls.AddRange(new Control[] { btnAddRow, btnDeleteRow, btnLoadBdgkl, btnSavePipes });
            FloorsHostBridge034.RoundControl(btnAddRow, 10);
            FloorsHostBridge034.RoundControl(btnDeleteRow, 10);
            FloorsHostBridge034.RoundControl(btnLoadBdgkl, 10);
            FloorsHostBridge034.RoundControl(btnSavePipes, 10);

            var statusBar = new System.Windows.Forms.Panel { Dock = DockStyle.Bottom, Height = 22, BackColor = FloorsHostBridge034.Slate50 };
            statusLeftLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = FloorsHostBridge034.Slate600,
                Font = new Font("Segoe UI", 8.2f),
                AutoEllipsis = true
            };
            statusRightLabel = new Label
            {
                Dock = DockStyle.Right,
                Width = 160,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = FloorsHostBridge034.Slate600,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold)
            };
            statusBar.Controls.Add(statusLeftLabel);
            statusBar.Controls.Add(statusRightLabel);

            body.Controls.Add(gridCard);
            body.Controls.Add(spacer);
            body.Controls.Add(toolbarCard);
            body.Controls.Add(actionBar);
            body.Controls.Add(statusBar);

            return body;
        }

        private void AddFilterPill(FlowLayoutPanel flow, string key, string label, int width)
        {
            var btn = new Button
            {
                Text = label,
                Size = new Size(width, 26),
                Margin = new Padding(0, 2, 6, 0),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += delegate
            {
                activeCategory = key;
                RefreshFilterPills();
                RefreshGrid();
            };
            FloorsHostBridge034.RoundControl(btn, 8);
            filterButtons[key] = btn;
            flow.Controls.Add(btn);
        }

        private void RefreshFilterPills()
        {
            foreach (var kv in filterButtons)
            {
                bool active = kv.Key == activeCategory;
                kv.Value.BackColor = active ? FloorsHostBridge034.Navy900 : FloorsHostBridge034.Slate100;
                kv.Value.ForeColor = active ? Color.White : FloorsHostBridge034.Slate600;
                kv.Value.FlatAppearance.BorderColor = active ? FloorsHostBridge034.Navy900 : FloorsHostBridge034.Slate300;
            }
        }

        private static Button MakeSecondaryButton(string text, int width, int left)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(width, 30),
                Location = new Point(left, 8),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = FloorsHostBridge034.Navy900,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = FloorsHostBridge034.Slate300;
            return b;
        }

        private bool MatchesFilter(PipeRule057 r, string query)
        {
            string w = (r.wire ?? "").ToUpperInvariant();
            string p = (r.pipe ?? "").ToUpperInvariant();
            if (activeCategory == "PVC" && !w.Contains("PVC")) return false;
            if (activeCategory == "XLPE" && !w.Contains("XLPE") && !w.Contains("DSTA")) return false;
            if (activeCategory == "MV" && !w.Contains("24KV") && !w.Contains("35KV")) return false;
            if (activeCategory == "HDPE" && !p.Contains("HDPE")) return false;

            if (!string.IsNullOrEmpty(query))
            {
                if (!w.Contains(query) && !p.Contains(query))
                    return false;
            }
            return true;
        }

        private void RefreshGrid()
        {
            if (gridView == null) return;
            suppressGridEvents = true;
            try
            {
                string query = (searchBox == null ? "" : searchBox.Text ?? "").Trim().ToUpperInvariant();
                gridView.Rows.Clear();
                int stt = 1;
                foreach (var item in masterRows)
                {
                    if (!MatchesFilter(item, query)) continue;
                    int idx = gridView.Rows.Add(stt++, item.wire ?? "", item.pipe ?? "");
                    gridView.Rows[idx].Tag = item;
                }
            }
            finally
            {
                suppressGridEvents = false;
            }
        }

        private void HandleCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (suppressGridEvents || e.RowIndex < 0) return;
            var row = gridView.Rows[e.RowIndex];
            var item = row.Tag as PipeRule057;
            if (item == null) return;

            if (e.ColumnIndex == 1)
                item.wire = Convert.ToString(row.Cells[1].Value) ?? "";
            else if (e.ColumnIndex == 2)
                item.pipe = Convert.ToString(row.Cells[2].Value) ?? "";

            SyncToHostGrid(true);
            SetStatus("Chưa lưu · Bấm ✓ Lưu mặc định để ghi cấu hình.", false);
        }

        private void AddNewRow()
        {
            if (!pipeAvailable) return;
            gridView.EndEdit();
            var item = new PipeRule057 { wire = "", pipe = "" };
            masterRows.Add(item);

            if (activeCategory != "ALL" || !string.IsNullOrEmpty(searchBox.Text))
            {
                activeCategory = "ALL";
                searchBox.Text = "";
                RefreshFilterPills();
            }
            RefreshGrid();
            if (gridView.Rows.Count > 0)
            {
                int last = gridView.Rows.Count - 1;
                gridView.CurrentCell = gridView.Rows[last].Cells[1];
                gridView.BeginEdit(true);
            }
            SyncToHostGrid(true);
            SetStatus("Đã thêm dòng mới · Nhập cấu hình dây và cỡ ống rồi Lưu mặc định.", false);
        }

        private void DeleteSelectedRow()
        {
            if (!pipeAvailable || gridView.CurrentRow == null) return;
            gridView.CancelEdit();
            var item = gridView.CurrentRow.Tag as PipeRule057;
            if (item != null)
                masterRows.Remove(item);
            RefreshGrid();
            SyncToHostGrid(true);
            SetStatus("Đã xóa dòng · Bấm ✓ Lưu mặc định để ghi thay đổi.", false);
        }

        private void MergeBdgklCatalog()
        {
            if (!pipeAvailable || catalogRules.Count == 0) return;
            gridView.EndEdit();
            var existing = new HashSet<string>();
            foreach (var item in masterRows)
            {
                string k = PipeRules057.Key(item.wire);
                if (!string.IsNullOrEmpty(k)) existing.Add(k);
            }

            int added = 0;
            foreach (var r in catalogRules)
            {
                string k = PipeRules057.Key(r.wire);
                if (!string.IsNullOrEmpty(k) && existing.Add(k))
                {
                    masterRows.Add(new PipeRule057 { wire = r.wire, pipe = r.pipe });
                    added++;
                }
            }

            if (added > 0)
            {
                RefreshGrid();
                SyncToHostGrid(true);
                SetStatus(string.Format("Đã nạp bổ sung {0} quy cách từ BDGKL · Bấm ✓ Lưu mặc định.", added), false);
            }
            else
            {
                SetStatus("Bảng đã có đủ toàn bộ quy cách từ BDGKL.", false);
            }
        }

        private void SaveToHost()
        {
            if (!pipeAvailable || host == null) return;
            if (!gridView.EndEdit()) return;

            SyncToHostGrid(false);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var saveMethod = typeof(FloorsUi054).GetMethod("SavePipes", flags);
            if (saveMethod != null)
            {
                bool ok = (bool)saveMethod.Invoke(host, null);
                var dirtyField = typeof(FloorsUi054).GetField("pipeDirty", flags);
                pipeDirty = dirtyField != null && (bool)dirtyField.GetValue(host);
                UpdateStatusFromHost();
                if (ok)
                    SetStatus(string.Format("Đã lưu mặc định {0} quy cách cấu hình dây → cỡ ống.", masterRows.Count), false);
            }
        }
    }
}
