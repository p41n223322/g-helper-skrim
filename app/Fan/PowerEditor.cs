using GHelper.UI;

namespace GHelper.Fan;

internal sealed record PowerField(string Key,string Caption,string Unit,int Min,int Max,int Value,int Step=1);

// Numeric entries are display values, including the GPU base watts.
// Presets are deliberately independent of the mode and its enable switches.
internal sealed class PowerEditor : Form
{
    internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"GHelper","PowerPresets");
    readonly Dictionary<string,NumericUpDown> boxes=new();
    internal Dictionary<string,int> Values=>boxes.ToDictionary(p=>p.Key,p=>(int)p.Value.Value);

    internal static void Validate(PowerField[] fields,Dictionary<string,int> values)
    {
        if(!values.Keys.ToHashSet().SetEquals(fields.Select(f=>f.Key)))
            throw new InvalidDataException("This preset uses different controls.");
        foreach(var f in fields)
        {
            int v=values[f.Key];
            if(v<f.Min || v>f.Max || (v!=f.Value && v%f.Step!=0))
                throw new InvalidDataException($"{f.Caption} needs {f.Min} to {f.Max} {f.Unit} in steps of {f.Step}.");
        }
        int last=int.MinValue;
        foreach(string key in new[]{"CPU","Total","Slow","Fast"})
            if(values.TryGetValue(key,out int next))
            {
                if(next<last)throw new InvalidDataException("Keep the sustained limit at or below boost limits, and CPU at or below platform power.");
                last=next;
            }
    }

    internal PowerEditor(string section,string mode,PowerField[] fields,string[] colors,string action,string note)
    {
        Text=$"{section}   /   {mode}";
        StartPosition=FormStartPosition.CenterParent;
        AutoScaleMode=AutoScaleMode.Font;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Padding=new Padding(14);
        Color C(int i)=>ThemeBook.ColorAt(colors,i);
        BackColor=C(0);ForeColor=C(1);
        var body=new TableLayoutPanel{Location=new Point(Padding.Left,Padding.Top),AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=4,RowCount=0,Margin=Padding.Empty};
        Controls.Add(body);
        var status=new Label{AutoSize=true,MaximumSize=new Size(460,0),Margin=new Padding(3,10,3,10),Text=note,Name="Notice"};
        var name=new ComboBox{Name="Presets",AccessibleName="Preset name",Margin=new Padding(3,8,3,3),Width=180,MaxLength=48,FlatStyle=FlatStyle.Flat,BackColor=C(3),ForeColor=C(1)};
        string folder=Path.Combine(Folder,section);
        string FileName()=>Path.Combine(folder,Path.GetFileName(CurveDraft.FileFor(name.Text)));
        void ListNames()
        {
            string saved=name.Text;
            name.Items.Clear();
            if(Directory.Exists(folder))
                foreach(var path in Directory.GetFiles(folder,"curve-*.json").OrderBy(p=>p))
                    name.Items.Add(Path.GetFileName(path)[6..^5]);
            name.Text=saved;
        }
        Button ButtonFor(string title,Action click)
        {
            var b=new Button{Text=title,Name=title,AutoSize=true,BackColor=C(2),ForeColor=C(1),FlatStyle=FlatStyle.Flat,Padding=new Padding(3)};
            b.FlatAppearance.BorderColor=C(4);
            b.Click+=(_,_)=>{try{click();}catch(Exception ex){status.Text=ex.Message;}};
            return b;
        }
        void Wide(Control c)
        {
            int r=body.RowCount++;
            body.Controls.Add(c,0,r);body.SetColumnSpan(c,4);
        }
        Label Caption(string text)=>new(){Text=text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(3,8,10,8)};
        FlowLayoutPanel Row(params Control[] controls)
        {
            var p=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
            p.Controls.AddRange(controls);return p;
        }
        Wide(Row(name,ButtonFor("Load",()=>{
            var data=CurveDraft.Read<Dictionary<string,int>>(FileName());
            Validate(fields,data);
            foreach(var pair in data)boxes[pair.Key].Value=pair.Value;
            status.Text="Loaded into preview. "+note;
        }),ButtonFor("Save preset",()=>{
            var data=Values;Validate(fields,data);
            CurveDraft.Write(FileName(),data);ListNames();status.Text="Preset saved. Mode unchanged.";
        }),ButtonFor("Delete",()=>{
            if(name.SelectedItem is not string selected || selected!=name.Text)throw new InvalidDataException("Select a saved preset.");
            File.Delete(FileName());name.Text="";ListNames();status.Text="Preset removed.";
        })));
        int header=body.RowCount++;
        int col=0;
        foreach(string title in new[]{"Setting","Current","New","Range"}){var h=Caption(title);h.ForeColor=C(8);body.Controls.Add(h,col++,header);}
        foreach(var f in fields)
        {
            int r=body.RowCount++;
            var input=new NumericUpDown{Name=f.Key,AccessibleName=f.Caption,Minimum=f.Min,Maximum=f.Max,Increment=f.Step,Value=f.Value,
                TextAlign=HorizontalAlignment.Right,Width=82,Anchor=AnchorStyles.Right,BackColor=C(3),ForeColor=C(1)};
            boxes.Add(f.Key,input);
            body.Controls.Add(Caption(f.Caption),0,r);
            body.Controls.Add(Caption(f.Key=="Clock"&&f.Value==f.Max?"Default":$"{f.Value} {f.Unit}"),1,r);
            body.Controls.Add(input,2,r);
            body.Controls.Add(Caption($"{f.Min} … {f.Max} {f.Unit}"),3,r);
        }
        Wide(status);
        var apply=ButtonFor(action,()=>{Validate(fields,Values);DialogResult=DialogResult.OK;});
        apply.FlatAppearance.BorderColor=C(8);
        var cancel=ButtonFor("Cancel",()=>DialogResult=DialogResult.Cancel);
        CancelButton=cancel;
        Wide(Row(apply,ButtonFor("Reset edits",()=>{foreach(var f in fields)boxes[f.Key].Value=f.Value;status.Text=note;}),cancel));
        ListNames();
    }
}
