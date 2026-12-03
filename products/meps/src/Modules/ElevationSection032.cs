using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Tvxd.Meps {
    public sealed class ElevationSection032 : Form {
        readonly Floors054 model;
        readonly DataGridView rows = new DataGridView();
        readonly System.Windows.Forms.Panel diagram = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, AutoScroll = true };
        readonly System.Windows.Forms.Panel paper = new System.Windows.Forms.Panel { BackColor = Color.White };
        readonly Color teal = Color.FromArgb(0,126,119);
        static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
        static string LabelValue(decimal v) { return v == 0 ? "±0,000" : v.ToString("+0.000;-0.000", Vi); }

        public static void Attach(FloorsUi054 host) {
            var bar = host.Controls.OfType<FlowLayoutPanel>().FirstOrDefault(p => p.Controls.OfType<Button>().Any(b => b.Text == "LƯU MẪU"));
            if (bar == null) return;
            var open = new Button { Text = "CAO ĐỘ TẦNG", AutoSize = true };
            bar.Controls.Add(open);
            open.Click += delegate {
                try {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var type = typeof(FloorsUi054);
                    if (!host.ValidateChildren() || !(bool)type.GetMethod("CommitInputs",flags).Invoke(host,null)) return;
                    var live = (Floors054)type.GetField("data",flags).GetValue(host);
                    var copy = live.Clone();
                    copy.datum = Floors054.Number(((TextBox)type.GetField("datum",flags).GetValue(host)).Text);
                    using (var editor = new ElevationSection032(copy)) {
                        if (editor.ShowDialog(host) != DialogResult.OK) return;
                        host.Result = copy;
                        host.DialogResult = DialogResult.OK;
                        host.Close();
                    }
                } catch (Exception ex) { MessageBox.Show(host,ex.GetBaseException().Message,"Cao độ tầng"); }
            };
        }

        public ElevationSection032(Floors054 copy) {
            model = copy;
            Text = "INPUT BKL  /  Cao độ tầng";
            Size = new Size(950,585); MinimumSize = new Size(700,400);
            StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI",9);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount=2, RowCount=3, Padding=new Padding(10) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,44)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,56));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); layout.RowStyles.Add(new RowStyle(SizeType.Percent,100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute,37));
            layout.Controls.Add(new Label {Text="Nhập cốt so với mốc chuẩn (m)",AutoSize=true},0,0);
            layout.Controls.Add(new Label {Text="Mặt cắt · mốc cao độ (m)",AutoSize=true},1,0);
            rows.Dock=DockStyle.Fill; rows.AllowUserToAddRows=false; rows.AllowUserToDeleteRows=false; rows.AllowUserToResizeRows=false;
            rows.RowHeadersVisible=false; rows.MultiSelect=false; rows.BackgroundColor=Color.White; rows.RowTemplate.Height=26;
            rows.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
            rows.Columns.Add("level","Mốc cao độ"); rows.Columns.Add("elevation","Cốt (m)");
            rows.Columns[0].ReadOnly=true;
            foreach(DataGridViewColumn c in rows.Columns)c.SortMode=DataGridViewColumnSortMode.NotSortable;
            rows.Rows.Add("Sàn "+model.floors[0].name,LabelValue(model.datum));
            var floors=model.Elevations();
            for(int i=0;i<floors.Length;i++){
                var f=model.floors[i];
                rows.Rows.Add("Trần "+f.name,f.ceilingHeight.HasValue?LabelValue(floors[i]+f.ceilingHeight.Value):"");
            }
            diagram.Controls.Add(paper);
            diagram.Resize+=delegate{ResizePaper();}; paper.Paint+=Draw;
            rows.CellEndEdit+=delegate{paper.Invalidate();};
            rows.SelectionChanged+=delegate{paper.Invalidate();};
            paper.MouseClick+=delegate(object sender,MouseEventArgs e){
                int index=rows.Rows.Count-1-(e.Y-8)/Pitch();
                if(e.Y>=8 && index>=0 && index<rows.Rows.Count)rows.CurrentCell=rows.Rows[index].Cells[1];
            };
            layout.Controls.Add(rows,0,1);layout.Controls.Add(diagram,1,1);
            var actions=new FlowLayoutPanel { Dock=DockStyle.Fill };
            var add=new Button{Text="+ Thêm tầng",Width=92,Height=27};var save=new Button{Text="Lưu",Width=62,Height=27,BackColor=teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            add.Click+=delegate{AddFloor();};save.Click+=delegate{try{Apply();DialogResult=DialogResult.OK;}catch(Exception e){MessageBox.Show(this,e.Message,Text);}};
            actions.Controls.Add(add);actions.Controls.Add(save);layout.Controls.Add(actions,0,2);Controls.Add(layout);
        }

        decimal? Read(int i){
            string s=Convert.ToString(rows[1,i].Value).Trim();
            if(s=="")return null;
            if(s=="±0,000")return 0m;
            return Floors054.Number(s);
        }
        void Apply(){
            if(!rows.EndEdit())throw new InvalidOperationException("Kết thúc nhập cốt trước khi lưu.");
            var candidate=model.Clone();
            candidate.datum=Read(0)??throwMissing();
            var floors=candidate.Elevations();
            for(int i=0;i<floors.Length;i++){
                decimal? abs=Read(i+1);
                if(abs.HasValue && abs.Value<floors[i])throw new InvalidOperationException("Cốt trần thấp hơn sàn "+candidate.floors[i].name);
                candidate.floors[i].ceilingHeight=abs-floors[i];
            }
            candidate.Validate();model.datum=candidate.datum;model.floors=candidate.floors;
        }
        static decimal throwMissing(){throw new InvalidOperationException("Nhập cốt sàn chuẩn.");}
        void AddFloor(){
            using(var f=new Form{Text="Thêm tầng",ClientSize=new Size(360,115),StartPosition=FormStartPosition.CenterParent}){
                var name=new TextBox{Left=168,Top=10,Width=172,Text="TẦNG "+(model.floors.Count+1)};
                var baseZ=new TextBox{Left=168,Top=40,Width=172};
                var ok=new Button{Text="Thêm",Left=268,Top=77,DialogResult=DialogResult.OK};
                f.Controls.AddRange(new Control[]{new Label{Text="Tên tầng",Left=10,Top=12},name,new Label{Text="Cốt sàn tầng mới (m)",Left=10,Top=43,Width=155},baseZ,ok});f.AcceptButton=ok;
                if(f.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    Apply();decimal rise=Floors054.Number(baseZ.Text)-model.Elevations().Last();
                    model.Insert(model.floors.Count-1,name.Text,rise);
                    int r=rows.Rows.Add("Trần "+model.floors.Last().name,"");rows.CurrentCell=rows[1,r];ResizePaper();
                }catch(Exception e){MessageBox.Show(this,e.Message,Text);}
            }
        }
        int Pitch(){return Math.Max(28,Math.Min(60,(diagram.ClientSize.Height-16)/Math.Max(1,rows.Rows.Count)));}
        void ResizePaper(){paper.Size=new Size(Math.Max(200,diagram.ClientSize.Width-20),16+Pitch()*rows.Rows.Count);paper.Invalidate();}
        void Draw(object sender,PaintEventArgs e){
            int pitch=Pitch(),width=paper.Width;
            for(int i=0;i<rows.Rows.Count;i++){
                int y=8+(rows.Rows.Count-1-i)*pitch;
                bool selected=rows.CurrentCell!=null && rows.CurrentCell.RowIndex==i;
                if(selected)e.Graphics.FillRectangle(Brushes.Honeydew,0,y,width,pitch);
                int lineEnd=width/3;
                using(var pen=new Pen(selected?teal:Color.SlateGray)){if(i>0)pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;e.Graphics.DrawLine(pen,10,y+pitch/2,lineEnd,y+pitch/2);}
                var style=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(e.Graphics,Convert.ToString(rows[0,i].Value),Font,new Rectangle(lineEnd+4,y,width-lineEnd-102,pitch),Color.MidnightBlue,style);
                string v=Convert.ToString(rows[1,i].Value);TextRenderer.DrawText(e.Graphics,v==""?"Chưa nhập":v+" m",Font,new Rectangle(width-97,y,94,pitch),selected?teal:Color.MidnightBlue,style|TextFormatFlags.Right);
            }
        }
    }
}
