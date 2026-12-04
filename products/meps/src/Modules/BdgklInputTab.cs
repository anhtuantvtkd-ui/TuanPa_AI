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
            var tabs = FindFirstTabControl(form);
            AttachToTabControl(tabs);
            BdgklZones042.Attach(tabs);
            var host = form as FloorsUi054;
            ElevationSection032.Attach(host);
            DeviceHeightsDialog033.Attach(host);
            AttachPipeCatalogSync(host);
        }

        public static List<PipeRule057> LoadCatalogPipeRules(string catalogPath)
        {
            // Filtered from INPUT/BKL CAP DIEN DD/Chon ong tinh toan.xlsx (sheet CHỌN_ỐNG_HDPE):
            // - CU/PVC & CU/PVC/PVC up to 16mm2 with explicit prefix + mm2
            // - 4-core wires & all Cu/XLPE cables verbatim from Excel
            return new List<PipeRule057>
            {
                new PipeRule057 { wire = "CU/PVC 2x(1x1.5)mm2", pipe = "D16" },
                new PipeRule057 { wire = "CU/PVC 2x(1x1.5)-E1.5mm2", pipe = "D16" },
                new PipeRule057 { wire = "CU/PVC 3x(1x1.5)-E1.5mm2", pipe = "D16" },
                new PipeRule057 { wire = "CU/PVC 2x(1x2.5)mm2", pipe = "D16" },
                new PipeRule057 { wire = "CU/PVC 2x(1x2.5)-E2.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC 2x(1x2.5)-E1.5mm2", pipe = "D16" },
                new PipeRule057 { wire = "CU/PVC 2x(1x4)mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC 2x(1x4)-E4mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 2x(1x4)-E2.5mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 2x(1x6)-E6mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 2x(1x6)-E4mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 2x(1x10)-E10mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 2x(1x10)-E6mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 2x(1x16)-E16mm2", pipe = "D32" },
                new PipeRule057 { wire = "CU/PVC 2x(1x16)-E10mm2", pipe = "D32" },
                new PipeRule057 { wire = "CU/PVC 3x(1x2.5)-E2.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC 3x(1x4)-E4mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 3x(1x6)-E6mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC 3x(1x10)-E10mm2", pipe = "D32" },
                new PipeRule057 { wire = "CU/PVC 3x(1x16)-E16mm2", pipe = "D32" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x1.5mm2", pipe = "D16" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x1.5+E1.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC/PVC 3x1.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x2.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x2.5+E2.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC/PVC 3x2.5mm2", pipe = "D20" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x4mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x4+E4mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC/PVC 3x4mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x6mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x6+E6mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC/PVC 3x6mm2", pipe = "D25" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x10mm2", pipe = "D32" },
                new PipeRule057 { wire = "CU/PVC/PVC 2x10+E10mm2", pipe = "D32" },
                new PipeRule057 { wire = "CU/PVC/PVC 3x10mm2", pipe = "D32" },
                new PipeRule057 { wire = "Cu/PVC/PVC 4x1.5", pipe = "D20" },
                new PipeRule057 { wire = "Cu/PVC/PVC 4x2.5", pipe = "D25" },
                new PipeRule057 { wire = "Cu/PVC/PVC 4x4", pipe = "D25" },
                new PipeRule057 { wire = "Cu/PVC/PVC 4x6", pipe = "D32" },
                new PipeRule057 { wire = "Cu/PVC/PVC 4x10", pipe = "D40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x1.5", pipe = "D25" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x2.5", pipe = "D25" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x4", pipe = "D32" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x6", pipe = "D32" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x10", pipe = "D32" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x16", pipe = "D40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x25", pipe = "D50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x35", pipe = "D50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x50", pipe = "D63" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x70", pipe = "D63" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x95", pipe = "HDPE 85/65" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x120", pipe = "HDPE 105/80" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x150", pipe = "HDPE 105/80" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x185", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x240", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x300", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 4x400", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x2.5+1x1.5", pipe = "D25" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x4+1x2.5", pipe = "D25" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x6+1x4", pipe = "D32" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x10+1x6", pipe = "D32" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x16+1x10", pipe = "D32" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x25+1x16", pipe = "D40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x35+1x16", pipe = "D40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x35+1x25", pipe = "D40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x50+1x25", pipe = "D50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x50+1x35", pipe = "D50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x70+1x35", pipe = "D50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x70+1x50", pipe = "D50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x95+1x50", pipe = "D63" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x95+1x70", pipe = "D63" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x120+1x70", pipe = "D63" },
                new PipeRule057 { wire = "Cu/XLPE/PVC 3x120+1x95", pipe = "D63" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x2.5", pipe = "HDPE 32/25" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x4", pipe = "HDPE 40/30" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x6", pipe = "HDPE 40/30" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x10", pipe = "HDPE 50/40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x16", pipe = "HDPE 50/40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x25", pipe = "HDPE 65/50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x35", pipe = "HDPE 65/50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x50", pipe = "HDPE 65/50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x70", pipe = "HDPE 85/65" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x95", pipe = "HDPE 105/80" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x120", pipe = "HDPE 105/80" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x150", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x185", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x240", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x300", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 4x400", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x2.5+1x1.5", pipe = "HDPE 32/25" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x4+1x2.5", pipe = "HDPE 40/30" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x6+1x4", pipe = "HDPE 40/30" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x10+1x6", pipe = "HDPE 50/40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x16+1x10", pipe = "HDPE 50/40" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x25+1x16", pipe = "HDPE 65/50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x35+1x25", pipe = "HDPE 65/50" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x50+1x35", pipe = "HDPE 85/65" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x70+1x50", pipe = "HDPE 85/65" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x95+1x70", pipe = "HDPE 105/80" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x120+1x95", pipe = "HDPE 105/80" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x150+1x120", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x185+1x150", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x240+1x185", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x300+1x240", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x400+1x300", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x35 - 24kV", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x50 - 24kV", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x70 - 24kV", pipe = "HDPE 130/100" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x95 - 24kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x120 - 24kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x150 - 24kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x185 - 24kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x240 - 24kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x300 - 24kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x400 - 24kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x35 - 35kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x50 - 35kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x70 - 35kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x95 - 35kV", pipe = "HDPE 160/125" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x120 - 35kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x150 - 35kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x185 - 35kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x240 - 35kV", pipe = "HDPE 195/150" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x300 - 35kV", pipe = "HDPE 230/175" },
                new PipeRule057 { wire = "Cu/XLPE/PVC/DSTA/PVC 3x400 - 35kV", pipe = "HDPE 230/175" }
            };
        }

        private static string ResolveCatalogPath()
        {
            string directory = Path.GetDirectoryName(typeof(BdgklInputTab).Assembly.Location);
            string cand = string.IsNullOrEmpty(directory) ? null : Path.Combine(directory, CatalogFile);
            if (!string.IsNullOrEmpty(cand) && File.Exists(cand)) return cand;
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TVXD", "MEPS060", CatalogFile);
            return File.Exists(local) ? local : null;
        }

        private static void AttachPipeCatalogSync(FloorsUi054 host)
        {
            if (host == null) return;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var type = typeof(FloorsUi054);
            var pipesField = type.GetField("pipes", flags);
            var pipesGrid = pipesField == null ? null : pipesField.GetValue(host) as DataGridView;
            if (pipesGrid == null) return;

            var availField = type.GetField("pipeAvailable", flags);
            bool pipeAvailable = availField != null && (bool)availField.GetValue(host);
            if (!pipeAvailable) return;

            var expectedField = type.GetField("pipeExpected", flags);
            string pipeExpected = expectedField == null ? null : expectedField.GetValue(host) as string;
            var loadingField = type.GetField("pipeLoading", flags);
            var dirtyField = type.GetField("pipeDirty", flags);
            var noticeField = type.GetField("pipeNotice", flags);
            var noticeLbl = noticeField == null ? null : noticeField.GetValue(host) as Label;

            string catalogPath = ResolveCatalogPath();
            List<PipeRule057> catalogRules;
            try
            {
                catalogRules = LoadCatalogPipeRules(catalogPath);
            }
            catch (IOException ex)
            {
                if (noticeLbl != null)
                {
                    noticeLbl.Text = ("KHÔNG NẠP ĐƯỢC DANH MỤC BDGKL · " + ex.Message).ToUpperInvariant();
                    noticeLbl.ForeColor = Color.Firebrick;
                }
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                if (noticeLbl != null)
                {
                    noticeLbl.Text = ("KHÔNG NẠP ĐƯỢC DANH MỤC BDGKL · " + ex.Message).ToUpperInvariant();
                    noticeLbl.ForeColor = Color.Firebrick;
                }
                return;
            }
            if (catalogRules.Count == 0) return;

            if (pipeExpected == null)
            {
                if (loadingField != null) loadingField.SetValue(host, true);
                try
                {
                    pipesGrid.Rows.Clear();
                    foreach (var r in catalogRules)
                        pipesGrid.Rows.Add(r.wire, r.pipe);
                }
                finally
                {
                    if (loadingField != null) loadingField.SetValue(host, false);
                }
                if (dirtyField != null) dirtyField.SetValue(host, false);
                if (noticeLbl != null)
                {
                    noticeLbl.Text = ("ĐÃ NẠP " + catalogRules.Count + " QUY CÁCH DÂY→ỐNG TỪ BDGKL · BẤM LƯU MẶC ĐỊNH ĐỂ GIỮ.").ToUpperInvariant();
                    noticeLbl.ForeColor = Color.Teal;
                }
            }

            var pipeTab = host.Controls.Find("pipeRules057", true).FirstOrDefault() as TabPage;
            if (pipeTab != null)
            {
                var bar = pipeTab.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();
                if (bar != null && !bar.Controls.Cast<Control>().Any(c => c.Name == "btnLoadBdgklPipes037"))
                {
                    var loadBtn = new Button
                    {
                        Name = "btnLoadBdgklPipes037",
                        Text = "NẠP QUY CÁCH BDGKL",
                        AutoSize = false,
                        Font = host.Font,
                        Width = Math.Max(120, TextRenderer.MeasureText("NẠP QUY CÁCH BDGKL", host.Font).Width + 16),
                        Height = 24,
                        FlatStyle = FlatStyle.Flat,
                        BackColor = Color.FromArgb(220, 233, 242),
                        ForeColor = Color.FromArgb(35, 67, 87),
                        Padding = new Padding(7, 2, 7, 2),
                        Margin = new Padding(3),
                        Cursor = Cursors.Hand
                    };
                    loadBtn.FlatAppearance.BorderSize = 0;
                    loadBtn.Click += delegate
                    {
                        pipesGrid.EndEdit();
                        var existing = new HashSet<string>();
                        foreach (DataGridViewRow row in pipesGrid.Rows)
                        {
                            string k = PipeRules057.Key(Convert.ToString(row.Cells[0].Value));
                            if (!string.IsNullOrEmpty(k)) existing.Add(k);
                        }
                        int added = 0;
                        if (loadingField != null) loadingField.SetValue(host, true);
                        try
                        {
                            foreach (var r in catalogRules)
                            {
                                string k = PipeRules057.Key(r.wire);
                                if (existing.Add(k))
                                {
                                    pipesGrid.Rows.Add(r.wire, r.pipe);
                                    added++;
                                }
                            }
                        }
                        finally
                        {
                            if (loadingField != null) loadingField.SetValue(host, false);
                        }
                        if (added > 0 && dirtyField != null) dirtyField.SetValue(host, true);
                        if (noticeLbl != null)
                        {
                            noticeLbl.Text = (added > 0
                                ? "ĐÃ NẠP BỔ SUNG " + added + " QUY CÁCH TỪ BDGKL · BẤM LƯU MẶC ĐỊNH."
                                : "BẢNG ĐÃ CÓ ĐỦ QUY CÁCH TỪ BDGKL.").ToUpperInvariant();
                            noticeLbl.ForeColor = Color.Teal;
                        }
                    };
                    bar.Controls.Add(loadBtn);
                }
            }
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

        [CommandMethod("MEPS_BKL_ZONE")]
        public static void DefineZones() { BdgklZones042.Run(); }

        [CommandMethod("MEPS_BKL_ZONE_CHECK")]
        public static void CheckZones() { BdgklZones042.CheckFloor(); }

        [CommandMethod("MEPS_BKL_ZONE_VISIBLE")]
        public static void ToggleZones() { BdgklZones042.Toggle(); }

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
