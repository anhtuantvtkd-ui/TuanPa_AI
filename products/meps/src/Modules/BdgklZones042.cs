using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Drawing = System.Drawing;
using Cad = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Tvxd.Meps
{
    public static class BdgklZones042
    {
        public const string LayerName = "TVXD-BKL-RANH-VUNG";
        public const string TagApplication = "TVXD_BKL_ZONE_042";

        sealed class Seed
        {
            public string Name;
            public Point3d Point;
        }

        sealed class Candidate : IDisposable
        {
            public Seed Seed;
            public Polyline Outline;
            public string Problem;
            public void Dispose() { if (Outline != null) Outline.Dispose(); }
        }

        public static void Attach(TabControl tabs)
        {
            if (tabs == null || tabs.TabPages.ContainsKey(TagApplication)) return;
            var page = new TabPage("VÙNG BÓC") { Name = TagApplication, Padding = new Padding(12) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            AddButton(bar, "LỚP KIẾN TRÚC", ConfigureLayers);
            AddButton(bar, "KHOANH RANH TẦNG", () => PromptFromForm(tabs));
            AddButton(bar, "BẬT / TẮT RANH VÀ TAG", Toggle);
            AddButton(bar, "KIỂM TRA TAG TẦNG", CheckFloor);
            AddButton(bar, "ĐO TUYẾN TRONG RANH", BdgklInputTab.QueueZoneTakeoff);
            AddButton(bar, "XUẤT BDGKL", BdgklInputTab.ExportApprovedZones);
            var description = new Label {
                Text = "Chọn nguồn Xref kiến trúc sạch và quét tầng, hoặc chọn polyline kín. Đặt tên từng khu trước khi ghi vào DWG.",
                Dock = DockStyle.Top, Height = 55, Padding = new Padding(0, 8, 0, 0)
            };
            page.Controls.Add(description);
            page.Controls.Add(bar);
            bar.BringToFront();
            tabs.TabPages.Add(page);
        }

        static void ConfigureLayers()
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try { BdgklXrefLayers042.Configure(doc.Database); }
            catch (System.Exception ex) { MessageBox.Show(ex.Message, "LỚP KIẾN TRÚC"); }
        }

        static void AddButton(FlowLayoutPanel parent, string caption, Action action)
        {
            var button = new Button { Text = caption, AutoSize = true };
            button.Click += delegate { action(); };
            parent.Controls.Add(button);
        }

        static void PromptFromForm(TabControl tabs)
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            var form = tabs.FindForm();
            if (doc == null || form == null) return;
            try
            {
                using (var interaction = doc.Editor.StartUserInteraction(form.Handle)) Run();
            }
            catch (System.Exception ex) { MessageBox.Show(form, ex.Message, "VÙNG BÓC"); }
        }

        public static void Run()
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var db = doc.Database;
            var ed = doc.Editor;
            try
            {
                if (!db.TileMode || !ed.CurrentUserCoordinateSystem.IsEqualTo(Matrix3d.Identity))
                    throw new InvalidOperationException("Mở Model và đặt UCS về World trước khi khoanh ranh.");
                double units = UnitsPerMetre(db.Insunits);
                var floor = PickFloor(ReadFloors(db));
                if (floor == null) return;
                var source = new PromptKeywordOptions("\nChọn cách khoanh ranh [KienTruc/KhepRanh/TheoTen/Polyline] <KienTruc>: ");
                source.Keywords.Add("KienTruc");
                source.Keywords.Add("KhepRanh");
                source.Keywords.Add("TheoTen");
                source.Keywords.Add("Polyline");
                source.Keywords.Default = "KienTruc";
                source.AllowNone = true;
                var mode = ed.GetKeywords(source);
                if (mode.Status != PromptStatus.OK && mode.Status != PromptStatus.None) return;
                if (mode.StringResult != "TheoTen")
                {
                    if (mode.StringResult == "Polyline") ManualBoundary(db, ed, floor, units);
                    else XrefBoundaries(db, ed, floor, units, mode.StringResult == "KhepRanh");
                    return;
                }
                var sample = new PromptEntityOptions("\nChọn một tên phòng mẫu trên mặt bằng tầng: ");
                sample.SetRejectMessage("\nChọn TEXT hoặc MTEXT.");
                sample.AddAllowedClass(typeof(DBText), true);
                sample.AddAllowedClass(typeof(MText), true);
                var label = ed.GetEntity(sample);
                if (label.Status != PromptStatus.OK) return;
                var start = ed.GetPoint("\nChọn góc thứ nhất bao hết mặt bằng tầng: ");
                if (start.Status != PromptStatus.OK) return;
                var end = ed.GetCorner("\nChọn góc đối diện: ", start.Value);
                if (end.Status != PromptStatus.OK) return;
                var selection = ed.SelectWindow(start.Value, end.Value);
                if (selection.Status != PromptStatus.OK) return;

                var seeds = new List<Seed>();
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var example = (Entity)tr.GetObject(label.ObjectId, OpenMode.ForRead);
                    if (example.Layer == LayerName)
                        throw new InvalidOperationException("Chọn tên phòng gốc của mặt bằng, không chọn tag đã tạo.");
                    foreach (var id in selection.Value.GetObjectIds())
                    {
                        var item = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (item == null || item.LayerId != example.LayerId) continue;
                        var seed = ReadSeed(item);
                        if (seed != null) seeds.Add(seed);
                    }
                }
                if (seeds.Count == 0) throw new InvalidOperationException("Không tìm thấy tên phòng trên layer đã chọn.");
                if (seeds.Count > 250) throw new InvalidOperationException("Có hơn 250 nhãn trên layer trong vùng quét. Chọn layer tên phòng hoặc quét từng phần của tầng.");

                var bounds = new Extents3d(new Point3d(Math.Min(start.Value.X, end.Value.X), Math.Min(start.Value.Y, end.Value.Y), 0),
                    new Point3d(Math.Max(start.Value.X, end.Value.X), Math.Max(start.Value.Y, end.Value.Y), 0));
                var candidates = new List<Candidate>();
                try
                {
                    foreach (var seed in seeds.OrderByDescending(item => item.Point.Y).ThenBy(item => item.Point.X))
                        candidates.Add(Trace(ed, seed, bounds));
                    var approved = Review(candidates, floor.name, bounds);
                    if (approved.Count == 0) return;
                    Save(db, floor, approved, units);
                    ed.Regen();
                    ed.WriteMessage("\nĐã lưu {0} vùng cho {1}. Ctrl+S để ghi vào DWG.", approved.Count, floor.name);
                }
                finally { foreach (var item in candidates) item.Dispose(); }
            }
            catch (System.Exception ex) { ed.WriteMessage("\nVÙNG BÓC: " + ex.Message); }
        }

        static void XrefBoundaries(Database db, Editor ed, Floor054 floor, double units, bool closeGaps)
        {
            var source = new PromptEntityOptions("\nChọn một block/Xref kiến trúc; Enter nếu đang mở DWG kiến trúc sạch: ");
            source.AllowNone = true;
            source.SetRejectMessage("\nChọn block chứa mặt bằng kiến trúc.");
            source.AddAllowedClass(typeof(BlockReference), false);
            var picked = ed.GetEntity(source);
            if (picked.Status != PromptStatus.OK && picked.Status != PromptStatus.None) return;
            var a = ed.GetPoint("\nChọn góc đầu tiên bao trọn mặt bằng tầng: ");
            if (a.Status != PromptStatus.OK) return;
            var b = ed.GetCorner("\nChọn góc đối diện: ", a.Value);
            if (b.Status != PromptStatus.OK) return;
            var range = new Extents3d(new Point3d(Math.Min(a.Value.X, b.Value.X), Math.Min(a.Value.Y, b.Value.Y), 0),
                new Point3d(Math.Max(a.Value.X, b.Value.X), Math.Max(a.Value.Y, b.Value.Y), 0));
            var guides = new List<Point3d>();
            if (closeGaps)
            {
                while (true)
                {
                    var start = ed.GetPoint(new PromptPointOptions("\nChọn đầu đoạn khép ranh; Enter để quét: ") { AllowNone = true });
                    if (start.Status == PromptStatus.None) break;
                    if (start.Status != PromptStatus.OK) return;
                    var end = ed.GetPoint(new PromptPointOptions("\nChọn đầu còn lại của đoạn khép ranh: ") {
                        UseBasePoint = true, BasePoint = start.Value
                    });
                    if (end.Status != PromptStatus.OK) return;
                    guides.Add(start.Value);
                    guides.Add(end.Value);
                }
            }
            var proposals = BdgklXrefRegions042.FindWithGuides(db,
                picked.Status == PromptStatus.None ? ObjectId.Null : picked.ObjectId, range, units, guides);
            try
            {
                var items = proposals.Select(p => new Candidate {
                    Seed = new Seed { Name = p.Name, Point = p.Seed }, Outline = p.Outline, Problem = p.Note
                }).ToList();
                ApproveAndSave(db, ed, floor, units, range, items);
            }
            finally { foreach (var proposal in proposals) proposal.Dispose(); }
        }

        static void ManualBoundary(Database db, Editor ed, Floor054 floor, double units)
        {
            var opt = new PromptEntityOptions("\nChọn polyline kín đã kiểm tra cho khu vực cần bổ sung: ");
            opt.SetRejectMessage("\nChọn một polyline kín trong Model.");
            opt.AddAllowedClass(typeof(Polyline), true);
            var chosen = ed.GetEntity(opt);
            if (chosen.Status != PromptStatus.OK) return;
            Polyline outline;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var p = (Polyline)tr.GetObject(chosen.ObjectId, OpenMode.ForRead);
                if (!p.Closed || p.NumberOfVertices < 3 || !p.Normal.IsEqualTo(Vector3d.ZAxis) || ReadTag(p) != null)
                    throw new InvalidOperationException("Chọn polyline kín mới, nằm trên mặt phẳng WCS.");
                outline = (Polyline)p.Clone();
            }
            using (var item = new Candidate { Outline = outline, Seed = new Seed { Name = "", Point = chosen.PickedPoint } })
            {
                var ext = outline.GeometricExtents;
                ApproveAndSave(db, ed, floor, units, ext, new List<Candidate> { item });
            }
        }

        static void ApproveAndSave(Database db, Editor ed, Floor054 floor, double units, Extents3d bounds, List<Candidate> items)
        {
            var approved = Review(items, floor.name, bounds);
            if (approved.Count == 0) return;
            Save(db, floor, approved, units);
            ed.Regen();
            ed.WriteMessage("\nĐã lưu {0} vùng có tên của {1}. Ctrl+S để ghi vào DWG.", approved.Count, floor.name);
        }

        static Floors054 ReadFloors(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                string raw = FloorsCad054.Read(db, tr);
                if (raw == null) throw new InvalidOperationException("Khai báo và lưu tầng trong INPUT BKL trước.");
                return Floors054.Decode(raw);
            }
        }

        public static void CheckFloor()
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;
            try
            {
                var floor = PickFloor(ReadFloors(doc.Database));
                if (floor == null) return;
                var report = ReadFloorTags(doc.Database, floor.id);
                ed.WriteMessage("\n{0} · {1} vùng có cặp ranh và tag hợp lệ.", floor.name, report.Count);
                foreach (string name in report) ed.WriteMessage("\n  " + name);
            }
            catch (System.Exception ex) { ed.WriteMessage("\nVÙNG BÓC: " + ex.Message); }
        }

        public static List<string> ReadFloorTags(Database db, string floorId)
        {
            var outlines = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var labels = new Dictionary<string, string[]>(StringComparer.Ordinal);
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in model)
                {
                    var entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (entity == null) continue;
                    var tag = ReadTag(entity);
                    if (tag == null || tag[1] != floorId) continue;
                    var outline = entity as Polyline;
                    var label = entity as MText;
                    var set = tag[0] == "BOUNDARY" && outline != null && outline.Closed ? outlines
                        : tag[0] == "LABEL" && label != null && label.Text == tag[4] ? labels : null;
                    if (set == null || set.ContainsKey(tag[2]))
                        throw new InvalidOperationException("Ranh / tag hỏng hoặc trùng mã: " + tag[4] + " (" + entity.Handle + ").");
                    set.Add(tag[2], tag);
                }
            }
            foreach (var zone in outlines)
            {
                string[] label;
                if (!labels.TryGetValue(zone.Key, out label) || !zone.Value.Skip(1).SequenceEqual(label.Skip(1)))
                    throw new InvalidOperationException("Ranh không khớp tag khu vực: " + zone.Value[4] + ".");
            }
            if (outlines.Count != labels.Count) throw new InvalidOperationException("Tầng có tag không còn đường ranh.");
            return outlines.Values.Select(zone => zone[4]).OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static Floor054 PickFloor(Floors054 floors)
        {
            using (var dialog = new Form { Text = "VÙNG BÓC · CHỌN TẦNG", Width = 390, Height = 145, StartPosition = FormStartPosition.CenterParent })
            {
                var list = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
                list.Items.AddRange(floors.floors.Select(f => (object)f.name).ToArray());
                if (list.Items.Count == 1) list.SelectedIndex = 0;
                var ok = new Button { Dock = DockStyle.Bottom, Text = "CHỌN TẦNG", DialogResult = DialogResult.OK };
                ok.Enabled = list.SelectedIndex >= 0;
                list.SelectedIndexChanged += delegate { ok.Enabled = list.SelectedIndex >= 0; };
                dialog.Controls.Add(list);
                dialog.Controls.Add(ok);
                dialog.AcceptButton = ok;
                return Cad.ShowModalDialog(dialog) == DialogResult.OK && list.SelectedIndex >= 0 ? floors.floors[list.SelectedIndex] : null;
            }
        }

        static Seed ReadSeed(Entity entity)
        {
            var text = entity as DBText;
            var mtext = entity as MText;
            if (text == null && mtext == null) return null;
            string name = string.Join(" ", (text != null ? text.TextString : mtext.Text)
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            if (name.Length == 0 || name.Length > 60) return null;
            Extents3d ext = entity.GeometricExtents;
            return new Seed { Name = name, Point = ext.MinPoint + (ext.MaxPoint - ext.MinPoint) * .5 };
        }

        static Candidate Trace(Editor editor, Seed seed, Extents3d floor)
        {
            var row = new Candidate { Seed = seed };
            try
            {
                var objects = editor.TraceBoundary(seed.Point, true);
                try
                {
                    var outline = objects.Count == 1 ? objects[0] as Polyline : null;
                    if (outline == null || !outline.Closed || outline.NumberOfVertices < 3 ||
                        !outline.Normal.IsEqualTo(Vector3d.ZAxis))
                        throw new InvalidOperationException("Ranh hở, có lỗ hoặc không xác định được một polyline kín.");
                    var ext = outline.GeometricExtents;
                    if (ext.MinPoint.X < floor.MinPoint.X || ext.MinPoint.Y < floor.MinPoint.Y ||
                        ext.MaxPoint.X > floor.MaxPoint.X || ext.MaxPoint.Y > floor.MaxPoint.Y)
                        throw new InvalidOperationException("Ranh vượt khỏi vùng quét tầng.");
                    using (var region = ToRegion(outline)) { }
                    row.Outline = (Polyline)outline.Clone();
                }
                finally { foreach (DBObject item in objects) item.Dispose(); }
            }
            catch (System.Exception ex) { row.Problem = ex.Message; }
            return row;
        }

        static List<Candidate> Review(List<Candidate> candidates, string floorName, Extents3d bounds)
        {
            using (var dialog = new Form { Text = "DUYỆT RANH · " + floorName, Width = 920, Height = 470, StartPosition = FormStartPosition.CenterParent })
            using (var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill })
            {
                grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Ghi", FillWeight = 15 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Tên khu vực", FillWeight = 75 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Trạng thái ranh", ReadOnly = true });
                foreach (var item in candidates)
                {
                    int i = grid.Rows.Add(false, item.Seed.Name, item.Problem ?? "Tìm thấy ranh kín");
                    grid.Rows[i].Tag = item;
                    grid.Rows[i].Cells[0].ReadOnly = item.Outline == null;
                }
                var ok = new Button { Dock = DockStyle.Bottom, Text = "LƯU CÁC VÙNG ĐÃ CHỌN", DialogResult = DialogResult.OK };
                ok.Click += delegate
                {
                    if (!grid.EndEdit()) { dialog.DialogResult = DialogResult.None; return; }
                    var selected = grid.Rows.Cast<DataGridViewRow>().Where(row => Equals(row.Cells[0].Value, true)).ToArray();
                    var names = selected.Select(row => Convert.ToString(row.Cells[1].Value).Trim()).ToArray();
                    if (names.Length == 0 || names.Any(string.IsNullOrWhiteSpace) ||
                        names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
                    {
                        dialog.DialogResult = DialogResult.None;
                        MessageBox.Show(dialog, "Chọn vùng cần lưu và nhập tên riêng cho từng vùng, kể cả từng khu WC.", "DUYỆT RANH");
                    }
                };
                var preview = new Panel { Dock = DockStyle.Right, Width = 385, BackColor = Drawing.Color.White };
                preview.Paint += delegate(object sender, PaintEventArgs e) {
                    DrawPreview(e.Graphics, preview.ClientRectangle, bounds, candidates, grid.CurrentRow == null ? null : grid.CurrentRow.Tag as Candidate);
                };
                grid.SelectionChanged += delegate { preview.Invalidate(); };
                dialog.Controls.Add(grid);
                dialog.Controls.Add(preview);
                dialog.Controls.Add(ok);
                dialog.AcceptButton = ok;
                var approved = new List<Candidate>();
                if (Cad.ShowModalDialog(dialog) != DialogResult.OK || !grid.EndEdit()) return approved;
                foreach (DataGridViewRow row in grid.Rows)
                {
                    var item = (Candidate)row.Tag;
                    if (item.Outline == null || !Equals(row.Cells[0].Value, true)) continue;
                    item.Seed.Name = Convert.ToString(row.Cells[1].Value).Trim();
                    approved.Add(item);
                }
                return approved;
            }
        }

        static void DrawPreview(Drawing.Graphics graphics, Drawing.Rectangle frame, Extents3d bounds,
            List<Candidate> candidates, Candidate current)
        {
            const int margin = 20;
            double width = bounds.MaxPoint.X - bounds.MinPoint.X;
            double height = bounds.MaxPoint.Y - bounds.MinPoint.Y;
            if (width <= 0 || height <= 0 || frame.Width <= margin * 2 || frame.Height <= margin * 3) return;
            double scale = Math.Min((frame.Width - margin * 2) / width, (frame.Height - margin * 3) / height);
            Func<Point3d, Drawing.PointF> screen = p => new Drawing.PointF(
                (float)(margin + (p.X - bounds.MinPoint.X) * scale),
                (float)(margin * 2 + (bounds.MaxPoint.Y - p.Y) * scale));
            graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.DrawString("Ranh đã dò trong phạm vi quét", Drawing.SystemFonts.MessageBoxFont, Drawing.Brushes.DimGray, margin, 12);
            using (var known = new Drawing.Pen(Drawing.Color.LightSlateGray, 1))
            using (var selected = new Drawing.Pen(Drawing.Color.Teal, 2))
            using (var fill = new Drawing.SolidBrush(Drawing.Color.FromArgb(44, 0, 128, 128)))
            {
                foreach (var item in candidates.Where(c => c != current && c.Outline != null))
                    graphics.DrawPolygon(known, PreviewPoints(item.Outline, screen));
                if (current == null) return;
                if (current.Outline != null)
                {
                    var points = PreviewPoints(current.Outline, screen);
                    graphics.FillPolygon(fill, points);
                    graphics.DrawPolygon(selected, points);
                }
                var seed = screen(current.Seed.Point);
                graphics.FillEllipse(Drawing.Brushes.Teal, seed.X - 3, seed.Y - 3, 6, 6);
            }
        }

        static Drawing.PointF[] PreviewPoints(Polyline outline, Func<Point3d, Drawing.PointF> screen)
        {
            var points = new List<Drawing.PointF>();
            for (int i = 0; i < outline.NumberOfVertices; ++i)
            {
                int pieces = outline.GetBulgeAt(i) == 0 ? 1 : 12;
                for (int j = 0; j < pieces; ++j)
                    points.Add(screen(outline.GetPointAtParameter(i + (double)j / pieces)));
            }
            return points.ToArray();
        }

        static double UnitsPerMetre(UnitsValue unit)
        {
            switch (unit)
            {
                case UnitsValue.Millimeters: return 1000;
                case UnitsValue.Centimeters: return 100;
                case UnitsValue.Meters: return 1;
                default: throw new InvalidOperationException("Xác định đơn vị bản vẽ là mm, cm hoặc m trước khi tạo tag.");
            }
        }

        static Region ToRegion(Polyline poly)
        {
            var objects = Region.CreateFromCurves(new DBObjectCollection { poly });
            if (objects.Count == 1 && objects[0] is Region)
            {
                var region = (Region)objects[0];
                if (region.Area > 0) return region;
            }
            foreach (DBObject item in objects) item.Dispose();
            throw new InvalidOperationException("Ranh không tạo được một vùng kín hợp lệ.");
        }

        static bool Overlaps(Region a, Region b)
        {
            using (var overlap = (Region)a.Clone())
            using (var other = (Region)b.Clone())
            {
                overlap.BooleanOperation(BooleanOperationType.BoolIntersect, other);
                return !overlap.IsNull && overlap.Area > Math.Min(a.Area, b.Area) * 1e-8;
            }
        }

        static MText MakeTag(Database db, Polyline outline, Region region, string name, double units)
        {
            var ext = outline.GeometricExtents;
            double width = ext.MaxPoint.X - ext.MinPoint.X;
            double height = ext.MaxPoint.Y - ext.MinPoint.Y;
            double font = Math.Min(.10 * units, Math.Min(height / 12, width / 16));
            var text = new MText();
            try
            {
                text.SetDatabaseDefaults(db);
                text.Attachment = AttachmentPoint.TopLeft;
                text.TextHeight = font;
                text.Width = width * .55;
                text.Contents = name.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}");
                double w = text.ActualWidth, h = text.ActualHeight, pad = font * .6;
                for (int row = 0; row < 20; ++row)
                {
                    double y = ext.MaxPoint.Y - pad - row * height / 20;
                    for (int col = 0; col < 20; ++col)
                    {
                        double x = ext.MinPoint.X + pad + col * width / 20;
                        if (x + w + pad > ext.MaxPoint.X || y - h - pad < ext.MinPoint.Y) continue;
                        using (var box = Rectangle(x - pad, y - h - pad, x + w + pad, y + pad, outline.Elevation))
                        using (var footprint = ToRegion(box))
                        using (var inside = (Region)footprint.Clone())
                        using (var area = (Region)region.Clone())
                        {
                            inside.BooleanOperation(BooleanOperationType.BoolIntersect, area);
                            if (inside.IsNull || inside.Area < footprint.Area * (1 - 1e-8)) continue;
                        }
                        text.Location = new Point3d(x, y, outline.Elevation);
                        return text;
                    }
                }
                throw new InvalidOperationException("Không đủ chỗ đặt tag trong ranh: " + name);
            }
            catch { text.Dispose(); throw; }
        }

        static Polyline Rectangle(double x1, double y1, double x2, double y2, double z)
        {
            var poly = new Polyline(4) { Elevation = z, Closed = true };
            poly.AddVertexAt(0, new Point2d(x1, y1), 0, 0, 0);
            poly.AddVertexAt(1, new Point2d(x2, y1), 0, 0, 0);
            poly.AddVertexAt(2, new Point2d(x2, y2), 0, 0, 0);
            poly.AddVertexAt(3, new Point2d(x1, y2), 0, 0, 0);
            return poly;
        }

        public static string[] ReadTag(Entity entity)
        {
            using (var rb = entity.GetXDataForApplication(TagApplication))
            {
                if (rb == null) return null;
                var values = rb.AsArray();
                if (values.Length != 6 || values.Skip(1).Any(v => v.TypeCode != (int)DxfCode.ExtendedDataAsciiString))
                    throw new InvalidOperationException("Tag vùng bị lỗi trên đối tượng " + entity.Handle);
                var fields = values.Skip(1).Select(v => (string)v.Value).ToArray();
                Guid parsed;
                if (!Guid.TryParseExact(fields[1], "N", out parsed) || !Guid.TryParseExact(fields[2], "N", out parsed) ||
                    (!string.IsNullOrEmpty(fields[3]) && !Guid.TryParseExact(fields[3], "N", out parsed)) ||
                    string.IsNullOrWhiteSpace(fields[4]))
                    throw new InvalidOperationException("Mã tag vùng không hợp lệ trên đối tượng " + entity.Handle);
                return fields;
            }
        }

        static void SetTag(Entity entity, string role, string floorId, string areaId, string roomId, string title)
        {
            var fields = new[] { role, floorId, areaId, roomId, title };
            using (var rb = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, TagApplication)))
            {
                foreach (var field in fields) rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, field));
                entity.XData = rb;
            }
        }

        static void Save(Database db, Floor054 floor, List<Candidate> approved, double units)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var regions = new List<Region>();
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in model)
                    {
                        var existing = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                        if (existing == null) continue;
                        var tag = ReadTag(existing);
                        if (tag == null || tag[0] != "BOUNDARY" || tag[1] != floor.id) continue;
                        names.Add(tag[4].Normalize());
                        regions.Add(ToRegion(existing));
                    }

                    var layer = GetLayer(db, tr, true);
                    if (layer.IsLocked || layer.IsFrozen)
                        throw new InvalidOperationException("Mở khóa và rã đông layer " + LayerName + " trước khi ghi ranh.");
                    if (!layer.IsWriteEnabled) layer.UpgradeOpen();
                    layer.IsPlottable = false;
                    layer.IsOff = false;
                    var apps = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
                    if (!apps.Has(TagApplication))
                    {
                        apps.UpgradeOpen();
                        var app = new RegAppTableRecord { Name = TagApplication };
                        apps.Add(app);
                        tr.AddNewlyCreatedDBObject(app, true);
                    }
                    model.UpgradeOpen();
                    foreach (var item in approved)
                    {
                        string name = item.Seed.Name.Normalize();
                        if (name.Length == 0 || name.Length > 60 || name.Any(char.IsControl) || !names.Add(name))
                            throw new InvalidOperationException("Tên khu vực trống, quá dài hoặc đã có trong tầng: " + name);
                        var region = ToRegion(item.Outline);
                        try
                        {
                            if (regions.Any(other => Overlaps(other, region)))
                                throw new InvalidOperationException("Ranh bị chồng với một vùng cùng tầng: " + name);
                            regions.Add(region);
                        }
                        catch { region.Dispose(); throw; }
                        var room = FindRoom(floor, name);
                        string roomId = room == null ? "" : room.id;
                        string areaId = Guid.NewGuid().ToString("N");
                        using (var outline = (Polyline)item.Outline.Clone())
                        using (var text = MakeTag(db, outline, region, name, units))
                        {
                            outline.LayerId = layer.ObjectId;
                            outline.ColorIndex = 256;
                            text.LayerId = layer.ObjectId;
                            model.AppendEntity(outline);
                            tr.AddNewlyCreatedDBObject(outline, true);
                            model.AppendEntity(text);
                            tr.AddNewlyCreatedDBObject(text, true);
                            SetTag(outline, "BOUNDARY", floor.id, areaId, roomId, name);
                            SetTag(text, "LABEL", floor.id, areaId, roomId, name);
                        }
                    }
                    tr.Commit();
                }
            }
            finally { foreach (var region in regions) region.Dispose(); }
        }

        static Room054 FindRoom(Floor054 floor, string name)
        {
            var exact = floor.rooms.FirstOrDefault(room =>
                string.Equals(room.name.Trim().Normalize(), name, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;
            int separator = name.IndexOfAny(new[] { '-', '–', '—', ':' });
            if (separator < 1) return null;
            string code = name.Substring(0, separator).Trim();
            return floor.rooms.FirstOrDefault(room =>
                string.Equals(room.name.Trim().Normalize(), code, StringComparison.OrdinalIgnoreCase));
        }

        static LayerTableRecord GetLayer(Database db, Transaction tr, bool create)
        {
            var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (layers.Has(LayerName)) return (LayerTableRecord)tr.GetObject(layers[LayerName], OpenMode.ForRead);
            if (!create) return null;
            layers.UpgradeOpen();
            var layer = new LayerTableRecord { Name = LayerName, IsPlottable = false };
            layer.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 4);
            layers.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
            return layer;
        }

        public static void Toggle()
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var layer = GetLayer(doc.Database, tr, false);
                    if (layer == null) { doc.Editor.WriteMessage("\nChưa có layer ranh vùng."); return; }
                    if (layer.ObjectId == doc.Database.Clayer)
                        throw new InvalidOperationException("Chọn layer khác làm layer hiện hành trước khi bật/tắt ranh.");
                    layer.UpgradeOpen();
                    layer.IsOff = !layer.IsOff;
                    layer.IsPlottable = false;
                    tr.Commit();
                }
                doc.Editor.Regen();
            }
            catch (System.Exception ex) { doc.Editor.WriteMessage("\nVÙNG BÓC: " + ex.Message); }
        }
    }
}
