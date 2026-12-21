using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(Tvxd.Meps.LightGridPick062))]

namespace Tvxd.Meps
{
    public sealed class LightGridPick062
    {
        private static int _rows = 3;
        private static int _cols = 4;
        private static double _mx = 0.0;
        private static double _my = 0.0;
        private static double _scale = 1.0;

        public static void AttachPickButton(TableLayoutPanel panel)
        {
            if (panel == null) return;
            try
            {
                Control existingBtn = panel.GetControlFromPosition(0, 4);
                if (existingBtn != null)
                {
                    panel.SetColumnSpan(existingBtn, 2);
                    existingBtn.Margin = new Padding(0, 2, 3, 0);
                }

                var pickBtn = new Button();
                pickBtn.Text = "CH\u1ECCN BLOCK R\u1EA2I";
                pickBtn.Dock = DockStyle.Fill;
                pickBtn.FlatStyle = FlatStyle.Flat;
                pickBtn.FlatAppearance.BorderSize = 0;
                pickBtn.BackColor = Color.FromArgb(0x28, 0x8F, 0x84);
                pickBtn.ForeColor = Color.White;
                pickBtn.Cursor = Cursors.Hand;
                pickBtn.Margin = new Padding(3, 2, 0, 0);
                if (existingBtn != null && existingBtn.Font != null)
                    pickBtn.Font = existingBtn.Font;

                pickBtn.Click += delegate
                {
                    ReadPanelParams(panel);
                    Document doc = AcadApp.DocumentManager.MdiActiveDocument;
                    if (doc == null) return;
                    try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
                    doc.SendStringToExecute("TVXDLIGHTGRIDPICK ", true, false, false);
                };

                panel.Controls.Add(pickBtn, 2, 4);
                panel.SetColumnSpan(pickBtn, 2);
            }
            catch { }
        }

        private static void ReadPanelParams(TableLayoutPanel panel)
        {
            var rCtrl = panel.GetControlFromPosition(1, 1) as NumericUpDown;
            var cCtrl = panel.GetControlFromPosition(3, 1) as NumericUpDown;
            var mxCtrl = panel.GetControlFromPosition(1, 2) as NumericUpDown;
            var myCtrl = panel.GetControlFromPosition(3, 2) as NumericUpDown;
            var scCtrl = panel.GetControlFromPosition(1, 3) as NumericUpDown;

            if (rCtrl != null) _rows = Math.Max(1, Math.Min(1000, (int)rCtrl.Value));
            if (cCtrl != null) _cols = Math.Max(1, Math.Min(1000, (int)cCtrl.Value));
            if (mxCtrl != null) _mx = (double)mxCtrl.Value;
            if (myCtrl != null) _my = (double)myCtrl.Value;
            if (scCtrl != null) _scale = (double)scCtrl.Value;
            if (_scale <= 0.0 || double.IsNaN(_scale) || double.IsInfinity(_scale)) _scale = 1.0;
        }

        public static List<ObjectId> PlaceGrid(
            Database db,
            ObjectId sourceBlockId,
            Point3d corner1Ucs,
            Point3d corner2Ucs,
            Matrix3d ucsToWcs,
            int rows,
            int cols,
            double marginX,
            double marginY,
            double extraScale,
            out string blockDisplayName)
        {
            blockDisplayName = "";
            if (db == null) throw new ArgumentNullException("db");
            if (sourceBlockId.IsNull || sourceBlockId.IsErased)
                throw new ArgumentException("Block m\u1EABu kh\u00F4ng h\u1EE3p l\u1EC7.");
            if (rows < 1 || cols < 1 || (long)rows * (long)cols > 1000L)
                throw new ArgumentException("S\u1ED1 h\u00E0ng/c\u1ED9t ph\u1EA3i >= 1 v\u00E0 t\u1ED5ng s\u1ED1 block <= 1000.");
            if (double.IsNaN(extraScale) || double.IsInfinity(extraScale) || extraScale <= 0.0)
                throw new ArgumentException("T\u1EF7 l\u1EC7 ph\u1EA3i > 0.");

            double[] xs = HtktWireFix027.ComputeLightGridAxis(corner1Ucs.X, corner2Ucs.X, cols, marginX, "X");
            double[] ys = HtktWireFix027.ComputeLightGridAxis(corner1Ucs.Y, corner2Ucs.Y, rows, marginY, "Y");

            var created = new List<ObjectId>(rows * cols);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var srcBr = tr.GetObject(sourceBlockId, OpenMode.ForRead) as BlockReference;
                if (srcBr == null)
                    throw new ArgumentException("\u0110\u1ED1i t\u01B0\u1EE3ng \u0111\u01B0\u1EE3c ch\u1ECDn kh\u00F4ng ph\u1EA3i l\u00E0 Block.");

                ObjectId btrId = srcBr.IsDynamicBlock ? srcBr.DynamicBlockTableRecord : srcBr.BlockTableRecord;
                var srcBtr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                if (srcBtr.IsFromExternalReference || srcBtr.IsFromOverlayReference)
                    throw new ArgumentException("Kh\u00F4ng th\u1EC3 r\u1EA3i l\u01B0\u1EDBi t\u1EEB Xref; h\u00E3y ch\u1ECDn 1 block th\u00F4ng th\u01B0\u1EDDng.");

                var layer = (LayerTableRecord)tr.GetObject(srcBr.LayerId, OpenMode.ForRead);
                if (layer.IsLocked)
                    throw new ArgumentException("Layer '" + layer.Name + "' c\u1EE7a block m\u1EABu \u0111ang b\u1ECB kh\u00F3a; h\u00E3y m\u1EDF kh\u00F3a tr\u01B0\u1EDBc khi r\u1EA3i.");

                blockDisplayName = srcBtr.Name;
                ObjectId targetSpaceId = db.CurrentSpaceId;
                Point3d srcPos = srcBr.Position;
                var srcIds = new ObjectIdCollection();
                srcIds.Add(sourceBlockId);

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        var mapping = new IdMapping();
                        db.DeepCloneObjects(srcIds, targetSpaceId, mapping, false);
                        if (!mapping.Contains(sourceBlockId))
                            throw new InvalidOperationException("Kh\u00F4ng sao ch\u00E9p \u0111\u01B0\u1EE3c block m\u1EABu.");

                        ObjectId clonedId = mapping[sourceBlockId].Value;
                        var clone = (BlockReference)tr.GetObject(clonedId, OpenMode.ForWrite);
                        Point3d targetWcs = new Point3d(xs[c], ys[r], 0.0).TransformBy(ucsToWcs);
                        clone.TransformBy(Matrix3d.Displacement(targetWcs - srcPos));
                        if (Math.Abs(extraScale - 1.0) > 1e-9)
                            clone.TransformBy(Matrix3d.Scaling(extraScale, targetWcs));

                        created.Add(clonedId);
                    }
                }
                tr.Commit();
            }
            return created;
        }

        [CommandMethod("TVXDLIGHTGRIDPICK", CommandFlags.Modal)]
        public void RunPickBlockGrid()
        {
            Document doc = AcadApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var peo = new PromptEntityOptions("\nCh\u1ECDn 1 block m\u1EABu b\u1EA5t k\u1EF3 tr\u00EAn b\u1EA3n v\u1EBD \u0111\u1EC3 r\u1EA3i l\u01B0\u1EDBi (Esc h\u1EE7y): ");
                peo.SetRejectMessage("\nCh\u1EC9 ch\u1ECDn Block (INSERT).");
                peo.AddAllowedClass(typeof(BlockReference), true);
                PromptEntityResult per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK) return;

                var p1Opt = new PromptPointOptions("\nCh\u1ECDn g\u00F3c th\u1EE9 nh\u1EA5t c\u1EE7a v\u00F9ng r\u1EA3i l\u01B0\u1EDBi (Esc h\u1EE7y): ");
                PromptPointResult p1Res = ed.GetPoint(p1Opt);
                if (p1Res.Status != PromptStatus.OK) return;

                var p2Opt = new PromptCornerOptions("\nCh\u1ECDn g\u00F3c \u0111\u1ED1i di\u1EC7n c\u1EE7a v\u00F9ng r\u1EA3i l\u01B0\u1EDBi (Esc h\u1EE7y): ", p1Res.Value);
                PromptPointResult p2Res = ed.GetCorner(p2Opt);
                if (p2Res.Status != PromptStatus.OK) return;

                Matrix3d ucsToWcs = ed.CurrentUserCoordinateSystem;
                string bname;
                List<ObjectId> placed = PlaceGrid(db, per.ObjectId, p1Res.Value, p2Res.Value, ucsToWcs, _rows, _cols, _mx, _my, _scale, out bname);
                ed.WriteMessage(string.Format(
                    "\nMEPS R\u1EA3i l\u01B0\u1EDBi block: \u0110\u00E3 r\u1EA3i {0} block '{1}' ({2} h\u00E0ng x {3} c\u1ED9t, Bi\u00EAn X={4}, Bi\u00EAn Y={5}). D\u00F9ng UNDO \u0111\u1EC3 ho\u00E0n t\u00E1c.\n",
                    placed.Count, bname, _rows, _cols, _mx, _my));
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\nMEPS R\u1EA3i l\u01B0\u1EDBi block: " + ex.Message + "\n");
            }
        }
    }
}
