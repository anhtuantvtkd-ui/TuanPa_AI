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
        private const string TabName = "BdgklInputTab";
        private const string TabCaption = "Quy cách BDGKL";
        private const string CatalogFile = "BDGKL_DANH_MUC_PVC.tsv";
        private static readonly string[] DrawingPresets = {
            "TVXD_WIRE_PVC_10", "TVXD_WIRE_PVC_6", "TVXD_WIRE_PVC_4",
            "TVXD_WIRE_PVC_2P5", "TVXD_WIRE_PVC_1P5"
        };

        public static void AttachToFloorsForm(Form form)
        {
            if (form == null) return;
            AttachToTabControl(FindFirstTabControl(form));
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
                var route = new TextBox { Dock = DockStyle.Fill };
                tab = Create(bindings, DrawingPresets, () => route.Text, () => {
                    if (CadApp.DocumentManager.MdiActiveDocument != document)
                        throw new InvalidOperationException("Hãy mở lại INPUT BKL trong bản vẽ hiện hành.");
                    string command = ScanCommand(directory);
                    tabs.FindForm().Close();
                    document.SendStringToExecute(command, true, false, false);
                }, () => ExportWorkbook(directory));
                var grid = (TableLayoutPanel)tab.Controls[0];
                grid.Controls.Add(new Label { Text = "Mã lộ (BDGKL_ROW)", AutoSize = true }, 0, 4);
                grid.Controls.Add(route, 1, 4);
                var refresh = (Action)tab.Tag;
                route.TextChanged += delegate { refresh(); };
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

        private static string ScanCommand(string directory)
        {
            string path = Path.Combine(directory, "MEPSA1SCAN.lsp").Replace('\\', '/');
            string catalogPath = Path.Combine(directory, CatalogFile).Replace('\\', '/');
            return "(progn (load \"" + path + "\") (setq meps-bdgkl-catalog-path \"" +
                catalogPath + "\") (c:MEPSBDGKL)) ";
        }

        [CommandMethod("MEPS_BDGKL_TAB")]
        public static void ShowInput()
        {
            var document = CadApp.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                string directory = Path.GetDirectoryName(typeof(BdgklInputTab).Assembly.Location);
                var bindings = new BdgklPipeBindings(Path.Combine(directory, CatalogFile), document.Database);
                using (var dialog = new Form { Text = "INPUT BKL", Width = 760, Height = 330 })
                {
                    var route = new TextBox { Dock = DockStyle.Top };
                    var label = new Label { Text = "Mã lộ (số dòng BDGKL_ROW trong bảng ánh xạ)", Dock = DockStyle.Top };
                    var tabs = new TabControl { Dock = DockStyle.Fill };
                    string command = null;
                    tabs.TabPages.Add(Create(bindings, DrawingPresets, () => route.Text, () => {
                        command = ScanCommand(directory);
                        dialog.Close();
                    }, () => ExportWorkbook(directory)));
                    route.TextChanged += delegate { ((Action)tabs.TabPages[0].Tag)(); };
                    dialog.Controls.Add(tabs);
                    dialog.Controls.Add(route);
                    dialog.Controls.Add(label);
                    CadApp.ShowModalDialog(dialog);
                    if (command != null) document.SendStringToExecute(command, true, false, false);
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
                Process.Start(new ProcessStartInfo(powershell, "-NoProfile -NoExit -File " +
                    Quote(script) + " -Template " + Quote(template) + " -Csv " + Quote(open.FileName) +
                    " -Output " + Quote(save.FileName)) { UseShellExecute = true });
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
                note.Text = resolved == null ? "Chưa gán quy cách." : "Nguồn CHỌN_ỐNG_HDPE, dòng " + resolved.SourceRow;
            };
            presets.TextChanged += delegate { refresh(); };
            tab.Tag = refresh;
            specs.SelectedIndexChanged += delegate {
                var current = specs.SelectedItem as BdgklPipeSpec;
                if (current != null) note.Text = current.Description + " · dòng " + current.SourceRow;
            };
            grid.Controls.Add(new Label { Text = "Preset CAD", AutoSize = true }, 0, 0); grid.Controls.Add(presets, 1, 0);
            grid.Controls.Add(new Label { Text = "Quy cách dây → ống", AutoSize = true }, 0, 1); grid.Controls.Add(specs, 1, 1);
            grid.Controls.Add(note, 1, 2);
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
            AddButton(buttons, "Gán riêng cho lộ", () => save(true));
            AddButton(buttons, "Quét Model", scanModel);
            AddButton(buttons, "Xuất BDGKL", exportXlsx);
            grid.Controls.Add(buttons, 0, 3); grid.SetColumnSpan(buttons, 2);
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
