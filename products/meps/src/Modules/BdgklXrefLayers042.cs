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
        static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        internal readonly HashSet<string> Boundaries;
        internal readonly HashSet<string> Labels;
        readonly bool useDefaultNames;

        internal BdgklXrefLayers042(IEnumerable<string> boundaries, IEnumerable<string> labels, bool useDefaultNames = false)
        {
            this.useDefaultNames = useDefaultNames;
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
            return Boundaries.Contains(useDefaultNames ? ShortName(layer) : layer.Trim().Normalize());
        }

        internal bool IsLabel(string layer)
        {
            return Labels.Contains(useDefaultNames ? ShortName(layer) : layer.Trim().Normalize());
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
                    available.Add(record.Name.Normalize());
                }
            }
            if (!current.useDefaultNames)
            {
                available.UnionWith(current.Boundaries);
                available.UnionWith(current.Labels);
            }
            available.Remove("0");
            available.Remove("Defpoints");
            available.Remove(BdgklZones042.LayerName);
            var ordered = available.OrderBy(v => v, StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray();

            using (var dialog = new Form { Text = "LỚP KIẾN TRÚC · VÙNG BÓC", Width = 720, Height = 550,
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, AutoScaleMode = AutoScaleMode.Dpi })
            {
                var lists = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
                lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                var boundaries = AddList(lists, 0, "TƯỜNG, VÁCH VÀ CỬA", ordered, current.IsBoundary);
                var labels = AddList(lists, 1, "TÊN PHÒNG / KHU VỰC", ordered, current.IsLabel);
                var controls = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
                var suggest = new Button { Text = "GỢI Ý LỚP", AutoSize = true };
                var save = new Button { Text = "LƯU TRONG DWG", AutoSize = true };
                var cancel = new Button { Text = "HỦY", AutoSize = true, DialogResult = DialogResult.Cancel };
                suggest.Click += delegate {
                    var wall = new HashSet<string>(DefaultBoundaries.Concat(SuggestedBoundaries), Names);
                    var text = new HashSet<string>(new[] { "A-TEXT", "TEXT", "KTV-KT-TEXT CHU" }, Names);
                    Check(boundaries, v => wall.Contains(ShortName(v)));
                    Check(labels, v => text.Contains(ShortName(v)));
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
                controls.Controls.AddRange(new Control[] { suggest, save, cancel });
                dialog.Controls.Add(lists);
                dialog.Controls.Add(controls);
                dialog.CancelButton = cancel;
                Cad.ShowModalDialog(dialog);
            }
        }

        static CheckedListBox AddList(TableLayoutPanel panel, int column, string title, object[] choices, Func<string, bool> selected)
        {
            var group = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(8) };
            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
            list.Items.AddRange(choices);
            Check(list, selected);
            group.Controls.Add(list);
            panel.Controls.Add(group, column, 0);
            return list;
        }

        static void Check(CheckedListBox list, Func<string, bool> selected)
        {
            for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, selected((string)list.Items[i]));
        }
    }
}
