using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Cad = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Tvxd.Meps
{
    internal sealed class BdgklXrefLayers042
    {
        internal const string RecordKey = "TVXD_BKL_ARCH_LAYERS_042";

        static readonly string[] DefaultBoundaries = {
            "A-WALL", "A-FINISH", "A-DOOR", "A-LINE VIEW", "CAT (T&D)", "THAY (T&D)"
        };
        static readonly string[] SuggestedBoundaries = {
            "CAT", "NÉT CẮT", "MANH", "MANH2", "KTTC", "THAY", "NETTHAY", "A-THAY-L",
            "HIEN TRANG", "CỨA", "CUA", "KT-CUA", "1.CUA 154"
        };
        static readonly string[] SuggestedLabels = { "A-TEXT", "TEXT", "KTV-KT-TEXT CHU" };
        static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        internal readonly HashSet<string> Boundaries;
        internal readonly HashSet<string> Labels;
        internal readonly bool UseDefaultNames;

        internal BdgklXrefLayers042(IEnumerable<string> boundaries, IEnumerable<string> labels, bool useDefaultNames = false)
        {
            UseDefaultNames = useDefaultNames;
            Boundaries = Set(boundaries);
            Labels = Set(labels);
            if (Boundaries.Count == 0 || Boundaries.Overlaps(Labels))
                throw new InvalidOperationException("Chọn ít nhất một lớp ranh. Lớp tên phòng phải riêng với lớp ranh.");
        }

        static HashSet<string> Set(IEnumerable<string> list)
        {
            var names = new HashSet<string>(list.Select(s => s.Trim().Normalize()), Names);
            if (names.Count > 1024 || names.Any(s => s.Length == 0 || s.Length > 200 || s.Any(char.IsControl)))
                throw new InvalidOperationException("Danh sách lớp kiến trúc không hợp lệ.");
            return names;
        }

        internal static string ShortName(string layer)
        {
            string name = layer.Split('|').Last();
            int bind = name.LastIndexOf("$0$", StringComparison.OrdinalIgnoreCase);
            return (bind >= 0 ? name.Substring(bind + 3) : name).Trim().Normalize();
        }

        internal bool IsBoundary(string layer)
        {
            return Boundaries.Contains(UseDefaultNames ? ShortName(layer) : layer.Trim().Normalize());
        }

        internal bool IsLabel(string layer)
        {
            return Labels.Contains(UseDefaultNames ? ShortName(layer) : layer.Trim().Normalize());
        }

        internal static BdgklXrefLayers042 Read(Database db, Transaction tr)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (!nod.Contains(RecordKey)) return new BdgklXrefLayers042(DefaultBoundaries, new[] { "A-TEXT" }, true);
            var record = tr.GetObject(nod.GetAt(RecordKey), OpenMode.ForRead) as Xrecord;
            if (record == null) throw new InvalidOperationException("Cấu hình lớp kiến trúc trong DWG bị lỗi.");
            using (var buffer = record.Data)
            {
                if (buffer == null) throw new InvalidOperationException("Cấu hình lớp kiến trúc trong DWG bị rỗng.");
                var items = buffer.AsArray();
                if (items.Length < 2 || items.Length > 2049 || items.Any(v => v.TypeCode != (int)DxfCode.Text) ||
                    !Equals(items[0].Value, "1"))
                    throw new InvalidOperationException("Phiên bản cấu hình lớp kiến trúc không hợp lệ.");
                var data = items.Skip(1).Select(v => v.Value as string).ToArray();
                if (data.Any(s => s == null || !(s.StartsWith("R|", StringComparison.Ordinal) ||
                    s.StartsWith("N|", StringComparison.Ordinal))))
                    throw new InvalidOperationException("Vai trò lớp kiến trúc không hợp lệ.");
                return new BdgklXrefLayers042(
                    data.Where(s => s[0] == 'R').Select(s => s.Substring(2)),
                    data.Where(s => s[0] == 'N').Select(s => s.Substring(2)));
            }
        }

        internal void Save(Database db, Transaction tr)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            Xrecord record;
            if (nod.Contains(RecordKey))
            {
                record = tr.GetObject(nod.GetAt(RecordKey), OpenMode.ForWrite) as Xrecord;
                if (record == null) throw new InvalidOperationException("Không đọc được cấu hình lớp kiến trúc trong DWG.");
            }
            else
            {
                nod.UpgradeOpen();
                record = new Xrecord();
                nod.SetAt(RecordKey, record);
                tr.AddNewlyCreatedDBObject(record, true);
            }
            var items = new[] { "1" }.Concat(Boundaries.OrderBy(v => v, Names).Select(r => "R|" + r))
                .Concat(Labels.OrderBy(v => v, Names).Select(r => "N|" + r));
            using (var buffer = new ResultBuffer(items.Select(s => new TypedValue((int)DxfCode.Text, s)).ToArray()))
                record.Data = buffer;
        }

        static bool InternalLayer(string layer)
        {
            string name = ShortName(layer);
            return Names.Equals(name, "0") || Names.Equals(name, "Defpoints") ||
                Names.Equals(name, BdgklZones042.LayerName) ||
                name.StartsWith("TVXD_LEGEND", StringComparison.OrdinalIgnoreCase);
        }

        static bool SuggestBoundary(string layer)
        {
            string name = ShortName(layer);
            return DefaultBoundaries.Contains(name, Names) || SuggestedBoundaries.Contains(name, Names) ||
                (Names.Equals(name, "MATBANG") &&
                 (layer.StartsWith("XR_NLH_15P$0$", StringComparison.OrdinalIgnoreCase) ||
                  layer.StartsWith("XR_NLH_15P|", StringComparison.OrdinalIgnoreCase)));
        }

        static bool SuggestLabel(string layer)
        {
            return SuggestedLabels.Contains(ShortName(layer), Names);
        }

        internal static BdgklXrefLayers042 SuggestForSource(Transaction tr, ObjectId definition, string inherited)
        {
            var walls = new HashSet<string>(Names);
            var labels = new HashSet<string>(Names);
            CollectLayers(tr, definition, inherited, walls, labels, new HashSet<ObjectId>(), 0);
            var suggested = walls.Where(SuggestBoundary).ToArray();
            return suggested.Length == 0 ? null : new BdgklXrefLayers042(suggested, labels.Where(SuggestLabel));
        }

        static void CollectLayers(Transaction tr, ObjectId definition, string inherited,
            HashSet<string> walls, HashSet<string> labels, HashSet<ObjectId> ancestors, int depth)
        {
            if (depth > 8 || !ancestors.Add(definition)) return;
            try
            {
                var block = (BlockTableRecord)tr.GetObject(definition, OpenMode.ForRead);
                if (block.IsUnloaded) return;
                foreach (ObjectId id in block)
                {
                    var entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (entity == null) continue;
                    string layer = entity.Layer == "0" && inherited != null ? inherited : entity.Layer;
                    var child = entity as BlockReference;
                    if (child != null)
                        CollectLayers(tr, child.BlockTableRecord, layer, walls, labels, ancestors, depth + 1);
                    else if (!InternalLayer(layer))
                    {
                        if (entity is Line || entity is Polyline || entity is Arc) walls.Add(layer);
                        else if (entity is DBText || entity is MText) labels.Add(layer);
                    }
                }
            }
            finally { ancestors.Remove(definition); }
        }

        internal static void Configure(Database db)
        {
            BdgklXrefLayers042 current;
            var available = new HashSet<string>(Names);
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                current = Read(db, tr);
                var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in table)
                {
                    var record = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!InternalLayer(record.Name)) available.Add(record.Name.Normalize());
                }
            }
            if (!current.UseDefaultNames)
            {
                available.UnionWith(current.Boundaries);
                available.UnionWith(current.Labels);
            }
            available.RemoveWhere(InternalLayer);
            var ordered = available.OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).ToArray();

            using (var dialog = new Form { Text = "LỚP KIẾN TRÚC · VÙNG BÓC", Width = 720, Height = 550,
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, AutoScaleMode = AutoScaleMode.Dpi })
            {
                var lists = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
                lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                var boundaries = AddList(lists, 0, "TƯỜNG, VÁCH VÀ CỬA");
                var labels = AddList(lists, 1, "TÊN PHÒNG / KHU VỰC");
                Fill(boundaries, ordered, false, SuggestBoundary, current.IsBoundary);
                Fill(labels, ordered, false, SuggestLabel, current.IsLabel);
                var controls = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
                var all = new CheckBox { Text = "HIỆN TẤT CẢ LỚP", AutoSize = true, Margin = new Padding(8, 7, 6, 3) };
                all.CheckedChanged += delegate {
                    var walls = new HashSet<string>(boundaries.CheckedItems.Cast<string>(), Names);
                    var names = new HashSet<string>(labels.CheckedItems.Cast<string>(), Names);
                    Fill(boundaries, ordered, all.Checked, SuggestBoundary, walls.Contains);
                    Fill(labels, ordered, all.Checked, SuggestLabel, names.Contains);
                };
                var suggest = new Button { Text = "GỢI Ý LỚP", AutoSize = true };
                var save = new Button { Text = "LƯU TRONG DWG", AutoSize = true };
                var cancel = new Button { Text = "HỦY", AutoSize = true, DialogResult = DialogResult.Cancel };
                suggest.Click += delegate {
                    Check(boundaries, SuggestBoundary);
                    Check(labels, SuggestLabel);
                };
                save.Click += delegate {
                    try
                    {
                        var chosen = new BdgklXrefLayers042(boundaries.CheckedItems.Cast<string>(), labels.CheckedItems.Cast<string>());
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            chosen.Save(db, tr);
                            tr.Commit();
                        }
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (System.Exception ex) { MessageBox.Show(dialog, ex.Message, "LỚP KIẾN TRÚC"); }
                };
                controls.Controls.AddRange(new Control[] { suggest, all, save, cancel });
                dialog.Controls.Add(lists);
                dialog.Controls.Add(controls);
                dialog.CancelButton = cancel;
                Cad.ShowModalDialog(dialog);
            }
        }

        static CheckedListBox AddList(TableLayoutPanel panel, int column, string title)
        {
            var group = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(8) };
            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
            group.Controls.Add(list);
            panel.Controls.Add(group, column, 0);
            return list;
        }

        static void Fill(CheckedListBox list, IEnumerable<string> names, bool all,
            Func<string, bool> suggest, Func<string, bool> selected)
        {
            list.BeginUpdate();
            try
            {
                list.Items.Clear();
                list.Items.AddRange(names.Where(v => all || suggest(v) || selected(v))
                    .OrderByDescending(v => selected(v) || suggest(v)).Cast<object>().ToArray());
                Check(list, selected);
            }
            finally { list.EndUpdate(); }
        }

        static void Check(CheckedListBox list, Func<string, bool> selected)
        {
            for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, selected((string)list.Items[i]));
        }
    }
}
