namespace GHelper.UI;

internal sealed class ThemeEditor : Form
{
    readonly Dictionary<string,string[]> defaults=new(StringComparer.OrdinalIgnoreCase)
    {
        ["GHelper default"]=ThemeBook.Default,
        ["Midnight"]=ThemeBook.ExpandLegacy(["#161920","#ECF1FA","#282F3C","#202633","#424E63","#334A69","#1B2130","#3A465D","#50BCF4"]),
        ["Violet"]=ThemeBook.ExpandLegacy(["#1B1726","#F5EFFC","#322A46","#262034","#544467","#503966","#211B30","#433858","#C5A3FF"]),
        ["Daylight"]=ThemeBook.ExpandLegacy(["#F3F6FB","#19253A","#FFFFFF","#E9EEF6","#BFCADD","#D0DFF7","#FAFCFF","#C9D4E7","#2063AA"]),
    };
    static ComboBox LibraryList(string name,int width)=>new()
    {
        Name=name, AccessibleName=name, DropDownStyle=ComboBoxStyle.DropDownList,
        Width=width, DropDownWidth=310, MaxDropDownItems=12,
        Margin=new Padding(3,8,3,4), FlatStyle=FlatStyle.Flat,
        BackColor=Color.FromArgb(48,54,69), ForeColor=Color.White
    };
    readonly ComboBox palettes=LibraryList("Palettes",224);
    readonly ComboBox collections=LibraryList("Collections",160);
    readonly ComboBox fontChoice=LibraryList("Font family",224);
    Button? deletePalette,deleteCollection;
    string? DraftFont=>fontChoice.SelectedIndex>0?fontChoice.SelectedItem as string:null;
    readonly ListBox windows=new(){Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.None};
    readonly Label title=new(){AutoSize=true};
    readonly TextBox[] hex=new TextBox[ThemeBook.Names.Length];
    readonly Button[] swatches=new Button[ThemeBook.Names.Length];
    readonly Panel preview=new(){Dock=DockStyle.Fill,Margin=new Padding(8)};
    readonly Label message=new(){AutoSize=true,Margin=new Padding(4,8,4,0)};
    readonly string[] keys=ThemeBook.Windows.Keys.ToArray();
    string[] draft=ThemeBook.Default;
    int index=-1;
    bool updating;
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
        ClientSize=new Size(850,740);
        MinimumSize=new Size(620,470);
        MaximizeBox=true;
        var body=new TableLayoutPanel {Dock=DockStyle.Fill,MinimumSize=new Size(824,700),Padding=new Padding(14),ColumnCount=2,RowCount=1};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,198));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Controls.Add(body);
        var side=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(6),BackColor=Color.FromArgb(33,36,46)};
        side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<6;i++)side.RowStyles.Add(i==1?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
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
            if(WindowThemes.Book.Items.ContainsKey(keys[e.Index]) || WindowThemes.Book.Fonts.ContainsKey(keys[e.Index]))
                e.Graphics.FillEllipse(Brushes.DeepSkyBlue,e.Bounds.Right-10,e.Bounds.Top+e.Bounds.Height/2-3,6,6);
        };
        windows.Items.AddRange(ThemeBook.Windows.Values.ToArray());
        side.Controls.Add(windows,0,1);
        side.Controls.Add(new Label{Text="ALL WINDOWS",AutoSize=true,Margin=new Padding(4,8,4,6)},0,2);
        side.Controls.Add(collections,0,3);
        side.Controls.Add(Line(ActionButton("Load all",()=>{
            if(collections.SelectedItem is not string name){message.Text="Save a collection first.";return;}
            Apply(ThemeBook.Read(LibraryPath(name,false)),true);
        }),ActionButton("Save all…",()=>SaveNamed(WindowThemes.Book,false))),0,4);
        deleteCollection=ActionButton("Delete collection",()=>DeleteNamed(false));
        side.Controls.Add(deleteCollection,0,5);

        var main=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(12,0,0,0)};
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<6;i++)main.RowStyles.Add(i==3?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        body.Controls.Add(main,1,0);
        title.Margin=new Padding(4,10,0,8);
        title.ForeColor=Color.LightSkyBlue;
        main.Controls.Add(title,0,0);
        deletePalette=ActionButton("Delete palette",()=>DeleteNamed(true));
        main.Controls.Add(Line(palettes,ActionButton("Load",LoadPalette),
            ActionButton("Save palette…",()=>{if(Valid())SaveNamed(new ThemeBook{Palette=draft,FontFamily=DraftFont},true);}),deletePalette),0,1);
        palettes.SelectedIndexChanged+=(_,_)=>UpdateDeleteButtons();
        collections.SelectedIndexChanged+=(_,_)=>UpdateDeleteButtons();
        RefreshLibrary();
        fontChoice.Items.Add("GHelper default font");
        fontChoice.Items.AddRange(ThemeFonts.Installed);
        fontChoice.SelectedIndex=0;
        fontChoice.SelectedIndexChanged+=(_,_)=>{
            if(updating)return;
            message.Text="Unsaved changes";
            preview.Invalidate();
        };
        main.Controls.Add(Line(new Label{Text="Font family",AutoSize=true,Margin=new Padding(3,14,4,0)},fontChoice),0,2);
        var edit=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=hex.Length};
        foreach(int width in new[]{116,46,90})edit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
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
        main.Controls.Add(edit,0,3);
        main.Controls.Add(Line(ActionButton("Apply to this window",()=>ApplyDraft(false),true),
            ActionButton("Apply to all windows",()=>ApplyDraft(true))),0,4);
        main.Controls.Add(message,0,5);
        windows.SelectedIndexChanged+=(_,_)=>{
            if(updating || windows.SelectedIndex<0)return;
            index=windows.SelectedIndex;
            Reload();
        };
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
        var b=new Button{Name=caption,Text=caption,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlatStyle=FlatStyle.Flat,
            BackColor=primary?Color.FromArgb(32,99,170):Color.FromArgb(48,54,69),ForeColor=ForeColor,Padding=new Padding(6,4,6,4)};
        b.FlatAppearance.BorderSize=0;
        b.Click+=(_,_)=>{try{action();}catch(Exception ex){MessageBox.Show(b.FindForm()??this,ex.Message,"Themes",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};
        return b;
    }
    void Reload()
    {
        title.Text=ThemeBook.Windows[Key]+"   /   Color palette";
        Fill(WindowThemes.Book.Items.GetValueOrDefault(Key)??ThemeBook.Default,WindowThemes.Book.Fonts.GetValueOrDefault(Key),false);
        windows.Invalidate();
    }
    void Fill(string[] values,string? family=null,bool changed=true)
    {
        updating=true;
        draft=(string[])values.Clone();
        for(int i=0;i<hex.Length;i++)
        {
            hex[i].Text=draft[i];
            hex[i].ForeColor=ForeColor;
            swatches[i].BackColor=ThemeBook.ColorAt(draft,i);
        }
        if(family!=null && !fontChoice.Items.Contains(family))fontChoice.Items.Add(family);
        fontChoice.SelectedIndex=family==null?0:fontChoice.FindStringExact(family);
        updating=false;
        message.Text=changed?"Unsaved changes":"Click a swatch or type #RRGGBB.";
        preview.Invalidate();
    }
    bool Valid()
    {
        foreach(var box in hex)if(!ThemeBook.Valid(box.Text)){message.Text="Enter six hex digits after #.";box.Focus();return false;}
        return true;
    }
    void ApplyDraft(bool all)
    {
        if(!Valid())return;
        // Loading the built-in default followed by Apply removes overrides, so system theme changes still work.
        Apply(WindowThemes.Book.With(all?null:Key,draft.SequenceEqual(ThemeBook.Default)?null:draft,DraftFont),all);
    }
    void Apply(ThemeBook book,bool all)
    {
        WindowThemes.Commit(book,all);
        Reload();
        message.Text=all?"All windows updated.":"Window theme updated.";
    }
    static string Folder(bool single)=>Path.Combine(WindowThemes.StorageFolder,single?"Palettes":"Collections");
    static string Suffix(bool single)=>single?".palette.json":".themes.json";
    internal static string LibraryPath(string name,bool single)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Length>48||name!=name.Trim()||name.EndsWith('.')||
            name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
            System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9]) *(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new InvalidDataException("Choose a valid name up to 48 characters.");
        return Path.Combine(Folder(single),name+Suffix(single));
    }
    void RefreshLibrary()
    {
        foreach(bool single in new[]{true,false})
        {
            var list=single?palettes:collections;
            var old=list.SelectedItem as string;
            list.Items.Clear();
            if(single)list.Items.AddRange(defaults.Keys.ToArray());
            try
            {
                if(Directory.Exists(Folder(single)))
                    foreach(string path in Directory.GetFiles(Folder(single),"*"+Suffix(single)).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
                    {
                        string name=Path.GetFileName(path)[..^Suffix(single).Length];
                        if(name.Length>0 && (!single||!defaults.ContainsKey(name)))list.Items.Add(name);
                    }
            }
            catch(Exception ex){Logger.WriteLine("Theme library: "+ex.Message);}
            list.Enabled=list.Items.Count>0;
            if(old!=null)list.SelectedItem=old;
            if(list.SelectedIndex<0 && list.Enabled)list.SelectedIndex=0;
        }
        UpdateDeleteButtons();
    }
    void UpdateDeleteButtons()
    {
        if(deletePalette!=null)deletePalette.Enabled=palettes.SelectedItem is string name && !defaults.ContainsKey(name);
        if(deleteCollection!=null)deleteCollection.Enabled=collections.SelectedItem is string;
    }
    void DeleteNamed(bool single)
    {
        var list=single?palettes:collections;
        if(list.SelectedItem is not string name || (single && defaults.ContainsKey(name)))return;
        File.Delete(LibraryPath(name,single));
        RefreshLibrary();
        message.Text="Deleted "+name+". Applied themes are unchanged.";
    }
    void LoadPalette()
    {
        if(palettes.SelectedItem is not string name)return;
        if(defaults.TryGetValue(name,out var builtIn))Fill(builtIn);
        else
        {
            var book=ThemeBook.Read(LibraryPath(name,true),true);
            Fill(book.Palette!,book.FontFamily);
        }
    }
    bool SaveNamed(ThemeBook book,bool single)
    {
        using var dialog=new Form {Text=single?"Save palette":"Save all active themes",
            Name="ThemeNameDialog",ClientSize=new Size(360,118),StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,
            BackColor=BackColor,ForeColor=ForeColor,AutoScaleMode=AutoScaleMode.Font};
        var nameBox=new TextBox {Name="ThemeName",Left=14,Top=34,Width=330,MaxLength=48,
            BackColor=Color.FromArgb(48,54,69),ForeColor=ForeColor,
            Text=single?ThemeBook.Windows[Key]+" "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"):"All "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")};
        var cancel=ActionButton("Cancel",()=>dialog.DialogResult=DialogResult.Cancel);
        var save=ActionButton("Save",()=>{
            var name=nameBox.Text.Trim();
            if(single && defaults.ContainsKey(name))throw new InvalidDataException("Choose a name other than a built-in palette.");
            var path=LibraryPath(name,single);
            book.Write(path);
            RefreshLibrary();
            var list=single?palettes:collections;
            list.SelectedIndex=list.FindStringExact(name);
            message.Text="Saved "+name;
            dialog.DialogResult=DialogResult.OK;
        },true);
        cancel.Location=new Point(195,72);
        save.Location=new Point(280,72);
        dialog.Controls.AddRange(new Control[]{new Label{Text=single?"Palette name":"Collection name",Left=12,Top=10,AutoSize=true},nameBox,cancel,save});
        dialog.AcceptButton=save;
        dialog.CancelButton=cancel;
        dialog.Shown+=(_,_)=>{nameBox.Focus();nameBox.SelectAll();};
        return dialog.ShowDialog(this)==DialogResult.OK;
    }
    void DrawPreview(object? sender,PaintEventArgs e)
    {
        var g=e.Graphics;
        using var sampleFont=ThemeFonts.Create(DraftFont,Font);
        var textFont=sampleFont??Font;
        int w=preview.ClientSize.Width,h=preview.ClientSize.Height;
        if(w<80||h<100)return;
        Color C(int i)=>ThemeBook.ColorAt(draft,i);
        void Rect(int i,int x,int y,int width,int height){using var b=new SolidBrush(C(i));g.FillRectangle(b,x,y,width,height);}
        void LabelAt(string s,int y)=>TextRenderer.DrawText(g,s,textFont,new Rectangle(16,y,w-32,h/9),C(1),TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        g.Clear(C(0));
        LabelAt("Preview",4);
        Rect(3,10,h/7,w-20,h/8); LabelAt("Power mode",h/7);
        Rect(2,10,2*h/7,w-20,h/8);
        using var edge=new Pen(C(4));
        g.DrawRectangle(edge,10,2*h/7,w-20,h/8);
        LabelAt("Balanced",2*h/7);
        Rect(5,10,3*h/7,w-20,h/8);Rect(8,10,3*h/7,3,h/8);LabelAt("Selected",3*h/7);
        int checkSize=Math.Max(13,textFont.Height);
        int checkY=4*h/7;
        ThemeCheckBox.DrawGlyph(g,new Rectangle(12,checkY,checkSize,checkSize),CheckState.Checked,
            C(ThemeBook.CheckboxBorder),C(ThemeBook.CheckboxFill),C(ThemeBook.Checkmark),C(0));
        TextRenderer.DrawText(g,"Enabled",textFont,new Rectangle(18+checkSize,checkY,w-30-checkSize,checkSize),C(1),TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        int chartY=checkY+checkSize+8;
        int chartH=h-chartY-10;
        if(chartH<20)return;
        Rect(6,10,chartY,w-20,chartH);
        using var grid=new Pen(C(7));
        for(int i=1;i<5;i++){int y=chartY+chartH*i/5;g.DrawLine(grid,10,y,w-10,y);}
        using var line=new Pen(C(8),2);
        g.DrawLines(line,new Point[]{new(14,h-16),new(w/3,chartY+chartH*2/3),new(2*w/3,chartY+chartH/3),new(w-14,chartY+8)});
    }
}
