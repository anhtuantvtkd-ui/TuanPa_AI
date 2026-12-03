using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using CadApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(Tvxd.Meps.BdgklInputTab))]

namespace Tvxd.Meps
{
    public sealed class BdgklPipeSpec
    {
        public readonly string Key, Pipe, SourceRow, Description;
        public BdgklPipeSpec(string[] fields)
        {
            Key = fields[0]; Pipe = fields[1]; SourceRow = fields[2]; Description = fields[3];
        }
        public override string ToString() { return Key + "  →  " + Pipe; }
    }

    public sealed class BdgklPipeBindings
    {
        private readonly Dictionary<string, BdgklPipeSpec> catalog = new Dictionary<string, BdgklPipeSpec>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> defaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, string>> routes =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        internal const string RecordName = "TVXD_BDGKL_SPEC_030";
        private readonly Database database;
        internal Database Database { get { return database; } }

        public BdgklPipeBindings(string catalogPath, Database database)
        {
            this.database = database;
            foreach (string line in File.ReadLines(catalogPath, Encoding.UTF8))
            {
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var parts = line.Split('\t');
                int row;
                int diameter;
                if (parts.Length != 4 || parts[0].Length == 0 || parts[1].Length < 2 ||
                    parts[1][0] != 'D' || !int.TryParse(parts[1].Substring(1), out diameter) || diameter <= 0 ||
                    !int.TryParse(parts[2], out row) || row < 10)
                    throw new InvalidDataException("Danh mục dây–ống sai định dạng.");
                catalog.Add(parts[0], new BdgklPipeSpec(parts));
            }
            if (catalog.Count == 0) throw new InvalidDataException("Danh mục dây–ống trống.");
            using (var tr = database.TransactionManager.StartTransaction())
            {
                var dictionary = (DBDictionary)tr.GetObject(database.NamedObjectsDictionaryId, OpenMode.ForRead);
                if (dictionary.Contains(RecordName))
                {
                    var record = tr.GetObject(dictionary.GetAt(RecordName), OpenMode.ForRead) as Xrecord;
                    if (record != null)
                    {
                        using (var buffer = record.Data)
                        {
                            var values = buffer == null ? new TypedValue[0] : buffer.AsArray();
                            if (values.Length % 3 == 0 && !values.Any(v => v.TypeCode != (int)DxfCode.Text))
                            {
                                for (int i = 0; i < values.Length; i += 3)
                                {
                                    string route = values[i].Value as string;
                                    string preset = values[i + 1].Value as string;
                                    string key = values[i + 2].Value as string;
                                    if (route == null || string.IsNullOrEmpty(preset) || string.IsNullOrEmpty(key)) continue;
                                    if (!catalog.ContainsKey(key) || !ValidPreset(preset)) continue;
                                    GetBindings(route == "*" ? "" : route)[preset] = key;
                                }
                            }
                        }
                    }
                }
                tr.Commit();
            }
        }

        public IEnumerable<BdgklPipeSpec> Specs { get { return catalog.Values.OrderBy(x => int.Parse(x.SourceRow)); } }

        private Dictionary<string, string> GetBindings(string route)
        {
            if (route.Length == 0) return defaults;
            Dictionary<string, string> scoped;
            if (!routes.TryGetValue(route, out scoped))
            {
                scoped = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                routes.Add(route, scoped);
            }
            return scoped;
        }

        public void Bind(string preset, string key, string route)
        {
            if (!ValidPreset(preset) || !catalog.ContainsKey(key))
                throw new ArgumentException("Cần chọn preset và quy cách có trong danh mục.");
            route = (route ?? "").Trim();
            int row;
            if (route.Length != 0 && (!int.TryParse(route, out row) || row < 12))
                throw new ArgumentException("Mã lộ phải là số dòng BDGKL (từ 12).");
            if (route.Length != 0) route = int.Parse(route).ToString(System.Globalization.CultureInfo.InvariantCulture);
            preset = preset.Trim();
            var values = new List<TypedValue>();
            foreach (var pair in defaults)
                if (route.Length != 0 || !StringComparer.OrdinalIgnoreCase.Equals(pair.Key, preset))
                    AddBinding(values, "", pair.Key, pair.Value);
            foreach (var scoped in routes)
                foreach (var pair in scoped.Value)
                    if (scoped.Key != route || !StringComparer.OrdinalIgnoreCase.Equals(pair.Key, preset))
                        AddBinding(values, scoped.Key, pair.Key, pair.Value);
            AddBinding(values, route, preset, key);

            using (var tr = database.TransactionManager.StartTransaction())
            {
                var dictionary = (DBDictionary)tr.GetObject(database.NamedObjectsDictionaryId, OpenMode.ForRead);
                Xrecord record;
                if (dictionary.Contains(RecordName))
                    record = (Xrecord)tr.GetObject(dictionary.GetAt(RecordName), OpenMode.ForWrite);
                else
                {
                    dictionary.UpgradeOpen();
                    record = new Xrecord();
                    dictionary.SetAt(RecordName, record);
                    tr.AddNewlyCreatedDBObject(record, true);
                }
                using (var buffer = new ResultBuffer(values.ToArray())) record.Data = buffer;
                tr.Commit();
            }
            GetBindings(route)[preset] = key;
        }

        private static void AddBinding(List<TypedValue> data, string route, string preset, string key)
        {
            foreach (string field in new[] { route.Length == 0 ? "*" : route, preset, key })
                data.Add(new TypedValue((int)DxfCode.Text, field));
        }

        private static bool ValidPreset(string preset)
        {
            return !string.IsNullOrWhiteSpace(preset) && preset.Length <= 200 && !preset.Any(char.IsControl);
        }

        public BdgklPipeSpec Resolve(string preset, string route)
        {
            if (string.IsNullOrWhiteSpace(preset)) return null;
            Dictionary<string, string> scoped;
            string key;
            preset = preset.Trim();
            int row;
            if (int.TryParse(route, out row) && routes.TryGetValue(row.ToString(System.Globalization.CultureInfo.InvariantCulture), out scoped) &&
                scoped.TryGetValue(preset, out key)) return catalog[key];
            return defaults.TryGetValue(preset, out key) ? catalog[key] : null;
        }
    }

    public static class BdgklInputTab
    {
        private sealed class MappingSelection
        {
            public string Path;
            public string EditablePath;
            public string Row;
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Database, MappingSelection> selections =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Database, MappingSelection>();

        private const string TabName = "BdgklInputTab";
        private const string TabCaption = "Bóc khối lượng";
        private const string CatalogFile = "BDGKL_DANH_MUC_PVC.tsv";
        private static readonly string[] DrawingPresets = {
            "TVXD_WIRE_PVC_10", "TVXD_WIRE_PVC_6", "TVXD_WIRE_PVC_4",
            "TVXD_WIRE_PVC_2P5", "TVXD_WIRE_PVC_1P5"
        };

        public static void AttachToFloorsForm(Form form)
        {
            if (form == null) return;
            AttachToTabControl(FindFirstTabControl(form));
            ElevationSection032.Attach((FloorsUi054)form);
        }

        private static TabControl FindFirstTabControl(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                var tabs = child as TabControl ?? FindFirstTabControl(child);
                if (tabs != null) return tabs;
            }
            return null;
        }

        public static void AttachToTabControl(TabControl tabs)
        {
            if (tabs == null || tabs.TabPages.Cast<TabPage>().Any(page =>
                string.Equals(page.Name, TabName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(page.Text, TabCaption, StringComparison.OrdinalIgnoreCase))) return;

            TabPage tab = null;
            try
            {
                var document = CadApp.DocumentManager.MdiActiveDocument;
                if (document == null) throw new InvalidOperationException("Chưa có bản vẽ đang mở.");
                string directory = Path.GetDirectoryName(typeof(BdgklInputTab).Assembly.Location);
                if (!File.Exists(Path.Combine(directory, CatalogFile)))
                    directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "TVXD", "MEPS060");
                string catalogPath = Path.Combine(directory, CatalogFile);
                if (!File.Exists(catalogPath))
                    throw new FileNotFoundException("Thiếu danh mục " + CatalogFile + ".");

                var bindings = new BdgklPipeBindings(catalogPath, document.Database);
                var route = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
                var selection = selections.GetValue(document.Database, db => new MappingSelection());
                Func<string> rowId = () => route.SelectedItem == null ? "" : ((RouteChoice)route.SelectedItem).Row;
                tab = Create(bindings, DrawingPresets, rowId, () => {
                    if (CadApp.DocumentManager.MdiActiveDocument != document)
                        throw new InvalidOperationException("Hãy mở lại INPUT BKL trong bản vẽ hiện hành.");
                    string command = ScanCommand(directory, selection.Path, route.SelectedItem as RouteChoice);
                    tabs.FindForm().Close();
                    document.SendStringToExecute(command, true, false, false);
                }, () => ExportWorkbook(directory));
                var grid = (TableLayoutPanel)tab.Controls[0];
                grid.Controls.Add(new Label { Text = "Tầng / phòng / lộ", AutoSize = true }, 0, 1);
                grid.Controls.Add(route, 1, 1);
                var mapName = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Text = "Chưa chọn bảng ghép" };
                var refresh = (Action)tab.Tag;
                route.SelectedIndexChanged += delegate { selection.Row = rowId(); refresh(); };
                Action<string> readMap = path => {
                    var choices = File.ReadLines(path, Encoding.UTF8)
                        .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith("#"))
                        .Select(line => new RouteChoice(line)).ToList();
                    if (choices.Count == 0 || choices.GroupBy(c => c.Row).Any(g => g.Count() > 1))
                        throw new InvalidDataException("Bảng ghép trống hoặc trùng dòng Excel.");
                    string lastRow = selection.Path == path ? selection.Row : null;
                    selection.Path = path;
                    mapName.Text = Path.GetFileName(path);
                    route.DataSource = choices;
                    route.SelectedItem = choices.Find(c => c.Row == lastRow) ?? choices[0];
                };
                var mapButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
                AddButton(mapButtons, "Chọn bảng ghép của bản vẽ", delegate {
                    using (var picker = new OpenFileDialog { Filter = "Bảng ghép (*.tsv)|*.tsv" }) {
                        if (picker.ShowDialog() != DialogResult.OK) return;
                        readMap(picker.FileName);
                    }
                });
                mapButtons.Controls.Add(mapName);
                grid.Controls.Add(mapButtons, 0, 0);
                grid.SetColumnSpan(mapButtons, 2);
                var routeTools = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
                AddButton(routeTools, "Thông số đoạn / ống chung", delegate {
                    var choice = route.SelectedItem as RouteChoice;
                    if (choice == null || CadApp.DocumentManager.MdiActiveDocument != document)
                        throw new InvalidOperationException("Chọn phòng và đoạn trên bản vẽ hiện hành.");
                    var others = route.Items.Cast<RouteChoice>().Where(x => x.Row != choice.Row && x.Floor == choice.Floor && x.Room == choice.Room).ToArray();
                    string updated = choice.Edit(selection.Path, selection.EditablePath, document.Database, others);
                    if (updated != null) {
                        selection.EditablePath = updated;
                        readMap(updated);
                        route.SelectedItem = route.Items.Cast<RouteChoice>().First(x => x.Row == choice.Row);
                    }
                });
                AddButton(routeTools, "Xem đoạn trên Model", delegate {
                    var choice = route.SelectedItem as RouteChoice;
                    if (choice == null || CadApp.DocumentManager.MdiActiveDocument != document)
                        throw new InvalidOperationException("Chọn bảng ghép và đoạn trong bản vẽ hiện hành.");
                    string action = "(meps-bdgkl-preview " + LispString(choice.Handles) + ")";
                    string loader = "(load " + LispString(Path.Combine(directory, "MEPSA1SCAN.lsp").Replace('\\','/')) + ")";
                    tabs.FindForm().Close();
                    document.SendStringToExecute("(progn " + loader + " " + action + ") ", true, false, false);
                });
                grid.Controls.Add(routeTools, 1, 2);
                if (selection.Path != null && File.Exists(selection.Path)) {
                    try { readMap(selection.Path); }
                    catch (System.IO.IOException) { selection.Path = null; }
                    catch (InvalidDataException) { selection.Path = null; }
                }
            }
            catch (System.Exception error)
            {
                if (tab != null) tab.Dispose();
                tab = new TabPage();
                tab.Controls.Add(new Label { Text = error.Message, Dock = DockStyle.Fill, Padding = new Padding(10) });
            }
            tab.Name = TabName;
            tab.Text = TabCaption;
            tab.Dock = DockStyle.Fill;
            tabs.TabPages.Add(tab);
        }

        private sealed class RouteChoice
        {
            private readonly string[] fields;
            public readonly string Row;
            public string Floor { get { return fields[0]; } }
            public string Room { get { return fields[1]; } }
            public string Handles { get { return fields[17]; } }
            public RouteChoice(string line)
            {
                fields = line.Split('\t');
                int row;
                if (fields.Length != 22 || !int.TryParse(fields[19], out row) || row < 12)
                    throw new InvalidDataException("Chọn bảng ghép tuyến có 22 cột của BDGKL.");
                Row = row.ToString();
            }
            public string Edit(string mapping, string editablePath, Database db, RouteChoice[] others)
            {
                var original = string.Join("\t", fields);
                using (var form = new Form { Text = ToString(), Width = 670, Height = 615, StartPosition = FormStartPosition.CenterParent })
                using (var table = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 2, Padding = new Padding(8) }) {
                    form.Controls.Add(table);
                    table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
                    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    Action<string,Control> add = (label, control) => {
                        int i = table.RowCount++;
                        table.Controls.Add(new Label { Text = label, AutoSize = true }, 0, i);
                        control.Dock = DockStyle.Top;
                        table.Controls.Add(control, 1, i);
                    };
                    var direction = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                    direction.Items.AddRange(new object[] { "TRAN", "SAN", "TUONG" });
                    direction.SelectedItem = fields[5];
                    add("Hướng đi (trần / sàn / tường)", direction);
                    string[] labels = { "Sàn đến trần (m)", "Cao độ điểm đầu (m)", "Cao độ điểm cuối (m)", "Đoạn đứng bổ sung (m)", "Số điểm trong nhóm", "Số đầu chờ", "Dài mỗi đầu chờ (m)", "Ống chung ngang (m)", "Ống chung đứng (m)" };
                    int[] columns = { 6,7,8,9,10,11,12,15,16 };
                    var inputs = columns.Select(c => new TextBox { Text = fields[c] }).ToArray();
                    for (int i = 0; i < inputs.Length; i++) add(labels[i], inputs[i]);
                    var shared = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                    shared.Items.AddRange(others.Cast<object>().ToArray());
                    add("Đoạn đã tính phần ống chung", shared);
                    var reason = new TextBox();
                    add("Căn cứ thay đổi", reason);

                    Floors054 floors = null;
                    using (var tr = db.TransactionManager.StartTransaction()) {
                        string raw = FloorsCad054.Read(db, tr);
                        if (!string.IsNullOrEmpty(raw)) floors = Floors054.Decode(raw);
                    }
                    var floor = floors == null ? null : floors.floors.FirstOrDefault(f => string.Equals(f.name.Trim().ToUpperInvariant().Replace("TẦNG ", "T"), Floor.Trim().ToUpperInvariant().Replace("TẦNG ", "T"), StringComparison.Ordinal) && f.rooms.Any(r => string.Equals(r.name, Room, StringComparison.OrdinalIgnoreCase)));
                    if (floor != null) {
                        var room = floor.rooms.First(r => string.Equals(r.name, Room, StringComparison.OrdinalIgnoreCase));
                        var devices = new[] { new ComboBox(), new ComboBox() };
                        for (int i = 0; i < devices.Length; i++) {
                            devices[i].DropDownStyle = ComboBoxStyle.DropDownList;
                            devices[i].Items.AddRange(floors.devices.Select(d => d.name).ToArray());
                            add(i == 0 ? "Loại thiết bị đầu trong INPUT" : "Loại thiết bị cuối trong INPUT", devices[i]);
                        }
                        var use = new Button { Text = "Lấy cao độ INPUT đã lưu của " + floor.name + " / " + room.name };
                        use.Click += delegate {
                            var values = new decimal?[] { floors.CeilingHeight(floor.id, room.id), null, null };
                            for (int i = 0; i < 2; i++) if (devices[i].SelectedIndex >= 0)
                                values[i+1] = floors.Height(floors.devices[devices[i].SelectedIndex].id, room.id);
                            if (values.Any(v => !v.HasValue)) {
                                MessageBox.Show(form, "Cần cao độ trần đã lưu và hai loại thiết bị có cao độ áp dụng."); return;
                            }
                            for (int i = 0; i < 3; i++) inputs[i].Text = values[i].Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        };
                        add("Nguồn cao độ", use);
                    } else add("Nguồn cao độ", new Label { Text = "Theo bảng ghép. Chưa ghép được phòng trong INPUT.", AutoSize = true });
                    string result = null;
                    var save = new Button { Text = "Lưu bảng ghép mới", AutoSize = true };
                    save.Click += delegate {
                        try {
                            if (direction.SelectedItem == null || string.IsNullOrWhiteSpace(reason.Text) || reason.Text.Any(char.IsControl))
                                throw new InvalidDataException("Chọn hướng đi và ghi căn cứ.");
                            var next = (string[])fields.Clone();
                            next[5] = direction.Text;
                            for (int i = 0; i < columns.Length; i++) {
                                decimal value;
                                if (!decimal.TryParse(inputs[i].Text.Trim().Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint,
                                    System.Globalization.CultureInfo.InvariantCulture, out value) || value < 0 ||
                                    ((i == 4 || i == 5) && decimal.Truncate(value) != value) || (i == 4 && value < 1))
                                    throw new InvalidDataException("Kiểm tra " + labels[i]);
                                next[columns[i]] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                            }
                            bool changedShared = next[15] != fields[15] || next[16] != fields[16];
                            if (changedShared && (decimal.Parse(next[15], System.Globalization.CultureInfo.InvariantCulture) > 0 ||
                                decimal.Parse(next[16], System.Globalization.CultureInfo.InvariantCulture) > 0) && shared.SelectedItem == null)
                                throw new InvalidDataException("Chọn đoạn đã tính phần ống chung.");
                            if (Enumerable.Range(6, 3).Any(c => next[c] != fields[c])) next[20] += " | INPUT_HEIGHT_OVERRIDE";
                            if (changedShared) next[20] += " | INPUT_SHARED_OVERRIDE";
                            next[20] += " | " + reason.Text.Trim() + (shared.SelectedItem == null ? "" : " | Ống đã tính ở dòng " + ((RouteChoice)shared.SelectedItem).Row);
                            bool editingCopy = string.Equals(mapping, editablePath, StringComparison.OrdinalIgnoreCase);
                            using (var pick = new SaveFileDialog { Filter = "Bảng ghép (*.tsv)|*.tsv",
                                FileName = editingCopy ? Path.GetFileName(mapping) : "BDGKL_hieu_chinh_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".tsv",
                                InitialDirectory = editingCopy ? Path.GetDirectoryName(mapping) : null, OverwritePrompt = true }) {
                                if (pick.ShowDialog(form) != DialogResult.OK) return;
                                bool update = editingCopy && string.Equals(pick.FileName, mapping, StringComparison.OrdinalIgnoreCase);
                                if (!update && File.Exists(pick.FileName)) throw new IOException("Chọn tên mới để giữ bảng ghép nguồn. Chỉ bản hiệu chỉnh đang mở mới được cập nhật.");
                                var lines = File.ReadAllLines(mapping, Encoding.UTF8);
                                if (lines.Count(line => line == original) != 1) throw new IOException("Bảng ghép đã đổi. Mở lại trước khi lưu.");
                                lines[Array.IndexOf(lines, original)] = string.Join("\t", next);
                                string staged = Path.Combine(Path.GetDirectoryName(pick.FileName), "bdgkl-" + Guid.NewGuid().ToString("N") + ".tmp");
                                try {
                                    File.WriteAllLines(staged, lines, new UTF8Encoding(false));
                                    if (update) File.Replace(staged, pick.FileName, null);
                                    else File.Move(staged, pick.FileName);
                                } finally { if (File.Exists(staged)) File.Delete(staged); }
                                result = pick.FileName;
                                form.DialogResult = DialogResult.OK;
                            }
                        } catch (System.Exception ex) { MessageBox.Show(form, ex.Message, "Thông số đoạn"); }
                    };
                    add("Áp dụng sau khi quét lại", save);
                    form.ShowDialog();
                    return result;
                }
            }

            public override string ToString()
            {
                return string.Join(" / ", fields.Take(3)) + " · " + fields[3] + " → " + fields[4] + " · dòng " + Row;
            }
        }

        private static string LispString(string text)
        {
            if (text.Any(char.IsControl)) throw new InvalidDataException("Ký tự không hợp lệ trong bảng ghép.");
            return Quote(text.Replace("\\", "\\\\").Replace("\"", "\\\""));
        }

        private static string ScanCommand(string directory, string mapping, RouteChoice choice)
        {
            string path = Path.Combine(directory, "MEPSA1SCAN.lsp").Replace('\\', '/');
            string catalogPath = Path.Combine(directory, CatalogFile).Replace('\\', '/');
            return "(progn (load \"" + path + "\") (setq meps-bdgkl-catalog-path \"" +
                catalogPath + "\") (meps-bdgkl-scan " + (mapping == null ? "nil" : Quote(mapping.Replace('\\', '/'))) + " " + (choice == null ? "nil" : "(list " + LispString(choice.Floor) + " " + LispString(choice.Room) + ")") + ")) ";
        }

        [CommandMethod("MEPS_BDGKL_TAB")]
        public static void ShowInput()
        {
            var document = CadApp.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                using (var dialog = new Form { Text = "INPUT BKL", Width = 850, Height = 370 })
                {
                    var tabs = new TabControl { Dock = DockStyle.Fill };
                    dialog.Controls.Add(tabs);
                    AttachToTabControl(tabs);
                    CadApp.ShowModalDialog(dialog);
                }
            }
            catch (System.Exception error)
            {
                document.Editor.WriteMessage("\nINPUT BKL: " + error.Message);
            }
        }

        private static void ExportWorkbook(string directory)
        {
            using (var open = new OpenFileDialog())
            using (var save = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", OverwritePrompt = false })
            {
                open.Title = "Chọn mẫu BDGKL";
                open.Filter = save.Filter;
                if (open.ShowDialog() != DialogResult.OK) return;
                string template = open.FileName;
                open.Title = "Chọn CSV từ MEPSBDGKL";
                open.Filter = "CSV (*.csv)|*.csv";
                open.FileName = "";
                if (open.ShowDialog() != DialogResult.OK || save.ShowDialog() != DialogResult.OK) return;
                string powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                string script = Path.Combine(directory, "Export-BdgklTemplate.ps1");
                Process.Start(new ProcessStartInfo(powershell, "-NoProfile -ExecutionPolicy RemoteSigned -NoExit -File " +
                    Quote(script) + " -Template " + Quote(template) + " -Csv " + Quote(open.FileName) +
                    " -Review -Output " + Quote(save.FileName)) { UseShellExecute = true });
            }
        }

        private static string Quote(string path) { return "\"" + path + "\""; }

        public static TabPage Create(BdgklPipeBindings bindings, IEnumerable<string> drawingPresets,
            Func<string> routeId, Action scanModel, Action exportXlsx)
        {
            if (bindings == null || drawingPresets == null || routeId == null || scanModel == null || exportXlsx == null)
                throw new ArgumentNullException("Thiếu dữ liệu hoặc thao tác của INPUT BKL.");
            var tab = new TabPage("BÓC KHỐI LƯỢNG");
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(10), ColumnCount = 2 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var presets = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
            foreach (var value in drawingPresets.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase)) presets.Items.Add(value);
            var specs = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var spec in bindings.Specs) specs.Items.Add(spec);
            var note = new Label { AutoSize = true, ForeColor = Color.Teal, Dock = DockStyle.Fill };
            Action refresh = delegate {
                var resolved = bindings.Resolve(presets.Text, routeId());
                specs.SelectedItem = resolved;
                note.Text = resolved == null ? "Khi quét sẽ tra theo preset dây trên CAD." : "Nguồn CHỌN_ỐNG_HDPE, dòng " + resolved.SourceRow;
            };
            presets.TextChanged += delegate { refresh(); };
            tab.Tag = refresh;
            specs.SelectedIndexChanged += delegate {
                var current = specs.SelectedItem as BdgklPipeSpec;
                if (current != null) note.Text = current.Description + " · dòng " + current.SourceRow;
            };
            grid.Controls.Add(new Label { Text = "Preset dây trên CAD", AutoSize = true }, 0, 3); grid.Controls.Add(presets, 1, 3);
            grid.Controls.Add(new Label { Text = "Quy cách dây → ống", AutoSize = true }, 0, 4); grid.Controls.Add(specs, 1, 4);
            grid.Controls.Add(note, 1, 5);
            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            Action<bool> save = local => {
                var spec = specs.SelectedItem as BdgklPipeSpec;
                var preset = presets.Text;
                var route = local ? routeId() : null;
                if (string.IsNullOrWhiteSpace(preset) || spec == null || (local && string.IsNullOrWhiteSpace(route))) {
                    note.Text = "Chọn preset, quy cách và lộ (nếu dùng riêng)."; return;
                }
                var document = CadApp.DocumentManager.MdiActiveDocument;
                if (document == null || document.Database != bindings.Database)
                    throw new InvalidOperationException("Hãy mở lại INPUT BKL trong bản vẽ hiện hành.");
                using (document.LockDocument())
                    bindings.Bind(preset, spec.Key, route);
                refresh();
            };
            AddButton(buttons, "Gán mặc định", () => save(false));
            AddButton(buttons, "Gán riêng cho đoạn", () => save(true));
            AddButton(buttons, "Quét vùng phòng trên Model", scanModel);
            AddButton(buttons, "Duyệt và xuất Excel", exportXlsx);
            grid.Controls.Add(buttons, 0, 6); grid.SetColumnSpan(buttons, 2);
            tab.Controls.Add(grid);
            if (presets.Items.Count > 0) presets.SelectedIndex = 0; else refresh();
            return tab;
        }

        private static void AddButton(Control container, string caption, Action click)
        {
            var button = new Button { Text = caption, AutoSize = true };
            button.Click += delegate {
                try { click(); }
                catch (System.Exception error) { MessageBox.Show(error.Message, "INPUT BKL"); }
            };
            container.Controls.Add(button);
        }
    }
}
