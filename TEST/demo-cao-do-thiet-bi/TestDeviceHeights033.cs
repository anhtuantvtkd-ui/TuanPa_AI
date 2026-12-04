using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Tvxd.Meps;

class TestDeviceHeights033
{
    static void Assert(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException("ASSERTION FAILED: " + msg);
    }

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs ra)
        {
            string simple = new System.Reflection.AssemblyName(ra.Name).Name + ".dll";
            foreach (var dir in new[] {
                @"D:\TuanPa_AI\products\meps\release\TVXD.BG_V4\MEPS060",
                @"C:\Program Files\Autodesk\AutoCAD 2021"
            })
            {
                string cand = Path.Combine(dir, simple);
                if (File.Exists(cand)) return System.Reflection.Assembly.LoadFrom(cand);
            }
            return null;
        };
        return RunTests(args);
    }

    static int RunTests(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory;
        Directory.CreateDirectory(outDir);

        // 1. ClassifyDevice coverage (7 defaults + custom Vietnamese device names)
        Assert(DeviceHeightsDialog033.ClassifyDevice("Ổ CẮM").Kind == DeviceIconKind033.Socket, "OC icon");
        Assert(DeviceHeightsDialog033.ClassifyDevice("CÔNG TẮC").Kind == DeviceIconKind033.Switch, "CT icon");
        Assert(DeviceHeightsDialog033.ClassifyDevice("TỦ ĐIỆN").Kind == DeviceIconKind033.Panel, "TD icon");
        Assert(DeviceHeightsDialog033.ClassifyDevice("ĐÈN TƯỜNG").Kind == DeviceIconKind033.WallLight, "DT icon");
        Assert(DeviceHeightsDialog033.ClassifyDevice("ĐÈN TREO").Kind == DeviceIconKind033.Pendant, "DR pendant");
        Assert(DeviceHeightsDialog033.ClassifyDevice("ĐÈN ỐP TRẦN").Kind == DeviceIconKind033.CeilingSurface, "DOP ceiling");
        Assert(DeviceHeightsDialog033.ClassifyDevice("ĐÈN ÂM TRẦN").Kind == DeviceIconKind033.CeilingRecessed, "DAM recessed");
        var bnl = DeviceHeightsDialog033.ClassifyDevice("BÌNH NÓNG LẠNH");
        Assert(bnl.Code == "BN" && bnl.Kind == DeviceIconKind033.Generic, "Custom BNL style");

        // 2. Multi-floor & differing per-room heights isolation + CopyRoomHeights
        var model = Floors054.New();
        model.datum = 0m;
        model.floors[0].name = "TẦNG 1";
        model.floors[0].ceilingHeight = 3.600m;
        model.Insert(0, "TẦNG 2", 3.600m);
        model.floors[1].ceilingHeight = 3.400m;

        model.AddRoom(0, "Phòng khách");
        model.AddRoom(0, "Bếp");
        model.AddRoom(0, "WC-01");
        model.AddRoom(1, "Ngủ 2");
        model.AddRoom(1, "WC-02");

        var rPk = model.floors[0].rooms[0];
        var rBep = model.floors[0].rooms[1];
        var rWc1 = model.floors[0].rooms[2];
        var rNg2 = model.floors[1].rooms[0];
        var rWc2 = model.floors[1].rooms[1];

        rBep.ceilingHeight = 3.300m;
        rWc1.ceilingHeight = 2.700m;
        rWc2.ceilingHeight = 2.700m;

        var dOc = model.devices.First(x => x.name == "Ổ CẮM");
        var dCt = model.devices.First(x => x.name == "CÔNG TẮC");
        var dTd = model.devices.First(x => x.name == "TỦ ĐIỆN");
        var dDt = model.devices.First(x => x.name == "ĐÈN TƯỜNG");
        var dDr = model.devices.First(x => x.name == "ĐÈN TREO");
        var dDop = model.devices.First(x => x.name == "ĐÈN ỐP TRẦN");
        var dDam = model.devices.First(x => x.name == "ĐÈN ÂM TRẦN");

        model.SetHeight(dOc.id, null, 0.400m);
        model.SetHeight(dCt.id, null, 1.200m);
        model.SetHeight(dTd.id, null, 1.500m);
        model.SetHeight(dDt.id, null, 2.200m);
        model.SetHeight(dDr.id, null, 2.800m);
        model.SetHeight(dDop.id, null, 3.550m);
        model.SetHeight(dDam.id, null, 3.600m);

        model.SetHeight(dOc.id, rBep.id, 1.150m);
        model.SetHeight(dDt.id, rBep.id, 2.350m);
        model.SetHeight(dDop.id, rBep.id, 3.250m);
        model.SetHeight(dDam.id, rBep.id, 3.300m);

        model.SetHeight(dOc.id, rWc1.id, 1.350m);
        model.SetHeight(dCt.id, rWc1.id, 1.250m);
        model.SetHeight(dDt.id, rWc1.id, 2.150m);
        model.SetHeight(dDam.id, rWc1.id, 2.700m);

        // Existing spurious override on destination room WC-02 to verify overwriteInherited
        model.SetHeight(dTd.id, rWc2.id, 1.750m);

        Assert(model.Height(dOc.id, rPk.id) == 0.400m, "PK inherits common OC");
        Assert(model.Height(dOc.id, rBep.id) == 1.150m, "Bep OC override");
        Assert(model.Height(dOc.id, rWc1.id) == 1.350m, "WC-01 OC override");

        // Merge copy first (keep WC-02 TĐ 1.750)
        DeviceHeightsDialog033.CopyRoomHeights(model, rWc1.id, new[] { rWc2.id }, false);
        Assert(model.Height(dOc.id, rWc2.id) == 1.350m, "WC-02 copied OC");
        Assert(model.Height(dTd.id, rWc2.id) == 1.750m, "WC-02 preserved TĐ when overwrite=false");

        // Overwrite copy clears stale TĐ override
        DeviceHeightsDialog033.CopyRoomHeights(model, rWc1.id, new[] { rWc2.id }, true);
        Assert(model.Height(dOc.id, rWc2.id) == 1.350m, "WC-02 still 1.350");
        Assert(model.Height(dTd.id, rWc2.id) == 1.500m && !rWc2.heights.ContainsKey(dTd.id), "WC-02 reverted TĐ to common when overwrite=true");

        // 3. Callout deconfliction even with zero rooms or coincident heights
        var emptyRoomsModel = Floors054.New();
        using (var zeroRoomsDlg = new DeviceHeightsDialog033(emptyRoomsModel))
        {
            zeroRoomsDlg.CreateControl();
            Assert(zeroRoomsDlg.ResultModel.devices.Count >= 7, "0 rooms dialog initialized");
        }

        // 4. Visual render of actual WinForms Form in Common + WC-01 Room + Matrix modes
        RenderFormScreenshot(model, model.floors[0].id, null, false, Path.Combine(outDir, "winforms-common.png"));
        RenderFormScreenshot(model, model.floors[0].id, rWc1.id, false, Path.Combine(outDir, "winforms-wc1.png"));
        RenderFormScreenshot(model, model.floors[0].id, rBep.id, true, Path.Combine(outDir, "winforms-matrix.png"));

        // 5. Verify Codex review regression cases:
        // 5a. Untouched 4-decimal precision preserved without creating fake room override
        model.SetHeight(dCt.id, rPk.id, 1.2345m);
        using (var precisionDlg = new DeviceHeightsDialog033(model, model.floors[0].id, rPk.id))
        {
            precisionDlg.CreateControl();
            // Simulate OK save without touching untouched fields via Save button click
            var saveBtn = precisionDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<Button>().First(b => b.Text.Contains("Lưu cao độ"));
            saveBtn.PerformClick();
            Assert(precisionDlg.ResultModel.Height(dCt.id, rPk.id) == 1.2345m, "4-decimal height 1.2345 preserved");
            Assert(!precisionDlg.ResultModel.floors[0].rooms[0].heights.ContainsKey(dOc.id), "Untouched inherited OC not turned into room override");
        }

        // 5b. Atomic CopyRoomHeights on invalid destination ID (no partial write to rPk)
        int pkBefore = rPk.heights.Count;
        bool atomicThrew = false;
        try
        {
            DeviceHeightsDialog033.CopyRoomHeights(model, rWc1.id, new[] { rPk.id, "nonexistent-room-id" }, true);
        }
        catch (InvalidOperationException) { atomicThrew = true; }
        Assert(atomicThrew && rPk.heights.Count == pkBefore, "CopyRoomHeights is atomic when an invalid destination ID is given");

        // 5c. Malformed '1+2' in UI textbox blocks matrix switch & Enter on untouched inherited field keeps inheritance
        using (var uiDlg = new DeviceHeightsDialog033(model, model.floors[0].id, rPk.id))
        {
            uiDlg.StartPosition = FormStartPosition.Manual; uiDlg.Location = new Point(-2000, -2000); uiDlg.ShowInTaskbar = false; uiDlg.Show();
            var ocBox = uiDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().First(t => object.Equals(t.Tag, dOc.id));
            // Simulate Enter while untouched on inherited OC
            var onKeyDown = typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            onKeyDown.Invoke(ocBox, new object[] { new KeyEventArgs(Keys.Enter) });
            var saveBtn = uiDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<Button>().First(b => b.Text.Contains("Lưu cao độ"));
            saveBtn.PerformClick();
            Assert(!uiDlg.ResultModel.floors[0].rooms[0].heights.ContainsKey(dOc.id), "Enter on untouched inherited field must not create room override");
            uiDlg.Close();
        }
        using (var invalidDlg = new DeviceHeightsDialog033(model, model.floors[0].id, rPk.id))
        {
            invalidDlg.StartPosition = FormStartPosition.Manual; invalidDlg.Location = new Point(-2000, -2000); invalidDlg.ShowInTaskbar = false; invalidDlg.Show();
            var matrixBtn = invalidDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<Button>().First(b => b.Text == "So sánh các phòng");
            var grid = invalidDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<DataGridView>().First();
            matrixBtn.PerformClick();
            Assert(grid.Parent.Visible, "Matrix view active initially");

            var ocBox = invalidDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().First(t => object.Equals(t.Tag, dOc.id));
            ocBox.Text = "1+2";
            var onDblClick = typeof(DataGridView).GetMethod("OnCellDoubleClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            onDblClick.Invoke(grid, new object[] { new DataGridViewCellEventArgs(0, 1) });
            Assert(grid.Parent.Visible, "Invalid '1+2' blocks Matrix CellDoubleClick return to Section view");

            ocBox.Text = "0,450";
            onDblClick.Invoke(grid, new object[] { new DataGridViewCellEventArgs(2, 2) });
            Assert(!grid.Parent.Visible, "Valid Matrix CellDoubleClick switches back to Section view");
            invalidDlg.Close();
        }

        // 5d. Null ceiling in Common mode renders '-' in Matrix (not fabricated 3.600m)
        var noCeilModel = Floors054.New();
        noCeilModel.floors[0].ceilingHeight = null;
        using (var noCeilDlg = new DeviceHeightsDialog033(noCeilModel))
        {
            noCeilDlg.CreateControl();
            var grid = noCeilDlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<DataGridView>().First();
            Assert(Convert.ToString(grid.Rows[0].Cells[1].Value) == "", "Null ceiling common row shows empty/unset");
        }

        // 6. Verify ElevationSectionPanel035 (Mặt cắt tầng nhúng trực tiếp + tự cộng dồn):
        // Case A: datum=0, TẦNG 1=3.6005m, TẦNG 2 (rise=4.000m, ceil=3.200m => abs=+7.2005m, step=3.600m), TẦNG 3 (rise=3.200m, ceil=3.600m => abs=+10.8005m)
        var secModel = Floors054.New();
        secModel.datum = 0.000m;
        secModel.floors[0].name = "TẦNG 1";
        secModel.floors[0].ceilingHeight = 3.6005m; // 4-decimal precision check
        secModel.AddRoom(0, "WC-01");
        secModel.floors[0].rooms[0].ceilingHeight = 2.700m;
        var secOc = secModel.devices.First(x => x.name == "Ổ CẮM");
        secModel.SetHeight(secOc.id, secModel.floors[0].rooms[0].id, 1.350m);
        secModel.Insert(0, "TẦNG 2", 4.000m);
        secModel.floors[1].ceilingHeight = 3.2005m; // abs = 7.2005m -> step from T1 (3.6005) = 3.600m
        secModel.Insert(1, "TẦNG 3", 3.200m); // S3 = 7.200m
        secModel.floors[2].ceilingHeight = 3.6005m; // abs = 10.8005m -> step from T2 = 3.600m

        using (var hostForm = new Form { Width = 880, Height = 580, StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000), ShowInTaskbar = false })
        {
            var secPanel = new ElevationSectionPanel035(secModel, 1) { Dock = DockStyle.Fill };
            hostForm.Controls.Add(secPanel);
            hostForm.Show();
            hostForm.PerformLayout();
            Application.DoEvents();

            using (var bmp = new Bitmap(hostForm.Width, hostForm.Height))
            {
                hostForm.DrawToBitmap(bmp, new Rectangle(0, 0, hostForm.Width, hostForm.Height));
                bmp.Save(Path.Combine(outDir, "winforms-mat-cat-tang.png"), ImageFormat.Png);
            }

            // TẦNG 2 box (Tag == 2) should display incremental step "3,600" (7.2005 - 3.6005)
            var t2Box = secPanel.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().First(t => object.Equals(t.Tag, 2));
            Assert(t2Box.Text == "3,600", "TẦNG 2 incremental step displays 3,600 (got '" + t2Box.Text + "')");

            // Editing TẦNG 2 step from 3,600 to 3,800 (+Enter) must auto-accumulate T2=7.4005 (ceil=3.4005 from S2=4.000) and T3=11.0005 (ceil=3.8005 from S3=7.200), while preserving T1=3.6005!
            var onKeyDown = typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            t2Box.Text = "3,800";
            onKeyDown.Invoke(t2Box, new object[] { new KeyEventArgs(Keys.Enter) });
            Assert(secPanel.ResultModel.floors[0].ceilingHeight == 3.6005m, "T1 untouched 4-decimal ceiling height preserved");
            Assert(secPanel.ResultModel.floors[1].ceilingHeight == 3.4005m, "T2 auto-accumulated ceiling from S2=4.000 is 3.4005 (got " + secPanel.ResultModel.floors[1].ceilingHeight + ")");
            Assert(secPanel.ResultModel.floors[2].ceilingHeight == 3.8005m, "T3 auto-accumulated ceiling from S3=7.200 is 3.8005 (got " + secPanel.ResultModel.floors[2].ceilingHeight + ")");
            Assert(secPanel.ResultModel.floors[0].rooms[0].ceilingHeight == 2.700m, "Floor section preserves custom room ceiling");
            Assert(secPanel.ResultModel.Height(secOc.id, secModel.floors[0].rooms[0].id) == 1.350m, "Floor section preserves custom room device height");

            // Clearing TẦNG 2 -> null must update TẦNG 3 label to TỪ SÀN and Escape on TẦNG 3 must restore 3,8005 (not stale 3,600)
            t2Box.Text = "";
            onKeyDown.Invoke(t2Box, new object[] { new KeyEventArgs(Keys.Enter) });
            Assert(!secPanel.ResultModel.floors[1].ceilingHeight.HasValue, "Clearing TẦNG 2 sets ceilingHeight=null");
            var row3Card = secPanel.Controls.Cast<Control>().SelectMany(Flatten).OfType<Label>()
                .Where(l => l.Text.Contains("TỪ SÀN") && l.Text.Contains("3,8005")).ToList();
            Assert(row3Card.Count > 0, "TẦNG 3 card label updated to TỪ SÀN mode after TẦNG 2 became null");

            var t3Box = secPanel.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().First(t => object.Equals(t.Tag, 3));
            t3Box.Text = "9,999";
            onKeyDown.Invoke(t3Box, new object[] { new KeyEventArgs(Keys.Escape) });
            Assert(t3Box.Text == "3,8005", "Escape on TẦNG 3 restores updated height 3,8005 rather than stale 3,600 (got '" + t3Box.Text + "')");
        }

        // 6a2. Regression: clearing TẦNG 1, typing 3,800, then pressing Escape restores BOTH TẦNG 1 and TẦNG 2 cleanly
        var escModel = Floors054.New();
        escModel.floors[0].name = "TẦNG 1";
        escModel.floors[0].ceilingHeight = 3.600m;
        escModel.Insert(0, "TẦNG 2", 3.600m);
        escModel.floors[1].ceilingHeight = 3.600m;
        using (var escForm = new Form { Width = 880, Height = 580, StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000), ShowInTaskbar = false })
        {
            var escPanel = new ElevationSectionPanel035(escModel, 0) { Dock = DockStyle.Fill };
            escForm.Controls.Add(escPanel);
            escForm.Show();
            var t1Box = escPanel.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().First(t => object.Equals(t.Tag, 1));
            var onKeyDown = typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            t1Box.Text = "";
            t1Box.Text = "3,800";
            onKeyDown.Invoke(t1Box, new object[] { new KeyEventArgs(Keys.Escape) });
            Assert(escPanel.ResultModel.floors[0].ceilingHeight == 3.600m && escPanel.ResultModel.floors[1].ceilingHeight == 3.600m,
                "Escape after blank+retype on TẦNG 1 restores BOTH TẦNG 1 and TẦNG 2 to 3.600 (got " + escPanel.ResultModel.floors[0].ceilingHeight + " / " + escPanel.ResultModel.floors[1].ceilingHeight + ")");
        }

        // 6b. Basement negative datum allowed, rejected negative ceiling height restores cleanly on Escape, & rise <= 0 rejected
        var baseModel = Floors054.New();
        baseModel.datum = -3.000m;
        baseModel.floors[0].name = "TẦNG HẦM";
        baseModel.floors[0].ceilingHeight = 2.500m; // abs = -0.500m
        using (var baseForm = new Form { Width = 880, Height = 580, StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000), ShowInTaskbar = false })
        {
            var basePanel = new ElevationSectionPanel035(baseModel, 0) { Dock = DockStyle.Fill };
            baseForm.Controls.Add(basePanel);
            baseForm.Show();

            var ceilBox = basePanel.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().First(t => object.Equals(t.Tag, 1));
            Assert(ceilBox.Text == "2,500", "Basement floor-to-ceiling height displays 2,500");

            // Valid ceiling height edit (2.600m -> abs -0.400m) commits cleanly
            ceilBox.Text = "2,600";
            var onKeyDown = typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            onKeyDown.Invoke(ceilBox, new object[] { new KeyEventArgs(Keys.Enter) });
            Assert(basePanel.ResultModel.floors[0].ceilingHeight == 2.600m, "Basement ceilingHeight=2.600 commits cleanly");

            // Invalid negative height (-0.500 < 0) must reject AND Escape must restore 2,600
            ceilBox.Text = "-0,500";
            onKeyDown.Invoke(ceilBox, new object[] { new KeyEventArgs(Keys.Enter) });
            Assert(basePanel.ResultModel.floors[0].ceilingHeight == 2.600m, "Rejected negative height leaves model unchanged");
            onKeyDown.Invoke(ceilBox, new object[] { new KeyEventArgs(Keys.Escape) });
            Assert(ceilBox.Text == "2,600", "Escape restores last valid height 2,600 rather than rejected value");
        }

        // Verify Insert rejects rise <= 0 and accepts valid rise
        bool badRiseThrew = false;
        try { baseModel.Insert(0, "TẦNG LỖI", 0m); } catch (InvalidOperationException) { badRiseThrew = true; }
        Assert(badRiseThrew, "Floors054.Insert rejects rise <= 0");

        // 6c. Regression: deconflicted card clicks never steal another row's card, line clicks transition from
        // a different row to the nearest line, and sub-4px floor highlight never bleeds past an upper floor base (clear white below).
        var crowdModel = Floors054.New();
        crowdModel.datum = 0.000m;
        crowdModel.floors[0].name = "TẦNG 1";
        crowdModel.floors[0].ceilingHeight = 3.600m;
        crowdModel.Insert(0, "TẦNG 2", 3.600m);
        crowdModel.floors[1].ceilingHeight = 0.010m; // < 0.5px on screen above baseZ[1]=+3.600m
        crowdModel.Insert(1, "TẦNG 3", 6.400m);
        crowdModel.floors[2].ceilingHeight = 6.400m;
        using (var crowdForm = new Form { Width = 880, Height = 580, StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000), ShowInTaskbar = false })
        {
            var crowdPanel = new ElevationSectionPanel035(crowdModel, 1) { Dock = DockStyle.Fill };
            crowdForm.Controls.Add(crowdPanel);
            crowdForm.Show();
            crowdForm.PerformLayout();
            Application.DoEvents();

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var canvas = (Control)typeof(ElevationSectionPanel035).GetField("sectionCanvas", flags).GetValue(crowdPanel);
            var itemsField = typeof(ElevationSectionPanel035).GetField("items", flags).GetValue(crowdPanel);
            var itemsList = ((System.Collections.IEnumerable)itemsField).Cast<object>().ToList();
            var clickMethod = typeof(ElevationSectionPanel035).GetMethod("HandleDiagramClick", flags);
            var selField = typeof(ElevationSectionPanel035).GetField("selectedRowIndex", flags);
            var itemType = itemsList[0].GetType();
            var cardBoxField = itemType.GetField("CardHitBox");
            var lineYField = itemType.GetField("DrawnLineY");

            using (var bmp = new Bitmap(canvas.Width, canvas.Height))
            {
                canvas.DrawToBitmap(bmp, new Rectangle(0, 0, canvas.Width, canvas.Height));

                // TẦNG 2 (selectedRowIndex == 2) has base at DrawnLineY[1] (+3.600m) over unhatched white TẦNG 1 interior.
                // xWallL=24, accentBar is at x=34..39 -> sample x=36, yBase2 + 2 must be pure white.
                float yBase2 = (float)lineYField.GetValue(itemsList[1]);
                int yBelowBase = Math.Min(bmp.Height - 1, (int)Math.Ceiling(yBase2) + 2);
                Color belowColor = bmp.GetPixel(36, yBelowBase);
                Assert(belowColor.R == 255 && belowColor.G == 255 && belowColor.B == 255,
                    "Sub-4px upper floor highlight must stay pure white below floor base (got " + belowColor + ")");
            }

            // Clicking every right-rail CardHitBox in reverse (starting at selected=2 -> 3 -> 2 -> 1 -> 0) transitions cleanly
            for (int idx = itemsList.Count - 1; idx >= 0; idx--)
            {
                var cardRect = (RectangleF)cardBoxField.GetValue(itemsList[idx]);
                int cx = (int)Math.Round(cardRect.Left + cardRect.Width * 0.5f);
                int cy = (int)Math.Round(cardRect.Top + cardRect.Height * 0.5f);
                clickMethod.Invoke(crowdPanel, new object[] { canvas, new MouseEventArgs(MouseButtons.Left, 1, cx, cy, 0) });
                int selectedNow = (int)selField.GetValue(crowdPanel);
                Assert(selectedNow == idx, "Clicking displaced CardHitBox[" + idx + "] selects exact row " + idx + " (got " + selectedNow + ")");
            }

            // Now selectedRowIndex == 0: verify line clicks force real transitions (0 -> 3 -> 2 -> 0)
            float yLine3 = (float)lineYField.GetValue(itemsList[3]);
            clickMethod.Invoke(crowdPanel, new object[] { canvas, new MouseEventArgs(MouseButtons.Left, 1, 120, (int)Math.Round(yLine3), 0) });
            Assert((int)selField.GetValue(crowdPanel) == 3, "Clicking DrawnLineY[3] transitions from row 0 to row 3");

            float yLine2 = (float)lineYField.GetValue(itemsList[2]);
            clickMethod.Invoke(crowdPanel, new object[] { canvas, new MouseEventArgs(MouseButtons.Left, 1, 120, (int)Math.Floor(yLine2), 0) });
            Assert((int)selField.GetValue(crowdPanel) == 2, "Clicking DrawnLineY[2] transitions from row 3 to row 2 (nearest line)");

            float yLine0 = (float)lineYField.GetValue(itemsList[0]);
            clickMethod.Invoke(crowdPanel, new object[] { canvas, new MouseEventArgs(MouseButtons.Left, 1, 120, (int)Math.Round(yLine0), 0) });
            Assert((int)selField.GetValue(crowdPanel) == 0, "Clicking DrawnLineY[0] transitions from row 2 to row 0");
        }

        // 6d. TASK-0036: Narrow ElevationSectionPanel035 has zero overlap between metaLabel & boxHost, and live typing works
        {
            var narrowModel = Floors054.New();
            narrowModel.datum = 0m;
            narrowModel.floors[0].name = "TẦNG 1";
            narrowModel.floors[0].ceilingHeight = 3.600m;
            narrowModel.Insert(0, "TẦNG 2", 4.000m);
            narrowModel.floors[1].ceilingHeight = 3.200m;
            narrowModel.Insert(1, "TẦNG 3", 3.200m);
            narrowModel.floors[2].ceilingHeight = 3.600m;

            using (var f = new Form { Size = new Size(580, 380), StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000), ShowInTaskbar = false })
            using (var inlinePanel = new ElevationSectionPanel035(narrowModel, 1))
            {
                inlinePanel.Dock = DockStyle.Fill;
                f.Controls.Add(inlinePanel);
                f.Show();
                f.PerformLayout();
                Application.DoEvents();

                const System.Reflection.BindingFlags bflags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var listPanel = typeof(ElevationSectionPanel035).GetField("levelListPanel", bflags).GetValue(inlinePanel) as FlowLayoutPanel;
                Assert(listPanel != null && listPanel.Controls.Count == 4, "4 level cards rendered");

                foreach (Control card in listPanel.Controls)
                {
                    var box = card.Controls.OfType<System.Windows.Forms.Panel>().FirstOrDefault();
                    var lbls = card.Controls.OfType<Label>().ToList();
                    Assert(box != null && box.Visible, "boxHost must be visible");
                    foreach (var lbl in lbls)
                    {
                        if (lbl.Top >= 20)
                            Assert(box.Left >= lbl.Right, "metaLabel must not overlap boxHost (box.Left=" + box.Left + ", lbl.Right=" + lbl.Right + ")");
                    }
                }

                var editorsMap = (Dictionary<int, TextBox>)typeof(ElevationSectionPanel035).GetField("editors", bflags).GetValue(inlinePanel);
                TextBox t2Box = editorsMap[2];
                t2Box.Focus();
                Application.DoEvents();
                t2Box.Text = "3.8";
                Application.DoEvents();

                Assert(inlinePanel.ResultModel.floors[1].ceilingHeight == 3.400m, "Typing 3.8 on TẦNG 2 updates ceilingHeight to 3.400m");
                Assert(inlinePanel.ResultModel.floors[2].ceilingHeight == 3.800m, "Typing 3.8 on TẦNG 2 cascades TẦNG 3 to 3.800m");
                f.Close();
            }
        }

        // 7. TASK-0037: BdgklInputTab.LoadCatalogPipeRules loads the 125 filtered Chon ong tinh toan.xlsx rules cleanly
        {
            var catRules = BdgklInputTab.LoadCatalogPipeRules(null);
            Assert(catRules.Count == 125, "Expected 125 filtered pipe rules, got " + catRules.Count);
            var pr = new PipeRules057 { rows = catRules };
            pr.Validate();
            Assert(catRules.Any(r => r.wire == "CU/PVC 2x(1x1.5)mm2" && r.pipe == "D16"), "CU/PVC 2x(1x1.5)mm2 -> D16");
            Assert(catRules.Any(r => r.wire == "CU/PVC 2x(1x1.5)-E1.5mm2" && r.pipe == "D16"), "CU/PVC 2x(1x1.5)-E1.5mm2 -> D16");
            Assert(catRules.Any(r => r.wire == "CU/PVC/PVC 2x1.5mm2" && r.pipe == "D16"), "CU/PVC/PVC 2x1.5mm2 -> D16");
            Assert(catRules.Any(r => r.wire == "CU/PVC/PVC 2x1.5+E1.5mm2" && r.pipe == "D20"), "CU/PVC/PVC 2x1.5+E1.5mm2 -> D20");
            Assert(catRules.Any(r => r.wire == "Cu/PVC/PVC 4x10" && r.pipe == "D40"), "Cu/PVC/PVC 4x10 -> D40");
            Assert(catRules.Any(r => r.wire == "Cu/XLPE/PVC/DSTA/PVC 3x400 - 35kV" && r.pipe == "HDPE 230/175"), "Cu/XLPE/PVC/DSTA/PVC 3x400 - 35kV -> HDPE 230/175");
        }

        // 8. TASK-0039: DeviceHeightsDialog033 has + Phòng/Sửa tên/Xóa phòng buttons and updates immediately on click to another editor
        {
            var rModel = Floors054.New();
            rModel.floors[0].name = "TẦNG 1";
            rModel.floors[0].ceilingHeight = 3.600m;
            rModel.AddRoom(0, "WC-01");
            using (var rdlg = new DeviceHeightsDialog033(rModel, rModel.floors[0].id, rModel.floors[0].rooms[0].id))
            {
                rdlg.StartPosition = FormStartPosition.Manual;
                rdlg.Location = new Point(-2000, -2000);
                rdlg.ShowInTaskbar = false;
                rdlg.Show();
                rdlg.PerformLayout();
                Application.DoEvents();

                Assert(rdlg.Controls.Find("btnAddRoom039", true).Any(), "btnAddRoom039 present in DeviceHeightsDialog033");
                Assert(rdlg.Controls.Find("btnRenameRoom039", true).Any(), "btnRenameRoom039 present in DeviceHeightsDialog033");
                Assert(rdlg.Controls.Find("btnDeleteRoom039", true).Any(), "btnDeleteRoom039 present in DeviceHeightsDialog033");

                var boxes = rdlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<TextBox>().ToList();
                Assert(boxes.Count >= 2, "At least 2 device editors");
                boxes[0].Focus();
                Application.DoEvents();
                boxes[0].Text = "0.65";
                boxes[1].Focus(); // click/move to another box -> triggers Validating + Validated immediately
                Application.DoEvents();
                Assert(rdlg.ResultModel.Height(rModel.devices[0].id, rModel.floors[0].rooms[0].id) == 0.65m,
                    "Moving focus to another editor commits and refreshes immediately");
                rdlg.Close();
            }
        }

        Console.WriteLine("ALL MANAGED FLOOR & DEVICE HEIGHTS TESTS PASSED (including WinForms render & Codex regressions)!");
        return 0;
    }

    static void RenderFormScreenshot(Floors054 model, string floorId, string roomId, bool matrix, string path)
    {
        using (var dlg = new DeviceHeightsDialog033(model, floorId, roomId))
        {
            dlg.StartPosition = FormStartPosition.Manual;
            dlg.Location = new Point(-2000, -2000);
            dlg.ShowInTaskbar = false;
            dlg.Show();
            dlg.PerformLayout();
            Application.DoEvents();
            if (matrix)
            {
                var matrixBtn = dlg.Controls.Cast<Control>().SelectMany(Flatten).OfType<Button>().FirstOrDefault(b => b.Text == "So sánh các phòng");
                if (matrixBtn != null) { matrixBtn.PerformClick(); Application.DoEvents(); }
            }
            using (var bmp = new Bitmap(dlg.Width, dlg.Height))
            {
                dlg.DrawToBitmap(bmp, new Rectangle(0, 0, dlg.Width, dlg.Height));
                bmp.Save(path, ImageFormat.Png);
            }
            dlg.Close();
        }
    }

    static IEnumerable<Control> Flatten(Control c)
    {
        yield return c;
        foreach (Control child in c.Controls)
            foreach (var nested in Flatten(child))
                yield return nested;
    }

    static TabControl FindTabControl(Control root)
    {
        foreach (Control child in root.Controls)
        {
            var tc = child as TabControl ?? FindTabControl(child);
            if (tc != null) return tc;
        }
        return null;
    }
}
