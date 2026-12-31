namespace GHelper.UI;

internal sealed class ThemeEditor : Form
{
    readonly ListBox windows=new(){Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
    readonly Label title=new(){AutoSize=true};
    readonly TextBox[] hex=new TextBox[ThemeBook.Names.Length];
    readonly Button[] swatches=new Button[ThemeBook.Names.Length];
    readonly Panel preview=new(){Dock=DockStyle.Fill,Margin=new Padding(8)};
    readonly Label message=new(){AutoSize=true,Margin=new Padding(4,8,4,0)};
    readonly string[] keys=ThemeBook.Windows.Keys.ToArray();
    string[] draft=ThemeBook.Default;
    int index=-1;
    bool updating,dirty;
    string Key=>keys[index];

    internal static void Open(RForm owner,string key)
    {
        using var editor=new ThemeEditor(key);
        editor.ShowDialog(owner);
    }

    internal ThemeEditor(string key)
    {
        Text="GHelper   /   Themes";
        StartPosition=FormStartPosition.CenterParent;
        AutoScaleMode=AutoScaleMode.Font;
        AutoScroll=true;
        BackColor=Color.FromArgb(25,27,34);
        ForeColor=Color.FromArgb(235,239,247);
        ClientSize=new Size(788,554);
        MinimumSize=new Size(580,420);
        MaximizeBox=true;
        var body=new TableLayoutPanel {Dock=DockStyle.Fill,MinimumSize=new Size(762,528),Padding=new Padding(14),ColumnCount=2,RowCount=1};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,182));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Controls.Add(body);
        var side=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(6),BackColor=Color.FromArgb(33,36,46)};
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<7;i++)side.RowStyles.Add(i==1?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        body.Controls.Add(side,0,0);
        side.Controls.Add(new Label{Text="WINDOWS",AutoSize=true,Margin=new Padding(4,8,4,12)},0,0);
        windows.Name="ThemeWindows";
        windows.BackColor=side.BackColor;
        windows.ForeColor=ForeColor;
        windows.DrawMode=DrawMode.OwnerDrawFixed;
        windows.ItemHeight=Font.Height+10;
        windows.DrawItem+=(_,e)=>{
            if(e.Index<0)return;
            bool selected=e.State.HasFlag(DrawItemState.Selected);
            using var brush=new SolidBrush(selected?Color.FromArgb(52,79,115):side.BackColor);
            e.Graphics.FillRectangle(brush,e.Bounds);
            var rect=Rectangle.Inflate(e.Bounds,-6,0);
            TextRenderer.DrawText(e.Graphics,ThemeBook.Windows[keys[e.Index]],Font,rect,ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            if(WindowThemes.Book.Items.ContainsKey(keys[e.Index]))
                e.Graphics.FillEllipse(Brushes.DeepSkyBlue,e.Bounds.Right-10,e.Bounds.Top+e.Bounds.Height/2-3,6,6);
        };
        windows.Items.AddRange(ThemeBook.Windows.Values.ToArray());
        side.Controls.Add(windows,0,1);
        side.Controls.Add(new Label{Text="ALL WINDOWS",AutoSize=true,Margin=new Padding(4,8,4,6)},0,2);
        side.Controls.Add(ActionButton("Save all…",()=>SaveFile(WindowThemes.Book,false)),0,3);
        side.Controls.Add(ActionButton("Load all…",()=>{var book=LoadFile(false);if(book!=null)ReplaceAll(book,"Load the selected theme collection for all windows?");}),0,4);
        side.Controls.Add(ActionButton("Undo last bulk change",()=>{
            if(!File.Exists(WindowThemes.Backup)){message.Text="No backup yet.";return;}
            ReplaceAll(ThemeBook.Read(WindowThemes.Backup),"Restore all windows from the previous backup?");
        }),0,5);

        side.Controls.Add(ActionButton("Reset all to default",()=>ReplaceAll(new ThemeBook(),"Restore GHelper defaults for all windows?")),0,6);

        var main=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(12,0,0,0)};
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<6;i++)main.RowStyles.Add(i==2?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        body.Controls.Add(main,1,0);
        title.Margin=new Padding(4,10,0,8);
        title.ForeColor=Color.LightSkyBlue;
        main.Controls.Add(title,0,0);
        main.Controls.Add(Line(
            ActionButton("Midnight",()=>Fill(["#161920","#ECF1FA","#282F3C","#202633","#424E63","#334A69","#1B2130","#3A465D","#50BCF4"])),
            ActionButton("Violet",()=>Fill(["#1B1726","#F5EFFC","#322A46","#262034","#544467","#503966","#211B30","#433858","#C5A3FF"])),
            ActionButton("Daylight",()=>Fill(["#F3F6FB","#19253A","#FFFFFF","#E9EEF6","#BFCADD","#D0DFF7","#FAFCFF","#C9D4E7","#2063AA"]))),0,1);
        var edit=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=hex.Length};
        foreach(int width in new[]{96,46,90})edit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
        edit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<hex.Length;i++)
        {
            int n=i;
            edit.RowStyles.Add(new RowStyle(SizeType.Percent,100f/hex.Length));
            edit.Controls.Add(new Label{Text=ThemeBook.Names[i],AutoSize=true,Anchor=AnchorStyles.Left},0,i);
            var b=swatches[i]=new Button {AccessibleName=ThemeBook.Names[i]+" color",Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Color.DimGray;
            b.Click+=(_,_)=>{
                using var dialog=new ColorDialog{FullOpen=true,Color=b.BackColor};
                if(dialog.ShowDialog(this)==DialogResult.OK)hex[n].Text=ThemeBook.Hex(dialog.Color);
            };
            edit.Controls.Add(b,1,i);
            var box=hex[i]=new TextBox {Name="Color"+i,AccessibleName=ThemeBook.Names[i]+" hex",MaxLength=7,Anchor=AnchorStyles.Left|AnchorStyles.Right,BackColor=side.BackColor,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle};
            box.TextChanged+=(_,_)=>{
                if(updating)return;
                dirty=true;
                box.ForeColor=ThemeBook.Valid(box.Text)?ForeColor:Color.Salmon;
                if(ThemeBook.Valid(box.Text))
                {
                    draft[n]=box.Text.ToUpperInvariant();
                    b.BackColor=ThemeBook.ColorAt(draft,n);
                    preview.Invalidate();
                }
                message.Text="Unsaved changes";
            };
            edit.Controls.Add(box,2,i);
        }
        edit.Controls.Add(preview,3,0);
        edit.SetRowSpan(preview,hex.Length);
        preview.Paint+=DrawPreview;
        main.Controls.Add(edit,0,2);
        main.Controls.Add(Line(ActionButton("Load palette…",()=>{var book=LoadFile(true);if(book!=null)Fill(book.Palette!);}),
            ActionButton("Save palette…",()=>{if(Valid())SaveFile(new ThemeBook{Palette=draft},true);}),
            ActionButton("Use GHelper default",()=>{if(Confirm("Restore GHelper colors for this window?"))Apply(WindowThemes.Book.With(Key,null),false);})),0,3);
        main.Controls.Add(Line(ActionButton("Apply to this window",()=>{if(Valid())Apply(WindowThemes.Book.With(Key,draft),false);},true),
            ActionButton("Apply to all windows…",()=>{if(Valid())ReplaceAll(WindowThemes.Book.With(null,draft),"Apply the current "+ThemeBook.Windows[Key]+" palette to all windows?");})),0,4);
        main.Controls.Add(message,0,5);
        windows.SelectedIndexChanged+=(_,_)=>{
            if(updating || windows.SelectedIndex<0)return;
            if(!Discard()){updating=true;windows.SelectedIndex=index;updating=false;return;}
            index=windows.SelectedIndex;
            Reload();
        };
        FormClosing+=(_,e)=>{if(e.CloseReason==CloseReason.UserClosing&&!Discard())e.Cancel=true;};
        windows.SelectedIndex=Math.Max(0,Array.IndexOf(keys,key));
    }

    static FlowLayoutPanel Line(params Control[] controls)
    {
        var line=new FlowLayoutPanel {AutoSize=true,Dock=DockStyle.Top,Margin=Padding.Empty,WrapContents=true};
        line.Controls.AddRange(controls);
        return line;
    }
    Button ActionButton(string caption,Action action,bool primary=false)
    {
        var b=new Button{Text=caption,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlatStyle=FlatStyle.Flat,
            BackColor=primary?Color.FromArgb(32,99,170):Color.FromArgb(48,54,69),ForeColor=ForeColor,Padding=new Padding(6,4,6,4)};
        b.FlatAppearance.BorderSize=0;
        b.Click+=(_,_)=>{try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Themes",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        return b;
    }
    void Reload()
    {
        title.Text=ThemeBook.Windows[Key]+"   /   Color palette";
        Fill(WindowThemes.Book.Items.GetValueOrDefault(Key)??ThemeBook.Default,false);
        windows.Invalidate();
    }
    void Fill(string[] values,bool changed=true)
    {
        updating=true;
        draft=(string[])values.Clone();
        for(int i=0;i<hex.Length;i++)
        {
            hex[i].Text=draft[i];
            hex[i].ForeColor=ForeColor;
            swatches[i].BackColor=ThemeBook.ColorAt(draft,i);
        }
        updating=false;
        dirty=changed;
        message.Text=changed?"Unsaved changes":"Click a swatch or type #RRGGBB.";
        preview.Invalidate();
    }
    bool Valid()
    {
        foreach(var box in hex)if(!ThemeBook.Valid(box.Text)){message.Text="Enter six hex digits after #.";box.Focus();return false;}
        double Light(int i){
            var c=ThemeBook.ColorAt(draft,i);
            double Linear(double n)=>n<=0.04045?n/12.92:Math.Pow((n+0.055)/1.055,2.4);
            return .2126*Linear(c.R/255d)+.7152*Linear(c.G/255d)+.0722*Linear(c.B/255d)+.05;
        }
        double t=Light(1);
        return !new[]{0,2,3,5,6}.Any(i=>Math.Max(t,Light(i))/Math.Min(t,Light(i))<3) ||
            Confirm("Some text may be hard to read. Continue?");
    }
    bool Confirm(string text)=>MessageBox.Show(this,text,"Themes",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    bool Discard()=>!dirty||Confirm("Discard unsaved palette changes?");
    void ReplaceAll(ThemeBook next,string question)
    {
        if(!Confirm(question+"\n\nThis replaces all active window themes and any unapplied edits."))return;
        var answer=MessageBox.Show(this,"Save a separate copy of all active themes first?\nAn automatic backup is also kept.","Themes",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
        if(answer==DialogResult.Cancel || (answer==DialogResult.Yes&&!SaveFile(WindowThemes.Book,false)))return;
        Apply(next,true);
    }
    void Apply(ThemeBook book,bool all)
    {
        WindowThemes.Commit(book,all);
        Reload();
        message.Text=all?"All windows updated. Previous themes backed up.":"Window theme updated.";
    }
    const string Single="Window palette (*.palette.json)|*.palette.json";
    const string All="Window themes (*.themes.json)|*.themes.json";
    bool SaveFile(ThemeBook book,bool single)
    {
        using var d=new SaveFileDialog{Filter=single?Single:All,FileName=single?Key+".palette.json":"GHelper.themes.json",OverwritePrompt=true,RestoreDirectory=true};
        if(d.ShowDialog(this)!=DialogResult.OK)return false;
        if(new[]{"active.json","active.json.bak","before-all.json"}.Any(name=>
            string.Equals(Path.Combine(WindowThemes.StorageFolder,name),d.FileName,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Choose a different file name. This file is managed by GHelper.");
        book.Write(d.FileName);
        message.Text="Saved "+Path.GetFileName(d.FileName);
        return true;
    }
    ThemeBook? LoadFile(bool single)
    {
        using var d=new OpenFileDialog{Filter=single?Single:All,RestoreDirectory=true};
        if(d.ShowDialog(this)!=DialogResult.OK)return null;
        var loaded=ThemeBook.Read(d.FileName,single);
        if(single && !Discard())return null;
        return loaded;
    }
    void DrawPreview(object? sender,PaintEventArgs e)
    {
        var g=e.Graphics;
        int w=preview.ClientSize.Width,h=preview.ClientSize.Height;
        if(w<80||h<100)return;
        Color C(int i)=>ThemeBook.ColorAt(draft,i);
        void Rect(int i,int x,int y,int width,int height){using var b=new SolidBrush(C(i));g.FillRectangle(b,x,y,width,height);}
        void LabelAt(string s,int y)=>TextRenderer.DrawText(g,s,Font,new Rectangle(16,y,w-32,h/9),C(1),TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        g.Clear(C(0));
        LabelAt("Preview",4);
        Rect(3,10,h/7,w-20,h/8); LabelAt("Power mode",h/7);
        Rect(2,10,2*h/7,w-20,h/8);
        using var edge=new Pen(C(4));
        g.DrawRectangle(edge,10,2*h/7,w-20,h/8);
        LabelAt("Balanced",2*h/7);
        Rect(5,10,3*h/7,w-20,h/8);Rect(8,10,3*h/7,3,h/8);LabelAt("Selected",3*h/7);
        Rect(6,10,4*h/7,w-20,3*h/7-10);
        using var grid=new Pen(C(7));
        for(int i=1;i<5;i++){int y=4*h/7+(3*h/7-10)*i/5;g.DrawLine(grid,10,y,w-10,y);}
        using var line=new Pen(C(8),2);
        g.DrawLines(line,new Point[]{new(14,h-22),new(w/3,h-36),new(2*w/3,5*h/7),new(w-14,4*h/7+14)});
    }
}
