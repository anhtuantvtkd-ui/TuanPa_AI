using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace Tvxd.Meps
{
    public static class HtktWireFix027
    {
        // TASK-0055 (V45): Keep decimal dots in cable layer names (E-DAY-PVC-1.5, E-DAY-PVC-2.5,
        // E-DAY-XLPE-2X2.5, E-DAY-XLPE-4X2.5) instead of 1P5/2P5 while staying 100% compatible
        // with legacy E-DAY-*-*P5 layers and TVXD_WIRE_*_*P5 identity/BKL codes.
        public static string FormatCableLayer(string insulation, int cores, string sectionText)
        {
            string prefix = cores > 0 ? cores.ToString(CultureInfo.InvariantCulture) + "X" : "";
            return "E-DAY-" + insulation + "-" + prefix + sectionText;
        }

        public static bool SameCableLayer(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            if (a == null || b == null) return false;
            return string.Equals(a.Replace('.', 'P'), b.Replace('.', 'P'), StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeCableLayerName(string layer)
        {
            if (string.IsNullOrEmpty(layer)) return layer;
            if (layer.EndsWith("1P5", StringComparison.OrdinalIgnoreCase))
                return layer.Substring(0, layer.Length - 3) + "1.5";
            if (layer.EndsWith("2P5", StringComparison.OrdinalIgnoreCase))
                return layer.Substring(0, layer.Length - 3) + "2.5";
            return layer;
        }

        public static void NormalizeWireCatalog(object catalogObj)
        {
            if (catalogObj == null) return;
            try
            {
                var wiresField = catalogObj.GetType().GetField("wires");
                if (wiresField == null) return;
                var wires = wiresField.GetValue(catalogObj) as IEnumerable;
                if (wires == null) return;
                FieldInfo presetField = null;
                foreach (var w in wires)
                {
                    if (w == null) continue;
                    if (presetField == null) presetField = w.GetType().GetField("presetLayer");
                    if (presetField == null) break;
                    var pl = presetField.GetValue(w) as string;
                    if (!string.IsNullOrEmpty(pl) && pl.StartsWith("E-DAY-", StringComparison.OrdinalIgnoreCase))
                    {
                        var norm = NormalizeCableLayerName(pl);
                        if (!string.Equals(norm, pl, StringComparison.Ordinal))
                            presetField.SetValue(w, norm);
                    }
                }
            }
            catch { }
        }

        // TASK-0043: standard E- names for the HTKT blocks that Library.Name095 has no
        // table row for. Library entries keep their legacy names, so entry ids, label
        // panels and drawings made with older versions are unchanged.
        public static string StandardName044(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            if (name.StartsWith("HTKT-", StringComparison.Ordinal)) return "E-" + name;
            var m = System.Text.RegularExpressions.Regex.Match(name, "^Cot den kep ([0-9]+)M lap 90$");
            if (m.Success) return "E-DEN-COT-KEP-" + m.Groups[1].Value + "M-LAP90";
            return name;
        }

        public static string ResolveHtktLayer(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (code.StartsWith("E-HTKT-", StringComparison.OrdinalIgnoreCase)) code = code.Substring(2);
            if (code.StartsWith("E-DEN-COT-KEP-", StringComparison.OrdinalIgnoreCase)) return "E-HT-DEN";
            if (code.StartsWith("HTKT-BE-", StringComparison.OrdinalIgnoreCase) ||
                code.StartsWith("HTKT-GANIVO-", StringComparison.OrdinalIgnoreCase))
            {
                return "E-HT-TTLL";
            }
            if (code.StartsWith("HTKT-TU-", StringComparison.OrdinalIgnoreCase))
            {
                return "E-HT-TU";
            }
            if (code.StartsWith("Cot den kep ", StringComparison.OrdinalIgnoreCase))
            {
                return "E-HT-DEN";
            }
            return null;
        }

        public static bool IsCustomLinetype(string ltName)
        {
            return !string.IsNullOrEmpty(ltName) &&
                   ltName.StartsWith("DIEN_SS_", StringComparison.OrdinalIgnoreCase);
        }

        public static ObjectId EnsureCustomLinetype(Database db, Transaction tr, string ltName)
        {
            if (!IsCustomLinetype(ltName)) return ObjectId.Null;

            var table = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            if (table.Has(ltName))
            {
                var existing = (LinetypeTableRecord)tr.GetObject(table[ltName], OpenMode.ForRead);
                if (!existing.IsErased) return table[ltName];
            }

            string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string linPath = Path.Combine(dllDir, "LIBRARY_0_6", "linetypes076", "DayDien_" + ltName + ".lin");
            if (!File.Exists(linPath))
            {
                string localDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TVXD", "MEPS060", "LIBRARY_0_6", "linetypes076");
                string alt = Path.Combine(localDir, "DayDien_" + ltName + ".lin");
                if (File.Exists(alt)) linPath = alt;
            }
            if (!File.Exists(linPath)) return ObjectId.Null;

            // Ensure TextStyle "Tuan_arial" exists only after .lin file is verified
            var st = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (!st.Has("Tuan_arial"))
            {
                st.UpgradeOpen();
                var rec = new TextStyleTableRecord
                {
                    Name = "Tuan_arial",
                    FileName = "arial.ttf",
                    XScale = 1.0,
                    ObliquingAngle = 0.0
                };
                st.Add(rec);
                tr.AddNewlyCreatedDBObject(rec, true);
            }

            db.LoadLineTypeFile(ltName, linPath);
            if (table.Has(ltName)) return table[ltName];
            return ObjectId.Null;
        }

        // TASK-0060 (V50): Auto-project picked points with Z != 0 onto XY plane (Z = 0)
        // in MEPS Wire draw so snapping to blocks/Xrefs at non-zero elevation never blocks drawing.
        public static Point3d ProjectPointToXY(Point3d p)
        {
            if (!double.IsNaN(p.X) && !double.IsInfinity(p.X)
                && !double.IsNaN(p.Y) && !double.IsInfinity(p.Y)
                && !double.IsNaN(p.Z) && !double.IsInfinity(p.Z)
                && p.Z != 0.0)
            {
                return new Point3d(p.X, p.Y, 0.0);
            }
            return p;
        }

        // TASK-0061 (V51): Lighting grid axis calculation with half-step lighting standard (a/2 - a - a/2)
        // when margin m == 0.0 (auto mode), and fixed wall margin when m > 0.0.
        public static double[] ComputeLightGridAxis(double p, double q, int n, double m, string ax)
        {
            double lo = Math.Min(p, q);
            double hi = Math.Max(p, q);
            double len = hi - lo;
            if (!(len > 0.0) || double.IsInfinity(len))
                throw new ArgumentException("Kich thuoc phong theo truc " + ax + " phai > 0 va huu han (hai goc khong duoc trung toa do).");
            if (double.IsNaN(m) || double.IsInfinity(m) || m < 0.0)
                throw new ArgumentException("Le theo truc " + ax + " phai la so huu han khong am.");
            if (m > 0.0 && !(m < len / 2.0))
                throw new ArgumentException("Le theo truc " + ax + " phai nho hon nua kich thuoc phong.");

            double[] res = new double[n];
            if (n == 1)
            {
                res[0] = lo + len / 2.0;
                return res;
            }
            if (m == 0.0)
            {
                // Standard lighting half-step layout: wall margin = L/(2n), spacing = L/n
                double step = len / n;
                for (int i = 0; i < n; i++)
                    res[i] = lo + step * (i + 0.5);
                return res;
            }
            double start = lo + m;
            double end = hi - m;
            double stepFixed = (end - start) / (n - 1);
            for (int i = 0; i < n; i++)
                res[i] = (i == n - 1) ? end : (start + i * stepFixed);
            return res;
        }
    }
}
