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
    internal sealed class SectionCanvas033 : System.Windows.Forms.Panel
    {
        public SectionCanvas033()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    public enum DeviceIconKind033
    {
        Socket,
        Switch,
        Panel,
        WallLight,
        Pendant,
        CeilingSurface,
        CeilingRecessed,
        Generic
    }

    public sealed class DeviceVisualStyle033
    {
        public string Code;
        public string Description;
        public Color AccentColor;
        public Color BadgeBackColor;
        public DeviceIconKind033 Kind;
    }

    internal sealed class PlottedDevice033
    {
        public DeviceHeight055 Device;
        public DeviceVisualStyle033 Style;
        public decimal? EffectiveHeight;
        public decimal? CommonHeight;
        public bool IsOwn;
        public bool ExceedsCeiling;
        public float WallX;
        public float Y;
        public float LabelY;
        public RectangleF SymbolHitBox;
        public RectangleF CalloutHitBox;
    }

    public sealed class DeviceHeightsDialog033 : Form
    {
        private readonly DeviceHeightsPanel033 panel;

        public Floors054 ResultModel { get { return panel.ResultModel; } }

        public static void Attach(FloorsUi054 host)
        {
            if (host == null) return;
            var tabs = FloorsHostBridge034.FindTabControl(host);
            if (tabs == null) return;
            var deviceTab = tabs.TabPages.Cast<TabPage>()
                .FirstOrDefault(t => string.Equals(t.Text, "CAO ĐỘ THIẾT BỊ", StringComparison.OrdinalIgnoreCase));
            if (deviceTab == null || deviceTab.Controls.Cast<Control>().Any(c => c.Name == "inlineDeviceHeights033"))
                return;

            foreach (Control oldCtrl in deviceTab.Controls.Cast<Control>().ToList())
                oldCtrl.Visible = false;
            deviceTab.Controls.Clear();
            deviceTab.Padding = new Padding(0);

            var inlinePanel = new DeviceHeightsPanel033(host)
            {
                Name = "inlineDeviceHeights033",
                Dock = DockStyle.Fill
            };
            deviceTab.Controls.Add(inlinePanel);

            host.MinimumSize = new Size(Math.Max(host.MinimumSize.Width, 1080), Math.Max(host.MinimumSize.Height, 620));
            if (host.Width < 1140) host.Width = 1140;
            if (host.Height < 660) host.Height = 660;
        }

        public DeviceHeightsDialog033(Floors054 source, string initialFloorId, string initialRoomId)
        {
            Text = "INPUT BKL / Cao độ thiết bị";
            ClientSize = new Size(1080, 636);
            MinimumSize = new Size(920, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 9f);

            panel = new DeviceHeightsPanel033(source, initialFloorId, initialRoomId)
            {
                Dock = DockStyle.Fill
            };
            Controls.Add(panel);
            if (panel.InitialFocusControl != null)
                ActiveControl = panel.InitialFocusControl;
        }

        public DeviceHeightsDialog033(Floors054 source)
            : this(source, null, null)
        {
        }

        internal static void ComputeCalloutLabelPositions(IList<PlottedDevice033> sortedTopToBottom, float minGap, float minTopY, float maxBottomY)
        {
            DeviceHeightsPanel033.ComputeCalloutLabelPositions(sortedTopToBottom, minGap, minTopY, maxBottomY);
        }

        public static void CopyRoomHeights(Floors054 targetModel, string sourceRoomId, IEnumerable<string> destinationRoomIds, bool overwriteInherited)
        {
            DeviceHeightsPanel033.CopyRoomHeights(targetModel, sourceRoomId, destinationRoomIds, overwriteInherited);
        }

        public static DeviceVisualStyle033 ClassifyDevice(string name)
        {
            return DeviceHeightsPanel033.ClassifyDevice(name);
        }
    }

    public sealed class DeviceHeightsPanel033 : System.Windows.Forms.Panel
    {
        private static readonly Color Navy900 = Color.FromArgb(15, 37, 68);
        private static readonly Color Navy800 = Color.FromArgb(22, 50, 92);
        private static readonly Color Navy700 = Color.FromArgb(30, 58, 95);
        private static readonly Color Teal700 = Color.FromArgb(15, 118, 110);
        private static readonly Color Teal600 = Color.FromArgb(13, 148, 136);
        private static readonly Color Teal500 = Color.FromArgb(20, 184, 166);
        private static readonly Color Teal50 = Color.FromArgb(240, 253, 250);
        private static readonly Color Amber700 = Color.FromArgb(180, 83, 9);
        private static readonly Color Amber600 = Color.FromArgb(217, 119, 6);
        private static readonly Color Amber50 = Color.FromArgb(255, 251, 235);
        private static readonly Color Slate900 = Color.FromArgb(15, 23, 42);
        private static readonly Color Slate700 = Color.FromArgb(51, 65, 85);
        private static readonly Color Slate600 = Color.FromArgb(71, 85, 105);
        private static readonly Color Slate500 = Color.FromArgb(100, 116, 139);
        private static readonly Color Slate300 = Color.FromArgb(203, 213, 225);
        private static readonly Color Slate200 = Color.FromArgb(226, 232, 240);
        private static readonly Color Slate100 = Color.FromArgb(241, 245, 249);
        private static readonly Color Slate50 = Color.FromArgb(248, 250, 252);
        private static readonly Color DangerRed = Color.FromArgb(185, 28, 28);
        private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

        private readonly FloorsUi054 host;
        private Floors054 model;
        private bool roomMode;
        private string selectedFloorId;
        private string selectedRoomId;
        private string selectedDeviceId;
        private bool matrixViewActive;
        private bool suppressEvents;
        private bool syncingFromHost;
        private bool committingToHost;

        private Label headerScopePill;
        private Button btnModeCommon;
        private Button btnModeRoom;
        private ComboBox floorCombo;
        private Button btnCopyRoom;
        private FlowLayoutPanel roomPillsFlow;
        private Label scopeHintLabel;
        private Label scopeStatLabel;
        private FlowLayoutPanel deviceListPanel;
        private Button btnAddDevice;
        private Button btnRenameDevice;
        private Button btnDeleteDevice;
        private Button btnSave;
        private Label statusLeftLabel;
        private Label statusRightLabel;

        private Label previewTitleLabel;
        private Button btnViewSection;
        private Button btnViewMatrix;
        private System.Windows.Forms.Panel sectionContainer;
        private Label sectionCeilingLabel;
        private SectionCanvas033 sectionCanvas;
        private System.Windows.Forms.Panel matrixContainer;
        private DataGridView matrixGrid;

        private readonly List<PlottedDevice033> plottedItems = new List<PlottedDevice033>();
        private readonly Dictionary<string, TextBox> editorBoxes = new Dictionary<string, TextBox>();
        private readonly Dictionary<string, Button> editorResetButtons = new Dictionary<string, Button>();
        private readonly HashSet<string> dirtyEditors = new HashSet<string>();

        public Floors054 ResultModel { get { return model; } }
        internal Control InitialFocusControl { get; private set; }

        internal DeviceHeightsPanel033(FloorsUi054 hostForm)
        {
            if (hostForm == null) throw new ArgumentNullException("hostForm");
            host = hostForm;
            int floorIdx;
            string roomId;
            Floors054 live;
            if (!FloorsHostBridge034.CommitAndReadHost(host, out live, out floorIdx, out roomId) || live == null)
            {
                live = ReadLiveModelSafe() ?? Floors054.New();
                floorIdx = 0;
                roomId = null;
            }
            string initFloorId = (floorIdx >= 0 && floorIdx < live.floors.Count) ? live.floors[floorIdx].id : live.floors[0].id;
            InitializeState(live, initFloorId, roomId);
            HookHostSync();
        }

        public DeviceHeightsPanel033(Floors054 source, string initialFloorId, string initialRoomId)
        {
            InitializeState(source, initialFloorId, initialRoomId);
        }

        private void InitializeState(Floors054 source, string initialFloorId, string initialRoomId)
        {
            if (source == null) throw new ArgumentNullException("source");
            model = source.Clone();
            model.SeedDevices();
            model.Validate();

            selectedFloorId = !string.IsNullOrEmpty(initialFloorId) && model.floors.Any(f => f.id == initialFloorId)
                ? initialFloorId
                : model.floors[0].id;
            var allRooms = model.floors.SelectMany(f => f.rooms).ToList();
            if (!string.IsNullOrEmpty(initialRoomId) && allRooms.Any(r => r.id == initialRoomId))
            {
                roomMode = true;
                selectedRoomId = initialRoomId;
                var ownerFloor = model.floors.First(f => f.rooms.Any(r => r.id == initialRoomId));
                selectedFloorId = ownerFloor.id;
            }
            else
            {
                roomMode = false;
                var floorRooms = CurrentFloor().rooms;
                selectedRoomId = floorRooms.Count > 0 ? floorRooms[0].id : (allRooms.Count > 0 ? allRooms[0].id : null);
            }

            selectedDeviceId = model.devices.Count > 0 ? model.devices[0].id : null;

            BuildLayout();
            RefreshAll();
            TextBox initDevBox;
            if (!string.IsNullOrEmpty(selectedDeviceId) && editorBoxes.TryGetValue(selectedDeviceId, out initDevBox))
                InitialFocusControl = initDevBox;
        }

        private void HookHostSync()
        {
            var tabs = FloorsHostBridge034.FindTabControl(host);
            if (tabs != null)
            {
                tabs.Deselecting += delegate(object s, TabControlCancelEventArgs e)
                {
                    var myTab = Parent as TabPage;
                    if (myTab != null && e.TabPage == myTab && !syncingFromHost)
                    {
                        if (!CommitAllPendingInputs())
                        {
                            e.Cancel = true;
                            return;
                        }
                        PushModelToHostIfAttached();
                    }
                };
            }
            VisibleChanged += delegate
            {
                if (Visible && !committingToHost)
                {
                    SyncFromHost();
                }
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
                if (datumBox != null && decimal.TryParse(datumBox.Text.Trim().Replace(',', '.'),
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out dVal))
                    copy.datum = dVal;
                return copy;
            }
            catch
            {
                return null;
            }
        }

        public void SyncFromHost()
        {
            if (host == null || syncingFromHost) return;
            syncingFromHost = true;
            try
            {
                var latest = ReadLiveModelSafe();
                if (latest == null) return;
                latest.SeedDevices();
                latest.Validate();
                model = latest;

                if (string.IsNullOrEmpty(selectedFloorId) || !model.floors.Any(f => f.id == selectedFloorId))
                    selectedFloorId = model.floors[0].id;
                var fl = model.floors.First(f => f.id == selectedFloorId);
                if (string.IsNullOrEmpty(selectedRoomId) || !fl.rooms.Any(r => r.id == selectedRoomId))
                    selectedRoomId = fl.rooms.Count > 0 ? fl.rooms[0].id : null;
                if (string.IsNullOrEmpty(selectedDeviceId) || !model.devices.Any(d => d.id == selectedDeviceId))
                    selectedDeviceId = model.devices.Count > 0 ? model.devices[0].id : null;

                dirtyEditors.Clear();
                RefreshAll();
            }
            finally
            {
                syncingFromHost = false;
            }
        }

        private void PushModelToHostIfAttached()
        {
            if (host == null || syncingFromHost || committingToHost) return;
            committingToHost = true;
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var copy = model.Clone();
                typeof(FloorsUi054).GetField("data", flags).SetValue(host, copy);
                var inlineSection = host.Controls.Find("inlineFloorSection035", true).FirstOrDefault() as ElevationSectionPanel035;
                if (inlineSection != null)
                    inlineSection.SyncFromHost(true, true);
            }
            finally
            {
                committingToHost = false;
            }
        }

        private IWin32Window DialogOwner()
        {
            var f = FindForm();
            return (IWin32Window)f ?? this;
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

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = Slate300
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 488));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            body.Controls.Add(BuildLeftPanel(), 0, 0);
            body.Controls.Add(BuildRightPanel(), 1, 0);

            root.Controls.Add(body, 0, 1);
            Controls.Add(root);
        }

        private Control BuildHeaderBar()
        {
            var header = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Navy900,
                Padding = new Padding(16, 8, 16, 8)
            };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Teal600, 3))
                    e.Graphics.DrawLine(pen, 0, header.Height - 2, header.Width, header.Height - 2);
            };

            var title = new Label
            {
                Text = "INPUT BKL  /  Cao độ thiết bị",
                AutoSize = true,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                Location = new Point(16, 13)
            };

            headerScopePill = new Label
            {
                AutoSize = false,
                Size = new Size(196, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Navy800,
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            headerScopePill.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Slate500, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, headerScopePill.Width - 1, headerScopePill.Height - 1);
            };

            var unitPill = new Label
            {
                Text = "Đơn vị: mét (m) · Từ sàn ±0,000",
                AutoSize = false,
                Size = new Size(216, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(19, 78, 74),
                ForeColor = Color.FromArgb(204, 251, 241),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            unitPill.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Teal500, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, unitPill.Width - 1, unitPill.Height - 1);
            };

            Action layoutPills = delegate
            {
                int w = header.ClientSize.Width;
                headerScopePill.Location = new Point(Math.Max(title.Right + 12, w - headerScopePill.Width - 16), 13);
                unitPill.Location = new Point(Math.Max(title.Right + 12, headerScopePill.Left - unitPill.Width - 8), 13);
            };
            header.Resize += delegate { layoutPills(); };
            layoutPills();

            header.Controls.Add(title);
            header.Controls.Add(unitPill);
            header.Controls.Add(headerScopePill);
            return header;
        }

        private Control BuildLeftPanel()
        {
            var panel = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Slate50,
                Padding = new Padding(12, 10, 12, 8),
                Margin = new Padding(0, 0, 1, 0)
            };

            var scopeCard = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.White,
                Padding = new Padding(8, 7, 8, 6)
            };
            scopeCard.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, scopeCard.Width - 1.5f, scopeCard.Height - 1.5f), 10f))
                using (var pen = new Pen(Slate300, 1f))
                    e.Graphics.DrawPath(pen, path);
            };
            FloorsHostBridge034.RoundControl(scopeCard, 10);

            var scopeTop = new System.Windows.Forms.Panel { Dock = DockStyle.Top, Height = 30 };
            btnModeCommon = new Button
            {
                Text = "Thông số chung",
                Size = new Size(116, 27),
                Location = new Point(0, 1),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnModeCommon.FlatAppearance.BorderSize = 1;
            btnModeCommon.Click += delegate { SwitchMode(false); };

            btnModeRoom = new Button
            {
                Text = "Riêng theo phòng",
                Size = new Size(124, 27),
                Location = new Point(118, 1),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnModeRoom.FlatAppearance.BorderSize = 1;
            btnModeRoom.Click += delegate { SwitchMode(true); };

            floorCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 104,
                Location = new Point(252, 2),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            floorCombo.SelectedIndexChanged += delegate
            {
                if (suppressEvents || floorCombo.SelectedIndex < 0) return;
                if (!CommitAllPendingInputs())
                {
                    suppressEvents = true;
                    try { floorCombo.SelectedIndex = Math.Max(0, model.floors.FindIndex(f => f.id == selectedFloorId)); }
                    finally { suppressEvents = false; }
                    return;
                }
                selectedFloorId = model.floors[floorCombo.SelectedIndex].id;
                var fl = CurrentFloor();
                selectedRoomId = fl.rooms.Count > 0 ? fl.rooms[0].id : null;
                RefreshAll();
            };

            btnCopyRoom = new Button
            {
                Text = "Chép phòng...",
                Size = new Size(94, 27),
                Location = new Point(362, 1),
                FlatStyle = FlatStyle.Flat,
                BackColor = Teal50,
                ForeColor = Teal700,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnCopyRoom.FlatAppearance.BorderColor = Teal600;
            btnCopyRoom.FlatAppearance.BorderSize = 1;
            btnCopyRoom.Click += delegate { OpenCopyRoomDialog(); };

            scopeTop.Controls.AddRange(new Control[] { btnModeCommon, btnModeRoom, floorCombo, btnCopyRoom });
            FloorsHostBridge034.RoundControl(btnModeCommon, 9);
            FloorsHostBridge034.RoundControl(btnModeRoom, 9);
            FloorsHostBridge034.RoundControl(btnCopyRoom, 9);

            roomPillsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 31,
                AutoScroll = true,
                WrapContents = true,
                Padding = new Padding(0, 3, 0, 0),
                BackColor = Color.White
            };

            var scopeSub = new System.Windows.Forms.Panel { Dock = DockStyle.Bottom, Height = 20 };
            scopeHintLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Slate600,
                Font = new Font("Segoe UI", 8f),
                AutoEllipsis = true
            };
            scopeStatLabel = new Label
            {
                Dock = DockStyle.Right,
                Width = 136,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Teal700,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold)
            };
            scopeSub.Controls.Add(scopeHintLabel);
            scopeSub.Controls.Add(scopeStatLabel);

            scopeCard.Controls.Add(scopeSub);
            scopeCard.Controls.Add(roomPillsFlow);
            scopeCard.Controls.Add(scopeTop);

            var colHead = new System.Windows.Forms.Panel { Dock = DockStyle.Top, Height = 24, Padding = new Padding(6, 6, 6, 0) };
            colHead.Controls.Add(new Label { Text = "LOẠI THIẾT BỊ", Left = 6, Top = 6, Width = 200, Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), ForeColor = Slate600 });
            colHead.Controls.Add(new Label { Text = "NGUỒN", Left = 228, Top = 6, Width = 86, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), ForeColor = Slate600 });
            colHead.Controls.Add(new Label { Text = "TỪ SÀN (M)", Left = 326, Top = 6, Width = 104, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), ForeColor = Slate600 });

            deviceListPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Slate50,
                Padding = new Padding(0, 2, 0, 2)
            };
            deviceListPanel.SizeChanged += delegate
            {
                int rw = Math.Max(420, deviceListPanel.ClientSize.Width - 22);
                foreach (Control c in deviceListPanel.Controls) c.Width = rw;
            };

            var actionBar = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Bottom,
                Width = 474,
                Height = 38,
                Padding = new Padding(0, 6, 0, 0)
            };
            btnAddDevice = MakeSecondaryButton("+ Thêm loại", 92, 0);
            btnAddDevice.Click += delegate { OpenDeviceNameDialog(false); };
            btnRenameDevice = MakeSecondaryButton("Đổi tên", 72, 98);
            btnRenameDevice.Click += delegate { OpenDeviceNameDialog(true); };
            btnDeleteDevice = MakeSecondaryButton("Xóa", 56, 176);
            btnDeleteDevice.ForeColor = DangerRed;
            btnDeleteDevice.Click += delegate { DeleteSelectedDevice(); };

            btnSave = new Button
            {
                Text = host != null ? "✓ Lưu vào DWG" : "✓ Lưu cao độ",
                Size = new Size(124, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(actionBar.Width - 124, 6),
                FlatStyle = FlatStyle.Flat,
                BackColor = Teal600,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += delegate { SaveAndClose(); };

            actionBar.Controls.AddRange(new Control[] { btnAddDevice, btnRenameDevice, btnDeleteDevice, btnSave });
            FloorsHostBridge034.RoundControl(btnAddDevice, 10);
            FloorsHostBridge034.RoundControl(btnRenameDevice, 10);
            FloorsHostBridge034.RoundControl(btnDeleteDevice, 10);
            FloorsHostBridge034.RoundControl(btnSave, 10);

            var statusBar = new System.Windows.Forms.Panel { Dock = DockStyle.Bottom, Height = 20 };
            statusLeftLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Slate600, Font = new Font("Segoe UI", 8f), AutoEllipsis = true };
            statusRightLabel = new Label { Dock = DockStyle.Right, Width = 165, TextAlign = ContentAlignment.MiddleRight, ForeColor = Slate600, Font = new Font("Segoe UI", 8f) };
            statusBar.Controls.Add(statusLeftLabel);
            statusBar.Controls.Add(statusRightLabel);

            panel.Controls.Add(deviceListPanel);
            panel.Controls.Add(colHead);
            panel.Controls.Add(scopeCard);
            panel.Controls.Add(actionBar);
            panel.Controls.Add(statusBar);

            return panel;
        }

        private static Button MakeSecondaryButton(string text, int width, int left)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(width, 30),
                Location = new Point(left, 6),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(232, 240, 248),
                ForeColor = Navy900,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(100, 116, 139);
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(212, 226, 240);
            return b;
        }

        private Control BuildRightPanel()
        {
            var panel = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(12, 10, 12, 10)
            };

            var head = new System.Windows.Forms.Panel { Dock = DockStyle.Top, Height = 30 };
            previewTitleLabel = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Navy900,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                AutoEllipsis = true
            };

            var tabHost = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Right,
                Width = 256,
                BackColor = Color.FromArgb(226, 232, 240),
                Padding = new Padding(2)
            };
            btnViewSection = new Button
            {
                Text = "Mặt cắt phòng",
                Size = new Size(108, 24),
                Location = new Point(2, 3),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnViewSection.FlatAppearance.BorderSize = 0;
            btnViewSection.Click += delegate { matrixViewActive = false; RefreshRightViewToggle(); };

            btnViewMatrix = new Button
            {
                Text = "So sánh các phòng",
                Size = new Size(140, 24),
                Location = new Point(112, 3),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnViewMatrix.FlatAppearance.BorderSize = 0;
            btnViewMatrix.Click += delegate { if (!CommitAllPendingInputs()) return; matrixViewActive = true; RefreshMatrix(); RefreshRightViewToggle(); };

            tabHost.Controls.Add(btnViewSection);
            tabHost.Controls.Add(btnViewMatrix);
            FloorsHostBridge034.RoundControl(tabHost, 8);
            FloorsHostBridge034.RoundControl(btnViewSection, 7);
            FloorsHostBridge034.RoundControl(btnViewMatrix, 7);
            head.Controls.Add(previewTitleLabel);
            head.Controls.Add(tabHost);

            var frame = new System.Windows.Forms.Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(1)
            };
            frame.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Slate300, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, frame.Width - 1, frame.Height - 1);
            };

            sectionContainer = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var legendBar = new System.Windows.Forms.Panel { Dock = DockStyle.Top, Height = 26, BackColor = Slate50, Padding = new Padding(10, 0, 10, 0) };
            legendBar.Controls.Add(new Label
            {
                Text = "-- Đang chọn    ● Đặt riêng phòng    ■ Sàn ±0,000 m",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Slate700,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold)
            });
            sectionCeilingLabel = new Label
            {
                Dock = DockStyle.Right,
                Width = 175,
                TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Navy700,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold)
            };
            legendBar.Controls.Add(sectionCeilingLabel);

            sectionCanvas = new SectionCanvas033 { Dock = DockStyle.Fill, BackColor = Color.White };
            sectionCanvas.Paint += PaintSection;
            sectionCanvas.MouseClick += HandleSectionClick;
            sectionContainer.Controls.Add(sectionCanvas);
            sectionContainer.Controls.Add(legendBar);

            matrixContainer = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8), Visible = false };
            var matrixIntro = new Label
            {
                Text = "Ô nền vàng cam = cao độ đặt riêng theo phòng; chữ xám = kế thừa Thông số chung. Click 1 lần chọn phòng · Click đúp mở mặt cắt.",
                Dock = DockStyle.Top,
                Height = 28,
                ForeColor = Slate600,
                Font = new Font("Segoe UI", 8.2f)
            };
            matrixGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                ColumnHeadersHeight = 46,
                GridColor = Slate200
            };
            matrixGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            matrixGrid.DefaultCellStyle.SelectionBackColor = Teal50;
            matrixGrid.DefaultCellStyle.SelectionForeColor = Navy900;
            matrixGrid.RowTemplate.Height = 30;
            matrixGrid.ColumnHeadersDefaultCellStyle.BackColor = Navy900;
            matrixGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            matrixGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            matrixGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            matrixGrid.CellClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                SelectMatrixCell(e.RowIndex, e.ColumnIndex);
            };
            matrixGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (SelectMatrixCell(e.RowIndex, e.ColumnIndex))
                {
                    matrixViewActive = false;
                    RefreshRightViewToggle();
                }
            };
            var matrixNote = new Label
            {
                Text = "Nguyên tắc áp dụng BDGKL: Mỗi phòng kế thừa Thông số chung trừ thiết bị đặt riêng; thay đổi 1 phòng không ảnh hưởng các phòng khác.",
                Dock = DockStyle.Bottom,
                Height = 42,
                Padding = new Padding(10, 6, 8, 6),
                BackColor = Teal50,
                ForeColor = Navy800,
                Font = new Font("Segoe UI", 8.1f)
            };
            matrixContainer.Controls.Add(matrixGrid);
            matrixContainer.Controls.Add(matrixNote);
            matrixContainer.Controls.Add(matrixIntro);

            frame.Controls.Add(matrixContainer);
            frame.Controls.Add(sectionContainer);

            panel.Controls.Add(frame);
            panel.Controls.Add(head);
            return panel;
        }

        private Floor054 CurrentFloor()
        {
            return model.floors.FirstOrDefault(f => f.id == selectedFloorId) ?? model.floors[0];
        }

        private Room054 CurrentRoom()
        {
            if (!roomMode || string.IsNullOrEmpty(selectedRoomId)) return null;
            return model.floors.SelectMany(f => f.rooms).FirstOrDefault(r => r.id == selectedRoomId);
        }

        private void SwitchMode(bool toRoomMode)
        {
            if (!CommitAllPendingInputs()) return;
            if (toRoomMode)
            {
                var allRooms = model.floors.SelectMany(f => f.rooms).ToList();
                if (allRooms.Count == 0)
                {
                    statusLeftLabel.Text = "Chưa có phòng nào. Bấm '+ Phòng' để tạo phòng mới.";
                    statusLeftLabel.ForeColor = Amber700;
                    roomMode = true;
                    selectedRoomId = null;
                    RefreshAll();
                    return;
                }
                if (CurrentRoom() == null)
                {
                    var fl = CurrentFloor();
                    var firstInFloor = fl.rooms.Count > 0 ? fl.rooms[0] : allRooms[0];
                    selectedFloorId = model.floors.First(f => f.rooms.Contains(firstInFloor)).id;
                    selectedRoomId = firstInFloor.id;
                }
            }
            roomMode = toRoomMode;
            RefreshAll();
        }

        private void RefreshAll()
        {
            suppressEvents = true;
            try
            {
                RefreshScopeControls();
                RefreshDeviceRows();
                RefreshStatusAndTitles();
                RefreshRightViewToggle();
                RefreshMatrix();
                sectionCanvas.Invalidate();
            }
            finally
            {
                suppressEvents = false;
            }
            PushModelToHostIfAttached();
        }

        private void RefreshScopeControls()
        {
            btnModeCommon.BackColor = roomMode ? Color.FromArgb(226, 232, 240) : Navy900;
            btnModeCommon.ForeColor = roomMode ? Navy900 : Color.White;
            btnModeCommon.FlatAppearance.BorderColor = roomMode ? Color.FromArgb(100, 116, 139) : Navy900;

            btnModeRoom.BackColor = roomMode ? Navy900 : Color.FromArgb(226, 232, 240);
            btnModeRoom.ForeColor = roomMode ? Color.White : Navy900;
            btnModeRoom.FlatAppearance.BorderColor = roomMode ? Navy900 : Color.FromArgb(100, 116, 139);

            floorCombo.Items.Clear();
            foreach (var f in model.floors) floorCombo.Items.Add(f.name);
            int idx = model.floors.FindIndex(f => f.id == selectedFloorId);
            if (idx < 0) { idx = 0; selectedFloorId = model.floors[0].id; }
            floorCombo.SelectedIndex = idx;
            floorCombo.Enabled = roomMode;

            var allRooms = model.floors.SelectMany(f => f.rooms).ToList();
            btnCopyRoom.Enabled = roomMode && CurrentRoom() != null && allRooms.Count > 1;

            while (roomPillsFlow.Controls.Count > 0)
            {
                var oldCtrl = roomPillsFlow.Controls[0];
                roomPillsFlow.Controls.RemoveAt(0);
                oldCtrl.Dispose();
            }
            roomPillsFlow.Height = roomMode ? 58 : 28;
            if (roomPillsFlow.Parent != null)
            {
                roomPillsFlow.Parent.Height = roomMode ? 124 : 92;
                roomPillsFlow.Parent.Invalidate();
            }
            if (!roomMode)
            {
                var info = new Label
                {
                    Text = "Chế độ mặc định chung cho mọi phòng chưa thiết lập riêng.",
                    AutoSize = true,
                    ForeColor = Slate500,
                    Font = new Font("Segoe UI", 8f, FontStyle.Italic),
                    Margin = new Padding(2, 4, 0, 0)
                };
                roomPillsFlow.Controls.Add(info);
            }
            else
            {
                var fl = CurrentFloor();
                if (fl.rooms.Count == 0)
                {
                    roomPillsFlow.Controls.Add(new Label
                    {
                        Text = "Chưa có phòng:",
                        AutoSize = true,
                        ForeColor = Amber700,
                        Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                        Margin = new Padding(2, 4, 6, 0)
                    });
                }
                else
                {
                    foreach (var r in fl.rooms)
                    {
                        var roomRef = r;
                        int ownCount = roomRef.heights.Count;
                        bool active = roomRef.id == selectedRoomId;
                        var pill = new Button
                        {
                            Text = ownCount > 0
                                ? string.Format("{0} ({1} riêng)", roomRef.name, ownCount)
                                : string.Format("{0} (Chung)", roomRef.name),
                            AutoSize = true,
                            Height = 24,
                            FlatStyle = FlatStyle.Flat,
                            BackColor = active ? Teal50 : (ownCount > 0 ? Amber50 : Slate50),
                            ForeColor = active ? Navy900 : (ownCount > 0 ? Amber700 : Slate700),
                            Font = new Font("Segoe UI", 8f, active ? FontStyle.Bold : FontStyle.Regular),
                            Margin = new Padding(0, 1, 5, 1),
                            Padding = new Padding(6, 0, 6, 0),
                            Cursor = Cursors.Hand
                        };
                        pill.FlatAppearance.BorderColor = active ? Teal600 : (ownCount > 0 ? Amber600 : Slate300);
                        pill.FlatAppearance.BorderSize = active ? 2 : 1;
                        pill.Click += delegate
                        {
                            if (!CommitAllPendingInputs()) return;
                            selectedRoomId = roomRef.id;
                            RefreshAll();
                        };
                        FloorsHostBridge034.RoundControl(pill, 9);
                        roomPillsFlow.Controls.Add(pill);
                    }
                }

                var addRoomBtn = new Button
                {
                    Name = "btnAddRoom039",
                    Text = "+ Phòng",
                    AutoSize = true,
                    Height = 24,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Teal600,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                    Margin = new Padding(0, 1, 5, 1),
                    Padding = new Padding(6, 0, 6, 0),
                    Cursor = Cursors.Hand
                };
                addRoomBtn.FlatAppearance.BorderSize = 0;
                addRoomBtn.Click += delegate { OpenRoomNameDialog(false); };
                FloorsHostBridge034.RoundControl(addRoomBtn, 9);
                roomPillsFlow.Controls.Add(addRoomBtn);

                if (CurrentRoom() != null)
                {
                    var renRoomBtn = new Button
                    {
                        Name = "btnRenameRoom039",
                        Text = "Sửa tên",
                        AutoSize = true,
                        Height = 24,
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.White,
                        ForeColor = Navy900,
                        Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                        Margin = new Padding(0, 1, 4, 1),
                        Padding = new Padding(5, 0, 5, 0),
                        Cursor = Cursors.Hand
                    };
                    renRoomBtn.FlatAppearance.BorderColor = Slate300;
                    renRoomBtn.Click += delegate { OpenRoomNameDialog(true); };
                    FloorsHostBridge034.RoundControl(renRoomBtn, 9);
                    roomPillsFlow.Controls.Add(renRoomBtn);

                    var delRoomBtn = new Button
                    {
                        Name = "btnDeleteRoom039",
                        Text = "Xóa phòng",
                        AutoSize = true,
                        Height = 24,
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(254, 242, 242),
                        ForeColor = DangerRed,
                        Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                        Margin = new Padding(0, 1, 4, 1),
                        Padding = new Padding(5, 0, 5, 0),
                        Cursor = Cursors.Hand
                    };
                    delRoomBtn.FlatAppearance.BorderColor = Color.FromArgb(248, 113, 113);
                    delRoomBtn.Click += delegate { DeleteSelectedRoom(); };
                    FloorsHostBridge034.RoundControl(delRoomBtn, 9);
                    roomPillsFlow.Controls.Add(delRoomBtn);
                }
            }
        }

        private void RefreshDeviceRows()
        {
            editorBoxes.Clear();
            editorResetButtons.Clear();
            dirtyEditors.Clear();
            deviceListPanel.SuspendLayout();
            try
            {
                while (deviceListPanel.Controls.Count > 0)
                {
                    var old = deviceListPanel.Controls[0];
                    deviceListPanel.Controls.RemoveAt(0);
                    old.Dispose();
                }

                var room = CurrentRoom();
                string roomId = room == null ? null : room.id;
                if (model.devices.Count > 0 && !model.devices.Any(d => d.id == selectedDeviceId))
                    selectedDeviceId = model.devices[0].id;

                int rowWidth = Math.Max(418, deviceListPanel.ClientSize.Width - 22);
                foreach (var d in model.devices)
                {
                    var dev = d;
                    decimal ownVal = 0m;
                    bool isOwn = room != null && room.heights.TryGetValue(dev.id, out ownVal);
                    decimal? effective = model.Height(dev.id, roomId);
                    bool selected = dev.id == selectedDeviceId;
                    var style = ClassifyDevice(dev.name);

                    var row = new System.Windows.Forms.Panel
                    {
                        Width = rowWidth,
                        Height = 46,
                        BackColor = selected ? Teal50 : Color.White,
                        Margin = new Padding(0, 0, 0, 4),
                        Cursor = Cursors.Hand,
                        Tag = dev.id
                    };
                    row.Paint += delegate(object s, PaintEventArgs e)
                    {
                        var borderColor = selected ? Teal600 : (isOwn ? Amber600 : Slate300);
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, row.Width - 1.5f, row.Height - 1.5f), 10f))
                        using (var pen = new Pen(borderColor, selected ? 2f : 1f))
                            e.Graphics.DrawPath(pen, path);
                        if (selected)
                        {
                            using (var barBrush = new SolidBrush(Teal600))
                                e.Graphics.FillRectangle(barBrush, 2, 7, 4, row.Height - 14);
                        }
                    };
                    FloorsHostBridge034.RoundControl(row, 10);

                    var codeChip = new Label
                    {
                        Text = style.Code,
                        Size = new Size(28, 28),
                        Location = new Point(10, 9),
                        TextAlign = ContentAlignment.MiddleCenter,
                        BackColor = style.BadgeBackColor,
                        ForeColor = style.AccentColor,
                        Font = new Font("Segoe UI", 8f, FontStyle.Bold)
                    };

                    var nameLbl = new Label
                    {
                        Text = dev.name.ToUpperInvariant(),
                        Location = new Point(45, 5),
                        Size = new Size(182, 18),
                        ForeColor = Navy900,
                        Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                        AutoEllipsis = true
                    };

                    var descLbl = new Label
                    {
                        Text = style.Description,
                        Location = new Point(45, 23),
                        Size = new Size(182, 16),
                        ForeColor = selected ? Teal700 : Slate500,
                        Font = new Font("Segoe UI", 7.6f, selected ? FontStyle.Bold : FontStyle.Regular),
                        AutoEllipsis = true
                    };

                    var badgeLbl = new Label
                    {
                        Text = isOwn ? "RIÊNG PHÒNG" : (!effective.HasValue ? "CHƯA NHẬP" : (selected ? "ĐANG CHỌN" : "DÙNG CHUNG")),
                        Location = new Point(232, isOwn ? 5 : 13),
                        Size = new Size(84, 18),
                        TextAlign = ContentAlignment.MiddleCenter,
                        BackColor = isOwn ? Amber50 : (selected && effective.HasValue ? Teal600 : Slate100),
                        ForeColor = !effective.HasValue ? DangerRed : (isOwn ? Amber700 : (selected ? Color.White : Slate700)),
                        Font = new Font("Segoe UI", 7.2f, FontStyle.Bold)
                    };

                    Label refLbl = null;
                    if (isOwn)
                    {
                        refLbl = new Label
                        {
                            Text = "Chung " + FormatRaw(dev.height),
                            Location = new Point(232, 24),
                            Size = new Size(84, 15),
                            TextAlign = ContentAlignment.MiddleCenter,
                            ForeColor = Slate500,
                            Font = new Font("Consolas", 7.5f)
                        };
                    }

                    var boxWrap = new System.Windows.Forms.Panel
                    {
                        Location = new Point(324, 9),
                        Size = new Size(92, 28),
                        BackColor = isOwn ? Color.FromArgb(255, 253, 245) : Color.White
                    };
                    boxWrap.Paint += delegate(object s, PaintEventArgs e)
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var path = FloorsHostBridge034.RoundedPath(new RectangleF(0.5f, 0.5f, boxWrap.Width - 1.5f, boxWrap.Height - 1.5f), 8f))
                        using (var pen = new Pen(selected ? Teal600 : (isOwn ? Amber600 : Slate300), selected ? 1.5f : 1f))
                            e.Graphics.DrawPath(pen, path);
                    };
                    FloorsHostBridge034.RoundControl(boxWrap, 8);

                    var txt = new TextBox
                    {
                        BorderStyle = BorderStyle.None,
                        Text = FormatRaw(effective),
                        TextAlign = HorizontalAlignment.Right,
                        Location = new Point(5, 5),
                        Width = 64,
                        BackColor = boxWrap.BackColor,
                        ForeColor = Navy900,
                        Font = new Font("Consolas", 10f, FontStyle.Bold),
                        Tag = dev.id,
                        Enabled = !roomMode || room != null
                    };
                    var unitLbl = new Label
                    {
                        Text = "m",
                        Location = new Point(71, 5),
                        Size = new Size(16, 18),
                        TextAlign = ContentAlignment.MiddleLeft,
                        ForeColor = Slate500,
                        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
                    };
                    boxWrap.Controls.Add(txt);
                    boxWrap.Controls.Add(unitLbl);
                    boxWrap.Click += delegate { if (txt.CanFocus) txt.Focus(); };
                    unitLbl.Click += delegate { if (txt.CanFocus) txt.Focus(); };
                    editorBoxes[dev.id] = txt;

                    decimal? preEditVal = model.Height(dev.id, roomId);
                    txt.TextChanged += delegate
                    {
                        if (suppressEvents) return;
                        dirtyEditors.Add(dev.id);
                        try
                        {
                            decimal? liveVal = FloorsHostBridge034.ParseStrictDecimal(txt.Text, false);
                            if (!liveVal.HasValue || liveVal.Value >= 0m)
                            {
                                model.SetHeight(dev.id, roomId, liveVal);
                                sectionCanvas.Invalidate();
                                RefreshStatusAndTitles();
                            }
                        }
                        catch { }
                    };
                    txt.Enter += delegate
                    {
                        if (!dirtyEditors.Contains(dev.id))
                            preEditVal = model.Height(dev.id, roomId);
                        if (selectedDeviceId != dev.id)
                        {
                            selectedDeviceId = dev.id;
                            RefreshDeviceSelectionHighlights();
                            sectionCanvas.Invalidate();
                        }
                    };
                    txt.KeyDown += delegate(object s, KeyEventArgs e)
                    {
                        if (e.KeyCode == Keys.Enter)
                        {
                            e.SuppressKeyPress = true;
                            if (!dirtyEditors.Contains(dev.id)) return;
                            if (CommitEditor(dev.id, txt.Text, false))
                                RefreshAll();
                        }
                        else if (e.KeyCode == Keys.Escape)
                        {
                            e.SuppressKeyPress = true;
                            suppressEvents = true;
                            try
                            {
                                model.SetHeight(dev.id, roomId, preEditVal);
                                txt.Text = FormatRaw(preEditVal);
                                dirtyEditors.Remove(dev.id);
                                sectionCanvas.Invalidate();
                                RefreshStatusAndTitles();
                            }
                            finally { suppressEvents = false; }
                        }
                    };
                    bool refreshOnValidated = false;
                    txt.Validating += delegate(object s, System.ComponentModel.CancelEventArgs e)
                    {
                        if (suppressEvents || !dirtyEditors.Contains(dev.id))
                        {
                            refreshOnValidated = false;
                            return;
                        }
                        if (!CommitEditor(dev.id, txt.Text, true))
                        {
                            refreshOnValidated = false;
                            e.Cancel = true;
                        }
                        else
                        {
                            refreshOnValidated = true;
                        }
                    };
                    txt.Validated += delegate
                    {
                        if (suppressEvents || !refreshOnValidated) return;
                        refreshOnValidated = false;
                        RefreshAfterEditOnly(dev.id);
                    };

                    var resetBtn = new Button
                    {
                        Text = "↺",
                        Size = new Size(24, 28),
                        Location = new Point(420, 9),
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.White,
                        ForeColor = Slate600,
                        Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                        Visible = isOwn,
                        Cursor = Cursors.Hand
                    };
                    resetBtn.FlatAppearance.BorderColor = Slate300;
                    FloorsHostBridge034.RoundControl(resetBtn, 8);
                    editorResetButtons[dev.id] = resetBtn;
                    resetBtn.Click += delegate
                    {
                        if (room == null || !CommitAllPendingInputs()) return;
                        model.SetHeight(dev.id, room.id, null);
                        selectedDeviceId = dev.id;
                        RefreshAll();
                    };

                    EventHandler selectRow = delegate
                    {
                        if (selectedDeviceId != dev.id)
                        {
                            if (!CommitAllPendingInputs()) return;
                            selectedDeviceId = dev.id;
                            RefreshAll();
                        }
                    };
                    row.Click += selectRow;
                    codeChip.Click += selectRow;
                    nameLbl.Click += selectRow;
                    descLbl.Click += selectRow;
                    badgeLbl.Click += selectRow;
                    if (refLbl != null) refLbl.Click += selectRow;

                    row.Controls.Add(codeChip);
                    row.Controls.Add(nameLbl);
                    row.Controls.Add(descLbl);
                    row.Controls.Add(badgeLbl);
                    if (refLbl != null) row.Controls.Add(refLbl);
                    row.Controls.Add(boxWrap);
                    row.Controls.Add(resetBtn);
                    deviceListPanel.Controls.Add(row);
                }
            }
            finally
            {
                deviceListPanel.ResumeLayout();
            }
        }

        private void RefreshDeviceSelectionHighlights()
        {
            RefreshStatusAndTitles();
            sectionCanvas.Invalidate();
        }

        private void RefreshAfterEditOnly(string editedId)
        {
            suppressEvents = true;
            try
            {
                TextBox box;
                var room = CurrentRoom();
                if (!string.IsNullOrEmpty(editedId) && editorBoxes.TryGetValue(editedId, out box) && !box.IsDisposed)
                {
                    decimal? val = model.Height(editedId, room == null ? null : room.id);
                    box.Text = FormatRaw(val);
                }
                Button resetBtn;
                if (!string.IsNullOrEmpty(editedId) && editorResetButtons.TryGetValue(editedId, out resetBtn) && !resetBtn.IsDisposed)
                {
                    resetBtn.Visible = room != null && room.heights.ContainsKey(editedId);
                }
                RefreshScopeControls();
                RefreshStatusAndTitles();
                RefreshRightViewToggle();
                RefreshMatrix();
                sectionCanvas.Invalidate();
            }
            finally
            {
                suppressEvents = false;
            }
            PushModelToHostIfAttached();
        }

        private bool CommitEditor(string deviceId, string rawText, bool force)
        {
            if (!force && !dirtyEditors.Contains(deviceId)) return true;
            var room = CurrentRoom();
            if (roomMode && room == null)
            {
                statusLeftLabel.Text = "Chưa chọn phòng để lưu cao độ riêng.";
                statusLeftLabel.ForeColor = DangerRed;
                return false;
            }
            try
            {
                decimal? parsed = FloorsHostBridge034.ParseStrictDecimal(rawText, false);
                model.SetHeight(deviceId, room == null ? null : room.id, parsed);
                dirtyEditors.Remove(deviceId);
                PushModelToHostIfAttached();
                return true;
            }
            catch (Exception ex)
            {
                statusLeftLabel.Text = ex.Message;
                statusLeftLabel.ForeColor = DangerRed;
                return false;
            }
        }

        private bool CommitAllPendingInputs()
        {
            foreach (var id in dirtyEditors.ToList())
            {
                TextBox box;
                if (editorBoxes.TryGetValue(id, out box) && !CommitEditor(id, box.Text, true))
                    return false;
            }
            return true;
        }

        private void RefreshStatusAndTitles()
        {
            var room = CurrentRoom();
            var fl = CurrentFloor();
            decimal? ceil = roomMode
                ? (room != null ? model.CeilingHeight(fl.id, room.id) : fl.ceilingHeight)
                : MaxCommonReferenceCeiling();

            if (!roomMode)
            {
                int defined = model.devices.Count(d => d.height.HasValue);
                scopeHintLabel.Text = "Áp dụng cho mọi phòng chưa đặt riêng · Từ sàn ±0,000 m";
                scopeStatLabel.Text = string.Format("{0} / {1} đã khai báo", defined, model.devices.Count);
                scopeStatLabel.ForeColor = Teal700;
                headerScopePill.Text = "Phạm vi: Thông số chung";
                previewTitleLabel.Text = matrixViewActive ? "Bảng so sánh cao độ các phòng" : "Mặt cắt thiết bị · Mặc định chung";
            }
            else if (room != null)
            {
                int ownCount = room.heights.Count;
                scopeHintLabel.Text = string.Format("{0} · {1}: Nhập số mới để đặt riêng; trống = lấy chung", fl.name, room.name);
                scopeStatLabel.Text = ownCount > 0 ? string.Format("{0} thiết bị đặt riêng", ownCount) : "Đang dùng mặc định";
                scopeStatLabel.ForeColor = ownCount > 0 ? Amber700 : Teal700;
                headerScopePill.Text = string.Format("{0} · {1}", fl.name, room.name);
                previewTitleLabel.Text = matrixViewActive
                    ? "Bảng so sánh cao độ các phòng"
                    : string.Format("Mặt cắt thiết bị · {0} · {1}", fl.name, room.name);
            }
            else
            {
                scopeHintLabel.Text = "Chưa có phòng nào để đặt riêng.";
                scopeStatLabel.Text = "0 phòng";
                scopeStatLabel.ForeColor = Amber700;
                headerScopePill.Text = "Chế độ theo phòng";
                previewTitleLabel.Text = "Bảng so sánh cao độ các phòng";
            }

            sectionCeilingLabel.Text = ceil.HasValue
                ? string.Format("Trần phòng: {0} m", FormatSigned(ceil.Value))
                : "Trần phòng: Chưa khai báo";

            var selDev = model.devices.FirstOrDefault(d => d.id == selectedDeviceId);
            if (selDev != null)
            {
                decimal? eff = model.Height(selDev.id, room == null ? null : room.id);
                bool isOwn = room != null && room.heights.ContainsKey(selDev.id);
                statusLeftLabel.Text = string.Format("Đang chọn: {0} ({1} m · {2})",
                    selDev.name.ToUpperInvariant(),
                    eff.HasValue ? FormatSigned(eff.Value) : "Chưa nhập",
                    isOwn ? "Riêng phòng" : "Dùng chung");
                statusLeftLabel.ForeColor = Slate600;
            }
            statusRightLabel.Text = ceil.HasValue
                ? string.Format("Trần tham chiếu: {0} m", FormatSigned(ceil.Value))
                : "Mốc sàn chuẩn: ±0,000 m";

            btnRenameDevice.Enabled = selDev != null;
            btnDeleteDevice.Enabled = selDev != null;
        }

        private decimal? MaxCommonReferenceCeiling()
        {
            var vals = model.floors.Select(f => f.ceilingHeight).Where(v => v.HasValue).Select(v => v.Value).ToList();
            return vals.Count > 0 ? (decimal?)vals.Max() : null;
        }

        private void RefreshRightViewToggle()
        {
            sectionContainer.Visible = !matrixViewActive;
            matrixContainer.Visible = matrixViewActive;

            btnViewSection.BackColor = !matrixViewActive ? Teal600 : Slate100;
            btnViewSection.ForeColor = !matrixViewActive ? Color.White : Slate600;

            btnViewMatrix.BackColor = matrixViewActive ? Teal600 : Slate100;
            btnViewMatrix.ForeColor = matrixViewActive ? Color.White : Slate600;

            RefreshStatusAndTitles();
        }

        private void RefreshMatrix()
        {
            matrixGrid.Columns.Clear();
            matrixGrid.Rows.Clear();

            matrixGrid.Columns.Add("room", "Phòng / Khu vực");
            matrixGrid.Columns.Add("ceiling", "Trần (m)");
            matrixGrid.Columns[0].MinimumWidth = 140;
            matrixGrid.Columns[0].FillWeight = 230;
            matrixGrid.Columns[1].MinimumWidth = 56;
            matrixGrid.Columns[1].FillWeight = 80;
            matrixGrid.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

            foreach (var d in model.devices)
            {
                var st = ClassifyDevice(d.name);
                var colIdx = matrixGrid.Columns.Add("dev_" + d.id, st.Code + "\n" + ShortHeader(d.name));
                matrixGrid.Columns[colIdx].Tag = d.id;
                matrixGrid.Columns[colIdx].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                matrixGrid.Columns[colIdx].DefaultCellStyle.Font = new Font("Consolas", 8.5f, FontStyle.Bold);
            }
            foreach (DataGridViewColumn c in matrixGrid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            int commonIdx = matrixGrid.Rows.Add();
            var commonRow = matrixGrid.Rows[commonIdx];
            commonRow.Cells[0].Value = "MẶC ĐỊNH CHUNG";
            commonRow.Cells[0].Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            commonRow.Cells[1].Value = FormatRaw(MaxCommonReferenceCeiling());
            commonRow.DefaultCellStyle.BackColor = Slate100;
            commonRow.DefaultCellStyle.ForeColor = Navy900;
            for (int c = 0; c < model.devices.Count; c++)
                commonRow.Cells[2 + c].Value = model.devices[c].height.HasValue ? FormatRaw(model.devices[c].height) : "—";

            foreach (var fl in model.floors)
            {
                foreach (var rm in fl.rooms)
                {
                    int ri = matrixGrid.Rows.Add();
                    var row = matrixGrid.Rows[ri];
                    row.Tag = rm.id;
                    row.Cells[0].Value = fl.name + " · " + rm.name;
                    row.Cells[0].Style.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                    bool isActRoom = roomMode && rm.id == selectedRoomId;
                    row.Cells[0].Style.ForeColor = isActRoom ? Teal700 : Navy900;
                    if (isActRoom) row.Cells[0].Style.BackColor = Teal50;

                    var rCeil = model.CeilingHeight(fl.id, rm.id);
                    row.Cells[1].Value = rCeil.HasValue ? FormatRaw(rCeil) : "—";
                    row.Cells[1].Style.BackColor = Slate50;
                    row.Cells[1].Style.ForeColor = Navy700;

                    for (int c = 0; c < model.devices.Count; c++)
                    {
                        var dev = model.devices[c];
                        decimal ownV;
                        bool own = rm.heights.TryGetValue(dev.id, out ownV);
                        decimal? eff = model.Height(dev.id, rm.id);
                        var cell = row.Cells[2 + c];
                        cell.Value = eff.HasValue ? FormatRaw(eff) : "—";
                        cell.Style.BackColor = own ? Amber50 : Color.White;
                        cell.Style.ForeColor = !eff.HasValue ? DangerRed : (own ? Amber700 : Slate500);
                    }
                }
            }
            matrixGrid.ClearSelection();
        }

        private bool SelectMatrixCell(int rowIndex, int columnIndex)
        {
            if (rowIndex < 0) return false;
            if (!CommitAllPendingInputs()) return false;
            string devId = columnIndex >= 2 ? matrixGrid.Columns[columnIndex].Tag as string : null;
            if (!string.IsNullOrEmpty(devId)) selectedDeviceId = devId;

            if (rowIndex == 0)
            {
                roomMode = false;
            }
            else
            {
                string rid = matrixGrid.Rows[rowIndex].Tag as string;
                if (!string.IsNullOrEmpty(rid))
                {
                    var fl = model.floors.First(f => f.rooms.Any(r => r.id == rid));
                    roomMode = true;
                    selectedFloorId = fl.id;
                    selectedRoomId = rid;
                }
            }
            RefreshAll();
            return true;
        }

        private void PaintSection(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            plottedItems.Clear();

            int w = sectionCanvas.ClientSize.Width;
            int h = sectionCanvas.ClientSize.Height;
            if (w < 300 || h < 240) return;

            var room = CurrentRoom();
            var fl = CurrentFloor();
            decimal? ceilDecl = roomMode
                ? (room != null ? model.CeilingHeight(fl.id, room.id) : fl.ceilingHeight)
                : MaxCommonReferenceCeiling();
            decimal ceilVal = ceilDecl ?? 3.600m;
            if (ceilVal <= 0m) ceilVal = 3.600m;

            var validHeights = new List<decimal>();
            foreach (var d in model.devices)
            {
                decimal? eff = model.Height(d.id, room == null ? null : room.id);
                if (eff.HasValue) validHeights.Add(eff.Value);
            }
            decimal maxH = Math.Max(ceilVal, validHeights.Count > 0 ? validHeights.Max() : ceilVal);
            if (maxH <= 0m) maxH = 3.600m;

            float xWallL = 70f;
            float xWallR = Math.Max(260f, w * 0.56f);
            float xRail = xWallR + 30f;
            float yFloor = h - 50f;
            float yTop = 58f;
            float scale = (yFloor - yTop) / (float)maxH;

            Func<decimal, float> yOf = delegate(decimal val)
            {
                return yFloor - (float)val * scale;
            };

            float yCeil = yOf(ceilVal);

            // Elevation Rail header
            using (var dashed = new Pen(Slate200, 1f) { DashStyle = DashStyle.Dash })
                g.DrawLine(dashed, xRail, 26f, xRail, yFloor + 12f);
            using (var hdrBrush = new SolidBrush(Slate500))
            using (var hdrFont = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                g.DrawString("MỐC CAO ĐỘ (M)", hdrFont, hdrBrush, xRail - 4f, 8f);

            // Room interior fill
            using (var roomBg = new SolidBrush(Color.FromArgb(180, 248, 250, 252)))
                g.FillRectangle(roomBg, xWallL + 10f, yCeil, xWallR - xWallL - 10f, yFloor - yCeil);

            // Ceiling slab & banner
            using (var slabBrush = new HatchBrush(HatchStyle.BackwardDiagonal, Slate300, Slate100))
            using (var slabPen = new Pen(Navy700, 1.3f))
            {
                g.FillRectangle(slabBrush, xWallL + 10f, yCeil - 14f, xWallR - xWallL - 10f, 14f);
                g.DrawRectangle(slabPen, xWallL + 10f, yCeil - 14f, xWallR - xWallL - 10f, 14f);
            }

            string ceilBannerText = ceilDecl.HasValue
                ? string.Format("TRẦN PHÒNG · {0} m", FormatSigned(ceilDecl.Value))
                : "TRẦN HIỂN THỊ · +3,600 m";
            var bannerRect = new RectangleF(xWallL + 16f, yCeil - 34f, 158f, 16f);
            using (var bBg = new SolidBrush(Color.White))
            using (var bPen = new Pen(Slate300, 1f))
            using (var bTxt = new SolidBrush(Navy700))
            using (var bFont = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            {
                g.FillRectangle(bBg, bannerRect);
                g.DrawRectangle(bPen, bannerRect.X, bannerRect.Y, bannerRect.Width, bannerRect.Height);
                TextRenderer.DrawText(g, ceilBannerText, bFont, Rectangle.Round(bannerRect), Navy700,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Grid ticks adapted cleanly to height range (default 0.5 m)
            decimal gridStep = maxH <= 8m ? 0.5m : (maxH <= 20m ? 1.0m : Math.Ceiling(maxH / 10m));
            using (var gridPen = new Pen(Slate200, 1f) { DashStyle = DashStyle.Dot })
            using (var tickBrush = new SolidBrush(Slate500))
            using (var tickFont = new Font("Consolas", 8f))
            {
                for (decimal t = gridStep; t <= maxH + 0.01m; t += gridStep)
                {
                    float yt = yOf(t);
                    if (yt >= 30f && yt < yFloor - 8f)
                    {
                        g.DrawLine(gridPen, xWallL + 6f, yt, xWallR, yt);
                        g.DrawString(t.ToString("0.0", Vi), tickFont, tickBrush, 28f, yt - 6f);
                    }
                }
            }
            using (var fTickFont = new Font("Consolas", 8f, FontStyle.Bold))
            using (var fTickBrush = new SolidBrush(Navy900))
                g.DrawString("0,0", fTickFont, fTickBrush, 28f, yFloor - 6f);

            // Structural side walls
            float wallTop = Math.Min(yCeil - 18f, yTop - 16f);
            using (var wallBrush = new HatchBrush(HatchStyle.ForwardDiagonal, Slate500, Slate200))
            using (var wallPen = new Pen(Navy700, 1.5f))
            {
                g.FillRectangle(wallBrush, xWallL, wallTop, 10f, yFloor - wallTop);
                g.DrawRectangle(wallPen, xWallL, wallTop, 10f, yFloor - wallTop);
                g.FillRectangle(wallBrush, xWallR, wallTop, 10f, yFloor - wallTop);
                g.DrawRectangle(wallPen, xWallR, wallTop, 10f, yFloor - wallTop);
            }

            // Ceiling dashed line & horizontal conduit route line
            using (var ceilDash = new Pen(Navy700, 2f) { DashStyle = DashStyle.Dash })
                g.DrawLine(ceilDash, xWallL + 10f, yCeil, xWallR, yCeil);

            float yRoute = yCeil + 18f;
            using (var routePen = new Pen(Slate500, 1.1f) { DashStyle = DashStyle.Dash })
                g.DrawLine(routePen, xWallL + 14f, yRoute, xWallR - 4f, yRoute);

            // Finished Floor slab + hatch
            using (var gHatch = new HatchBrush(HatchStyle.ForwardDiagonal, Slate500, Color.White))
                g.FillRectangle(gHatch, xWallL, yFloor, xWallR - xWallL + 20f, 20f);
            using (var floorPen = new Pen(Navy900, 2.8f))
                g.DrawLine(floorPen, xWallL, yFloor, xWallR + 22f, yFloor);
            using (var fLblFont = new Font("Segoe UI", 8.2f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, "MẶT SÀN HOÀN THIỆN (±0,000 m)", fLblFont,
                    new Rectangle((int)xWallL, (int)yFloor + 22, (int)(xWallR - xWallL + 20), 20),
                    Navy900, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Collect plotted devices; separate wall vs ceiling groups so ceiling lights never crowd each other
            float slotStart = xWallL + 84f;
            float slotEnd = Math.Max(slotStart + 70f, xWallR - 20f);
            var activeDevices = new List<PlottedDevice033>();
            foreach (var d in model.devices)
            {
                decimal? eff = model.Height(d.id, room == null ? null : room.id);
                if (!eff.HasValue) continue;
                decimal ownV;
                bool isOwn = room != null && room.heights.TryGetValue(d.id, out ownV);
                activeDevices.Add(new PlottedDevice033
                {
                    Device = d,
                    Style = ClassifyDevice(d.name),
                    EffectiveHeight = eff,
                    CommonHeight = d.height,
                    IsOwn = isOwn,
                    ExceedsCeiling = ceilDecl.HasValue && eff.Value > ceilDecl.Value + 0.001m,
                    Y = yOf(eff.Value)
                });
            }

            var ceilingGroup = activeDevices.Where(p =>
                p.Style.Kind == DeviceIconKind033.CeilingRecessed ||
                p.Style.Kind == DeviceIconKind033.CeilingSurface ||
                p.Style.Kind == DeviceIconKind033.Pendant).ToList();
            var wallGroup = activeDevices.Where(p => !ceilingGroup.Contains(p)).ToList();

            AssignGroupWallX(wallGroup, slotStart, slotEnd - 12f);
            AssignGroupWallX(ceilingGroup, slotStart + 14f, slotEnd);
            plottedItems.AddRange(activeDevices);

            // Deconflict right-rail callouts vertically and cap to rail capacity (selected & own prioritized)
            float minGap = 34f, minTopY = 38f, maxBottomY = yFloor - 28f;
            int maxCards = Math.Max(1, (int)((maxBottomY - minTopY) / minGap) + 1);
            var visibleRailItems = plottedItems.Count <= maxCards
                ? plottedItems
                : plottedItems
                    .OrderByDescending(p => p.Device.id == selectedDeviceId ? 2 : (p.IsOwn ? 1 : 0))
                    .ThenBy(p => p.Y)
                    .Take(maxCards)
                    .ToList();
            var rightSorted = visibleRailItems.OrderBy(p => p.Y).ToList();
            ComputeCalloutLabelPositions(rightSorted, minGap, minTopY, maxBottomY);
            if (plottedItems.Count > rightSorted.Count)
            {
                using (var noteFont = new Font("Segoe UI", 7.4f, FontStyle.Italic))
                using (var noteBrush = new SolidBrush(Slate500))
                    g.DrawString(string.Format("Hiển thị {0}/{1} mốc · xem hết ở So sánh phòng", rightSorted.Count, plottedItems.Count),
                        noteFont, noteBrush, xRail + 8f, 22f);
            }

            // Draw non-selected first, selected on top
            foreach (var item in plottedItems.OrderBy(p => p.Device.id == selectedDeviceId ? 1 : 0))
            {
                bool selected = item.Device.id == selectedDeviceId;
                Color accent = selected ? Teal600 : (item.IsOwn ? Amber600 : Slate500);

                // Vertical cable/conduit drop
                if (item.Style.Kind == DeviceIconKind033.Pendant && item.Y > yCeil)
                {
                    using (var pen = new Pen(accent, selected ? 2f : 1.4f))
                        g.DrawLine(pen, item.WallX, yCeil, item.WallX, item.Y);
                }
                else if (item.Style.Kind != DeviceIconKind033.CeilingRecessed &&
                         item.Style.Kind != DeviceIconKind033.CeilingSurface &&
                         item.Y > yRoute)
                {
                    using (var pen = new Pen(accent, selected ? 1.9f : 1.1f))
                    {
                        if (!selected) pen.DashStyle = DashStyle.Dot;
                        g.DrawLine(pen, item.WallX, yRoute, item.WallX, item.Y);
                    }
                }

                if (selected)
                {
                    using (var guide = new Pen(Teal600, 2f) { DashStyle = DashStyle.Dash })
                        g.DrawLine(guide, xWallL + 10f, item.Y, xWallR + 10f, item.Y);

                    float xDim = xWallL + 22f;
                    if (item.Y < yFloor - 14f)
                    {
                        using (var dimPen = new Pen(Teal600, 1.7f))
                            g.DrawLine(dimPen, xDim, yFloor, xDim, item.Y);
                        float midY = (item.Y + yFloor) * 0.5f;
                        var dimRect = new RectangleF(xDim + 5f, midY - 10f, 52f, 19f);
                        using (var bg = new SolidBrush(Color.White))
                        using (var pen = new Pen(Teal600, 1.3f))
                        using (var dFont = new Font("Consolas", 8f, FontStyle.Bold))
                        {
                            g.FillRectangle(bg, dimRect);
                            g.DrawRectangle(pen, dimRect.X, dimRect.Y, dimRect.Width, dimRect.Height);
                            TextRenderer.DrawText(g, FormatSigned(item.EffectiveHeight.Value) + "m", dFont,
                                Rectangle.Round(dimRect), Teal700, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        }
                    }

                    using (var haloFill = new SolidBrush(Color.FromArgb(36, 13, 148, 136)))
                    using (var haloPen = new Pen(Teal600, 1.2f) { DashStyle = DashStyle.Dot })
                    {
                        g.FillEllipse(haloFill, item.WallX - 16f, item.Y - 16f, 32f, 32f);
                        g.DrawEllipse(haloPen, item.WallX - 16f, item.Y - 16f, 32f, 32f);
                    }
                }

                DrawDeviceSymbol(g, item.Style.Kind, item.WallX, item.Y, selected, item.IsOwn);
                float chipY = (item.Style.Kind == DeviceIconKind033.CeilingRecessed || item.Style.Kind == DeviceIconKind033.CeilingSurface)
                    ? item.Y + 14f
                    : item.Y - 24f;
                var chipRect = new RectangleF(item.WallX - 13f, chipY, 26f, 13f);
                using (var chipBg = new SolidBrush(selected ? Teal600 : (item.IsOwn ? Amber600 : Navy700)))
                using (var chipFont = new Font("Segoe UI", 7f, FontStyle.Bold))
                {
                    g.FillRectangle(chipBg, chipRect);
                    TextRenderer.DrawText(g, item.Style.Code, chipFont, Rectangle.Round(chipRect), Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                item.SymbolHitBox = new RectangleF(item.WallX - 18f, item.Y - 24f, 36f, 44f);
            }

            // Draw right-rail callouts
            foreach (var item in rightSorted)
            {
                bool selected = item.Device.id == selectedDeviceId;
                Color lineCol = selected ? Teal600 : (item.IsOwn ? Amber600 : Slate500);
                Color triCol = selected ? Teal600 : (item.IsOwn ? Amber600 : Navy700);
                Color textCol = selected ? Teal700 : (item.IsOwn ? Amber700 : Navy700);

                using (var leaderPen = new Pen(lineCol, selected ? 1.7f : 1f))
                {
                    if (!selected) leaderPen.DashStyle = DashStyle.Dot;
                    g.DrawLines(leaderPen, new[]
                    {
                        new PointF(item.WallX, item.Y),
                        new PointF(xWallR + 10f, item.Y),
                        new PointF(xRail, item.LabelY)
                    });
                }

                FloorsHostBridge034.DrawElevationTriangle(g, xRail, item.LabelY, triCol);

                float cardWidth = Math.Max(140f, w - xRail - 18f);
                var cardRect = new RectangleF(xRail + 11f, item.LabelY - 14f, cardWidth, 28f);
                item.CalloutHitBox = cardRect;
                if (selected || item.IsOwn)
                {
                    using (var fill = new SolidBrush(selected ? Teal50 : Amber50))
                    using (var pen = new Pen(selected ? Teal600 : Amber600, selected ? 1.5f : 1.1f))
                    {
                        g.FillRectangle(fill, cardRect);
                        g.DrawRectangle(pen, cardRect.X, cardRect.Y, cardRect.Width, cardRect.Height);
                    }
                }

                string title = item.Device.name.ToUpperInvariant() + (item.IsOwn ? " · Riêng" : "");
                string valStr = FormatSigned(item.EffectiveHeight.Value) + " m" + (item.ExceedsCeiling ? " (!)" : "");
                using (var tFont = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                using (var vFont = new Font("Consolas", 8.8f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, title, tFont,
                        new Rectangle((int)cardRect.X + 6, (int)cardRect.Y + 1, (int)cardRect.Width - 10, 14),
                        textCol, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, valStr, vFont,
                        new Rectangle((int)cardRect.X + 6, (int)cardRect.Y + 13, (int)cardRect.Width - 10, 14),
                        item.ExceedsCeiling ? DangerRed : (selected ? Navy900 : Slate700),
                        TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            }

            // Floor datum marker on rail
            FloorsHostBridge034.DrawElevationTriangle(g, xRail, yFloor, Navy900);
            using (var df = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            using (var dv = new Font("Consolas", 8.8f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, "Cốt sàn hoàn thiện", df,
                    new Rectangle((int)xRail + 15, (int)yFloor - 13, 145, 14), Navy900, TextFormatFlags.Left);
                TextRenderer.DrawText(g, "±0,000 m", dv,
                    new Rectangle((int)xRail + 15, (int)yFloor, 145, 14), Navy900, TextFormatFlags.Left);
            }
        }

        private static void DrawDeviceSymbol(Graphics g, DeviceIconKind033 kind, float x, float y, bool selected, bool own)
        {
            Color stroke = selected ? Teal600 : (own ? Amber600 : Navy700);
            Color fill = selected ? Teal50 : (own ? Amber50 : Color.White);
            using (var bg = new SolidBrush(fill))
            using (var fg = new SolidBrush(stroke))
            using (var pen = new Pen(stroke, 1.8f))
            {
                if (kind == DeviceIconKind033.CeilingRecessed)
                {
                    var poly = new[]
                    {
                        new PointF(x - 10f, y), new PointF(x + 10f, y),
                        new PointF(x + 6f, y - 7f), new PointF(x - 6f, y - 7f)
                    };
                    g.FillPolygon(bg, poly);
                    g.DrawPolygon(pen, poly);
                }
                else if (kind == DeviceIconKind033.CeilingSurface)
                {
                    g.FillRectangle(bg, x - 11f, y, 22f, 7f);
                    g.DrawRectangle(pen, x - 11f, y, 22f, 7f);
                }
                else if (kind == DeviceIconKind033.Pendant)
                {
                    g.FillPie(bg, x - 10f, y - 9f, 20f, 18f, 180f, 180f);
                    g.DrawArc(pen, x - 10f, y - 9f, 20f, 18f, 180f, 180f);
                    g.DrawLine(pen, x - 10f, y, x + 10f, y);
                    g.FillEllipse(fg, x - 2.5f, y, 5f, 5f);
                }
                else if (kind == DeviceIconKind033.Panel)
                {
                    g.FillRectangle(bg, x - 10f, y - 13f, 20f, 26f);
                    g.DrawRectangle(pen, x - 10f, y - 13f, 20f, 26f);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(x - 4f, y - 5f), new PointF(x + 2f, y - 5f),
                        new PointF(x - 2f, y + 1f), new PointF(x + 4f, y + 1f),
                        new PointF(x - 3f, y + 8f)
                    });
                }
                else if (kind == DeviceIconKind033.Socket)
                {
                    g.FillRectangle(bg, x - 8.5f, y - 8.5f, 17f, 17f);
                    g.DrawRectangle(pen, x - 8.5f, y - 8.5f, 17f, 17f);
                    g.FillEllipse(fg, x - 4.5f, y - 1.5f, 3f, 3f);
                    g.FillEllipse(fg, x + 1.5f, y - 1.5f, 3f, 3f);
                }
                else if (kind == DeviceIconKind033.Switch)
                {
                    g.FillRectangle(bg, x - 8f, y - 9f, 16f, 18f);
                    g.DrawRectangle(pen, x - 8f, y - 9f, 16f, 18f);
                    g.DrawLine(pen, x - 3.5f, y - 3f, x + 3.5f, y - 3f);
                    g.DrawLine(pen, x - 3.5f, y + 3f, x + 3.5f, y + 3f);
                }
                else
                {
                    g.FillEllipse(bg, x - 8.5f, y - 8.5f, 17f, 17f);
                    g.DrawEllipse(pen, x - 8.5f, y - 8.5f, 17f, 17f);
                    g.DrawLine(pen, x - 4.5f, y - 4.5f, x + 4.5f, y + 4.5f);
                    g.DrawLine(pen, x - 4.5f, y + 4.5f, x + 4.5f, y - 4.5f);
                }
            }
        }

        private void HandleSectionClick(object sender, MouseEventArgs e)
        {
            foreach (var item in plottedItems)
            {
                if (item.SymbolHitBox.Contains(e.Location) || item.CalloutHitBox.Contains(e.Location))
                {
                    if (!CommitAllPendingInputs()) return;
                    selectedDeviceId = item.Device.id;
                    RefreshAll();
                    return;
                }
            }
        }

        private void OpenCopyRoomDialog()
        {
            if (!CommitAllPendingInputs()) return;
            var srcRoom = CurrentRoom();
            if (srcRoom == null) return;

            var allTargets = model.floors
                .SelectMany(fl => fl.rooms.Select(rm => new { Floor = fl, Room = rm }))
                .Where(x => x.Room.id != srcRoom.id)
                .ToList();
            if (allTargets.Count == 0) return;

            using (var dlg = new Form
            {
                Text = "Chép cao độ sang phòng khác",
                ClientSize = new Size(420, 320),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = Font
            })
            {
                var info = new Label
                {
                    Text = string.Format("Nguồn: {0} · {1} ({2} mục riêng)", CurrentFloor().name, srcRoom.name, srcRoom.heights.Count),
                    Location = new Point(14, 12),
                    Width = 390,
                    ForeColor = Navy900,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                };
                var list = new CheckedListBox
                {
                    Location = new Point(14, 38),
                    Size = new Size(392, 184),
                    CheckOnClick = true
                };
                foreach (var t in allTargets)
                    list.Items.Add(string.Format("{0} · {1} ({2} riêng)", t.Floor.name, t.Room.name, t.Room.heights.Count));

                var overwriteCheck = new CheckBox
                {
                    Text = "Chép đồng bộ cả mục Dùng chung (xóa riêng cũ ở phòng đích)",
                    Location = new Point(14, 232),
                    Width = 392,
                    Checked = true
                };
                var applyBtn = new Button
                {
                    Text = "Áp dụng sao chép",
                    Location = new Point(256, 268),
                    Size = new Size(150, 34),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Teal600,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                };
                applyBtn.FlatAppearance.BorderSize = 0;
                applyBtn.Click += delegate
                {
                    var pickedIds = new List<string>();
                    for (int i = 0; i < list.Items.Count; i++)
                    {
                        if (list.GetItemChecked(i)) pickedIds.Add(allTargets[i].Room.id);
                    }
                    if (pickedIds.Count == 0)
                    {
                        MessageBox.Show(dlg, "Chọn ít nhất 1 phòng đích cần sao chép.", "Chép phòng");
                        return;
                    }
                    CopyRoomHeights(model, srcRoom.id, pickedIds, overwriteCheck.Checked);
                    dlg.DialogResult = DialogResult.OK;
                };

                dlg.Controls.AddRange(new Control[] { info, list, overwriteCheck, applyBtn });
                dlg.AcceptButton = applyBtn;
                if (dlg.ShowDialog(DialogOwner()) == DialogResult.OK)
                    RefreshAll();
            }
        }

        private void OpenRoomNameDialog(bool rename)
        {
            if (!CommitAllPendingInputs()) return;
            int flIdx = Math.Max(0, model.floors.FindIndex(f => f.id == selectedFloorId));
            var fl = model.floors[flIdx];
            var current = rename ? CurrentRoom() : null;
            if (rename && current == null) return;

            using (var dlg = new Form
            {
                Text = rename ? "Đổi tên phòng" : ("Thêm phòng · " + fl.name),
                ClientSize = new Size(400, 145),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = Font
            })
            {
                var lbl = new Label { Text = "Tên phòng (VD: WC-01, PHÒNG BẾP, KHÁCH)", Left = 16, Top = 14, Width = 368 };
                var txt = new TextBox { Left = 16, Top = 42, Width = 368, Text = current == null ? "" : current.name };
                var ok = new Button
                {
                    Text = "Áp dụng",
                    Left = 264,
                    Top = 88,
                    Size = new Size(120, 32),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Teal600,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                ok.FlatAppearance.BorderSize = 0;
                FloorsHostBridge034.RoundControl(ok, 10);
                ok.Click += delegate
                {
                    try
                    {
                        var clone = model.Clone();
                        string clean = txt.Text.Trim();
                        string targetRoomId;
                        if (rename)
                        {
                            var r = clone.floors[flIdx].rooms.First(x => x.id == current.id);
                            r.name = clean;
                            clone.Validate();
                            model.floors[flIdx].rooms.First(x => x.id == current.id).name = clean;
                            targetRoomId = current.id;
                        }
                        else
                        {
                            clone.AddRoom(flIdx, clean);
                            clone.Validate();
                            var added = clone.floors[flIdx].rooms.Last();
                            model.floors[flIdx].rooms.Add(added);
                            targetRoomId = added.id;
                        }
                        roomMode = true;
                        selectedRoomId = targetRoomId;
                        dlg.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(dlg, ex.Message, "Kiểm tra tên phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };
                dlg.Controls.AddRange(new Control[] { lbl, txt, ok });
                dlg.AcceptButton = ok;
                if (dlg.ShowDialog(DialogOwner()) == DialogResult.OK)
                    RefreshAll();
            }
        }

        private void DeleteSelectedRoom()
        {
            if (!CommitAllPendingInputs()) return;
            var fl = CurrentFloor();
            var room = CurrentRoom();
            if (room == null) return;
            if (MessageBox.Show(DialogOwner(),
                string.Format("Xóa phòng {0} và các cao độ riêng của phòng này?", room.name),
                "Xác nhận xóa phòng", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            try
            {
                var clone = model.Clone();
                var targetFl = clone.floors.First(f => f.id == fl.id);
                targetFl.rooms.RemoveAll(r => r.id == room.id);
                clone.Validate();
            }
            catch (Exception ex)
            {
                statusLeftLabel.Text = ex.GetBaseException().Message;
                statusLeftLabel.ForeColor = DangerRed;
                return;
            }
            fl.rooms.RemoveAll(r => r.id == room.id);
            selectedRoomId = fl.rooms.Count > 0 ? fl.rooms[0].id : null;
            RefreshAll();
        }

        private void OpenDeviceNameDialog(bool rename)
        {
            if (!CommitAllPendingInputs()) return;
            if (rename && string.IsNullOrEmpty(selectedDeviceId)) return;
            var current = rename ? model.devices.FirstOrDefault(x => x.id == selectedDeviceId) : null;

            using (var dlg = new Form
            {
                Text = rename ? "Đổi tên loại thiết bị" : "Thêm loại thiết bị",
                ClientSize = new Size(400, 145),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Font = Font
            })
            {
                var lbl = new Label { Text = "Tên loại thiết bị (VD: BÌNH NÓNG LẠNH, MẶT LẠNH ĐH)", Left = 16, Top = 14, Width = 368 };
                var txt = new TextBox { Left = 16, Top = 42, Width = 368, Text = current == null ? "" : current.name };
                var ok = new Button
                {
                    Text = "Áp dụng",
                    Left = 264,
                    Top = 88,
                    Size = new Size(120, 32),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Teal600,
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                };
                ok.FlatAppearance.BorderSize = 0;
                ok.Click += delegate
                {
                    try
                    {
                        var clone = model.Clone();
                        string clean = txt.Text.Trim();
                        string targetId;
                        if (rename)
                        {
                            targetId = current.id;
                            clone.devices.Single(x => x.id == targetId).name = clean;
                        }
                        else
                        {
                            var added = new DeviceHeight055 { name = clean };
                            clone.devices.Add(added);
                            targetId = added.id;
                        }
                        clone.Validate();
                        model.devices = clone.devices;
                        selectedDeviceId = targetId;
                        dlg.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(dlg, ex.Message, "Kiểm tra tên thiết bị");
                    }
                };
                dlg.Controls.AddRange(new Control[] { lbl, txt, ok });
                dlg.AcceptButton = ok;
                if (dlg.ShowDialog(DialogOwner()) == DialogResult.OK) RefreshAll();
            }
        }

        private void DeleteSelectedDevice()
        {
            if (!CommitAllPendingInputs()) return;
            var dev = model.devices.FirstOrDefault(d => d.id == selectedDeviceId);
            if (dev == null) return;
            int count = model.floors.SelectMany(f => f.rooms).Count(r => r.heights.ContainsKey(dev.id));
            string msg = string.Format("Xóa loại \"{0}\" khỏi INPUT?\nSẽ bỏ {1} cao độ riêng của loại này trong các phòng.\nKhông xóa block trên bản vẽ.", dev.name, count);
            if (MessageBox.Show(DialogOwner(), msg, "Xác nhận xóa", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            model.RemoveDevice(dev.id);
            selectedDeviceId = model.devices.Count > 0 ? model.devices[0].id : null;
            RefreshAll();
        }

        private void SaveAndClose()
        {
            if (!CommitAllPendingInputs()) return;
            try
            {
                model.Validate();
                PushModelToHostIfAttached();
                if (host != null)
                {
                    if (!host.ValidateChildren()) return;
                    var copy = model.Clone();
                    copy.Validate();
                    host.Result = copy;
                    host.DialogResult = DialogResult.OK;
                    host.Close();
                }
                else
                {
                    var form = FindForm();
                    if (form != null)
                    {
                        form.DialogResult = DialogResult.OK;
                        form.Close();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(DialogOwner(), ex.Message, "Kiểm tra cao độ thiết bị", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void AssignGroupWallX(IList<PlottedDevice033> items, float startX, float endX)
        {
            if (items == null || items.Count == 0) return;
            for (int i = 0; i < items.Count; i++)
            {
                float frac = items.Count == 1 ? 0.5f : (float)i / (items.Count - 1);
                items[i].WallX = startX + frac * Math.Max(0f, endX - startX);
            }
        }

        internal static void ComputeCalloutLabelPositions(IList<PlottedDevice033> sortedTopToBottom, float minGap, float minTopY, float maxBottomY)
        {
            if (sortedTopToBottom == null || sortedTopToBottom.Count == 0) return;
            for (int i = 0; i < sortedTopToBottom.Count; i++)
            {
                float y = Math.Max(minTopY, Math.Min(maxBottomY, sortedTopToBottom[i].Y));
                if (i > 0 && y - sortedTopToBottom[i - 1].LabelY < minGap)
                    y = sortedTopToBottom[i - 1].LabelY + minGap;
                sortedTopToBottom[i].LabelY = y;
            }
            for (int j = sortedTopToBottom.Count - 2; j >= 0; j--)
            {
                if (sortedTopToBottom[j + 1].LabelY > maxBottomY)
                    sortedTopToBottom[j + 1].LabelY = maxBottomY;
                if (sortedTopToBottom[j + 1].LabelY - sortedTopToBottom[j].LabelY < minGap)
                    sortedTopToBottom[j].LabelY = sortedTopToBottom[j + 1].LabelY - minGap;
            }
            if (sortedTopToBottom[0].LabelY < minTopY)
            {
                float shift = minTopY - sortedTopToBottom[0].LabelY;
                for (int i = 0; i < sortedTopToBottom.Count; i++)
                    sortedTopToBottom[i].LabelY = Math.Min(maxBottomY, sortedTopToBottom[i].LabelY + shift);
            }
        }

        public static void CopyRoomHeights(Floors054 targetModel, string sourceRoomId, IEnumerable<string> destinationRoomIds, bool overwriteInherited)
        {
            if (targetModel == null) throw new ArgumentNullException("targetModel");
            if (destinationRoomIds == null) throw new ArgumentNullException("destinationRoomIds");
            targetModel.Validate();
            var allRooms = targetModel.floors.SelectMany(f => f.rooms).ToList();
            var src = allRooms.Single(r => r.id == sourceRoomId);
            var destinations = destinationRoomIds
                .Distinct()
                .Where(id => id != sourceRoomId)
                .Select(id => allRooms.Single(r => r.id == id))
                .ToList();

            foreach (var dest in destinations)
            {
                if (overwriteInherited) dest.heights.Clear();
                foreach (var kv in src.heights) dest.heights[kv.Key] = kv.Value;
            }
            targetModel.Validate();
        }

        public static DeviceVisualStyle033 ClassifyDevice(string name)
        {
            string upper = (name ?? "").Trim().ToUpperInvariant();
            if (upper.Contains("Ổ CẮM") || upper.Contains("O CAM"))
                return new DeviceVisualStyle033 { Code = "OC", Description = "Thiết bị gắn tường tầm thấp / bàn", AccentColor = Teal600, BadgeBackColor = Color.FromArgb(204, 251, 241), Kind = DeviceIconKind033.Socket };
            if (upper.Contains("CÔNG TẮC") || upper.Contains("CONG TAC"))
                return new DeviceVisualStyle033 { Code = "CT", Description = "Công tắc đèn / quạt cạnh cửa", AccentColor = Color.FromArgb(2, 132, 199), BadgeBackColor = Color.FromArgb(224, 242, 254), Kind = DeviceIconKind033.Switch };
            if (upper.Contains("TỦ") || upper.Contains("TU ĐIỆN") || upper.Contains("TU DIEN"))
                return new DeviceVisualStyle033 { Code = "TĐ", Description = "Tủ phân phối nhánh tầng / phòng", AccentColor = Amber600, BadgeBackColor = Color.FromArgb(254, 243, 199), Kind = DeviceIconKind033.Panel };
            if (upper.Contains("ĐÈN TƯỜNG") || upper.Contains("DEN TUONG"))
                return new DeviceVisualStyle033 { Code = "ĐT", Description = "Đèn hắt / đèn gương gắn tường", AccentColor = Color.FromArgb(124, 58, 237), BadgeBackColor = Color.FromArgb(237, 233, 254), Kind = DeviceIconKind033.WallLight };
            if (upper.Contains("TREO") || upper.Contains("THẢ"))
                return new DeviceVisualStyle033 { Code = "ĐR", Description = "Đèn thả trần (mặt đáy đèn)", AccentColor = Color.FromArgb(219, 39, 119), BadgeBackColor = Color.FromArgb(252, 231, 243), Kind = DeviceIconKind033.Pendant };
            if (upper.Contains("ỐP TRẦN") || upper.Contains("OP TRAN"))
                return new DeviceVisualStyle033 { Code = "ĐỐ", Description = "Đèn ốp bề mặt dưới trần", AccentColor = Teal700, BadgeBackColor = Color.FromArgb(204, 251, 241), Kind = DeviceIconKind033.CeilingSurface };
            if (upper.Contains("ÂM TRẦN") || upper.Contains("AM TRAN"))
                return new DeviceVisualStyle033 { Code = "ĐÂ", Description = "Downlight lắp âm mặt trần", AccentColor = Navy700, BadgeBackColor = Slate200, Kind = DeviceIconKind033.CeilingRecessed };

            var parts = upper.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            string code = parts.Length >= 2
                ? new string(new[] { parts[0][0], parts[1][0] })
                : (upper.Length >= 2 ? upper.Substring(0, 2) : (upper.Length == 1 ? upper : "TB"));
            DeviceIconKind033 kind = upper.Contains("TRẦN") || upper.Contains("TRAN")
                ? DeviceIconKind033.CeilingSurface
                : DeviceIconKind033.Generic;
            return new DeviceVisualStyle033 { Code = code, Description = "Thiết bị bổ sung trong INPUT", AccentColor = Navy700, BadgeBackColor = Slate200, Kind = kind };
        }

        private static string ShortHeader(string name)
        {
            string s = (name ?? "").Trim().ToUpperInvariant().Replace("ĐÈN ", "Đ.");
            return s.Length <= 9 ? s : s.Substring(0, 9);
        }

        private static string FormatRaw(decimal? val) { return FloorsHostBridge034.FormatRaw(val); }

        private static string FormatSigned(decimal val) { return FloorsHostBridge034.FormatSigned(val); }
    }
}
