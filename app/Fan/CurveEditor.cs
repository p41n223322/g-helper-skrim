using GHelper.UI;
using System.Drawing.Drawing2D;

namespace GHelper.Fan;

internal sealed class CurveEditor : Form
{
    sealed class Plot : Panel { public Plot(){DoubleBuffered=true;ResizeRedraw=true;} }
    readonly Plot plot=new(){Dock=DockStyle.Fill,Margin=new Padding(5,8,5,12)};
    readonly ComboBox fan=new(){Name="Fan",DropDownStyle=ComboBoxStyle.DropDownList,Width=100};
    readonly ComboBox library=new(){Name="Presets",Width=210,MaxLength=48};
    readonly NumericUpDown[] temp=new NumericUpDown[8], speed=new NumericUpDown[8];
    sealed class RpmBox : NumericUpDown
    {
        public int FirstStep;
        public override void UpButton()
        {
            if(Value==0) Value=FirstStep; else base.UpButton();
        }
        public override void DownButton()
        {
            if(Value<=FirstStep) Value=0; else base.DownButton();
        }
    }
    readonly Button[] swatches=new Button[4];
    readonly Label status=new(){AutoSize=true,Margin=new Padding(6)};
    readonly Dictionary<AsusFan,byte[]> original, floors;
    readonly Func<AsusFan,int,int> estimate;
    readonly bool clamp;
    readonly Color grid;
    internal Dictionary<AsusFan,byte[]> Draft;
    internal readonly Dictionary<AsusFan,string[]> Colors=CurveDraft.Colors();
    AsusFan Device=>(AsusFan)fan.SelectedItem!;
    byte[] Points=>Draft[Device];
    bool filling;
    int drag=-1;
    Color Ink(int n)=>ColorTranslator.FromHtml(Colors[Device][n]);
    internal CurveEditor(string mode,Dictionary<AsusFan,byte[]> initial,Dictionary<AsusFan,byte[]> floor,
        Func<AsusFan,int,int> rpmEstimate,bool clampGrid,bool enabled,string[] palette)
    {
        original=initial; floors=floor; estimate=rpmEstimate; clamp=clampGrid;
        Draft=initial.ToDictionary(x=>x.Key,x=>x.Value.ToArray());
        Text="Fan curves   /   "+mode;
        StartPosition=FormStartPosition.CenterParent;
        AutoScaleMode=AutoScaleMode.Font; AutoScroll=true;
        ClientSize=new Size(850,616); MinimumSize=new Size(620,450);
        Color C(int i)=>ThemeBook.ColorAt(palette,i);
        BackColor=C(0);ForeColor=C(1);plot.BackColor=C(6);grid=C(7);
        var body=new TableLayoutPanel{Dock=DockStyle.Fill,MinimumSize=new Size(810,560),Padding=new Padding(14),ColumnCount=1,RowCount=6};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<6;i++)body.RowStyles.Add(i==1?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        Controls.Add(body);
        Label Caption(string text)=>new(){Text=text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(5,7,5,7)};
        Button Action(string text,System.Action run)
        {
            var b=new Button{Name=text,Text=text,FlatStyle=FlatStyle.Flat,AutoSize=true,BackColor=C(2),ForeColor=C(1),Padding=new Padding(4,2,4,2)};
            b.FlatAppearance.BorderColor=C(4);
            b.Click+=(_,_)=>{try{run();}catch(Exception ex){status.Text=ex.Message;}};
            return b;
        }
        FlowLayoutPanel Row(params Control[] controls)
        {
            var row=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,Margin=Padding.Empty};
            row.Controls.AddRange(controls);return row;
        }
        foreach(var list in new[]{fan,library}){list.FlatStyle=FlatStyle.Flat;list.BackColor=C(3);list.ForeColor=C(1);list.Margin=new Padding(5,7,5,3);}
        foreach(var f in initial.Keys)fan.Items.Add(f);
        void RefreshNames(){
            string name=library.Text;
            library.Items.Clear();
            if(Directory.Exists(CurveDraft.Folder))
                foreach(var file in Directory.GetFiles(CurveDraft.Folder,"curve-*.json").OrderBy(x=>x))
                    library.Items.Add(Path.GetFileName(file)[6..^5]);
            library.Text=name;
        }
        try{RefreshNames();}catch(Exception ex){status.Text=ex.Message;}
        void ValidateAll(bool changedOnly=false){foreach(var pair in Draft)if(!changedOnly||!pair.Value.SequenceEqual(original[pair.Key]))try{CurveDraft.Validate(pair.Value,d=>estimate(pair.Key,d));}catch(InvalidDataException ex){throw new InvalidDataException(pair.Key+" • "+ex.Message);}}
        body.Controls.Add(Row(Caption(mode),fan,Caption("Preset"),library,
            Action("Load",()=>{Draft=CurveDraft.Load(library.Text,original.Keys);ShowPoints();status.Text="Loaded into preview.";}),
            Action("Save preset",()=>{ValidateAll();CurveDraft.Write(CurveDraft.FileFor(library.Text),Draft);RefreshNames();status.Text="Saved all fans to library.";}),
            Action("Delete",()=>{if(library.SelectedItem is not string name || name!=library.Text)throw new InvalidDataException("Select a saved preset.");
                File.Delete(CurveDraft.FileFor(name));library.Text="";RefreshNames();status.Text="Removed preset.";})),0,0);
        body.Controls.Add(plot,0,1);
        var table=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=9,RowCount=2};
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
        for(int k=0;k<8;k++)table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,12.5f));
        for(int k=0;k<2;k++)table.Controls.Add(Caption(new[]{"Temp °C","RPM"}[k]),0,k);
        for(int k=0;k<8;k++)
        {
            int i=k;
            NumericUpDown Box(bool isTemp)
            {
                NumericUpDown n=isTemp?new NumericUpDown{Maximum=110,Minimum=20}:new RpmBox{Increment=200};
                n.Name=(isTemp?"Temp":"Speed")+i;
                n.Dock=DockStyle.Fill;n.BackColor=C(3);n.ForeColor=C(1);
                n.TextAlign=HorizontalAlignment.Center;n.BorderStyle=BorderStyle.FixedSingle;
                n.ValueChanged+=(_,_)=>
                {
                    if(filling)return;
                    if(isTemp)Points[i]=(byte)n.Value;
                    else
                    {
                        Points[i+8]=DutyFor(i,(int)n.Value);
                        filling=true;
                        n.Value=estimate(Device,Points[i+8]);
                        filling=false;
                    }
                    UpdatePlot();
                };
                return n;
            }
            table.Controls.Add(temp[i]=Box(true),i+1,0);table.Controls.Add(speed[i]=Box(false),i+1,1);

        }
        body.Controls.Add(table,0,2);
        var style=Row();
        for(int k=0;k<4;k++){
            int i=k;
            var b=swatches[i]=Action("",()=>{
                using var picker=new ColorDialog{FullOpen=true,Color=Ink(i)};
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                Colors[Device][i]=ThemeBook.Hex(picker.Color);ShowPoints();
            });
            b.AutoSize=false;b.Size=new Size(30,25);b.AccessibleName="Color "+i;
            style.Controls.Add(b);style.Controls.Add(Caption(new[]{"Curve","Points","Firmware floor","Floor fill"}[i]));
        }
        style.Controls.Add(Action("Save colors",()=>{CurveDraft.Write(CurveDraft.ColorsPath,Colors);status.Text="Saved chart colors for all modes.";}));
        body.Controls.Add(style,0,3);
        body.Controls.Add(status,0,4);
        var apply=Action(enabled?"Save and apply":"Save to mode",()=>{
            ValidateAll(true);CurveDraft.Write(CurveDraft.ColorsPath,Colors);DialogResult=DialogResult.OK;
        });
        apply.FlatAppearance.BorderColor=C(8);
        var cancel=Action("Cancel",()=>DialogResult=DialogResult.Cancel);
        CancelButton=cancel;
        body.Controls.Add(Row(apply,Action("Revert fan",()=>{Draft[Device]=original[Device].ToArray();ShowPoints();}),cancel,
            Caption(enabled?"Apply Fan Curve is on":"Apply Fan Curve is off • saving leaves it off")),0,5);
        fan.SelectedIndexChanged+=(_,_)=>ShowPoints();
        fan.SelectedIndex=0;
        plot.Paint+=PaintPlot;
        plot.MouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            drag=Enumerable.Range(0,8).OrderBy(i=>Distance(i,e.Location)).First();
            if(Distance(drag,e.Location)>18*DeviceDpi/96f){drag=-1;return;}
            plot.Capture=true;
        };
        plot.MouseMove+=(_,e)=>{
            if(drag<0 || !plot.Capture)return;
            int i=drag;
            int lo=i==0?20:Points[i-1]+1,hi=i==7?110:Points[i+1]-1;
            if(clamp){lo=Math.Max(lo,30+i*10);hi=Math.Min(hi,39+i*10);}
            if(lo>hi)return;
            int x=Math.Clamp((int)Math.Round(20+90.0*(e.X-Graph.Left)/Graph.Width),lo,hi);
            int min=Math.Max(i==0?0:Points[i+7],(int)Math.Ceiling((x-70)*1.2));
            int max=i==7?100:Points[i+9];
            if(min>max)return;
            Points[i]=(byte)x;
            Points[i+8]=(byte)Math.Clamp((int)Math.Round(100.0*(Graph.Bottom-e.Y)/Graph.Height),min,max);
            ShowPoints();
        };
        plot.MouseUp+=(_,_)=>{drag=-1;plot.Capture=false;};
        plot.MouseCaptureChanged+=(_,_)=>drag=-1;
    }
    byte DutyFor(int i,int target)
    {
        if(target==0)return 0;
        var current=Points[i+8];
        if(estimate(Device,current)==target)return current;
        // A displayed RPM step can cover several firmware values. Prefer one
        // inside the neighbouring points and temperature floor when possible.
        int low=Math.Max(i==0?0:Points[i+7],(int)Math.Ceiling((Points[i]-70)*1.2));
        if(i==7)low=Math.Max(low,36);
        int high=i==7?100:Points[i+9];
        return (byte)Enumerable.Range(1,100)
            .OrderBy(d=>Math.Abs(estimate(Device,d)-target))
            .ThenByDescending(d=>estimate(Device,d))
            .ThenBy(d=>Math.Max(0,low-d)+Math.Max(0,d-high))
            .ThenBy(d=>d==100?0:d).First();
    }
    void ShowPoints()
    {
        filling=true;
        for(int i=0;i<8;i++)
        {
            temp[i].Value=Math.Clamp((int)Points[i],20,110);
            var box=(RpmBox)speed[i];
            box.Maximum=estimate(Device,100);
            box.FirstStep=estimate(Device,1);
            box.Value=estimate(Device,Math.Min(100,(int)Points[i+8]));
        }
        for(int i=0;i<4;i++){swatches[i].BackColor=Ink(i);swatches[i].Visible=i<2||floors.ContainsKey(Device);}
        filling=false;UpdatePlot();
    }
    void UpdatePlot()
    {

        try{CurveDraft.Validate(Points,d=>estimate(Device,d));status.Text="Preview only  •  Estimated RPM in 200 RPM steps  •  0 = OFF";}
        catch(InvalidDataException ex){status.Text=ex.Message;}
        plot.Invalidate();
    }
    Rectangle Graph=>new(Font.Height*4,Font.Height,Math.Max(1,plot.Width-Font.Height*6),Math.Max(1,plot.Height-Font.Height*3));
    Point At(int x,int y)=>new(Graph.Left+(x-20)*Graph.Width/90,Graph.Bottom-y*Graph.Height/100);
    Point Dot(int i)=>At(Points[i],Points[i+8]);
    double Distance(int i,Point p)=>Math.Sqrt(Math.Pow(Dot(i).X-p.X,2)+Math.Pow(Dot(i).Y-p.Y,2));
    void PaintPlot(object? sender,PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        using var axis=new Pen(grid);

        for(int x=20;x<=110;x+=10){
            var p=At(x,0);g.DrawLine(axis,p,At(x,100));
            TextRenderer.DrawText(g,x+"°",Font,new Point(p.X-Font.Height,p.Y+4),ForeColor);
        }
        for(int y=0;y<=100;y+=Graph.Height>=Font.Height*12?10:20){
            var p=At(20,y);g.DrawLine(axis,p,At(110,y));
            TextRenderer.DrawText(g,y==0?"OFF":estimate(Device,y).ToString(),Font,new Point(2,p.Y-Font.Height/2),ForeColor);
        }
        if(floors.TryGetValue(Device,out var f)&&f.Length>=8){
            var line=Enumerable.Range(0,9).Select(i=>At(30+i*10,f[Math.Min(i,7)])).ToArray();
            using var shade=new SolidBrush(Color.FromArgb(58,Ink(3)));
            using var edge=new Pen(Ink(2),1){DashStyle=DashStyle.Dash};
            g.FillPolygon(shade,line.Append(At(110,0)).Append(At(30,0)).ToArray());g.DrawLines(edge,line);
        }
        using var stroke=new Pen(Ink(0),Math.Max(2,DeviceDpi/40f));
        using var dot=new SolidBrush(Ink(1));
        g.DrawLines(stroke,Enumerable.Range(0,8).Select(Dot).ToArray());
        float r=Math.Max(5,DeviceDpi/18f);
        foreach(var p in Enumerable.Range(0,8).Select(Dot)){
            g.FillEllipse(dot,p.X-r,p.Y-r,2*r,2*r);
            using var outline=new Pen(plot.BackColor,1.5f);
            g.DrawEllipse(outline,p.X-r,p.Y-r,2*r,2*r);
        }
    }
}
