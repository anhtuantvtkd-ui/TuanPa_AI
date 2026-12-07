using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Autodesk.AutoCAD.Runtime;
using CadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Tvxd.Meps;

[assembly: CommandClass(typeof(TestNativeFloors033))]

public sealed class TestNativeFloors033
{
    [CommandMethod("TEST_HEIGHTS_033")]
    public void RunNativeCheck()
    {
        var ed = CadApp.DocumentManager.MdiActiveDocument.Editor;
        try
        {
            var model = Floors054.New();
            model.floors[0].name = "TẦNG 1";
            model.floors[0].ceilingHeight = 3.600m;
            model.AddRoom(0, "Phòng khách");
            model.AddRoom(0, "WC-01");
            var rWc = model.floors[0].rooms[1];
            rWc.ceilingHeight = 2.700m;
            var dOc = model.devices.First(x => x.name == "Ổ CẮM");
            model.SetHeight(dOc.id, null, 0.400m);
            model.SetHeight(dOc.id, rWc.id, 1.350m);

            using (var host = new FloorsUi054(model, id => false))
            {
                host.StartPosition = FormStartPosition.Manual;
                host.Location = new System.Drawing.Point(-2000, -2000);
                host.Size = host.MinimumSize;
                host.ShowInTaskbar = false;
                host.Show();
                Application.DoEvents();

                var floorBtn = host.Controls.OfType<FlowLayoutPanel>()
                    .SelectMany(p => p.Controls.OfType<Button>())
                    .FirstOrDefault(b => b.Name == "btnFloorSection032");
                if (floorBtn != null) throw new InvalidOperationException("Legacy top bar btnFloorSection032 should NOT exist");

                var floorBanner = host.Controls.Find("bannerFloorSection032", true).FirstOrDefault();
                if (floorBanner != null) throw new InvalidOperationException("Legacy bannerFloorSection032 should NOT exist");

                var inlineSection = host.Controls.Find("inlineFloorSection035", true).FirstOrDefault() as ElevationSectionPanel035;
                if (inlineSection == null || !inlineSection.Visible) throw new InvalidOperationException("Missing/hidden inlineFloorSection035 in MẶT CẮT TẦNG tab");

                const BindingFlags bflags = BindingFlags.Instance | BindingFlags.NonPublic;
                var ceilCtrl = typeof(FloorsUi054).GetField("ceilingInput", bflags).GetValue(host) as Control;
                if (ceilCtrl == null || ceilCtrl.Parent == null || ceilCtrl.Parent.Visible)
                    throw new InvalidOperationException("Old redundant ceilingBar must be hidden when inlineFloorSection035 is attached");

                var listPanel = typeof(ElevationSectionPanel035).GetField("levelListPanel", bflags).GetValue(inlineSection) as FlowLayoutPanel;
                if (listPanel == null || listPanel.Controls.Count == 0)
                    throw new InvalidOperationException("Missing level cards in inlineFloorSection035");
                foreach (Control card in listPanel.Controls)
                {
                    var box = card.Controls.OfType<System.Windows.Forms.Panel>().FirstOrDefault();
                    if (box == null || !box.Visible)
                        throw new InvalidOperationException("Input boxHost missing/hidden in host");
                    foreach (var lbl in card.Controls.OfType<Label>())
                    {
                        if (lbl.Top >= 20 && box.Left < lbl.Right)
                            throw new InvalidOperationException("metaLabel overlaps boxHost in host (box.Left=" + box.Left + ", lbl.Right=" + lbl.Right + ")");
                    }
                }
                using (var bmp = new System.Drawing.Bitmap(host.Width, host.Height))
                {
                    host.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, host.Width, host.Height));
                    bmp.Save(@"D:\TuanPa_AI\TEST\demo-cao-do-thiet-bi\winforms-host-v29.png", System.Drawing.Imaging.ImageFormat.Png);
                }

                var splitHost = host.Controls.OfType<SplitContainer>().FirstOrDefault();
                if (splitHost == null || !splitHost.Panel1Collapsed)
                    throw new InvalidOperationException("Legacy left tree panel (Panel1) must be collapsed");

                var bottomHost = host.Controls.OfType<FlowLayoutPanel>().FirstOrDefault(p => p.Dock == DockStyle.Bottom);
                if (bottomHost != null && bottomHost.Visible)
                    throw new InvalidOperationException("Legacy bottom bar must be hidden");

                foreach (var btnName in new[] { "btnAddFloor038", "btnDeleteFloor038", "btnOpenTemplate038", "btnSaveTemplate038", "btnSaveDwg038" })
                {
                    var b = inlineSection.Controls.Find(btnName, true).FirstOrDefault() as Button;
                    if (b == null || !b.Visible) throw new InvalidOperationException("Missing/hidden inline button: " + btnName);
                }

                var banner = host.Controls.Find("bannerDeviceHeights033", true).FirstOrDefault();
                if (banner != null) throw new InvalidOperationException("Legacy bannerDeviceHeights033 should NOT exist");
                var devTopBtn = host.Controls.Find("btnDeviceHeights033", true).FirstOrDefault();
                if (devTopBtn != null) throw new InvalidOperationException("Legacy btnDeviceHeights033 should NOT exist");

                var inlineDevice = host.Controls.Find("inlineDeviceHeights033", true).FirstOrDefault() as DeviceHeightsPanel033;
                if (inlineDevice == null) throw new InvalidOperationException("Missing inlineDeviceHeights033 in CAO ĐỘ THIẾT BỊ tab");
                var deviceTab = inlineDevice.Parent as TabPage;
                if (deviceTab == null || deviceTab.Controls.Count != 1)
                    throw new InvalidOperationException("CAO ĐỘ THIẾT BỊ tab must contain only inlineDeviceHeights033 (legacy core removed)");

                var tabCtrl = deviceTab.Parent as TabControl;
                if (tabCtrl != null)
                {
                    tabCtrl.SelectedTab = deviceTab;
                    Application.DoEvents();
                    if (!inlineDevice.Visible) throw new InvalidOperationException("inlineDeviceHeights033 must be visible when CAO ĐỘ THIẾT BỊ tab is selected");
                    using (var bmpDev = new System.Drawing.Bitmap(host.Width, host.Height))
                    {
                        host.DrawToBitmap(bmpDev, new System.Drawing.Rectangle(0, 0, host.Width, host.Height));
                        bmpDev.Save(@"D:\TuanPa_AI\TEST\demo-cao-do-thiet-bi\winforms-device-tab-v40.png", System.Drawing.Imaging.ImageFormat.Png);
                    }
                    // Verify invalid edit blocks tab switch and valid edit syncs to inlineSection on tab switch
                    const BindingFlags dflags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var edMap = (System.Collections.Generic.Dictionary<string, TextBox>)typeof(DeviceHeightsPanel033)
                        .GetField("editorBoxes", dflags).GetValue(inlineDevice);
                    var ocBox = edMap[dOc.id];
                    ocBox.Text = "1+2";
                    tabCtrl.SelectedIndex = 0;
                    Application.DoEvents();
                    if (tabCtrl.SelectedTab != deviceTab)
                        throw new InvalidOperationException("Invalid edit in inlineDeviceHeights033 must block tab switch");
                    ocBox.Text = "0,450";
                    tabCtrl.SelectedIndex = 0;
                    Application.DoEvents();
                    if (tabCtrl.SelectedTab == deviceTab)
                        throw new InvalidOperationException("Valid edit in inlineDeviceHeights033 should allow tab switch");
                    if (inlineSection.ResultModel.Height(dOc.id, null) != 0.450m)
                        throw new InvalidOperationException("Edited device height 0.450m did not sync to inlineFloorSection035 on tab switch");
                    // Restore 0.400m
                    tabCtrl.SelectedTab = deviceTab;
                    Application.DoEvents();
                    edMap = (System.Collections.Generic.Dictionary<string, TextBox>)typeof(DeviceHeightsPanel033)
                        .GetField("editorBoxes", dflags).GetValue(inlineDevice);
                    edMap[dOc.id].Text = "0,400";
                    tabCtrl.SelectedIndex = 0;
                    Application.DoEvents();
                }

                var specTab = host.Controls.Find("BdgklInputTab", true).FirstOrDefault();
                if (specTab != null) throw new InvalidOperationException("Legacy BdgklInputTab should NOT exist on FloorsUi054");

                // Exercise pending host grid edit + shared bridge CommitAndReadHost -> ApplyHostResult while host remains open
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var datumBox = (TextBox)typeof(FloorsUi054).GetField("datum", flags).GetValue(host);
                datumBox.Text = "0.25";
                var bridge = typeof(ElevationSection032).Assembly.GetType("Tvxd.Meps.FloorsHostBridge034");
                var readArgs = new object[] { host, null, 0, null };
                bool committed = (bool)bridge.GetMethod("CommitAndReadHost").Invoke(null, readArgs);
                if (!committed) throw new InvalidOperationException("CommitAndReadHost failed");
                var copied = (Floors054)readArgs[1];
                if (copied.datum != 0.25m) throw new InvalidOperationException("Host pending datum 0.25 not captured");

                copied.datum = 0.50m;
                bridge.GetMethod("ApplyHostResult").Invoke(null, new object[] { host, copied, 0, rWc.id, "NATIVE SYNC OK" });
                if (!host.Visible) throw new InvalidOperationException("ApplyHostResult closed INPUT BKL unexpectedly");
                if (datumBox.Text != "0.50" && datumBox.Text != "0.5") throw new InvalidOperationException("Host datum not synced: " + datumBox.Text);
                if (inlineSection.ResultModel.datum != 0.50m) throw new InvalidOperationException("Inline floor section did not sync datum=0.50 from host");

                using (var dlg = new DeviceHeightsDialog033(copied, copied.floors[0].id, rWc.id))
                {
                    dlg.CreateControl();
                    var roundTrip = Floors054.Decode(dlg.ResultModel.Encode());
                    if (roundTrip.Height(dOc.id, rWc.id) != 1.350m || roundTrip.Height(dOc.id, copied.floors[0].rooms[0].id) != 0.400m)
                        throw new InvalidOperationException("Per-room height round-trip mismatch");
                }
                host.Close();
            }

            // Native Regression 1: Inline edit -> Validating -> LƯU VÀO DWG must NOT be overwritten by stale ceilingBar,
            // and untouched 4-decimal ceiling (3.6005m) must NOT be rounded on Save.
            var saveModel = Floors054.New();
            saveModel.floors[0].name = "TẦNG 1";
            saveModel.floors[0].ceilingHeight = 3.6005m;
            saveModel.Insert(0, "TẦNG 2", 3.6005m);
            saveModel.floors[1].ceilingHeight = 3.600m;
            saveModel.AddRoom(0, "WC-01");
            var wcId = saveModel.floors[0].rooms[0].id;
            saveModel.floors[0].rooms[0].ceilingHeight = 2.700m;

            using (var host2 = new FloorsUi054(saveModel, id => false))
            {
                host2.StartPosition = FormStartPosition.Manual;
                host2.Location = new System.Drawing.Point(-2000, -2000);
                host2.ShowInTaskbar = false;
                host2.Show();
                Application.DoEvents();

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var inline2 = host2.Controls.Find("inlineFloorSection035", true).FirstOrDefault() as ElevationSectionPanel035;
                if (inline2 == null) throw new InvalidOperationException("Missing inlineFloorSection035 in host2");

                // Verify room selection preserved when focusing same-floor inline editor & hitting Enter
                var tree2 = (TreeView)typeof(FloorsUi054).GetField("tree", flags).GetValue(host2);
                tree2.SelectedNode = tree2.Nodes[0].Nodes[0]; // WC-01
                Application.DoEvents();

                var floor2Box = FindTaggedBox(inline2, 2);
                if (floor2Box == null) throw new InvalidOperationException("Missing TẦNG 2 inline textbox");

                // First test focus same-floor box (Tag 1) while WC-01 selected -> RoomId must remain WC-01!
                var floor1Box = FindTaggedBox(inline2, 1);
                floor1Box.Focus();
                Application.DoEvents();
                var curRoom = (string)typeof(FloorsUi054).GetMethod("RoomId", flags).Invoke(host2, null);
                if (curRoom != wcId) throw new InvalidOperationException("Focusing same-floor inline editor cleared active room selection");
                floor1Box.Text = "3,7005";
                typeof(Control).GetMethod("OnKeyDown", flags).Invoke(floor1Box, new object[] { new KeyEventArgs(Keys.Enter) });
                var curRoomAfterEnter = (string)typeof(FloorsUi054).GetMethod("RoomId", flags).Invoke(host2, null);
                var ceilingRoomAfterEnter = typeof(FloorsUi054).GetField("ceilingRoomId", flags).GetValue(host2) as string;
                if (curRoomAfterEnter != wcId || ceilingRoomAfterEnter != wcId)
                    throw new InvalidOperationException("Pressing Enter on same-floor inline editor lost WC-01 ceilingBar target");
                // Restore 3.6005m via Enter, then trigger host datum.Validated -> RefreshTree() -> RefreshCeiling()
                // while TẦNG 1 (3.6005m) is selected, verifying ceilingInput keeps full 4-decimal precision.
                floor1Box.Text = "3,6005";
                typeof(Control).GetMethod("OnKeyDown", flags).Invoke(floor1Box, new object[] { new KeyEventArgs(Keys.Enter) });
                tree2.SelectedNode = tree2.Nodes[0];
                Application.DoEvents();
                var datumBox2 = (TextBox)typeof(FloorsUi054).GetField("datum", flags).GetValue(host2);
                datumBox2.Text = "0.25";
                typeof(Control).GetMethod("OnValidated", flags).Invoke(datumBox2, new object[] { EventArgs.Empty });
                Application.DoEvents();
                var ceilInput2 = (TextBox)typeof(FloorsUi054).GetField("ceilingInput", flags).GetValue(host2);
                if (ceilInput2.Text != "3.6005")
                    throw new InvalidOperationException("RefreshTree/RefreshCeiling after datum edit rounded selected ceilingInput to: " + ceilInput2.Text);
                ceilInput2.Text = "3.6";
                typeof(Control).GetMethod("OnKeyDown", flags).Invoke(ceilInput2, new object[] { new KeyEventArgs(Keys.Escape) });
                if (ceilInput2.Text != "3.6005")
                    throw new InvalidOperationException("Escape on ceilingInput after typing rounded '3.6' failed to restore 3.6005: " + ceilInput2.Text);

                // Native Regression 3 (TASK-0038): - XÓA TẦNG deletes selected empty floor and updates model + host
                var delModel = Floors054.New();
                delModel.floors[0].name = "TẦNG 1";
                delModel.floors[0].ceilingHeight = 3.600m;
                delModel.Insert(0, "TẦNG 2", 3.600m);
                delModel.floors[1].ceilingHeight = 3.600m;
                using (var host5 = new FloorsUi054(delModel, id => false))
                {
                    host5.StartPosition = FormStartPosition.Manual;
                    host5.Location = new System.Drawing.Point(-2000, -2000);
                    host5.ShowInTaskbar = false;
                    host5.Show();
                    Application.DoEvents();

                    var inline5 = host5.Controls.Find("inlineFloorSection035", true).FirstOrDefault() as ElevationSectionPanel035;
                    var delBtn5 = inline5.Controls.Find("btnDeleteFloor038", true).FirstOrDefault() as Button;
                    if (delBtn5 == null) throw new InvalidOperationException("Missing btnDeleteFloor038");
                    delBtn5.PerformClick();
                    Application.DoEvents();

                    if (inline5.ResultModel.floors.Count != 1)
                        throw new InvalidOperationException("btnDeleteFloor038 should delete selected floor (remaining=" + inline5.ResultModel.floors.Count + ")");
                    host5.Close();
                }

                // Edit TẦNG 2 inline box to 3,800 WITHOUT pressing Enter, then click LƯU VÀO DWG directly
                host2.Activate();
                floor2Box = FindTaggedBox(inline2, 2);
                if (floor2Box == null) throw new InvalidOperationException("Missing TẦNG 2 inline textbox after datum refresh");
                floor2Box.Focus();
                Application.DoEvents();
                floor2Box.Text = "3,800";
                    var saveDwgBtn = inline2.Controls.Find("btnSaveDwg038", true).FirstOrDefault() as Button;
                if (saveDwgBtn == null) throw new InvalidOperationException("Missing btnSaveDwg038");
                saveDwgBtn.Focus();
                Application.DoEvents();
                typeof(Control).GetMethod("OnClick", flags).Invoke(saveDwgBtn, new object[] { EventArgs.Empty });
                Application.DoEvents();
                string lastTpl = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TVXD", "MEPS060", "LAST_INPUT.meps-input.json");
                if (!System.IO.File.Exists(lastTpl))
                    throw new InvalidOperationException("LƯU VÀO DWG did not auto-save LAST_INPUT.meps-input.json");
                if (host2.Result == null)
                {
                    var st = typeof(FloorsUi054).GetField("status", flags).GetValue(host2) as Label;
                    bool vc = host2.ValidateChildren();
                    bool ci = (bool)typeof(FloorsUi054).GetMethod("CommitInputs", flags).Invoke(host2, null);
                    throw new InvalidOperationException("LƯU VÀO DWG did not produce Result (vc=" + vc + ", ci=" + ci + ", status=" + (st == null ? "" : st.Text) + ", DialogResult=" + host2.DialogResult + ")");
                }
                if (host2.Result.floors[0].ceilingHeight != 3.6005m)
                    throw new InvalidOperationException("Untouched 4-decimal ceiling was rounded on Save: " + host2.Result.floors[0].ceilingHeight);
                if (host2.Result.floors[1].ceilingHeight != 3.800m)
                    throw new InvalidOperationException("Inline edit 3,800 before Save was overwritten by ceilingBar: " + host2.Result.floors[1].ceilingHeight);
                if (host2.Result.floors[0].rooms[0].ceilingHeight != 2.700m)
                    throw new InvalidOperationException("Room WC-01 ceiling lost on Save");
            }

            // Native Regression 2 (TASK-0037): CHỌN ỐNG auto-loads BDGKL catalog when pipeDefaultsPath doesn't exist,
            // and NẠP QUY CÁCH BDGKL merges missing rows when an existing custom pipeDefaultsPath is present.
            string tempPipeFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "test_pipes_037_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                using (var host3 = new FloorsUi054(saveModel, id => false, tempPipeFile))
                {
                    host3.StartPosition = FormStartPosition.Manual;
                    host3.Location = new System.Drawing.Point(-2000, -2000);
                    host3.ShowInTaskbar = false;
                    host3.Show();
                    Application.DoEvents();

                    var pipeView = host3.Controls.Find("pipeGridView041", true).FirstOrDefault() as DataGridView;
                    if (pipeView == null || pipeView.Rows.Count < 125)
                        throw new InvalidOperationException("CHỌN ỐNG should auto-load >= 125 BDGKL rows when file missing (got " + (pipeView == null ? -1 : pipeView.Rows.Count) + ")");
                    var tabs3 = host3.Controls.OfType<SplitContainer>().SelectMany(s => s.Panel2.Controls.OfType<TabControl>()).FirstOrDefault();
                    var pipeTab3 = host3.Controls.Find("pipeRules057", true).FirstOrDefault() as TabPage;
                    if (pipeTab3 == null || pipeTab3.Controls.Count != 1 || pipeTab3.Controls[0].Name != "inlinePipeRules041")
                        throw new InvalidOperationException("pipeRules057 must contain only inlinePipeRules041");
                    if (tabs3 != null && pipeTab3 != null) { tabs3.SelectedTab = pipeTab3; Application.DoEvents(); }
                    using (var bmp = new System.Drawing.Bitmap(host3.Width, host3.Height))
                    {
                        host3.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, host3.Width, host3.Height));
                        bmp.Save(@"D:\TuanPa_AI\TEST\demo-cao-do-thiet-bi\winforms-pipe-tab-v41.png", System.Drawing.Imaging.ImageFormat.Png);
                    }
                    host3.Close();
                }

                var custom = new PipeRules057();
                custom.rows.Add(new PipeRule057 { wire = "CU/PVC 2x(1x1.5)mm2", pipe = "D20" }); // custom override
                PipeRules057.Save(tempPipeFile, custom, null);

                using (var host4 = new FloorsUi054(saveModel, id => false, tempPipeFile))
                {
                    host4.StartPosition = FormStartPosition.Manual;
                    host4.Location = new System.Drawing.Point(-2000, -2000);
                    host4.ShowInTaskbar = false;
                    host4.Show();
                    Application.DoEvents();

                    var pipeView4 = host4.Controls.Find("pipeGridView041", true).FirstOrDefault() as DataGridView;
                    if (pipeView4 == null || pipeView4.Rows.Count != 1)
                        throw new InvalidOperationException("Existing custom pipe file should keep 1 row on open");

                    var tabs4 = host4.Controls.OfType<SplitContainer>().SelectMany(s => s.Panel2.Controls.OfType<TabControl>()).FirstOrDefault();
                    var pipeTab4 = host4.Controls.Find("pipeRules057", true).FirstOrDefault() as TabPage;
                    if (tabs4 != null && pipeTab4 != null) { tabs4.SelectedTab = pipeTab4; Application.DoEvents(); }

                    var loadBtn = host4.Controls.Find("btnLoadBdgklPipes037", true).FirstOrDefault() as Button;
                    if (loadBtn == null)
                        throw new InvalidOperationException("Missing btnLoadBdgklPipes037");
                    loadBtn.PerformClick();
                    Application.DoEvents();

                    if (pipeView4.Rows.Count < 125)
                        throw new InvalidOperationException("Merge from BDGKL should yield >= 125 unique rows (got " + pipeView4.Rows.Count + ")");
                    if (!object.Equals(pipeView4.Rows[0].Cells[2].Value, "D20"))
                        throw new InvalidOperationException("Existing custom override D20 should be preserved during merge");

                    var saveBtn4 = host4.Controls.Find("btnSavePipes041", true).FirstOrDefault() as Button;
                    if (saveBtn4 == null) throw new InvalidOperationException("Missing btnSavePipes041");
                    saveBtn4.PerformClick();
                    Application.DoEvents();

                    var hostGrid4 = (DataGridView)typeof(FloorsUi054).GetField("pipes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host4);
                    if (hostGrid4 == null || hostGrid4.Rows.Count != pipeView4.Rows.Count)
                        throw new InvalidOperationException("Host pipes grid count mismatch after save");
                    host4.Close();
                }
            }
            finally
            {
                if (System.IO.File.Exists(tempPipeFile)) System.IO.File.Delete(tempPipeFile);
                if (System.IO.File.Exists(tempPipeFile + ".bak")) System.IO.File.Delete(tempPipeFile + ".bak");
                if (System.IO.File.Exists(tempPipeFile + ".lock")) System.IO.File.Delete(tempPipeFile + ".lock");
            }

            ed.WriteMessage("\nNATIVE_TEST_033_PASS: FloorsUi054 + BdgklInputTab + DeviceHeightsDialog033 verified inside AutoCAD 2021.\n");
        }
        catch (System.Exception ex)
        {
            ed.WriteMessage("\nNATIVE_TEST_033_FAIL: " + ex.ToString() + "\n");
        }
    }

    private static TextBox FindTaggedBox(Control root, int tag)
    {
        if (root == null) return null;
        var tb = root as TextBox;
        if (tb != null && object.Equals(tb.Tag, tag)) return tb;
        foreach (Control c in root.Controls)
        {
            var found = FindTaggedBox(c, tag);
            if (found != null) return found;
        }
        return null;
    }

    private static Button FindButtonByText(Control root, string text)
    {
        if (root == null) return null;
        var btn = root as Button;
        if (btn != null && btn.Text == text) return btn;
        foreach (Control c in root.Controls)
        {
            var found = FindButtonByText(c, text);
            if (found != null) return found;
        }
        return null;
    }
}
