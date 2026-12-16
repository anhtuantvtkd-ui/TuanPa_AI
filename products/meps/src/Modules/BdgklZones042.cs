using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Drawing = System.Drawing;
using Cad = Autodesk.AutoCAD.ApplicationServices.Application;

namespace Tvxd.Meps
{
    public static class BdgklZones042
    {
        public const string LayerName = "TVXD-BKL-RANH-VUNG";
        public const string TagApplication = "TVXD_BKL_ZONE_042";
        const string DraftApplication = "TVXD_DESIGN_ZONE_DRAFT";
        const string MissingName = "THIẾU TÊN PHÒNG";
        const string R5Layer = "RP_OUT";
        const string R5PreviewLayer = "RP_PREVIEW";

        [DllImport("accore.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl,
            EntryPoint = "?acedEvaluateLisp@@YAHPEB_WAEAPEAUresbuf@@@Z", ExactSpelling = true)]
        static extern int EvaluateLisp(string expression, out IntPtr result);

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
            public bool NameEdited;
            public void Dispose() { if (Outline != null) Outline.Dispose(); }
        }

        public static void Attach(TabControl tabs)
        {
            if (tabs == null || tabs.TabPages.ContainsKey(TagApplication)) return;
            var page = new TabPage("VÙNG THIẾT KẾ") { Name = TagApplication, Padding = new Padding(12) };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            AddButton(bar, "QUÉT TẦNG", () => PromptFromForm(tabs, () => RunZoneScan(true)));
            AddButton(bar, "ĐẶT TÊN VÙNG", () => PromptFromForm(tabs, PromptRename));
            page.Controls.Add(bar);
            tabs.TabPages.Add(page);
        }

        static void AddButton(FlowLayoutPanel parent, string caption, Action action)
        {
            var primary = string.Equals(caption, "QUÉT TẦNG", StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Text = caption,
                AutoSize = true,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? System.Drawing.Color.FromArgb(13, 148, 136) : System.Drawing.Color.FromArgb(226, 236, 244),
                ForeColor = primary ? System.Drawing.Color.White : System.Drawing.Color.FromArgb(15, 23, 42),
                Font = new System.Drawing.Font("Segoe UI", 8.5f, System.Drawing.FontStyle.Bold),
                Padding = new Padding(10, 0, 10, 0),
                Margin = new Padding(0, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = primary ? System.Drawing.Color.FromArgb(15, 118, 110) : System.Drawing.Color.FromArgb(100, 116, 139);
            button.Click += delegate { action(); };
            parent.Controls.Add(button);
        }

        static void PromptFromForm(TabControl tabs, Action action)
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            var form = tabs.FindForm();
            if (doc == null || form == null) return;
            try
            {
                using (var interaction = doc.Editor.StartUserInteraction(form.Handle)) action();
            }
            catch (System.Exception ex) { MessageBox.Show(form, ex.Message, "VÙNG THIẾT KẾ"); }
        }

        public static void Run() { RunZoneScan(true); }

        static void PromptRename()
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;
            var db = doc.Database;
            var prompt = new PromptEntityOptions("\nChọn đường bao phòng đã lưu: ");
            prompt.SetRejectMessage("\nChọn đường bao polyline của phòng.");
            prompt.AddAllowedClass(typeof(Polyline), true);
            var picked = ed.GetEntity(prompt);
            if (picked.Status != PromptStatus.OK) return;

            string[] tag;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var outline = (Polyline)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                tag = ReadTag(outline) ?? ReadZoneTag(outline, DraftApplication);
            }
            if (tag == null || tag[0] != "BOUNDARY")
                throw new InvalidOperationException("Đường này chưa được lưu trong Vùng thiết kế.");
            var floor = ReadFloors(db).floors.FirstOrDefault(item => item.id == tag[1]);
            if (floor == null) throw new InvalidOperationException("Không tìm thấy tầng của vùng đã chọn.");
            var input = ed.GetString(new PromptStringOptions("\nNhập tên phòng: ") { AllowSpaces = true });
            if (input.Status != PromptStatus.OK) return;
            using (doc.LockDocument()) RenameSavedZone(db, picked.ObjectId, floor, input.StringResult);
            ed.Regen();
            ed.WriteMessage("\nĐã lưu tên phòng: " + input.StringResult.Trim());
        }

        static void RenameSavedZone(Database db, ObjectId id, Floor054 floor, string input)
        {
            string name = input.Trim().Normalize().ToUpperInvariant();
            if (!IsValidRoomName(name)) throw new InvalidOperationException("Nhập tên phòng từ 1 đến 60 ký tự.");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                RenameZoneInTransaction(db, tr, (Polyline)tr.GetObject(id, OpenMode.ForRead), floor, name);
                tr.Commit();
            }
        }

        static void RenameZoneInTransaction(Database db, Transaction tr, Polyline outline, Floor054 floor, string name, bool refreshLabel = false)
        {
            var tag = ReadTag(outline);
            bool draft = tag == null;
            string app = draft ? DraftApplication : TagApplication;
            if (draft) tag = ReadZoneTag(outline, DraftApplication);
            if (tag == null || tag[0] != "BOUNDARY" || tag[1] != floor.id || !outline.Closed)
                throw new InvalidOperationException("Không tìm thấy ranh phòng hợp lệ trong tầng.");
            if (!draft && tag[4] == name && !refreshLabel) return;

            var owner = (BlockTableRecord)tr.GetObject(outline.OwnerId, OpenMode.ForRead);
            var labels = new List<MText>();
            foreach (ObjectId labelId in owner)
            {
                var text = tr.GetObject(labelId, OpenMode.ForRead) as MText;
                if (text == null || text.LayerId != outline.LayerId) continue;
                var label = ReadZoneTag(text, app);
                if (label != null && label[0] == "LABEL" && tag.Skip(1).SequenceEqual(label.Skip(1))) labels.Add(text);
            }
            if (labels.Count != 1) throw new InvalidOperationException("Không tìm thấy đúng một nhãn đi kèm ranh phòng.");

            var room = FindRoom(floor, name);
            string roomId = room == null ? "" : room.id;
            using (var region = ToRegion(outline))
            using (var text = MakeTag(db, outline, region, name, UnitsPerMetre(db.Insunits)))
            {
                text.LayerId = outline.LayerId;
                if (!owner.IsWriteEnabled) owner.UpgradeOpen();
                owner.AppendEntity(text);
                tr.AddNewlyCreatedDBObject(text, true);
                if (!outline.IsWriteEnabled) outline.UpgradeOpen();
                if (draft)
                {
                    using (var clear = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, DraftApplication)))
                        outline.XData = clear;
                    outline.ColorIndex = 256;
                }
                SetTag(outline, "BOUNDARY", floor.id, tag[2], roomId, name);
                SetTag(text, "LABEL", floor.id, tag[2], roomId, name);
                labels[0].UpgradeOpen();
                labels[0].Erase();
            }
        }

        static bool IsValidRoomName(string name)
        {
            return name.Length > 0 && name.Length <= 60 && !name.Any(char.IsControl);
        }

        static void RunZoneScan(bool design)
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
                if (design && units == 1000 && TryRunR5(doc)) return;
                var floors = ReadFloors(db);
                var floor = design && floors.floors.Count == 1 ? floors.floors[0] : PickFloor(floors);
                if (floor == null) return;
                if (design)
                {
                    XrefBoundaries(db, ed, floor, units, false, true);
                    return;
                }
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
            catch (System.Exception ex) { ed.WriteMessage("\nVÙNG THIẾT KẾ: " + ex.Message); }
        }

        static bool TryRunR5(Autodesk.AutoCAD.ApplicationServices.Document doc)
        {
            string payload;
            using (var tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                var nod = (DBDictionary)tr.GetObject(doc.Database.NamedObjectsDictionaryId, OpenMode.ForRead);
                if (!nod.Contains("TVXD_ROOM_CONFIG")) return false;
                var profile = tr.GetObject(nod.GetAt("TVXD_ROOM_CONFIG"), OpenMode.ForRead) as DBDictionary;
                if (profile == null || !profile.Contains("R5")) return false;
                payload = FloorsCad054.Read(doc.Database, tr);
            }
            if (payload == null)
            {
                RunR5("(r5:meps-run \"-\")");
                return true;
            }
            var floors = Floors054.Decode(payload);
            var floor = floors.floors.Count == 1 ? floors.floors[0] : PickFloor(floors);
            if (floor != null) RunR5("(r5:meps-run \"" + floor.id + "\")");
            return true;
        }

        internal static void RunR5Setup()
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                if (!doc.Database.TileMode || doc.Database.Insunits != UnitsValue.Millimeters)
                    throw new InvalidOperationException("R5 cần bản vẽ Model với đơn vị milimét.");
                RunR5("(c:RPLAP)");
            }
            catch (System.Exception ex) { doc.Editor.WriteMessage("\nR5: " + ex.Message); }
        }

        static void RunR5(string action)
        {
            var location = Path.GetDirectoryName(typeof(BdgklZones042).Assembly.Location);
            string file = Path.Combine(location, "RANH_PHONG_R5.lsp");
            if (!File.Exists(file)) throw new FileNotFoundException("Thiếu tệp RANH_PHONG_R5.lsp trong bộ cài V38.", file);
            // Evaluate in the current command context so INPUT BKL remains open while AutoCAD prompts on the drawing.
            IntPtr result;
            string expression = "(progn (load \"" + file.Replace('\\', '/') + "\") " + action + ")";
            EvaluateLisp(expression, out result);
            if (result != IntPtr.Zero)
            {
                using (var buffer = (ResultBuffer)DisposableWrapper.Create(typeof(ResultBuffer), result, true)) { }
            }
        }

        internal static ResultBuffer AcceptR5(ResultBuffer arguments)
        {
            var doc = Cad.DocumentManager.MdiActiveDocument;
            if (doc == null) return R5Result(-1);
            var candidates = new List<Candidate>();
            try
            {
                var values = arguments == null ? new TypedValue[0] : arguments.AsArray();
                if (values.Length < 1 || (values.Length - 1) % 3 != 0)
                    throw new InvalidOperationException("Dữ liệu ranh R5 không hợp lệ.");
                if (values.Length == 1) return R5Result(0);
                var db = doc.Database;
                string floorId = (string)values[0].Value;
                string floorName;
                var outlines = new Dictionary<Candidate, ObjectId>();
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    string raw = FloorsCad054.Read(db, tr);
                    var floors = raw == null ? Floors054.New() : Floors054.Decode(raw);
                    var floor = SelectR5Floor(floors, raw, floorId);
                    floorName = floor.name;
                    for (int i = 1; i < values.Length; i += 3)
                    {
                        var source = tr.GetObject((ObjectId)values[i + 1].Value, OpenMode.ForRead) as Entity;
                        string name = R5RoomName(tr, source, (string)values[i + 2].Value);
                        var candidate = new Candidate { Seed = new Seed { Name = name } };
                        if (values[i].Value is ObjectId)
                        {
                            var id = (ObjectId)values[i].Value;
                            var outline = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                            if (outline == null || outline.Layer != R5PreviewLayer || !outline.Closed)
                                throw new InvalidOperationException("Ranh xem trước R5 không hợp lệ: " + name);
                            candidate.Outline = (Polyline)outline.Clone();
                            outlines.Add(candidate, id);
                        }
                        candidates.Add(candidate);
                    }
                }
                var approved = ReviewDesign(candidates, floorName);
                if (approved.Count == 0) return R5Result(0);
                if (doc != Cad.DocumentManager.MdiActiveDocument)
                    throw new InvalidOperationException("Bản vẽ đã thay đổi. Chưa lưu ranh.");
                BindR5Rooms(db, floorId, approved.Select(room => Tuple.Create(outlines[room], room.Seed.Name)));
                doc.Editor.WriteMessage("\nVÙNG THIẾT KẾ: đã lưu {0} ranh từ R5.", approved.Count);
                return R5Result(1);
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\nVÙNG THIẾT KẾ: " + ex.Message);
                return R5Result(-1);
            }
            finally { foreach (var candidate in candidates) candidate.Dispose(); }
        }

        static ResultBuffer R5Result(short code)
        {
            return new ResultBuffer(new TypedValue((int)LispDataType.Int16, code));
        }

        static Floor054 SelectR5Floor(Floors054 floors, string raw, string floorId)
        {
            var floor = floorId == "-" && raw == null ? floors.floors[0] : floors.floors.FirstOrDefault(item => item.id == floorId);
            if (floor == null) throw new InvalidOperationException("Tầng đã thay đổi trong lúc dựng ranh.");
            return floor;
        }

        static void BindR5Rooms(Database db, string floorId, IEnumerable<Tuple<ObjectId, string>> rooms)
        {
            var regions = new List<Region>();
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    string raw = FloorsCad054.Read(db, tr);
                    var floors = raw == null ? Floors054.New() : Floors054.Decode(raw);
                    var floor = SelectR5Floor(floors, raw, floorId);
                    ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
                    var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForRead);
                    foreach (ObjectId id in model)
                    {
                        var outline = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                        if (outline == null) continue;
                        var tag = ReadTag(outline) ?? ReadZoneTag(outline, DraftApplication);
                        if (tag != null && tag[0] == "BOUNDARY" && tag[1] == floor.id) regions.Add(ToRegion(outline));
                    }
                    RegisterZoneApplication(db, tr, TagApplication);
                    var layers = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    var layer = (LayerTableRecord)tr.GetObject(layers[R5Layer], OpenMode.ForRead);
                    if (layer.IsPlottable) { layer.UpgradeOpen(); layer.IsPlottable = false; }
                    model.UpgradeOpen();
                    foreach (var approved in rooms)
                    {
                        var outline = tr.GetObject(approved.Item1, OpenMode.ForRead) as Polyline;
                        string name = approved.Item2;
                        if (outline == null || outline.OwnerId != modelId || outline.Layer != R5PreviewLayer || !outline.Closed || ReadTag(outline) != null)
                            throw new InvalidOperationException("Ranh R5 không hợp lệ hoặc đã được ghi: " + name);
                        var region = ToRegion(outline);
                        var overlaps = regions.ToArray();
                        regions.Add(region);
                        if (overlaps.Any(other => Overlaps(other, region)))
                            throw new InvalidOperationException("Ranh R5 chồng với vùng đã có: " + name);
                        string areaId = Guid.NewGuid().ToString("N");
                        var room = FindRoom(floor, name);
                        string roomId = room == null ? "" : room.id;
                        using (var text = MakeTag(db, outline, region, name, 1000))
                        {
                            text.LayerId = layer.ObjectId;
                            model.AppendEntity(text);
                            tr.AddNewlyCreatedDBObject(text, true);
                            outline.UpgradeOpen();
                            outline.LayerId = layer.ObjectId;
                            SetTag(outline, "BOUNDARY", floor.id, areaId, roomId, name);
                            SetTag(text, "LABEL", floor.id, areaId, roomId, name);
                        }
                    }
                    if (raw == null) FloorsCad054.Save(db, floors, null);
                    tr.Commit();
                }
            }
            finally { foreach (var region in regions) region.Dispose(); }
        }

        static string R5RoomName(Transaction tr, Entity source, string raw)
        {
            var plain = source as DBText;
            var rich = source as MText;
            if (plain == null && rich == null) throw new InvalidOperationException("Thiếu chữ tên phòng gốc của ranh R5.");
            var style = (TextStyleTableRecord)tr.GetObject(plain == null ? rich.TextStyleId : plain.TextStyleId, OpenMode.ForRead);
            string name = BdgklXrefRegions042.NormalizeRoomText(raw, style.FileName);
            if (!IsValidRoomName(name)) throw new InvalidOperationException("Tên phòng R5 cần có từ 1 đến 60 ký tự: " + name);
            return name;
        }

        static void XrefBoundaries(Database db, Editor ed, Floor054 floor, double units, bool closeGaps, bool design = false)
        {
            var source = new PromptEntityOptions("\nChọn một block/Xref kiến trúc; Enter nếu đang mở DWG kiến trúc sạch: ");
            source.AllowNone = true;
            source.SetRejectMessage("\nChọn block chứa mặt bằng kiến trúc.");
            source.AddAllowedClass(typeof(BlockReference), false);
            var picked = ed.GetEntity(source);
            if (picked.Status != PromptStatus.OK && picked.Status != PromptStatus.None) return;
            bool wholeSource = design && picked.Status == PromptStatus.OK;
            var a = ed.GetPoint(new PromptPointOptions(wholeSource
                ? "\nEnter để quét toàn bộ mặt bằng đã chọn hoặc bấm góc đầu vùng quét: "
                : "\nChọn góc đầu tiên bao trọn mặt bằng tầng: ") { AllowNone = wholeSource });
            Extents3d range;
            if (wholeSource && a.Status == PromptStatus.None)
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var block = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                    var ext = block.GeometricExtents;
                    double margin = .10 * units;
                    range = new Extents3d(new Point3d(ext.MinPoint.X - margin, ext.MinPoint.Y - margin, 0),
                        new Point3d(ext.MaxPoint.X + margin, ext.MaxPoint.Y + margin, 0));
                }
            }
            else
            {
                if (a.Status != PromptStatus.OK) return;
                var b = ed.GetCorner("\nChọn góc đối diện: ", a.Value);
                if (b.Status != PromptStatus.OK) return;
                range = new Extents3d(new Point3d(Math.Min(a.Value.X, b.Value.X), Math.Min(a.Value.Y, b.Value.Y), 0),
                    new Point3d(Math.Max(a.Value.X, b.Value.X), Math.Max(a.Value.Y, b.Value.Y), 0));
            }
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
            ObjectId instance = picked.Status == PromptStatus.None ? ObjectId.Null : picked.ObjectId;
            var proposals = design ? BdgklXrefRegions042.FindDesignRooms(db, instance, range, units) :
                BdgklXrefRegions042.FindWithGuides(db, instance, range, units, guides);
            try
            {
                var items = proposals.Where(p => !design || (!string.IsNullOrWhiteSpace(p.Name) && !IsCirculation(p.Name))).Select(p => new Candidate {
                    Seed = new Seed { Name = p.Name, Point = p.Seed }, Outline = p.Outline, Problem = p.Note
                }).ToList();
                ApproveAndSave(db, ed, floor, units, range, items, design);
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

        static bool IsCirculation(string name)
        {
            return new[] { "Hành lang", "Cầu thang", "Thang bộ", "Sảnh" }.Any(prefix =>
                string.Equals(name, prefix, StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase));
        }

        static void ApproveAndSave(Database db, Editor ed, Floor054 floor, double units, Extents3d bounds, List<Candidate> items, bool design = false)
        {
            if (items.Count == 0)
            {
                ed.WriteMessage("\nKhông tìm thấy phòng trong phạm vi quét.");
                return;
            }
            var approved = Review(items, floor.name, bounds, design);
            if (approved.Count == 0) return;
            if (design)
            {
                int saved = SaveRegions(db, floor, approved, units, true);
                ed.Regen();
                ed.WriteMessage("\n{0}: đã ghi mới hoặc bổ sung tên cho {1} ranh. Ctrl+S để lưu DWG.", floor.name, saved);
                return;
            }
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

        static List<Candidate> Review(List<Candidate> candidates, string floorName, Extents3d bounds, bool design = false)
        {
            if (design) return ReviewDesign(candidates, floorName);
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

        static List<Candidate> ReviewDesign(List<Candidate> candidates, string floorName)
        {
            var named = candidates.Where(item => !string.IsNullOrWhiteSpace(item.Seed.Name)).ToList();
            var closed = named.Where(item => item.Outline != null).ToList();
            using (var font = new Drawing.Font("Arial", 10))
            using (var dialog = new Form { Text = "VÙNG THIẾT KẾ · " + floorName.ToUpperInvariant(), Width = 400, Height = 410,
                Font = font, KeyPreview = true, TopMost = true, StartPosition = FormStartPosition.CenterParent })
            using (var names = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill })
            {
                names.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "TÊN PHÒNG", MaxInputLength = 60, SortMode = DataGridViewColumnSortMode.NotSortable });
                names.EditingControlShowing += delegate(object sender, DataGridViewEditingControlShowingEventArgs e)
                {
                    var editor = e.Control as TextBox;
                    if (editor != null) editor.CharacterCasing = CharacterCasing.Upper;
                };
                foreach (var room in named)
                {
                    var row = names.Rows[names.Rows.Add(room.Seed.Name.ToUpperInvariant())];
                    row.Tag = room;
                    if (room.Outline != null) continue;
                    row.ReadOnly = true;
                    row.DefaultCellStyle.ForeColor = Drawing.Color.Firebrick;
                    row.Cells[0].ToolTipText = "CHƯA CÓ ĐƯỜNG BAO";
                }
                var save = new Button { Dock = DockStyle.Bottom, Text = "LƯU RANH", DialogResult = DialogResult.OK, Enabled = closed.Count > 0 };
                save.Click += delegate
                {
                    if (!names.EndEdit() || names.Rows.Cast<DataGridViewRow>().Any(row =>
                        !IsValidRoomName(Convert.ToString(row.Cells[0].Value).Trim())))
                    {
                        dialog.DialogResult = DialogResult.None;
                        MessageBox.Show(dialog, "Tên phòng đang sửa cần có từ 1 đến 60 ký tự.", "VÙNG THIẾT KẾ");
                    }
                };
                dialog.Controls.Add(names);
                if (named.Any(item => item.Outline == null))
                    dialog.Controls.Add(new Label { Dock = DockStyle.Top, Height = 24, Text = "TÊN MÀU ĐỎ: CHƯA CÓ ĐƯỜNG BAO" });
                else if (named.Count == 0)
                    dialog.Controls.Add(new Label { Dock = DockStyle.Top, Height = 24, Text = "CHƯA TÌM THẤY TÊN PHÒNG" });
                dialog.Controls.Add(save);
                dialog.AcceptButton = save;
                dialog.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode != Keys.Escape) return;
                    e.SuppressKeyPress = true;
                    dialog.DialogResult = DialogResult.Cancel;
                };
                if (Cad.ShowModalDialog(dialog) != DialogResult.OK || !names.EndEdit()) return new List<Candidate>();
                foreach (DataGridViewRow row in names.Rows)
                {
                    var room = (Candidate)row.Tag;
                    if (room.Outline == null) continue;
                    string name = Convert.ToString(row.Cells[0].Value).Trim().Normalize().ToUpperInvariant();
                    room.NameEdited = !string.Equals(name, room.Seed.Name.Normalize(), StringComparison.Ordinal);
                    room.Seed.Name = name;
                }
                return closed;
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
                text.TextStyleId = TextWrite110.EnsureTextStyle(db, db.TransactionManager.TopTransaction, TextWrite110.StyleName);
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
            return ReadZoneTag(entity, TagApplication);
        }

        static string[] ReadZoneTag(Entity entity, string application)
        {
            using (var rb = entity.GetXDataForApplication(application))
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

        static void SetTag(Entity entity, string role, string floorId, string areaId, string roomId, string title,
            string application = TagApplication)
        {
            var fields = new[] { role, floorId, areaId, roomId, title };
            using (var rb = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, application)))
            {
                foreach (var field in fields) rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, field));
                entity.XData = rb;
            }
        }

        static void RegisterZoneApplication(Database db, Transaction tr, string application)
        {
            var apps = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (apps.Has(application)) return;
            if (!apps.IsWriteEnabled) apps.UpgradeOpen();
            var app = new RegAppTableRecord { Name = application };
            apps.Add(app);
            tr.AddNewlyCreatedDBObject(app, true);
        }

        static void Save(Database db, Floor054 floor, List<Candidate> approved, double units)
        {
            SaveRegions(db, floor, approved, units, false);
        }

        static double SharedArea(Region first, Region second)
        {
            using (var overlap = (Region)first.Clone())
            using (var other = (Region)second.Clone())
            {
                overlap.BooleanOperation(BooleanOperationType.BoolIntersect, other);
                return overlap.IsNull ? 0 : overlap.Area;
            }
        }

        static void UpdateOutline(Polyline target, Polyline source)
        {
            if (!target.IsWriteEnabled) target.UpgradeOpen();
            for (int i = target.NumberOfVertices - 1; i >= source.NumberOfVertices; i--) target.RemoveVertexAt(i);
            for (int i = 0; i < source.NumberOfVertices; i++)
            {
                if (i == target.NumberOfVertices)
                {
                    target.AddVertexAt(i, source.GetPoint2dAt(i), source.GetBulgeAt(i), 0, 0);
                    continue;
                }
                target.SetPointAt(i, source.GetPoint2dAt(i));
                target.SetBulgeAt(i, source.GetBulgeAt(i));
            }
        }

        static int SaveRegions(Database db, Floor054 floor, List<Candidate> approved, double units, bool design)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var regions = new List<Region>();
            var savedBoundaries = new Dictionary<Region, Tuple<Polyline, string>>();
            var draftLabels = new Dictionary<string, MText>(StringComparer.Ordinal);
            int saved = 0;
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in model)
                    {
                        var entity = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (!(entity is Polyline) && !(design && entity is MText)) continue;
                        var tag = ReadTag(entity);
                        bool draft = tag == null;
                        if (draft) tag = ReadZoneTag(entity, DraftApplication);
                        if (tag == null || tag[1] != floor.id) continue;
                        var label = entity as MText;
                        if (draft && tag[0] == "LABEL" && label != null) draftLabels.Add(tag[2], label);
                        var existing = entity as Polyline;
                        if (existing == null || tag[0] != "BOUNDARY") continue;
                        if (!draft) names.Add(tag[4].Normalize());
                        var savedRegion = ToRegion(existing);
                        regions.Add(savedRegion);
                        if (design) savedBoundaries.Add(savedRegion, Tuple.Create(existing, draft ? tag[2] : null));
                    }

                    var layer = GetLayer(db, tr, true);
                    if (layer.IsLocked || layer.IsFrozen)
                        throw new InvalidOperationException("Mở khóa và rã đông layer " + LayerName + " trước khi ghi ranh.");
                    if (!layer.IsWriteEnabled) layer.UpgradeOpen();
                    layer.IsPlottable = false;
                    layer.IsOff = false;
                    RegisterZoneApplication(db, tr, TagApplication);
                    if (design) RegisterZoneApplication(db, tr, DraftApplication);
                    model.UpgradeOpen();
                    foreach (var item in approved)
                    {
                        string name = item.Seed.Name.Normalize();
                        if (design) name = name.ToUpperInvariant();
                        bool draft = design && name.Length == 0;
                        if (name.Length > 60 || name.Any(char.IsControl) || (!design && (name.Length == 0 || !names.Add(name))))
                            throw new InvalidOperationException("Tên khu vực trống, quá dài hoặc đã có trong tầng: " + name);
                        string title = draft ? MissingName : name;
                        var region = ToRegion(item.Outline);
                        string areaId = Guid.NewGuid().ToString("N");
                        try
                        {
                            var overlaps = regions.Where(other => Overlaps(other, region)).ToArray();
                            if (overlaps.Length > 0)
                            {
                                Tuple<Polyline, string> existing;
                                if (!design || overlaps.Length != 1 || !savedBoundaries.TryGetValue(overlaps[0], out existing))
                                    throw new InvalidOperationException("Ranh bị chồng với một vùng cùng tầng: " + title);
                                var previous = overlaps[0];
                                double cover = SharedArea(previous, region) / Math.Max(previous.Area, region.Area);
                                if (cover < .97) throw new InvalidOperationException("Ranh bị chồng với một vùng cùng tầng: " + title);
                                if (draft || existing.Item2 == null)
                                {
                                    bool refresh = !draft && cover < .9999 && existing.Item1.Layer == LayerName;
                                    if (!draft && (refresh || item.NameEdited))
                                    {
                                        if (refresh) UpdateOutline(existing.Item1, item.Outline);
                                        string finalName = item.NameEdited ? name : ReadTag(existing.Item1)[4];
                                        RenameZoneInTransaction(db, tr, existing.Item1, floor, finalName, refresh);
                                        saved++;
                                    }
                                    if (refresh)
                                    {
                                        savedBoundaries.Remove(previous);
                                        regions.Remove(previous);
                                        previous.Dispose();
                                        regions.Add(region);
                                        savedBoundaries.Add(region, existing);
                                    }
                                    else region.Dispose();
                                    continue;
                                }
                                MText oldLabel;
                                if (!draftLabels.TryGetValue(existing.Item2, out oldLabel))
                                    throw new InvalidOperationException("Không tìm thấy nhãn cảnh báo đi kèm ranh. Kiểm tra ranh trong DWG.");
                                areaId = existing.Item2;
                                oldLabel.UpgradeOpen();
                                oldLabel.Erase();
                                existing.Item1.UpgradeOpen();
                                existing.Item1.Erase();
                                savedBoundaries.Remove(overlaps[0]);
                                regions.Remove(overlaps[0]);
                                overlaps[0].Dispose();
                            }
                            regions.Add(region);
                        }
                        catch { region.Dispose(); throw; }
                        var room = draft ? null : FindRoom(floor, name);
                        string roomId = room == null ? "" : room.id;
                        string application = draft ? DraftApplication : TagApplication;
                        using (var outline = (Polyline)item.Outline.Clone())
                        using (var text = MakeTag(db, outline, region, title, units))
                        {
                            outline.LayerId = layer.ObjectId;
                            outline.ColorIndex = draft ? 2 : 256;
                            text.LayerId = layer.ObjectId;
                            if (draft) text.ColorIndex = 2;
                            model.AppendEntity(outline);
                            tr.AddNewlyCreatedDBObject(outline, true);
                            model.AppendEntity(text);
                            tr.AddNewlyCreatedDBObject(text, true);
                            SetTag(outline, "BOUNDARY", floor.id, areaId, roomId, title, application);
                            SetTag(text, "LABEL", floor.id, areaId, roomId, title, application);
                            saved++;
                        }
                    }
                    tr.Commit();
                }
            }
            finally { foreach (var region in regions) region.Dispose(); }
            return saved;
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
