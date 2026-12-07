using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace Tvxd.Meps
{
    internal static class BdgklXrefRegions042
    {
        const int MaxCells = 6000000;

        internal sealed class Area : IDisposable
        {
            public string Name;
            public string Note;
            public Point3d Seed;
            public Polyline Outline;
            public void Dispose() { if (Outline != null) Outline.Dispose(); }
        }

        sealed class Label
        {
            public string Text;
            public int Cell;
        }

        sealed class Segment
        {
            public readonly Point3d Start, End;
            public Segment(Point3d start, Point3d end) { Start = start; End = end; }
        }

        sealed class DesignGeometry
        {
            public readonly List<Segment> Walls = new List<Segment>();
            public readonly List<Segment> Thresholds = new List<Segment>();
            readonly double millimetre;

            public DesignGeometry(double units) { millimetre = units / 1000; }

            public void CloseDoorways(Grid grid)
            {
                foreach (var opening in Thresholds)
                {
                    var along = opening.End - opening.Start;
                    if (along.Length < 500 * millimetre || along.Length > 3500 * millimetre) continue;
                    along = along.GetNormal();
                    var left = Jambs(opening.Start, along, false).ToArray();
                    var right = Jambs(opening.End, along, true).ToArray();
                    var match = (from a in left from b in right
                                 where ((a - opening.Start) - (b - opening.End)).Length <= 2 * millimetre
                                 select new Segment(a, b)).FirstOrDefault();
                    if (match == null) continue;
                    grid.Line(match.Start, match.End);
                    Walls.Add(match);
                }
            }

            IEnumerable<Point3d> Jambs(Point3d at, Vector3d along, bool facingEnd)
            {
                double tolerance = 2 * millimetre;
                foreach (var wall in Walls)
                {
                    Point3d far;
                    if (wall.Start.DistanceTo(at) <= tolerance) far = wall.End;
                    else if (wall.End.DistanceTo(at) <= tolerance) far = wall.Start;
                    else continue;
                    var offset = far - at;
                    if (offset.Length < 60 * millimetre || offset.Length > 500 * millimetre ||
                        Math.Abs(offset.DotProduct(along)) > tolerance) continue;
                    if (Walls.Any(face => ExtendsAway(face, far, along, facingEnd, tolerance))) yield return far;
                }
            }

            static bool ExtendsAway(Segment segment, Point3d at, Vector3d along, bool forward, double tolerance)
            {
                var a = segment.Start - at;
                var b = segment.End - at;
                double u = a.DotProduct(along), v = b.DotProduct(along);
                return (a - along * u).Length <= tolerance && (b - along * v).Length <= tolerance &&
                    Math.Min(u, v) <= tolerance && Math.Max(u, v) >= -tolerance &&
                    (forward ? Math.Max(u, v) > tolerance : Math.Min(u, v) < -tolerance);
            }

            public List<Point2d> Snap(List<Point2d> original, double gridStep)
            {
                double tolerance = gridStep * 1.65;
                var axes = new double[original.Count];
                var vertical = new bool[original.Count];
                for (int i = 0; i < original.Count; i++)
                {
                    var a = original[i];
                    var b = original[(i + 1) % original.Count];
                    vertical[i] = a.X == b.X;
                    axes[i] = vertical[i]
                        ? NearestAxis(a.X, (a.Y + b.Y) / 2, tolerance, true)
                        : NearestAxis(a.Y, (a.X + b.X) / 2, tolerance, false);
                }
                var snapped = new List<Point2d>();
                for (int i = 0; i < original.Count; i++)
                {
                    int previous = (i + original.Count - 1) % original.Count;
                    if (vertical[previous] == vertical[i]) return original;
                    var next = vertical[i] ? new Point2d(axes[i], axes[previous]) : new Point2d(axes[previous], axes[i]);
                    if (snapped.Count == 0 || snapped[snapped.Count - 1] != next) snapped.Add(next);
                }
                if (snapped.Count > 1 && snapped[0] == snapped[snapped.Count - 1]) snapped.RemoveAt(snapped.Count - 1);
                if (snapped.Count < 4 || snapped.Distinct().Count() != snapped.Count) return original;
                var corners = new List<Point2d>();
                for (int i = 0; i < snapped.Count; i++)
                {
                    var a = snapped[(i + snapped.Count - 1) % snapped.Count];
                    var b = snapped[i];
                    var c = snapped[(i + 1) % snapped.Count];
                    if (a.X != b.X && a.Y != b.Y) return original;
                    if ((a.X == b.X && b.X == c.X) || (a.Y == b.Y && b.Y == c.Y)) continue;
                    corners.Add(b);
                }
                return corners.Count >= 4 ? corners : original;
            }

            public bool IsDoorSwing(Entity entity)
            {
                if (entity is Arc) return true;
                var poly = entity as Polyline;
                if (poly == null || !poly.Closed || poly.NumberOfVertices != 4) return false;
                var edges = Enumerable.Range(0, 4).Select(index =>
                    poly.GetPoint2dAt(index).GetDistanceTo(poly.GetPoint2dAt((index + 1) % 4))).ToArray();
                double shortest = edges.Min();
                return shortest > 0 && shortest <= 150 * millimetre && edges.Max() >= 8 * shortest;
            }

            double NearestAxis(double axis, double along, double tolerance, bool vertical)
            {
                double best = tolerance;
                double snapped = axis;
                foreach (var wall in Walls)
                {
                    double p = vertical ? wall.Start.X : wall.Start.Y, q = vertical ? wall.End.X : wall.End.Y;
                    if (Math.Abs(p - q) > .01 * millimetre || Math.Abs(p - axis) >= best) continue;
                    double u = vertical ? wall.Start.Y : wall.Start.X, v = vertical ? wall.End.Y : wall.End.X;
                    if (Math.Abs(u - v) <= .01 * millimetre || along < Math.Min(u, v) - tolerance ||
                        along > Math.Max(u, v) + tolerance) continue;
                    best = Math.Abs(p - axis);
                    snapped = p;
                }
                return snapped;
            }
        }

        sealed class Grid
        {
            public readonly Point3d Origin;
            public readonly double Step;
            public readonly int Width, Height;
            public readonly byte[] Cells;
            public readonly List<Label> Names = new List<Label>();
            public readonly DesignGeometry Geometry;

            public Grid(Extents3d ext, double units, bool design)
            {
                Origin = ext.MinPoint;
                Step = units * .02;
                double width = Math.Ceiling((ext.MaxPoint.X - Origin.X) / Step) + 1;
                double height = Math.Ceiling((ext.MaxPoint.Y - Origin.Y) / Step) + 1;
                if (width < 3 || height < 3 || width * height > MaxCells)
                    throw new InvalidOperationException("Vùng quét quá nhỏ hoặc quá lớn. Hãy chọn đúng một mặt bằng tầng.");
                Width = (int)width;
                Height = (int)height;
                Cells = new byte[Width * Height];
                if (design) Geometry = new DesignGeometry(units);
            }

            public bool Near(Point3d a, Point3d b)
            {
                return Math.Max(a.X, b.X) >= Origin.X - Step && Math.Min(a.X, b.X) <= Origin.X + Width * Step &&
                    Math.Max(a.Y, b.Y) >= Origin.Y - Step && Math.Min(a.Y, b.Y) <= Origin.Y + Height * Step;
            }

            public Point2d Local(Point3d p)
            {
                return new Point2d((p.X - Origin.X) / Step, (p.Y - Origin.Y) / Step);
            }

            public Point3d World(int cell)
            {
                return new Point3d(Origin.X + (cell % Width + .5) * Step, Origin.Y + (cell / Width + .5) * Step, 0);
            }

            public void Line(Point3d a, Point3d b)
            {
                var p = Local(a);
                var q = Local(b);
                double dx = q.X - p.X, dy = q.Y - p.Y;
                double first = 0, last = 1;
                if (!Clip(-dx, p.X, ref first, ref last) || !Clip(dx, Width - 1 - p.X, ref first, ref last) ||
                    !Clip(-dy, p.Y, ref first, ref last) || !Clip(dy, Height - 1 - p.Y, ref first, ref last)) return;
                int n = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) * (last - first) * 2));
                for (int i = 0; i <= n; i++)
                {
                    double t = first + (last - first) * i / n;
                    int x = (int)Math.Round(p.X + t * dx), y = (int)Math.Round(p.Y + t * dy);
                    Mark(x, y);
                    if (Math.Abs(dx) >= Math.Abs(dy)) Mark(x, y - 1);
                    else Mark(x + 1, y);
                }
            }

            static bool Clip(double rate, double gap, ref double first, ref double last)
            {
                if (Math.Abs(rate) < 1e-12) return gap >= 0;
                double t = gap / rate;
                if (rate < 0) first = Math.Max(first, t);
                else last = Math.Min(last, t);
                return first <= last;
            }

            void Mark(int x, int y)
            {
                if (x >= 0 && y >= 0 && x < Width && y < Height) Cells[y * Width + x] = 1;
            }

            public void AddLabel(string text, Point3d point)
            {
                var local = Local(point);
                int x = (int)Math.Round(local.X), y = (int)Math.Round(local.Y);
                if (x < 0 || y < 0 || x >= Width || y >= Height) return;
                Names.Add(new Label { Text = text, Cell = y * Width + x });
            }
        }

        internal static List<Area> Find(Database db, ObjectId instance, Extents3d bounds, double units)
        {
            return FindWithGuides(db, instance, bounds, units, new Point3d[0]);
        }

        internal static List<Area> FindWithGuides(Database db, ObjectId instance, Extents3d bounds,
            double units, IReadOnlyList<Point3d> guides)
        {
            return FindAreas(db, instance, bounds, units, guides, false);
        }

        internal static List<Area> FindDesignRooms(Database db, ObjectId instance, Extents3d bounds, double units)
        {
            return FindAreas(db, instance, bounds, units, new Point3d[0], true);
        }

        static List<Area> FindAreas(Database db, ObjectId instance, Extents3d bounds,
            double units, IReadOnlyList<Point3d> guides, bool design)
        {
            if (guides.Count % 2 != 0) throw new ArgumentException("Mỗi đoạn khép ranh cần hai điểm.", "guides");
            var grid = new Grid(bounds, units, design);
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var placement = instance.IsNull ? null : tr.GetObject(instance, OpenMode.ForRead) as BlockReference;
                if (!instance.IsNull && placement == null)
                    throw new InvalidOperationException("Đối tượng nguồn phải là một block hoặc Xref kiến trúc.");
                ObjectId definition = placement == null ? SymbolUtilityServices.GetBlockModelSpaceId(db) : placement.BlockTableRecord;
                string inherited = placement == null ? null : placement.Layer;
                var layers = BdgklXrefLayers042.Read(db, tr);
                if (layers.UseDefaultNames)
                    layers = BdgklXrefLayers042.SuggestForSource(tr, definition, inherited) ?? layers;
                Walk(tr, definition, placement == null ? Matrix3d.Identity : placement.BlockTransform,
                    inherited, grid, layers, new HashSet<ObjectId>(), 0, design);
            }
            if (grid.Geometry != null) grid.Geometry.CloseDoorways(grid);
            if (!grid.Cells.Contains((byte)1))
                throw new InvalidOperationException("Không thấy các lớp kiến trúc trong phạm vi đã chọn.");
            for (int i = 0; i < guides.Count; i += 2)
                grid.Line(guides[i], guides[i + 1]);
            return Regions(grid, design);
        }

        static void Walk(Transaction tr, ObjectId definition, Matrix3d transform, string inherited,
            Grid grid, BdgklXrefLayers042 layers, HashSet<ObjectId> path, int depth, bool design)
        {
            if (depth > 8 || !path.Add(definition)) return;
            try
            {
                var block = (BlockTableRecord)tr.GetObject(definition, OpenMode.ForRead);
                if (block.IsUnloaded) return;
                foreach (ObjectId id in block)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    string layer = e.Layer == "0" && inherited != null ? inherited : e.Layer;
                    var child = e as BlockReference;
                    if (child != null)
                    {
                        Walk(tr, child.BlockTableRecord, transform * child.BlockTransform, layer, grid, layers, path, depth + 1, design);
                        continue;
                    }
                    try
                    {
                        bool door = design && DoorLayer.IsMatch(BdgklXrefLayers042.ShortName(layer));
                        var threshold = door ? e as Line : null;
                        if (threshold != null)
                        {
                            var a = threshold.StartPoint.TransformBy(transform);
                            var b = threshold.EndPoint.TransformBy(transform);
                            if (grid.Near(a, b)) grid.Geometry.Thresholds.Add(new Segment(a, b));
                        }
                        if (layers.IsLabel(layer))
                        {
                            var text = e as DBText;
                            var rich = e as MText;
                            if (text == null && rich == null) continue;
                            string name = string.Join(" ", (text == null ? rich.Text : text.TextString)
                                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
                            if (design)
                            {
                                var styleId = text == null ? rich.TextStyleId : text.TextStyleId;
                                var style = tr.GetObject(styleId, OpenMode.ForRead) as TextStyleTableRecord;
                                name = DesignLabel(name, style == null ? "" : style.FileName);
                            }
                            if (name.Length < 1 || name.Length > 60) continue;
                            var ext = e.GeometricExtents;
                            grid.AddLabel(name, (ext.MinPoint + (ext.MaxPoint - ext.MinPoint) / 2).TransformBy(transform));
                        }
                        else if (layers.IsBoundary(layer))
                        {
                            if (door && grid.Geometry.IsDoorSwing(e)) continue;
                            var curve = e as Curve;
                            if (curve is Line)
                            {
                                var a = curve.StartPoint.TransformBy(transform);
                                var b = curve.EndPoint.TransformBy(transform);
                                grid.Line(a, b);
                                if (design && !door && grid.Near(a, b)) grid.Geometry.Walls.Add(new Segment(a, b));
                            }
                            else if (curve is Polyline || curve is Arc)
                            {
                                var poly = curve as Polyline;
                                var a = curve.StartPoint.TransformBy(transform);
                                int segments = poly == null ? 1 : (int)Math.Round(curve.EndParam - curve.StartParam);
                                for (int s = 0; s < segments; s++)
                                {
                                    int divisions = poly == null ? 32 : Math.Abs(poly.GetBulgeAt(s)) > 1e-10 ? 16 : 1;
                                    for (int i = 1; i <= divisions; i++)
                                    {
                                        double fraction = (s + (double)i / divisions) / segments;
                                        Point3d b = (s == segments - 1 && i == divisions ? curve.EndPoint
                                            : curve.GetPointAtParameter(curve.StartParam + (curve.EndParam - curve.StartParam) * fraction))
                                            .TransformBy(transform);
                                        grid.Line(a, b);
                                        if (design && !door && divisions == 1 && grid.Near(a, b))
                                            grid.Geometry.Walls.Add(new Segment(a, b));
                                        a = b;
                                    }
                                }
                            }
                        }
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception ex)
                    {
                        if (ex.ErrorStatus != Autodesk.AutoCAD.Runtime.ErrorStatus.DegenerateGeometry &&
                            ex.ErrorStatus != Autodesk.AutoCAD.Runtime.ErrorStatus.InvalidExtents &&
                            ex.ErrorStatus != Autodesk.AutoCAD.Runtime.ErrorStatus.InvalidInput) throw;
                    }
                }
            }
            finally { path.Remove(definition); }
        }

        const string Tcvn3 = "µ¸¶·¹¨»¾¼½Æ©ÇÊÈÉË®ÌÐÎÏÑªÒÕÓÔÖ×ÝØÜÞßãáâä«åèæçé¬êíëìîïóñòô­õøö÷ùúýûüþ";
        const string Vietnamese = "àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ";
        static readonly System.Text.RegularExpressions.Regex DoorLayer = new System.Text.RegularExpressions.Regex(
            @"(?:^|[^a-z0-9])(?:cua|cửa|door)(?=$|[^a-z0-9])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex RoomLabel = new System.Text.RegularExpressions.Regex(
            @"^(?:phong|p\s*\.|pn(?=\s*\d)|wc(?:\s*[-.]?\s*\d+[a-z]?)?|ve sinh|kho|bep|tam|van phong|ky thuat|ktv|thu vien|hoi truong|lop hoc|y te|khu thay do|gym|studio|hanh lang|cau thang|thang bo|sanh)(?:\b|(?<=\.))",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        static string DesignLabel(string name, string font)
        {
            name = NormalizeRoomText(name, font);
            string normalized = name.Normalize(System.Text.NormalizationForm.FormD);
            string key = new string(normalized.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) !=
                System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).Replace('đ', 'd').Replace('Đ', 'D');
            return RoomLabel.IsMatch(key) ? name : "";
        }

        internal static string NormalizeRoomText(string name, string font)
        {
            bool legacyFont = (font ?? "").IndexOf(".vn", StringComparison.OrdinalIgnoreCase) >= 0;
            // Accents such as Ò and Ô can be real Unicode Vietnamese, even in drawings with older text styles.
            bool legacyText = name.IndexOfAny("µ¸¶·¹¨»¾¼½Æ©ÇË®ÐÎÏÑªÖ×ØÜÞßä«åæç¬ëîïñö÷üþ".ToCharArray()) >= 0;
            bool unicodeVietnamese = name.Any(c => c == 'Ă' || c == 'ă' || c == 'Đ' || c == 'đ' ||
                c == 'Ơ' || c == 'ơ' || c == 'Ư' || c == 'ư' || (c >= '\u1EA0' && c <= '\u1EF9'));
            if (legacyText || (legacyFont && !unicodeVietnamese))
            {
                name = new string(name.Select(c => {
                    int index = Tcvn3.IndexOf(c);
                    return index < 0 ? c : Vietnamese[index];
                }).ToArray());
            }
            return name.Trim().Normalize().ToUpperInvariant();
        }

        static List<Area> Regions(Grid grid, bool design)
        {
            var result = new List<Area>();
            var pixels = new List<int>();
            var byCell = grid.Names.GroupBy(n => n.Cell).ToDictionary(g => g.Key, g => g.ToArray());
            var returnedLabels = new HashSet<Label>();
            var inside = new HashSet<int>();
            for (int index = 0; index < grid.Cells.Length; index++)
            {
                if (grid.Cells[index] != 0) continue;
                pixels.Clear();
                Visit(grid, pixels, index);
                bool touchesEdge = false;
                int left = grid.Width, right = 0, down = grid.Height, up = 0;
                double meanX = 0, meanY = 0;
                var labels = new List<Label>();
                for (int i = 0; i < pixels.Count; i++)
                {
                    int cell = pixels[i];
                    int x = cell % grid.Width, y = cell / grid.Width;
                    touchesEdge |= x == 0 || x == grid.Width - 1 || y == 0 || y == grid.Height - 1;
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    down = Math.Min(down, y); up = Math.Max(up, y);
                    meanX += x; meanY += y;
                    Label[] found;
                    if (byCell.TryGetValue(cell, out found)) labels.AddRange(found);
                    if (x > 0) Visit(grid, pixels, cell - 1);
                    if (x < grid.Width - 1) Visit(grid, pixels, cell + 1);
                    if (y > 0) Visit(grid, pixels, cell - grid.Width);
                    if (y < grid.Height - 1) Visit(grid, pixels, cell + grid.Width);
                }
                if (touchesEdge || pixels.Count < 1000 || Math.Min(right - left, up - down) < 10) continue;
                if (result.Count >= 250) throw new InvalidOperationException("Quá nhiều vùng trong phạm vi quét.");
                foreach (var n in labels) returnedLabels.Add(n);
                meanX /= pixels.Count;
                meanY /= pixels.Count;
                int seed = labels.Count == 0 ? pixels.OrderBy(c => Math.Pow(c % grid.Width - meanX, 2) +
                    Math.Pow(c / grid.Width - meanY, 2)).First() : labels[0].Cell;
                inside.Clear();
                foreach (int cell in pixels) inside.Add(cell);
                string[] names = labels.Select(n => n.Text).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var area = new Area {
                    Seed = grid.World(seed),
                    Name = names.Length == 1 ? names[0] : "",
                    Outline = Outline(grid, inside),
                    Note = names.Length > 1 ? "Nhiều nhãn trong cùng vùng; cần xác định phạm vi và tên." :
                        "Ranh đề xuất từ Xref (lưới 20 mm); kiểm tra cửa, tường và tên trước khi lưu."
                };
                if (area.Outline == null) area.Note = "Biên phức tạp hoặc có vùng lồng nhau; chọn một polyline kín đã duyệt.";
                result.Add(area);
                if (design && names.Length > 1)
                {
                    foreach (var label in labels.GroupBy(item => item.Text, StringComparer.OrdinalIgnoreCase).Select(group => group.First()))
                        result.Add(new Area { Name = label.Text, Seed = grid.World(label.Cell), Note = "Nhiều nhãn cùng một ranh." });
                }
            }
            foreach (var label in grid.Names.Where(l => !returnedLabels.Contains(l)))
                result.Add(new Area { Name = label.Text, Seed = grid.World(label.Cell),
                    Note = "Không tìm được vùng kín hợp lệ tại nhãn; cần chọn hoặc vẽ ranh." });
            return result;
        }

        static void Visit(Grid grid, List<int> queue, int p)
        {
            if (grid.Cells[p] != 0) return;
            grid.Cells[p] = 2;
            queue.Add(p);
        }

        static Polyline Outline(Grid grid, HashSet<int> cells)
        {
            int stride = grid.Width + 1;
            var next = new Dictionary<int, int>();
            foreach (int p in cells)
            {
                int k = (p / grid.Width) * stride + p % grid.Width;
                if ((!cells.Contains(p - grid.Width) && !Link(next, k, k + 1)) ||
                    (!cells.Contains(p + 1) && !Link(next, k + 1, k + stride + 1)) ||
                    (!cells.Contains(p + grid.Width) && !Link(next, k + stride + 1, k + stride)) ||
                    (!cells.Contains(p - 1) && !Link(next, k + stride, k))) return null;
            }
            if (next.Count < 4) return null;
            var best = new List<int>();
            double bestArea = 0;
            while (next.Count > 0)
            {
                int first = next.Keys.First(), v = first, to;
                var ring = new List<int>();
                double area = 0;
                do
                {
                    if (!next.TryGetValue(v, out to)) return null;
                    next.Remove(v);
                    ring.Add(v);
                    area += (double)(v % stride) * (to / stride) - (double)(to % stride) * (v / stride);
                    v = to;
                } while (v != first);
                if (area > bestArea) { best = ring; bestArea = area; }
                if (area < 0) return null;
            }
            if (best.Count < 4) return null;
            var points = new List<Point2d>();
            for (int i = 0; i < best.Count; i++)
            {
                int a = best[(i + best.Count - 1) % best.Count], b = best[i], c = best[(i + 1) % best.Count];
                if ((a % stride == b % stride && b % stride == c % stride) ||
                    (a / stride == b / stride && b / stride == c / stride)) continue;
                points.Add(new Point2d(grid.Origin.X + (b % stride) * grid.Step,
                    grid.Origin.Y + (b / stride) * grid.Step));
            }
            if (points.Count < 4) return null;
            if (grid.Geometry != null) points = grid.Geometry.Snap(points, grid.Step);
            var poly = new Polyline(points.Count) { Closed = true };
            for (int i = 0; i < points.Count; i++) poly.AddVertexAt(i, points[i], 0, 0, 0);
            return poly;
        }

        static bool Link(Dictionary<int, int> map, int from, int to)
        {
            if (map.ContainsKey(from)) return false;
            map.Add(from, to);
            return true;
        }
    }
}
