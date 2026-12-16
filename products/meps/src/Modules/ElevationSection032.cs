using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Tvxd.Meps
{
    internal static class FloorsHostBridge034
    {
        public static readonly Color Navy900 = Color.FromArgb(15, 37, 68);
        public static readonly Color Navy800 = Color.FromArgb(22, 50, 92);
        public static readonly Color Navy700 = Color.FromArgb(30, 58, 95);
        public static readonly Color Teal700 = Color.FromArgb(15, 118, 110);
        public static readonly Color Teal600 = Color.FromArgb(13, 148, 136);
        public static readonly Color Teal500 = Color.FromArgb(20, 184, 166);
        public static readonly Color Teal50 = Color.FromArgb(240, 253, 250);
        public static readonly Color Slate900 = Color.FromArgb(15, 23, 42);
        public static readonly Color Slate700 = Color.FromArgb(51, 65, 85);
        public static readonly Color Slate600 = Color.FromArgb(71, 85, 105);
        public static readonly Color Slate500 = Color.FromArgb(100, 116, 139);
        public static readonly Color Slate300 = Color.FromArgb(203, 213, 225);
        public static readonly Color Slate200 = Color.FromArgb(226, 232, 240);
        public static readonly Color Slate100 = Color.FromArgb(241, 245, 249);
        public static readonly Color Slate50 = Color.FromArgb(248, 250, 252);
        public static readonly Color DangerRed = Color.FromArgb(185, 28, 28);
        public static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        public static void AddTopBarButton(FloorsUi054 host, string name, string text, Color backColor, Action onClick)
        {
            if (host == null) return;
            var bar = host.Controls.OfType<FlowLayoutPanel>()
                .FirstOrDefault(p => p.Name == "mepsInputTopActionBar053");
            if (bar == null)
            {
                bar = new FlowLayoutPanel
                {
                    Name = "mepsInputTopActionBar053",
                    Dock = DockStyle.Top,
                    Height = 38,
                    BackColor = Color.FromArgb(238, 244, 249),
                    Padding = new Padding(10, 5, 10, 4),
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Visible = true
                };
                bar.Paint += delegate(object s, PaintEventArgs e)
                {
                    using (var pen = new Pen(Color.FromArgb(180, 198, 214)))
                        e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
                };
                host.Controls.Add(bar);
                var split = host.Controls.OfType<SplitContainer>().FirstOrDefault();
                if (split != null) split.BringToFront();
            }
            bar.Visible = true;
            if (bar.Controls.Cast<Control>().Any(c => c.Name == name)) return;

            var btn = new Button
            {
                Name = name,
                Text = text,
                AutoSize = true,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                UseMnemonic = false,
                Cursor = Cursors.Hand,
                Padding = new Padding(10, 0, 10, 0),
                Margin = new Padding(0, 0, 8, 0)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = ControlPaint.Dark(backColor, 0.15f);
            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(backColor, 0.12f);
            btn.Click += delegate { onClick(); };
            bar.Controls.Add(btn);
            host.Shown += delegate
            {
                if (!btn.IsDisposed)
                {
                    btn.BackColor = backColor;
                    btn.ForeColor = Color.White;
                    btn.FlatAppearance.BorderColor = ControlPaint.Dark(backColor, 0.15f);
                }
            };
        }

        public static void AddTabBanner(FloorsUi054 host, string tabText, string bannerName, string buttonText, Color backColor, Action onClick)
        {
            var tabs = FindTabControl(host);
            if (tabs == null) return;
            var target = tabs.TabPages.Cast<TabPage>()
                .FirstOrDefault(t => string.Equals(t.Text, tabText, StringComparison.OrdinalIgnoreCase));
            if (target == null || target.Controls.Cast<Control>().Any(c => c.Name == bannerName)) return;

            var banner = new System.Windows.Forms.Panel
            {
                Name = bannerName,
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Teal50,
                Padding = new Padding(8, 5, 8, 5)
            };
            var openBtn = new Button
            {
                Text = buttonText,
                Dock = DockStyle.Left,
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            openBtn.FlatAppearance.BorderSize = 0;
            openBtn.Click += delegate { onClick(); };
            banner.Controls.Add(openBtn);
            target.Controls.Add(banner);
        }

        public static TabControl FindTabControl(Control root)
        {
            if (root == null) return null;
            foreach (Control child in root.Controls)
            {
                var tc = child as TabControl ?? FindTabControl(child);
                if (tc != null) return tc;
            }
            return null;
        }

        public static bool CommitAndReadHost(FloorsUi054 host, out Floors054 copy, out int floorIdx, out string roomId)
        {
            copy = null;
            floorIdx = 0;
            roomId = null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(FloorsUi054);
            var heightsField = type.GetField("heights", flags);
            var heightsGrid = heightsField == null ? null : heightsField.GetValue(host) as DataGridView;
            var commit = type.GetMethod("CommitInputs", flags);
            if (!host.ValidateChildren() || (heightsGrid != null && !heightsGrid.EndEdit()) ||
                (commit != null && !(bool)commit.Invoke(host, null)))
                return false;

            var live = (Floors054)type.GetField("data", flags).GetValue(host);
            copy = live.Clone();
            var datumBox = (TextBox)type.GetField("datum", flags).GetValue(host);
            if (datumBox != null) copy.datum = Floors054.Number(datumBox.Text);

            var selectedMethod = type.GetMethod("Selected", flags);
            if (selectedMethod != null) floorIdx = (int)selectedMethod.Invoke(host, null);
            if (floorIdx < 0 || floorIdx >= copy.floors.Count) floorIdx = 0;

            var roomMethod = type.GetMethod("RoomId", flags);
            if (roomMethod != null) roomId = (string)roomMethod.Invoke(host, null);
            return true;
        }

        public static void ApplyHostResult(FloorsUi054 host, Floors054 updated, int returnFloorIdx, string returnRoomId, string statusText)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(FloorsUi054);
            updated.Validate();
            type.GetField("data", flags).SetValue(host, updated);
            var datumBox = (TextBox)type.GetField("datum", flags).GetValue(host);
            if (datumBox != null)
                datumBox.Text = updated.datum.ToString(CultureInfo.InvariantCulture);

            var refreshTree = type.GetMethod("RefreshTree", flags);
            if (refreshTree != null)
                refreshTree.Invoke(host, new object[] { Math.Max(0, Math.Min(returnFloorIdx, updated.floors.Count - 1)), returnRoomId });

            var statusField = type.GetField("status", flags);
            var statusLbl = statusField == null ? null : statusField.GetValue(host) as Label;
            if (statusLbl != null)
            {
                statusLbl.Text = statusText;
                statusLbl.ForeColor = Teal700;
            }

            var inlineSection = host.Controls.Find("inlineFloorSection035", true).FirstOrDefault() as ElevationSectionPanel035;
            if (inlineSection != null)
                inlineSection.SyncFromHost(true, true);
        }

        public static void SelectHostFloor(FloorsUi054 host, int floorIdx)
        {
            if (host == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var treeField = typeof(FloorsUi054).GetField("tree", flags);
            var tree = treeField == null ? null : treeField.GetValue(host) as TreeView;
            if (tree != null && floorIdx >= 0 && floorIdx < tree.Nodes.Count)
                tree.SelectedNode = tree.Nodes[floorIdx];
        }

        public static GraphicsPath RoundedPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void RoundControl(Control c, int radius)
        {
            if (c == null) return;
            Action apply = delegate
            {
                if (c.Width <= 2 || c.Height <= 2) return;
                using (var path = RoundedPath(new RectangleF(0, 0, c.Width, c.Height), radius))
                {
                    var old = c.Region;
                    c.Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            };
            c.Resize += delegate { apply(); };
            apply();
        }

        public static decimal? ParseStrictDecimal(string rawText, bool allowNegative)
        {
            string trimmed = (rawText ?? "").Trim();
            if (trimmed.Length == 0) return null;
            decimal val;
            if (trimmed.StartsWith("±"))
            {
                val = Floors054.Number(trimmed.Substring(1));
                if (val != 0m) throw new InvalidOperationException("DẤU ± CHỈ DÙNG CHO MỐC 0,000 M.");
            }
            else
            {
                val = Floors054.Number(trimmed);
            }
            if (!allowNegative && val < 0m)
                throw new InvalidOperationException("CAO ĐỘ HOẶC CHIỀU CAO PHẢI KHÔNG ÂM.");
            return val;
        }

        public static string FormatRaw(decimal? val)
        {
            if (!val.HasValue) return "";
            decimal v = val.Value;
            return v == Math.Round(v, 3) ? v.ToString("0.000", Vi) : v.ToString("0.######", Vi);
        }

        public static string FormatSigned(decimal val)
        {
            if (val == 0m) return "±0,000";
            return val == Math.Round(val, 3)
                ? val.ToString("+0.000;-0.000", Vi)
                : val.ToString("+0.######;-0.######", Vi);
        }

        public static void DrawElevationTriangle(Graphics g, float x, float y, Color color)
        {
            var pts = new[] { new PointF(x, y), new PointF(x - 6f, y - 8f), new PointF(x + 6f, y - 8f) };
            var half = new[] { new PointF(x, y), new PointF(x, y - 8f), new PointF(x + 6f, y - 8f) };
            using (var bg = new SolidBrush(Color.White))
            using (var fill = new SolidBrush(color))
            using (var pen = new Pen(color, 1.4f))
            {
                g.FillPolygon(bg, pts);
                g.FillPolygon(fill, half);
                g.DrawPolygon(pen, pts);
            }
        }
    }

    internal sealed class FloorLevelItem032
    {
        public int FloorIndex;
        public string FloorId;
        public string Name;
        public bool IsDatum;
        public bool IsIncrementalFromPrevCeiling;
        public decimal? InputStepOrElevation;
        public decimal? AbsoluteElevation;
        public decimal? HeightFromFloor;
        public RectangleF LineHitBox;
        public RectangleF CardHitBox;
        public float DrawnLineY;
    }

    public static class ElevationSection032
    {
        public static void Attach(FloorsUi054 host)
        {
            if (host == null) return;
            var tabs = FloorsHostBridge034.FindTabControl(host);
            if (tabs == null) return;
            var sectionTab = tabs.TabPages.Cast<TabPage>()
                .FirstOrDefault(t => string.Equals(t.Text, "MẶT CẮT TẦNG", StringComparison.OrdinalIgnoreCase));
            if (sectionTab == null || sectionTab.Controls.Cast<Control>().Any(c => c.Name == "inlineFloorSection035"))
                return;

            var oldDrawing = sectionTab.Controls.OfType<System.Windows.Forms.Panel>().FirstOrDefault();

            var panel = new ElevationSectionPanel035(host, oldDrawing)
            {
                Name = "inlineFloorSection035",
                Dock = DockStyle.Fill
            };
            sectionTab.Controls.Add(panel);
            if (oldDrawing != null)
            {
                oldDrawing.Visible = false;
                oldDrawing.SendToBack();
            }
            panel.BringToFront();

            // Hide redundant legacy host bars & left tree panel when new inline UI is active
            const BindingFlags hflags = BindingFlags.Instance | BindingFlags.NonPublic;
            var ceilingField = typeof(FloorsUi054).GetField("ceilingInput", hflags);
            var ceilingInput = ceilingField != null ? ceilingField.GetValue(host) as Control : null;
            if (ceilingInput != null && ceilingInput.Parent != null)
                ceilingInput.Parent.Visible = false;

            var routeField = typeof(FloorsUi054).GetField("routeInput", hflags);
            var routeInput = routeField != null ? routeField.GetValue(host) as Control : null;
            if (routeInput != null && routeInput.Parent != null)
                routeInput.Parent.Visible = false;

            var datumField = typeof(FloorsUi054).GetField("datum", hflags);
            var datumCtrl = datumField != null ? datumField.GetValue(host) as Control : null;
            if (datumCtrl != null && datumCtrl.Parent != null)
                datumCtrl.Parent.Visible = false;

            var bottomBar = host.Controls.OfType<FlowLayoutPanel>().FirstOrDefault(p => p.Dock == DockStyle.Bottom);
            if (bottomBar != null)
                bottomBar.Visible = false;

            var split = host.Controls.OfType<SplitContainer>().FirstOrDefault();
            if (split != null)
                split.Panel1Collapsed = true;

            // Ensure host FloorsUi054 is wide/tall enough for the inline 2-pane MẶT CẮT TẦNG layout
            host.MinimumSize = new Size(Math.Max(host.MinimumSize.Width, 980), Math.Max(host.MinimumSize.Height, 560));
            if (host.Width < 1120) host.Width = 1120;
            if (host.Height < 620) host.Height = 620;
        }
    }

    public sealed class ElevationSectionPanel035 : System.Windows.Forms.Panel
    {
        private readonly FloorsUi054 host;
        private readonly Control hostDrawing;
        private readonly List<FloorLevelItem032> items = new List<FloorLevelItem032>();
        private readonly Dictionary<int, Control> rowCards = new Dictionary<int, Control>();
        private readonly Dictionary<int, TextBox> editors = new Dictionary<int, TextBox>();
        private readonly Dictionary<int, string> lastValidTexts = new Dictionary<int, string>();
        private readonly HashSet<int> dirtyIndices = new HashSet<int>();
        private readonly List<Action> selectionVisualUpdaters = new List<Action>();
        private readonly Font metaRegularFont = new Font("Segoe UI", 7.4f, FontStyle.Regular);
        private readonly Font metaBoldFont = new Font("Segoe UI", 7.4f, FontStyle.Bold);

        private Floors054 model;
        private Floors054 committedModel;
        private int selectedRowIndex;
        private bool suppressEvents;
        private bool syncingFromHost;
        private bool committingToHost;
        private bool syncingCeilingPrecision;

        private FlowLayoutPanel levelListPanel;
        private Button btnAddFloor;
        private Button btnDeleteFloor;
        private Button btnOpenTemplate;
        private Button btnSaveTemplate;
        private Button btnSaveDwg;
        private Label statusLeftLabel;
        private Label statusRightLabel;
        private System.Windows.Forms.Panel sectionScrollContainer;
        private SectionCanvas033 sectionCanvas;

        public Floors054 ResultModel { get { return model; } }

        internal ElevationSectionPanel035(FloorsUi054 hostForm, Control legacyDrawing)
        {
            if (hostForm == null) throw new ArgumentNullException("hostForm");
            host = hostForm;
            hostDrawing = legacyDrawing;
            model = ReadLiveModelSafe() ?? Floors054.New();
            committedModel = model.Clone();
            BuildLayout();
            HookHostSync();
            SyncFromHost(true);
            SyncHostCeilingInputPrecision();
        }

        public ElevationSectionPanel035(Floors054 standaloneModel, int initialFloorIndex)
        {
            model = (standaloneModel ?? Floors054.New()).Clone();
            model.Validate();
            committedModel = model.Clone();
            BuildLayout();
            RebuildItemsFromModel();
            selectedRowIndex = initialFloorIndex >= 0 && (initialFloorIndex + 1) < items.Count
                ? initialFloorIndex + 1
                : (items.Count > 1 ? 1 : 0);
            RefreshAll();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                metaRegularFont.Dispose();
                metaBoldFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private void HookHostSync()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var treeField = typeof(FloorsUi054).GetField("tree", flags);
            var tree = treeField == null ? null : treeField.GetValue(host) as TreeView;
            if (tree != null)
            {
                tree.AfterSelect += delegate
                {
                    if (!committingToHost)
                    {
                        SyncHostCeilingInputPrecision();
                        SyncFromHost(false);
                    }
                };
            }

            if (hostDrawing != null)
            {
                hostDrawing.Invalidated += delegate
                {
                    if (!committingToHost)
                        SyncFromHost(true);
                };
            }

            var ceilingInput = typeof(FloorsUi054).GetField("ceilingInput", flags).GetValue(host) as TextBox;
            if (ceilingInput != null)
            {
                ceilingInput.TextChanged += delegate
                {
                    if (syncingCeilingPrecision) return;
                    var refField = typeof(FloorsUi054).GetField("refreshingCeiling", flags);
                    if (refField != null && (bool)refField.GetValue(host))
                        SyncHostCeilingInputPrecision();
                };
                ceilingInput.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape)
                        SyncHostCeilingInputPrecision();
                };
            }

            var datumBox = typeof(FloorsUi054).GetField("datum", flags).GetValue(host) as TextBox;
            if (datumBox != null)
            {
                datumBox.Validated += delegate
                {
                    if (!committingToHost)
                        SyncFromHost(true);
                };
            }

            VisibleChanged += delegate
            {
                if (Visible && !committingToHost)
                    SyncFromHost(true);
            };
        }

        private Floors054 ReadLiveModelSafe()
        {
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var live = typeof(FloorsUi054).GetField("data", flags).GetValue(host) as Floors054;
                if (live == null) return null;
                var copy = live.Clone();
                var datumBox = typeof(FloorsUi054).GetField("datum", flags).GetValue(host) as TextBox;
                decimal dVal;
                if (datumBox != null && TryParseSimpleNumber(datumBox.Text, out dVal))
                    copy.datum = dVal;
                return copy;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryParseSimpleNumber(string text, out decimal value)
        {
            value = 0m;
            if (string.IsNullOrWhiteSpace(text)) return false;
            return decimal.TryParse(text.Trim().Replace(',', '.'),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value);
        }

        private int ReadHostSelectedFloorIndex()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var m = typeof(FloorsUi054).GetMethod("Selected", flags);
            if (m == null) return 0;
            int idx = (int)m.Invoke(host, null);
            return Math.Max(0, Math.Min(idx, model.floors.Count - 1));
        }

        public void SyncFromHost(bool reloadModel, bool force = false)
        {
            if (syncingFromHost || host == null) return;
            if (!force && reloadModel && editors.Values.Any(tb => tb != null && (tb.Focused || tb.ContainsFocus)))
                return;
            syncingFromHost = true;
            try
            {
                if (reloadModel)
                {
                    var latest = ReadLiveModelSafe();
                    if (latest != null)
                    {
                        model = latest;
                        committedModel = model.Clone();
                        RebuildItemsFromModel();
                    }
                }
                int hostFloor = ReadHostSelectedFloorIndex();
                int targetRow = (hostFloor + 1) < items.Count ? hostFloor + 1 : 0;
                selectedRowIndex = targetRow;
                if (reloadModel) RefreshAll();
                else UpdateSelectionOnly();
            }
            finally
            {
                syncingFromHost = false;
            }
        }

        private int SelectedFloorIndex()
        {
            if (selectedRowIndex <= 0) return 0;
            return Math.Min(model.floors.Count - 1, selectedRowIndex - 1);
        }

        private void RebuildItemsFromModel()
        {
            items.Clear();
            var baseZ = model.Elevations();
            var absCeil = new decimal?[model.floors.Count];
            for (int i = 0; i < model.floors.Count; i++)
            {
                var fl = model.floors[i];
                absCeil[i] = fl.ceilingHeight.HasValue ? (decimal?)(baseZ[i] + fl.ceilingHeight.Value) : null;
            }

            items.Add(new FloorLevelItem032
            {
                FloorIndex = 0,
                FloorId = model.floors[0].id,
                Name = ("SÀN " + model.floors[0].name).ToUpperInvariant(),
                IsDatum = true,
                IsIncrementalFromPrevCeiling = false,
                InputStepOrElevation = model.datum,
                AbsoluteElevation = model.datum,
                HeightFromFloor = null
            });

            for (int i = 0; i < model.floors.Count; i++)
            {
                var fl = model.floors[i];
                bool hasPrevCeil = i > 0 && absCeil[i - 1].HasValue;
                decimal? inputVal;
                if (i == 0)
                {
                    inputVal = fl.ceilingHeight;
                }
                else if (hasPrevCeil)
                {
                    inputVal = absCeil[i].HasValue ? (decimal?)(absCeil[i].Value - absCeil[i - 1].Value) : null;
                }
                else
                {
                    inputVal = fl.ceilingHeight;
                }

                items.Add(new FloorLevelItem032
                {
                    FloorIndex = i,
                    FloorId = fl.id,
                    Name = ("TRẦN " + fl.name).ToUpperInvariant(),
                    IsDatum = false,
                    IsIncrementalFromPrevCeiling = hasPrevCeil,
                    InputStepOrElevation = inputVal,
                    AbsoluteElevation = absCeil[i],
                    HeightFromFloor = fl.ceilingHeight
                });
            }
        }

        private void BuildLayout()
        {
            BackColor = Color.White;
            Font = new Font("Segoe UI", 8.5f);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            root.Controls.Add(BuildHeaderBar(), 0, 0);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Color.White
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            body.Controls.Add(BuildLeftPane(), 0, 0);
            body.Controls.Add(BuildRightPane(), 1, 0);
            root.Controls.Add(body, 0, 1);

            Controls.Add(root);
        }

        private Control BuildHeaderBar()
        {
            var header = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = FloorsHostBridge034.Navy900,
                Padding = new Padding(10, 0, 10, 0)
            };

            var title = new Label
            {
                Text = "MẶT CẮT TẦNG · TỰ CỘNG DỒN CHIỀU CAO",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(10, 10)
            };

            var unitBadge = MakeHeaderPill("ĐƠN VỊ: MÉT (M)", FloorsHostBridge034.Teal700, FloorsHostBridge034.Teal500);
            var datumBadge = MakeHeaderPill("SÀN CHUẨN ±0,000 M", FloorsHostBridge034.Navy700, FloorsHostBridge034.Slate300);
            unitBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            datumBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            header.Resize += delegate
            {
                int right = header.ClientSize.Width - 10;
                datumBadge.Location = new Point(right - datumBadge.Width, 7);
                unitBadge.Location = new Point(datumBadge.Left - unitBadge.Width - 6, 7);
            };

            header.Controls.Add(title);
            header.Controls.Add(unitBadge);
            header.Controls.Add(datumBadge);

            var accent = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Bottom,
                Height = 2,
                BackColor = FloorsHostBridge034.Teal600
            };
            header.Controls.Add(accent);
            return header;
        }

        private static Label MakeHeaderPill(string text, Color back, Color border)
        {
            var lbl = new Label
            {
                Text = text,
                AutoSize = false,
                Size = new Size(TextRenderer.MeasureText(text, new Font("Segoe UI", 7.6f, FontStyle.Bold)).Width + 16, 22),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = back,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold)
            };
            lbl.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, lbl.Width - 1.5f, lbl.Height - 1.5f), 8f))
                using (var p = new Pen(border, 1f))
                    e.Graphics.DrawPath(p, path);
            };
            FloorsHostBridge034.RoundControl(lbl, 8);
            return lbl;
        }

        private Control BuildLeftPane()
        {
            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10, 8, 8, 6),
                BackColor = Color.White
            };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

            var topInfo = new System.Windows.Forms.Panel { Dock = DockStyle.Fill };
            var lblTitle = new Label
            {
                Text = "NHẬP CHIỀU CAO TỪNG TẦNG (KHÔNG CẦN CỘNG NHẨM)",
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = FloorsHostBridge034.Navy900,
                Location = new Point(0, 0),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "TẦNG 1 TỪ SÀN · TẦNG TRÊN TỪ TRẦN DƯỚI → TỰ CỘNG CỐT ±0,000 M",
                Font = new Font("Segoe UI", 7.1f, FontStyle.Regular),
                ForeColor = FloorsHostBridge034.Slate500,
                Location = new Point(0, 19),
                AutoSize = true
            };
            var colName = new Label
            {
                Text = "MỐC CAO ĐỘ",
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                ForeColor = FloorsHostBridge034.Slate500,
                Location = new Point(2, 36),
                AutoSize = true
            };
            var colVal = new Label
            {
                Text = "CHIỀU CAO NHẬP (M)",
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                ForeColor = FloorsHostBridge034.Slate500,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AutoSize = true
            };
            topInfo.Resize += delegate { colVal.Location = new Point(Math.Max(140, topInfo.ClientSize.Width - colVal.Width - 6), 36); };
            topInfo.Controls.AddRange(new Control[] { lblTitle, lblSub, colName, colVal });
            left.Controls.Add(topInfo, 0, 0);

            levelListPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.White,
                Margin = new Padding(0),
                Padding = new Padding(0, 2, 2, 2)
            };
            levelListPanel.Resize += delegate { ResizeRowCards(); };
            left.Controls.Add(levelListPanel, 0, 1);

            var ruleBanner = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = FloorsHostBridge034.Slate50,
                ForeColor = FloorsHostBridge034.Slate600,
                Font = new Font("Segoe UI", 7.1f, FontStyle.Regular),
                Padding = new Padding(8, 3, 8, 3),
                Text = "CHIỀU CAO TẦNG TÍNH TỪ SÀN ĐƯỢC LƯU SẴN ĐỂ PHỤC VỤ BÓC KHỐI LƯỢNG DÂY.",
                TextAlign = ContentAlignment.MiddleLeft
            };
            ruleBanner.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, ruleBanner.Width - 1.5f, ruleBanner.Height - 1.5f), 8f))
                using (var p = new Pen(FloorsHostBridge034.Slate200, 1f))
                    e.Graphics.DrawPath(p, path);
            };
            FloorsHostBridge034.RoundControl(ruleBanner, 8);
            left.Controls.Add(ruleBanner, 0, 2);

            var footer = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0) };
            btnAddFloor = new Button
            {
                Name = "btnAddFloor038",
                Text = "+ THÊM TẦNG",
                Size = new Size(88, 26),
                Location = new Point(0, 2),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                ForeColor = FloorsHostBridge034.Navy800,
                Font = new Font("Segoe UI", 7.4f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnAddFloor.FlatAppearance.BorderColor = FloorsHostBridge034.Navy800;
            btnAddFloor.FlatAppearance.BorderSize = 1;
            btnAddFloor.Click += delegate { AddFloorInline(); };

            btnDeleteFloor = new Button
            {
                Name = "btnDeleteFloor038",
                Text = "- XÓA TẦNG",
                Size = new Size(84, 26),
                Location = new Point(92, 2),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(254, 242, 242),
                ForeColor = FloorsHostBridge034.DangerRed,
                Font = new Font("Segoe UI", 7.4f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDeleteFloor.FlatAppearance.BorderColor = Color.FromArgb(248, 113, 113);
            btnDeleteFloor.FlatAppearance.BorderSize = 1;
            btnDeleteFloor.Click += delegate { DeleteFloorInline(); };

            btnOpenTemplate = new Button
            {
                Name = "btnOpenTemplate038",
                Text = "MỞ MẪU",
                Size = new Size(68, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(224, 236, 245),
                ForeColor = FloorsHostBridge034.Navy900,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnOpenTemplate.FlatAppearance.BorderSize = 1;
            btnOpenTemplate.FlatAppearance.BorderColor = Color.FromArgb(100, 136, 165);
            btnOpenTemplate.FlatAppearance.MouseOverBackColor = Color.FromArgb(202, 222, 238);
            btnOpenTemplate.Click += delegate { OpenTemplateInline(); };

            btnSaveTemplate = new Button
            {
                Name = "btnSaveTemplate038",
                Text = "LƯU MẪU",
                Size = new Size(70, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(224, 236, 245),
                ForeColor = FloorsHostBridge034.Navy900,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSaveTemplate.FlatAppearance.BorderSize = 1;
            btnSaveTemplate.FlatAppearance.BorderColor = Color.FromArgb(100, 136, 165);
            btnSaveTemplate.FlatAppearance.MouseOverBackColor = Color.FromArgb(202, 222, 238);
            btnSaveTemplate.Click += delegate { SaveTemplateInline(); };

            btnSaveDwg = new Button
            {
                Name = "btnSaveDwg038",
                Text = "LƯU VÀO DWG",
                Size = new Size(98, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = FloorsHostBridge034.Teal600,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.4f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSaveDwg.FlatAppearance.BorderSize = 0;
            btnSaveDwg.Click += delegate { SaveToDwgAndTemplate(); };

            statusLeftLabel = new Label
            {
                AutoSize = true,
                AutoEllipsis = true,
                Location = new Point(0, 34),
                Font = new Font("Segoe UI", 7.2f, FontStyle.Regular),
                ForeColor = FloorsHostBridge034.Slate500
            };
            statusRightLabel = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                ForeColor = FloorsHostBridge034.Teal700
            };
            footer.Resize += delegate
            {
                int w = footer.ClientSize.Width;
                btnSaveDwg.Location = new Point(Math.Max(200, w - btnSaveDwg.Width), 2);
                btnSaveTemplate.Location = new Point(btnSaveDwg.Left - btnSaveTemplate.Width - 4, 2);
                btnOpenTemplate.Location = new Point(btnSaveTemplate.Left - btnOpenTemplate.Width - 4, 2);
                int rightX = Math.Max(180, w - statusRightLabel.Width);
                statusRightLabel.Location = new Point(rightX, 34);
                statusLeftLabel.MaximumSize = new Size(Math.Max(120, rightX - 8), 18);
            };
            footer.Controls.AddRange(new Control[]
            {
                btnAddFloor, btnDeleteFloor, btnOpenTemplate, btnSaveTemplate, btnSaveDwg,
                statusLeftLabel, statusRightLabel
            });
            FloorsHostBridge034.RoundControl(btnAddFloor, 10);
            FloorsHostBridge034.RoundControl(btnDeleteFloor, 10);
            FloorsHostBridge034.RoundControl(btnOpenTemplate, 10);
            FloorsHostBridge034.RoundControl(btnSaveTemplate, 10);
            FloorsHostBridge034.RoundControl(btnSaveDwg, 10);
            left.Controls.Add(footer, 0, 3);

            return left;
        }

        private Control BuildRightPane()
        {
            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(6, 8, 10, 6),
                BackColor = FloorsHostBridge034.Slate50
            };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var topBar = new System.Windows.Forms.Panel { Dock = DockStyle.Fill };
            var lblDiagram = new Label
            {
                Text = "SƠ ĐỒ CAO ĐỘ (±0,000 M)",
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ForeColor = FloorsHostBridge034.Navy900,
                Location = new Point(2, 4),
                AutoSize = true
            };
            var lblLegend = new Label
            {
                Text = "-- TRẦN   -- CHỌN   ■ NỀN",
                Font = new Font("Segoe UI", 7.1f, FontStyle.Bold),
                ForeColor = FloorsHostBridge034.Slate500,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AutoSize = true
            };
            topBar.Resize += delegate { lblLegend.Location = new Point(Math.Max(180, topBar.ClientSize.Width - lblLegend.Width - 2), 5); };
            topBar.Controls.AddRange(new Control[] { lblDiagram, lblLegend });
            right.Controls.Add(topBar, 0, 0);

            sectionScrollContainer = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            sectionCanvas = new SectionCanvas033 { Location = new Point(0, 0), BackColor = Color.White };
            sectionCanvas.Paint += PaintSection;
            sectionCanvas.MouseClick += HandleDiagramClick;
            sectionScrollContainer.Controls.Add(sectionCanvas);
            sectionScrollContainer.Resize += delegate { ResizeSectionCanvas(); };
            right.Controls.Add(sectionScrollContainer, 0, 1);

            return right;
        }

        private void RefreshAll()
        {
            suppressEvents = true;
            try
            {
                RebuildRows();
                ResizeSectionCanvas();
                UpdateStatusBar();
                sectionCanvas.Invalidate();
            }
            finally
            {
                suppressEvents = false;
            }
        }

        private void UpdateSelectionOnly()
        {
            for (int i = 0; i < selectionVisualUpdaters.Count; i++)
                selectionVisualUpdaters[i]();
            UpdateStatusBar();
            sectionCanvas.Invalidate();
        }

        private void RebuildRows()
        {
            levelListPanel.SuspendLayout();
            levelListPanel.Controls.Clear();
            rowCards.Clear();
            editors.Clear();
            lastValidTexts.Clear();
            dirtyIndices.Clear();
            selectionVisualUpdaters.Clear();

            int cardWidth = Math.Max(220, levelListPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);

            // Topmost floor at top, datum floor at bottom (matches elevation section)
            for (int i = items.Count - 1; i >= 0; i--)
            {
                int rowIdx = i;
                var it = items[i];
                var card = new System.Windows.Forms.Panel
                {
                    Width = cardWidth,
                    Height = 58,
                    Margin = new Padding(0, 0, 0, 5),
                    BackColor = Color.White,
                    Cursor = Cursors.Hand
                };

                int boxWidth = 98;
                int boxLeft = cardWidth - boxWidth - 10;

                var titleLabel = new Label
                {
                    Text = it.Name,
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                    ForeColor = FloorsHostBridge034.Navy900,
                    Location = new Point(8, 6),
                    AutoSize = true,
                    AutoEllipsis = true
                };

                var badgeLabel = new Label
                {
                    Text = it.IsDatum ? "CỐT CHUẨN" : "ĐANG CHỌN",
                    Font = new Font("Segoe UI", 6.8f, FontStyle.Bold),
                    ForeColor = Color.White,
                    BackColor = it.IsDatum ? FloorsHostBridge034.Navy800 : FloorsHostBridge034.Teal600,
                    AutoSize = false,
                    Size = new Size(it.IsDatum ? 68 : 66, 16),
                    TextAlign = ContentAlignment.MiddleCenter
                };
                titleLabel.MaximumSize = new Size(Math.Max(24, boxLeft - badgeLabel.Width - 20), 18);
                badgeLabel.Location = new Point(Math.Min(titleLabel.Right + 6, boxLeft - badgeLabel.Width - 6), 7);

                var metaLabel = new Label
                {
                    Location = new Point(8, 27),
                    Size = new Size(Math.Max(80, boxLeft - 14), 26),
                    Font = metaRegularFont,
                    ForeColor = FloorsHostBridge034.Slate500
                };
                Action updateMetaLabel = delegate
                {
                    var cur = rowIdx >= 0 && rowIdx < items.Count ? items[rowIdx] : it;
                    string meta;
                    if (cur.IsDatum)
                    {
                        meta = "MẶT CHUẨN GỐC · NỀN ĐẤT";
                    }
                    else
                    {
                        string absStr = cur.AbsoluteElevation.HasValue
                            ? FloorsHostBridge034.FormatSigned(cur.AbsoluteElevation.Value) + " M"
                            : "CHƯA CÓ CỐT";
                        string flStr = cur.HeightFromFloor.HasValue
                            ? FloorsHostBridge034.FormatRaw(cur.HeightFromFloor) + " M"
                            : "CHƯA NHẬP";
                        string modeHint = cur.IsIncrementalFromPrevCeiling ? "TỪ TRẦN DƯỚI" : "TỪ SÀN";
                        meta = modeHint + " · CỐT " + absStr + "\nCAO TỪ SÀN: " + flStr;
                    }
                    metaLabel.Text = meta;
                };
                updateMetaLabel();

                var valBox = new TextBox
                {
                    Text = FloorsHostBridge034.FormatRaw(it.InputStepOrElevation),
                    Font = new Font("Consolas", 9.8f, FontStyle.Bold),
                    ForeColor = FloorsHostBridge034.Navy900,
                    BackColor = Color.White,
                    BorderStyle = BorderStyle.None,
                    TextAlign = HorizontalAlignment.Right,
                    ReadOnly = false,
                    Enabled = true,
                    TabStop = true,
                    Width = 72,
                    Location = new Point(6, 5),
                    Tag = rowIdx
                };
                var unitLbl = new Label
                {
                    Text = "M",
                    Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                    ForeColor = FloorsHostBridge034.Slate500,
                    Location = new Point(80, 7),
                    AutoSize = true
                };
                var boxHost = new System.Windows.Forms.Panel
                {
                    Size = new Size(boxWidth, 28),
                    Location = new Point(boxLeft, 13),
                    BackColor = Color.White
                };
                boxHost.Paint += delegate(object s, PaintEventArgs e)
                {
                    bool active = selectedRowIndex == rowIdx;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, boxHost.Width - 1.5f, boxHost.Height - 1.5f), 8f))
                    using (var p = new Pen(active ? FloorsHostBridge034.Teal600 : Color.FromArgb(148, 163, 184), active ? 2f : 1.5f))
                        e.Graphics.DrawPath(p, path);
                };
                FloorsHostBridge034.RoundControl(boxHost, 8);
                boxHost.Controls.Add(valBox);
                boxHost.Controls.Add(unitLbl);

                lastValidTexts[rowIdx] = valBox.Text;
                valBox.TextChanged += delegate
                {
                    if (!suppressEvents)
                    {
                        dirtyIndices.Add(rowIdx);
                        CommitSingleRow(rowIdx, valBox, false, true);
                    }
                };
                valBox.Enter += delegate { SelectRow(rowIdx, false); };
                valBox.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        e.SuppressKeyPress = true;
                        CommitSingleRow(rowIdx, valBox, true, false);
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        RestoreCommittedOnEscape();
                        e.SuppressKeyPress = true;
                    }
                };
                valBox.Validating += delegate(object s, System.ComponentModel.CancelEventArgs e)
                {
                    if (!dirtyIndices.Contains(rowIdx)) return;
                    if (!CommitSingleRow(rowIdx, valBox, false, false))
                        e.Cancel = true;
                };
                valBox.Leave += delegate
                {
                    if (dirtyIndices.Contains(rowIdx))
                        CommitSingleRow(rowIdx, valBox, false, false);
                };

                Action updateCardVisual = delegate
                {
                    bool active = selectedRowIndex == rowIdx;
                    badgeLabel.Visible = active || it.IsDatum;
                    titleLabel.MaximumSize = new Size(Math.Max(24, boxHost.Left - badgeLabel.Width - 20), 18);
                    badgeLabel.Location = new Point(Math.Min(titleLabel.Right + 6, boxHost.Left - badgeLabel.Width - 6), 7);
                    card.BackColor = active ? FloorsHostBridge034.Teal50 : Color.White;
                    metaLabel.ForeColor = active ? FloorsHostBridge034.Teal700 : FloorsHostBridge034.Slate500;
                    metaLabel.Font = active ? metaBoldFont : metaRegularFont;
                    updateMetaLabel();
                    card.Invalidate();
                    boxHost.Invalidate();
                };
                selectionVisualUpdaters.Add(updateCardVisual);
                updateCardVisual();

                card.Paint += delegate(object s, PaintEventArgs e)
                {
                    bool active = selectedRowIndex == rowIdx;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, card.Width - 1.5f, card.Height - 1.5f), 10f))
                    using (var p = new Pen(active ? FloorsHostBridge034.Teal600 : FloorsHostBridge034.Slate200, active ? 1.8f : 1f))
                        e.Graphics.DrawPath(p, path);
                };
                FloorsHostBridge034.RoundControl(card, 10);

                EventHandler selectRowClick = delegate
                {
                    SelectRow(rowIdx, true);
                };
                card.Click += selectRowClick;
                titleLabel.Click += selectRowClick;
                metaLabel.Click += selectRowClick;
                boxHost.Click += selectRowClick;
                unitLbl.Click += selectRowClick;

                card.Resize += delegate
                {
                    boxHost.Left = card.Width - boxHost.Width - 10;
                    metaLabel.Width = Math.Max(80, boxHost.Left - 14);
                    titleLabel.MaximumSize = new Size(Math.Max(24, boxHost.Left - badgeLabel.Width - 20), 18);
                    badgeLabel.Location = new Point(Math.Min(titleLabel.Right + 6, boxHost.Left - badgeLabel.Width - 6), 7);
                };

                card.Controls.AddRange(new Control[] { boxHost, titleLabel, badgeLabel, metaLabel });
                boxHost.BringToFront();
                levelListPanel.Controls.Add(card);
                rowCards[rowIdx] = card;
                editors[rowIdx] = valBox;
            }
            levelListPanel.ResumeLayout();
        }

        private void ResizeRowCards()
        {
            if (levelListPanel == null) return;
            int cardWidth = Math.Max(220, levelListPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);
            foreach (Control c in rowCards.Values)
            {
                c.Width = cardWidth;
                c.PerformLayout();
            }
        }

        private void SelectRow(int rowIdx, bool focusBox)
        {
            if (rowIdx < 0 || rowIdx >= items.Count) return;
            selectedRowIndex = rowIdx;
            UpdateSelectionOnly();
            if (host != null && !syncingFromHost)
            {
                int targetFloor = SelectedFloorIndex();
                if (ReadHostSelectedFloorIndex() != targetFloor)
                {
                    committingToHost = true;
                    try { FloorsHostBridge034.SelectHostFloor(host, targetFloor); }
                    finally { committingToHost = false; }
                }
            }
            TextBox tb;
            if (focusBox && editors.TryGetValue(rowIdx, out tb) && tb.CanFocus)
                tb.Focus();
        }

        private bool CommitSingleRow(int rowIdx, TextBox valBox, bool fullHostRefresh, bool isLivePreview)
        {
            try
            {
                var it = items[rowIdx];
                if (!dirtyIndices.Contains(rowIdx))
                {
                    if (!isLivePreview)
                        lastValidTexts[rowIdx] = valBox.Text;
                    return true;
                }

                decimal? parsed = FloorsHostBridge034.ParseStrictDecimal(valBox.Text, it.IsDatum);
                if (it.IsDatum && !parsed.HasValue)
                    throw new InvalidOperationException("MẶT SÀN CHUẨN KHÔNG ĐƯỢC ĐỂ TRỐNG.");

                var trial = model.Clone();
                ApplySingleRowChangeToModel(trial, rowIdx, parsed);
                trial.Validate();
                model = trial;
                if (!isLivePreview)
                    committedModel = model.Clone();
                RebuildItemsFromModel();

                suppressEvents = true;
                try
                {
                    for (int k = 0; k < items.Count; k++)
                    {
                        TextBox tb;
                        if (!editors.TryGetValue(k, out tb)) continue;
                        if (isLivePreview && k == rowIdx) continue;
                        tb.Text = FloorsHostBridge034.FormatRaw(items[k].InputStepOrElevation);
                        lastValidTexts[k] = tb.Text;
                    }
                    if (!isLivePreview)
                        dirtyIndices.Clear();
                }
                finally
                {
                    suppressEvents = false;
                }

                UpdateSelectionOnly();
                if (fullHostRefresh)
                    PushModelToHostIfAttached();
                else
                    PushModelDataOnlyToHost();
                return true;
            }
            catch (Exception ex)
            {
                string err = ex.Message.ToUpperInvariant();
                if (statusLeftLabel != null)
                {
                    statusLeftLabel.Text = err;
                    statusLeftLabel.ForeColor = FloorsHostBridge034.DangerRed;
                }
                if (host != null)
                {
                    var stField = typeof(FloorsUi054).GetField("status", BindingFlags.Instance | BindingFlags.NonPublic);
                    var stLbl = stField == null ? null : stField.GetValue(host) as Label;
                    if (stLbl != null)
                    {
                        stLbl.Text = err;
                        stLbl.ForeColor = FloorsHostBridge034.DangerRed;
                    }
                }
                return false;
            }
        }

        private void ApplySingleRowChangeToModel(Floors054 target, int rowIdx, decimal? newStepOrDatum)
        {
            if (rowIdx == 0)
            {
                target.datum = newStepOrDatum.Value;
                return;
            }

            int flIdx = items[rowIdx].FloorIndex;
            var baseZ = target.Elevations();
            var oldAbs = new decimal?[target.floors.Count];
            var oldSteps = new decimal?[target.floors.Count];
            for (int i = 0; i < target.floors.Count; i++)
            {
                oldAbs[i] = target.floors[i].ceilingHeight.HasValue
                    ? (decimal?)(baseZ[i] + target.floors[i].ceilingHeight.Value)
                    : null;
                if (i == 0)
                    oldSteps[i] = target.floors[0].ceilingHeight;
                else if (oldAbs[i].HasValue && oldAbs[i - 1].HasValue)
                    oldSteps[i] = oldAbs[i].Value - oldAbs[i - 1].Value;
            }

            if (!newStepOrDatum.HasValue)
            {
                target.floors[flIdx].ceilingHeight = null;
                return;
            }

            decimal newAbsAtFl;
            if (flIdx == 0)
            {
                newAbsAtFl = baseZ[0] + newStepOrDatum.Value;
            }
            else if (oldAbs[flIdx - 1].HasValue)
            {
                newAbsAtFl = oldAbs[flIdx - 1].Value + newStepOrDatum.Value;
            }
            else
            {
                newAbsAtFl = baseZ[flIdx] + newStepOrDatum.Value;
            }

            decimal newCeilH = newAbsAtFl - baseZ[flIdx];
            if (newCeilH < 0m)
            {
                throw new InvalidOperationException(string.Format(
                    "CỐT TRẦN {0} ({1} M) THẤP HƠN CỐT SÀN ({2} M).",
                    target.floors[flIdx].name.ToUpperInvariant(),
                    FloorsHostBridge034.FormatSigned(newAbsAtFl),
                    FloorsHostBridge034.FormatSigned(baseZ[flIdx])));
            }

            target.floors[flIdx].ceilingHeight = newCeilH;
            decimal runningAbs = newAbsAtFl;

            // Keep subsequent incremental steps intact in the contiguous ceiling chain
            for (int k = flIdx + 1; k < target.floors.Count; k++)
            {
                if (!oldSteps[k].HasValue) break;
                runningAbs = checked(runningAbs + oldSteps[k].Value);
                decimal h = runningAbs - baseZ[k];
                if (h < 0m)
                {
                    throw new InvalidOperationException(string.Format(
                        "SAU KHI CỘNG DỒN, CỐT TRẦN {0} ({1} M) THẤP HƠN CỐT SÀN ({2} M).",
                        target.floors[k].name.ToUpperInvariant(),
                        FloorsHostBridge034.FormatSigned(runningAbs),
                        FloorsHostBridge034.FormatSigned(baseZ[k])));
                }
                target.floors[k].ceilingHeight = h;
            }
        }

        private bool CommitAllPending()
        {
            for (int i = 0; i < items.Count; i++)
            {
                TextBox tb;
                if (!editors.TryGetValue(i, out tb) || !dirtyIndices.Contains(i)) continue;
                if (!CommitSingleRow(i, tb, true, false))
                    return false;
            }
            return true;
        }

        private void RestoreCommittedOnEscape()
        {
            if (committedModel == null) return;
            model = committedModel.Clone();
            RebuildItemsFromModel();
            suppressEvents = true;
            try
            {
                for (int k = 0; k < items.Count; k++)
                {
                    TextBox tb;
                    if (editors.TryGetValue(k, out tb))
                    {
                        tb.Text = FloorsHostBridge034.FormatRaw(items[k].InputStepOrElevation);
                        lastValidTexts[k] = tb.Text;
                    }
                }
                dirtyIndices.Clear();
            }
            finally
            {
                suppressEvents = false;
            }
            UpdateSelectionOnly();
            PushModelDataOnlyToHost();
        }

        private void SyncHostCeilingInputPrecision()
        {
            if (host == null || syncingCeilingPrecision) return;
            syncingCeilingPrecision = true;
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(FloorsUi054);
                var live = type.GetField("data", flags).GetValue(host) as Floors054;
                var ceilingInput = type.GetField("ceilingInput", flags).GetValue(host) as TextBox;
                if (live == null || ceilingInput == null) return;

                int selFl = ReadHostSelectedFloorIndex();
                var roomMethod = type.GetMethod("RoomId", flags);
                string curRoom = roomMethod == null ? null : roomMethod.Invoke(host, null) as string;
                var fl = live.floors[selFl];
                decimal? own = curRoom == null
                    ? fl.ceilingHeight
                    : fl.rooms.Where(r => r.id == curRoom).Select(r => r.ceilingHeight).FirstOrDefault();

                if (own.HasValue && own.Value != Math.Round(own.Value, 3))
                {
                    string exact = own.Value.ToString("0.######", CultureInfo.InvariantCulture);
                    if (ceilingInput.Text != exact)
                    {
                        var refField = type.GetField("refreshingCeiling", flags);
                        if (refField != null) refField.SetValue(host, true);
                        try { ceilingInput.Text = exact; }
                        finally { if (refField != null) refField.SetValue(host, false); }
                        var preview = type.GetMethod("PreviewCeiling", flags);
                        if (preview != null) preview.Invoke(host, null);
                    }
                }
            }
            finally
            {
                syncingCeilingPrecision = false;
            }
        }

        private void PushModelDataOnlyToHost()
        {
            if (host == null || syncingFromHost || committingToHost) return;
            committingToHost = true;
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(FloorsUi054);
                var copy = model.Clone();
                copy.Validate();
                type.GetField("data", flags).SetValue(host, copy);
                var datumBox = type.GetField("datum", flags).GetValue(host) as TextBox;
                if (datumBox != null)
                    datumBox.Text = copy.datum.ToString(CultureInfo.InvariantCulture);
                var refreshCeiling = type.GetMethod("RefreshCeiling", flags);
                if (refreshCeiling != null) refreshCeiling.Invoke(host, null);
                SyncHostCeilingInputPrecision();
            }
            finally
            {
                committingToHost = false;
            }
        }

        private void PushModelToHostIfAttached()
        {
            if (host == null || syncingFromHost || committingToHost) return;
            committingToHost = true;
            try
            {
                int retFloor = SelectedFloorIndex();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var roomMethod = typeof(FloorsUi054).GetMethod("RoomId", flags);
                string curRoom = roomMethod == null ? null : roomMethod.Invoke(host, null) as string;
                if (!string.IsNullOrEmpty(curRoom) &&
                    !model.floors[retFloor].rooms.Any(r => r.id == curRoom))
                    curRoom = null;
                FloorsHostBridge034.ApplyHostResult(host, model.Clone(), retFloor, curRoom,
                    "ĐÃ CẬP NHẬT MẶT CẮT TẦNG & CAO ĐỘ TÍNH TỪ SÀN. BẤM LƯU VÀO DWG ĐỂ GHI BẢN VẼ.");
                SyncHostCeilingInputPrecision();
            }
            finally
            {
                committingToHost = false;
            }
        }

        private void ApplyChangesToHost()
        {
            if (!CommitAllPending()) return;
            try
            {
                model.Validate();
                PushModelToHostIfAttached();
                if (statusLeftLabel != null)
                {
                    statusLeftLabel.Text = "ĐÃ ÁP DỤNG MẶT CẮT TẦNG VÀO INPUT BKL.";
                    statusLeftLabel.ForeColor = FloorsHostBridge034.Teal700;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message.ToUpperInvariant(), "KIỂM TRA MẶT CẮT TẦNG", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateStatusBar()
        {
            if (selectedRowIndex >= 0 && selectedRowIndex < items.Count)
            {
                var it = items[selectedRowIndex];
                string absStr = it.AbsoluteElevation.HasValue ? FloorsHostBridge034.FormatSigned(it.AbsoluteElevation.Value) + " M" : "CHƯA NHẬP";
                string flStr = !it.IsDatum && it.HeightFromFloor.HasValue
                    ? " · TỪ SÀN: " + FloorsHostBridge034.FormatRaw(it.HeightFromFloor) + " M"
                    : "";
                statusLeftLabel.ForeColor = FloorsHostBridge034.Slate500;
                statusLeftLabel.Text = string.Format("ĐANG CHỌN: {0} ({1}{2})", it.Name, absStr, flStr);
            }
            statusRightLabel.Text = string.Format("{0} MỐC CAO ĐỘ", items.Count);
        }

        private void ResizeSectionCanvas()
        {
            int cw = Math.Max(360, sectionScrollContainer.ClientSize.Width);
            int minH = Math.Max(340, sectionScrollContainer.ClientSize.Height);
            int targetH = Math.Max(minH, 90 + items.Count * 68);
            sectionCanvas.Size = new Size(cw, targetH);
        }

        private void PaintSection(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            int w = sectionCanvas.Width;
            int h = sectionCanvas.Height;
            if (w < 280 || h < 200) return;

            float xWallL = 24f;
            float xWallR = Math.Max(152f, w * 0.36f);
            float xRail = xWallR + 28f;
            float topY = 50f;
            float bottomY = h - 46f;

            using (var railPen = new Pen(FloorsHostBridge034.Slate200, 1f) { DashStyle = DashStyle.Dash })
                g.DrawLine(railPen, xRail, 22f, xRail, bottomY + 14f);
            using (var hdrFont = new Font("Segoe UI", 7.3f, FontStyle.Bold))
            using (var hdrBrush = new SolidBrush(FloorsHostBridge034.Slate500))
                g.DrawString("MỐC CAO ĐỘ (M)", hdrFont, hdrBrush, xRail + 8f, 6f);

            var baseZ = model.Elevations();
            int count = items.Count;
            var plotElevs = new decimal[count];
            for (int i = 0; i < count; i++)
            {
                if (items[i].AbsoluteElevation.HasValue)
                    plotElevs[i] = items[i].AbsoluteElevation.Value;
                else
                    plotElevs[i] = i == 0 ? model.datum : baseZ[items[i].FloorIndex] + 3.600m;
            }

            decimal minZ = Math.Min(plotElevs.Min(), baseZ.Min());
            decimal maxZ = Math.Max(plotElevs.Max(), baseZ.Max());
            if (maxZ <= minZ) maxZ = minZ + 3.600m;

            float spanY = Math.Max(80f, bottomY - topY);
            Func<decimal, float> yScale = delegate(decimal zVal)
            {
                double ratio = (double)((zVal - minZ) / (maxZ - minZ));
                return bottomY - (float)(ratio * spanY);
            };

            var yLine = new float[count];
            var yCard = new float[count];
            for (int i = 0; i < count; i++)
            {
                yLine[i] = yScale(plotElevs[i]);
                yCard[i] = yLine[i];
            }

            // Deconflict ONLY right-rail callout cards
            float minCardGap = 40f;
            for (int i = 1; i < count; i++)
            {
                if (yCard[i - 1] - yCard[i] < minCardGap)
                    yCard[i] = yCard[i - 1] - minCardGap;
            }
            if (count > 0 && yCard[count - 1] < topY)
            {
                float shiftDown = topY - yCard[count - 1];
                for (int i = 0; i < count; i++)
                    yCard[i] = Math.Min(bottomY, yCard[i] + shiftDown);
            }

            // Highlight selected floor zone strictly between that floor's scaled base and ceiling
            if (selectedRowIndex > 0 && selectedRowIndex < count)
            {
                int selFlIdx = items[selectedRowIndex].FloorIndex;
                float yZoneTop = yLine[selectedRowIndex];
                float yZoneBottom = yScale(baseZ[selFlIdx]);
                float zoneHeight = Math.Max(0f, yZoneBottom - yZoneTop);

                if (zoneHeight > 0.5f)
                {
                    using (var zoneFill = new SolidBrush(Color.FromArgb(28, 13, 148, 136)))
                    using (var accentBar = new SolidBrush(FloorsHostBridge034.Teal600))
                    {
                        g.FillRectangle(zoneFill, xWallL + 10f, yZoneTop, xWallR - xWallL - 10f, zoneHeight);
                        g.FillRectangle(accentBar, xWallL + 10f, yZoneTop, 5f, zoneHeight);
                    }

                    if (zoneHeight >= 28f)
                    {
                        float badgeY = (yZoneTop + yZoneBottom) * 0.5f - 13f;
                        var pillRect = new RectangleF(xWallL + 20f, badgeY, Math.Min(144f, xWallR - xWallL - 28f), 24f);
                        using (var pillBg = new SolidBrush(Color.White))
                        using (var pillPen = new Pen(FloorsHostBridge034.Teal600, 1.2f))
                        using (var pillFont = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                        {
                            g.FillRectangle(pillBg, pillRect);
                            g.DrawRectangle(pillPen, pillRect.X, pillRect.Y, pillRect.Width, pillRect.Height);
                            TextRenderer.DrawText(g, (model.floors[selFlIdx].name + " · ĐANG CHỌN").ToUpperInvariant(),
                                pillFont, Rectangle.Round(pillRect), FloorsHostBridge034.Teal700,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                        }
                    }
                }
            }

            // Structural side walls
            float wallTop = yLine.Min() - 12f;
            float wallBottom = yLine[0];
            using (var wallBrush = new HatchBrush(HatchStyle.ForwardDiagonal, FloorsHostBridge034.Slate500, FloorsHostBridge034.Slate200))
            using (var wallPen = new Pen(FloorsHostBridge034.Navy700, 1.5f))
            {
                g.FillRectangle(wallBrush, xWallL, wallTop, 9f, wallBottom - wallTop);
                g.DrawRectangle(wallPen, xWallL, wallTop, 9f, wallBottom - wallTop);
                g.FillRectangle(wallBrush, xWallR, wallTop, 9f, wallBottom - wallTop);
                g.DrawRectangle(wallPen, xWallR, wallTop, 9f, wallBottom - wallTop);
            }

            // Datum ground hatch
            using (var groundHatch = new HatchBrush(HatchStyle.ForwardDiagonal, FloorsHostBridge034.Slate500, Color.White))
                g.FillRectangle(groundHatch, xWallL - 22f, wallBottom, xWallR - xWallL + 52f, 22f);

            // Draw each level line + right callout card
            for (int i = 0; i < count; i++)
            {
                var it = items[i];
                float yl = yLine[i];
                float yc = yCard[i];
                bool selected = i == selectedRowIndex;

                if (it.IsDatum)
                {
                    using (var pen = new Pen(selected ? FloorsHostBridge034.Teal600 : FloorsHostBridge034.Navy900, 2.8f))
                        g.DrawLine(pen, xWallL - 22f, yl, xWallR + 30f, yl);
                    using (var ext = new Pen(selected ? FloorsHostBridge034.Teal600 : FloorsHostBridge034.Navy900, 1.3f))
                        g.DrawLine(ext, xWallR + 30f, yl, xRail, yc);
                }
                else
                {
                    Color lineCol = selected ? FloorsHostBridge034.Teal600 : FloorsHostBridge034.Navy700;
                    using (var pen = new Pen(lineCol, selected ? 2.4f : 1.8f) { DashStyle = DashStyle.Dash })
                        g.DrawLine(pen, xWallL + 9f, yl, xWallR, yl);
                    using (var ext = new Pen(selected ? FloorsHostBridge034.Teal600 : FloorsHostBridge034.Slate500, selected ? 1.6f : 1.0f))
                        g.DrawLine(ext, xWallR + 9f, yl, xRail, yc);

                    if (!selected)
                    {
                        float flBaseY = yScale(baseZ[it.FloorIndex]);
                        if ((flBaseY - yl) >= 18f)
                        {
                            float labelY = (yl + flBaseY) * 0.5f - 8f;
                            using (var zFont = new Font("Segoe UI", 8f, FontStyle.Bold))
                            using (var zBrush = new SolidBrush(FloorsHostBridge034.Slate500))
                                g.DrawString(model.floors[it.FloorIndex].name.ToUpperInvariant(), zFont, zBrush, xWallL + 18f, labelY);
                        }
                    }
                }

                Color markerCol = selected ? FloorsHostBridge034.Teal600 : FloorsHostBridge034.Navy800;
                FloorsHostBridge034.DrawElevationTriangle(g, xRail, yc, markerCol);

                float cardW = Math.Max(136f, w - xRail - 18f);
                var cardRect = new RectangleF(xRail + 10f, yc - 17f, cardW, 36f);
                var lineBand = new RectangleF(12f, yl - 14f, xRail - 12f, 28f);
                it.CardHitBox = cardRect;
                it.LineHitBox = lineBand;
                it.DrawnLineY = yl;

                if (selected)
                {
                    using (var bg = new SolidBrush(FloorsHostBridge034.Teal50))
                    using (var pen = new Pen(FloorsHostBridge034.Teal600, 1.5f))
                    {
                        g.FillRectangle(bg, cardRect);
                        g.DrawRectangle(pen, cardRect.X, cardRect.Y, cardRect.Width, cardRect.Height);
                    }
                }

                string valLabel;
                if (it.IsDatum)
                    valLabel = FloorsHostBridge034.FormatSigned(it.AbsoluteElevation.Value) + " M";
                else if (it.AbsoluteElevation.HasValue)
                    valLabel = FloorsHostBridge034.FormatSigned(it.AbsoluteElevation.Value) + " M (SÀN: " +
                        FloorsHostBridge034.FormatRaw(it.HeightFromFloor) + " M)";
                else
                    valLabel = "CHƯA NHẬP";

                using (var nFont = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                using (var vFont = new Font("Consolas", 8.8f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, it.Name, nFont,
                        new Rectangle((int)cardRect.X + 6, (int)cardRect.Y + 2, (int)cardRect.Width - 10, 15),
                        selected ? FloorsHostBridge034.Teal700 : FloorsHostBridge034.Navy800,
                        TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, valLabel, vFont,
                        new Rectangle((int)cardRect.X + 6, (int)cardRect.Y + 17, (int)cardRect.Width - 10, 16),
                        it.AbsoluteElevation.HasValue ? (selected ? FloorsHostBridge034.Teal700 : FloorsHostBridge034.Navy900) : FloorsHostBridge034.DangerRed,
                        TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            }
        }

        private void HandleDiagramClick(object sender, MouseEventArgs e)
        {
            int bestCardIdx = -1;
            float bestCardDist = float.MaxValue;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var card = items[i].CardHitBox;
                if (card.Contains(e.Location))
                {
                    float dist = Math.Abs(e.Y - (card.Top + card.Height * 0.5f));
                    if (dist < bestCardDist)
                    {
                        bestCardDist = dist;
                        bestCardIdx = i;
                    }
                }
            }
            if (bestCardIdx >= 0)
            {
                SelectRow(bestCardIdx, true);
                return;
            }

            int bestLineIdx = -1;
            float bestLineDist = float.MaxValue;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (items[i].LineHitBox.Contains(e.Location))
                {
                    float dist = Math.Abs(e.Y - items[i].DrawnLineY);
                    if (dist < bestLineDist)
                    {
                        bestLineDist = dist;
                        bestLineIdx = i;
                    }
                }
            }
            if (bestLineIdx >= 0)
                SelectRow(bestLineIdx, true);
        }

        private void AddFloorInline()
        {
            if (!CommitAllPending()) return;
            using (var dlg = new Form
            {
                Text = "THÊM TẦNG MỚI",
                ClientSize = new Size(406, 134),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = Font
            })
            {
                var name = new TextBox { Left = 196, Top = 14, Width = 192, Text = "TẦNG " + (model.floors.Count + 1) };
                var stepBox = new TextBox { Left = 196, Top = 48, Width = 192, Text = "3,600" };
                var ok = new Button
                {
                    Text = "THÊM TẦNG",
                    Left = 278,
                    Top = 86,
                    Size = new Size(110, 30),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = FloorsHostBridge034.Teal600,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
                };
                ok.FlatAppearance.BorderSize = 0;
                ok.Click += delegate
                {
                    try
                    {
                        decimal? stepVal = FloorsHostBridge034.ParseStrictDecimal(stepBox.Text, false);
                        if (!stepVal.HasValue || stepVal.Value <= 0m)
                            throw new InvalidOperationException("NHẬP CHIỀU CAO TẦNG MỚI > 0 M.");

                        var trial = model.Clone();
                        int prevIdx = trial.floors.Count - 1;
                        decimal prevRise = trial.floors[prevIdx].ceilingHeight.HasValue && trial.floors[prevIdx].ceilingHeight.Value > 0m
                            ? trial.floors[prevIdx].ceilingHeight.Value
                            : stepVal.Value;
                        trial.Insert(prevIdx, name.Text.Trim().ToUpperInvariant(), prevRise);
                        trial.floors[trial.floors.Count - 1].ceilingHeight = stepVal.Value;
                        trial.Validate();
                        model = trial;
                        committedModel = model.Clone();
                        dlg.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(dlg, ex.Message.ToUpperInvariant(), "THÊM TẦNG MỚI");
                    }
                };
                dlg.Controls.AddRange(new Control[]
                {
                    new Label { Text = "TÊN TẦNG", Left = 14, Top = 17, Width = 176, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold) },
                    name,
                    new Label { Text = "TỪ TRẦN TẦNG DƯỚI LÊN (M)", Left = 14, Top = 51, Width = 176, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold) },
                    stepBox,
                    ok
                });
                dlg.AcceptButton = ok;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    RebuildItemsFromModel();
                    selectedRowIndex = items.Count - 1;
                    RefreshAll();
                    PushModelToHostIfAttached();
                }
            }
        }

        private void DeleteFloorInline()
        {
            if (!CommitAllPending()) return;
            try
            {
                if (model.floors.Count <= 1)
                    throw new InvalidOperationException("CẦN GIỮ ÍT NHẤT MỘT TẦNG.");

                int flIdx = SelectedFloorIndex();
                var fl = model.floors[flIdx];
                Func<string, bool> linked = null;
                if (host != null)
                {
                    var linkedField = typeof(FloorsUi054).GetField("linked", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (linkedField != null) linked = linkedField.GetValue(host) as Func<string, bool>;
                }
                if (linked != null && linked(fl.id))
                    throw new InvalidOperationException("TẦNG ĐANG LIÊN KẾT ĐỐI TƯỢNG CAD, KHÔNG THỂ XÓA.");

                if (fl.rooms.Count > 0)
                {
                    var ans = MessageBox.Show(this,
                        string.Format("TẦNG {0} ĐANG CÓ {1} PHÒNG. XÓA TẦNG VÀ TOÀN BỘ PHÒNG TRONG TẦNG?",
                            fl.name.ToUpperInvariant(), fl.rooms.Count),
                        "XÁC NHẬN XÓA TẦNG",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (ans != DialogResult.Yes) return;
                }

                var trial = model.Clone();
                trial.floors[flIdx].rooms.Clear();
                trial.Delete(flIdx, linked);
                trial.Validate();
                model = trial;
                committedModel = model.Clone();
                RebuildItemsFromModel();
                selectedRowIndex = Math.Min(flIdx + 1, items.Count - 1);
                RefreshAll();
                PushModelToHostIfAttached();
                if (statusLeftLabel != null)
                {
                    statusLeftLabel.Text = "ĐÃ XÓA TẦNG " + fl.name.ToUpperInvariant() + ".";
                    statusLeftLabel.ForeColor = FloorsHostBridge034.Teal700;
                }
            }
            catch (Exception ex)
            {
                if (statusLeftLabel != null)
                {
                    statusLeftLabel.Text = ex.Message.ToUpperInvariant();
                    statusLeftLabel.ForeColor = FloorsHostBridge034.DangerRed;
                }
            }
        }

        private static string DefaultTemplateDirectory()
        {
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TVXD", "MEPS060");
        }

        private void AutoSaveLastTemplate(Floors054 source)
        {
            if (source == null) return;
            try
            {
                string dir = DefaultTemplateDirectory();
                System.IO.Directory.CreateDirectory(dir);
                Floors054.WriteTemplate(
                    System.IO.Path.Combine(dir, "LAST_INPUT.meps-input.json"),
                    source.Template("LAST_INPUT"));
            }
            catch (Exception ex)
            {
                if (statusLeftLabel != null)
                {
                    statusLeftLabel.Text = ("CHƯA LƯU ĐƯỢC MẪU TỰ ĐỘNG: " + ex.Message).ToUpperInvariant();
                    statusLeftLabel.ForeColor = FloorsHostBridge034.DangerRed;
                }
            }
        }

        private void SaveTemplateInline()
        {
            if (!CommitAllPending()) return;
            try
            {
                model.Validate();
                string dir = DefaultTemplateDirectory();
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                using (var dialog = new SaveFileDialog
                {
                    Title = "LƯU MẪU INPUT",
                    Filter = "Mẫu INPUT (*.meps-input.json)|*.meps-input.json",
                    InitialDirectory = dir,
                    FileName = "MODULE_INPUT.meps-input.json",
                    OverwritePrompt = true
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    Floors054.WriteTemplate(dialog.FileName,
                        model.Template(System.IO.Path.GetFileNameWithoutExtension(dialog.FileName)));
                    if (statusLeftLabel != null)
                    {
                        statusLeftLabel.Text = "ĐÃ LƯU MẪU: " + System.IO.Path.GetFileName(dialog.FileName).ToUpperInvariant();
                        statusLeftLabel.ForeColor = FloorsHostBridge034.Teal700;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message.ToUpperInvariant(), "LƯU MẪU");
            }
        }

        private void OpenTemplateInline()
        {
            try
            {
                string dir = DefaultTemplateDirectory();
                using (var dialog = new OpenFileDialog
                {
                    Title = "MỞ MẪU INPUT",
                    Filter = "Mẫu INPUT (*.meps-input.json)|*.meps-input.json",
                    InitialDirectory = System.IO.Directory.Exists(dir) ? dir : string.Empty,
                    CheckFileExists = true
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    var next = Floors054.FromTemplate(System.IO.File.ReadAllText(dialog.FileName));
                    next.Validate();
                    model = next;
                    committedModel = model.Clone();
                    RebuildItemsFromModel();
                    selectedRowIndex = items.Count > 1 ? 1 : 0;
                    RefreshAll();
                    PushModelToHostIfAttached();
                    if (statusLeftLabel != null)
                    {
                        statusLeftLabel.Text = "ĐÃ MỞ MẪU: " + System.IO.Path.GetFileName(dialog.FileName).ToUpperInvariant();
                        statusLeftLabel.ForeColor = FloorsHostBridge034.Teal700;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message.ToUpperInvariant(), "MỞ MẪU");
            }
        }

        private void SaveToDwgAndTemplate()
        {
            if (!CommitAllPending()) return;
            try
            {
                model.Validate();
                PushModelToHostIfAttached();
                if (host != null)
                {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var type = typeof(FloorsUi054);
                    var heightsField = type.GetField("heights", flags);
                    var heightsGrid = heightsField == null ? null : heightsField.GetValue(host) as DataGridView;
                    var commit = type.GetMethod("CommitInputs", flags);
                    if (!host.ValidateChildren() || (heightsGrid != null && !heightsGrid.EndEdit()) ||
                        (commit != null && !(bool)commit.Invoke(host, null)))
                        return;

                    var copy = model.Clone();
                    copy.Validate();
                    AutoSaveLastTemplate(copy);
                    host.Result = copy;
                    host.DialogResult = DialogResult.OK;
                    host.Close();
                }
                else
                {
                    AutoSaveLastTemplate(model);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message.ToUpperInvariant(), "LƯU VÀO DWG", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
