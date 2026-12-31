using GHelper.UI;

namespace GHelper.Mode.Frequency;

internal sealed class FrequencyPanel : UserControl
{
    readonly IFrequencyPanelBackend backend;
    readonly RButton ac = new() { Name="FrequencyAC", Text="AC", AccessibleName="AC adapter", BorderColor=RForm.colorStandard };
    readonly RButton dc = new() { Name="FrequencyDC", Text="Battery", AccessibleName="Battery DC", BorderColor=RForm.colorStandard };
    readonly RComboBox profiles = new() { Name="FrequencyProfile", DropDownStyle=ComboBoxStyle.DropDownList, NativeHeight=true };
    readonly Label[,] cells = new Label[3,4];
    readonly RTextBox[] fields = [new(),new(),new()];
    readonly Label active = new() { AutoSize=true };
    readonly Label windows = new() { AutoSize=true };
    readonly Label status = new() { Name="FrequencyStatus", AutoSize=true };
    readonly RButton import = new() { Name="FrequencyImport", Text="Import missing presets", Secondary=true, AutoSize=true, Padding=new Padding(2) };
    readonly RButton save = new() { Text="Save / Apply", BorderColor=RForm.colorStandard };
    readonly RButton reset = new() { Text="Reset all AC", Secondary=true };
    readonly System.Windows.Forms.Timer timer = new() { Interval=1500 };
    readonly TableLayoutPanel table = Grid("FrequencyLayout",100);
    readonly TableLayoutPanel presetsGrid = Grid("FrequencyPresets",36,22,22,20);
    readonly TableLayoutPanel editor = Grid("FrequencyEditor",36,64);
    readonly Label[] headers = new Label[4];
    readonly Label heading = new() { Text="CPU frequency limits", AutoSize=true };
    readonly Label editHeading = new() { Text="Edit preset", AutoSize=true };
    readonly Label savedHeading = new() { Text="Saved presets (MHz)", AutoSize=true };
    readonly Panel separator = new() { Height=1, Dock=DockStyle.Top };
    readonly Panel statusSeparator = new() { Height=1, Dock=DockStyle.Top };
    Font? boldFont;
    FrequencySource source = FrequencySource.AC;
    int selected;
    bool loading;
    bool dirty;
    internal static void AddLauncher(Panel power, Panel apply, Action open)
    {
        // Top-docked controls are laid out in reverse z-order. Keep this row
        // independent so machines without power sliders can still open limits.
        var row = new Panel { Dock=DockStyle.Top, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink, TabIndex=apply.TabIndex+1 };
        void Align() => row.Padding = new Padding(apply.Padding.Left, 0, apply.Padding.Right, apply.Padding.Bottom);
        Align();
        apply.PaddingChanged += (_,_) => Align();
        var button = new RButton { Name="FrequencyLauncher", Text="CPU frequency limits",
            Dock=DockStyle.Top, AutoSize=true, Padding=new Padding(2), Secondary=true };
        button.Click += (_,_) => open();
        row.Controls.Add(button);
        power.Controls.Add(row);
        power.Controls.SetChildIndex(row, 0);
    }

    internal FrequencyPanel(Action back) : this(back,new FrequencyPanelBackend()) { }

    internal FrequencyPanel(Action back, IFrequencyPanelBackend backend)
    {
        this.backend=backend;
        AutoScroll = true;
        Dock = DockStyle.Fill;
        Padding = new Padding(6,5,6,6);
        SuspendLayout();
        Controls.Add(table);
        AddWide(heading,0,4);
        AddWide(Pair(ac,dc),0,5);
        AddWide(savedHeading,0,2);
        string[] columns=["Profile","MAX","MAX1","MAX2"];
        for(int c=0;c<4;c++)
        {
            headers[c]=GridCell(columns[c],c==0);
            presetsGrid.Controls.Add(headers[c],c,0);
        }
        for(int r=0;r<3;r++)
        {
            int captured=r;
            for(int c=0;c<4;c++)
            {
                var cell=GridCell(c==0?FrequencyPresets.Profiles[r].Name:"—",c==0);
                cell.Name=$"Preset_{r}_{c}";
                cell.Cursor=Cursors.Hand;
                cell.Click+=(_,_)=>profiles.SelectedIndex=captured;
                cells[r,c]=cell;
                // Each named profile and its three limits occupy different cells.
                presetsGrid.Controls.Add(cell,c,r+1);
            }
        }
        AddWide(presetsGrid,0,5);
        AddWide(active,0,2);
        AddWide(windows,0,4);
        AddWide(separator,2,6);
        AddWide(editHeading,0,2);
        AddWide(profiles,0,4);
        for(int i=0;i<3;i++)
        {
            string key=i==0?"MAX":"MAX"+i;
            var caption=new Label { Text=key, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, AutoSize=false, Margin=new Padding(0,2,4,2) };
            editor.Controls.Add(caption,0,i);
            var field=fields[i];
            field.Name="Frequency"+key;
            field.Dock=DockStyle.Top;
            field.TextAlign=HorizontalAlignment.Right;
            field.AccessibleName="PROCFREQ"+key;
            field.MaxLength=5;
            field.Margin=new Padding(0,2,0,2);
            field.TextChanged+=(_,_)=>{if(!loading)dirty=true;};
            editor.Controls.Add(field,1,i);
        }
        AddWide(editor,0,2);
        AddWide(new Label{Text="0 = unlimited",AutoSize=true},0,5);
        AddWide(Pair(save,reset),0,4);
        var refresh = new RButton {Text="Refresh",Secondary=true};
        var close = new RButton {Text="Back to CPU",Secondary=true};
        AddWide(Pair(refresh,close),0,4);
        AddWide(import,0,3);
        AddWide(statusSeparator,3,5);
        AddWide(status,0,0);
        foreach (var m in FrequencyPresets.Profiles) profiles.Items.Add(m.Name);
        ac.Click+=(_,_)=>SwitchSource(FrequencySource.AC);
        dc.Click+=(_,_)=>SwitchSource(FrequencySource.DC);
        profiles.SelectedIndexChanged+=(_,_)=>{
            if(loading || profiles.SelectedIndex<0) return;
            if(!ConfirmDiscard()) { loading=true; profiles.SelectedIndex=selected; loading=false; return; }
            selected=profiles.SelectedIndex; LoadEditor();
        };
        save.Click+=(_,_)=>DoSave();
        reset.Click+=(_,_)=>DoReset();
        import.Click+=(_,_)=>DoImport();
        refresh.Click+=(_,_)=>RefreshReadings();
        close.Click+=(_,_)=>back();
        timer.Tick+=(_,_)=>RefreshReadings();
        VisibleChanged+=(_,_)=>{if(Visible){if(!dirty)LoadEditor();timer.Start();RefreshReadings();}else timer.Stop();};
        SizeChanged+=(_,_)=>FitText();
        FontChanged+=(_,_)=>SizeRows();
        selected=Math.Max(0,Array.FindIndex(FrequencyPresets.Profiles,p=>p.Id==backend.CurrentMode));
        loading=true; profiles.SelectedIndex=selected; loading=false;
        SizeRows();
        FitText();
        LoadEditor();
        ResumeLayout(true);
    }

    static TableLayoutPanel Grid(string name,params float[] widths)
    {
        var grid=new TableLayoutPanel {Name=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
            ColumnCount=widths.Length,Dock=DockStyle.Top,Margin=Padding.Empty,Padding=Padding.Empty,RowCount=0};
        foreach(float width in widths)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,width));
        return grid;
    }

    static Label GridCell(string text,bool left) => new()
    {
        Text=text,AutoSize=false,AutoEllipsis=true,Dock=DockStyle.Fill,
        TextAlign=left?ContentAlignment.MiddleLeft:ContentAlignment.MiddleCenter,
        Margin=Padding.Empty,Padding=new Padding(4,0,3,0)
    };

    void FitText()
    {
        int width=Math.Max(80,ClientSize.Width-Padding.Horizontal-4);
        status.MaximumSize=windows.MaximumSize=active.MaximumSize=new Size(width,0);
    }

    void SizeRows()
    {
        if(IsDisposed)return;
        // Height follows the inherited font at the actual display scaling.
        int line=Math.Max(Font.Height+8,22);
        presetsGrid.RowStyles.Clear();
        for(int r=0;r<4;r++)presetsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,line));
        presetsGrid.RowCount=4;
        editor.RowStyles.Clear();
        for(int r=0;r<3;r++)editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowCount=3;
        foreach(var f in fields)f.MinimumSize=new Size(0,Font.Height+7);
        profiles.ItemHeight=Font.Height+4;
        import.MinimumSize=new Size(0,Font.Height+10);
        var old=boldFont;
        boldFont=new Font(Font,FontStyle.Bold);
        heading.Font=editHeading.Font=boldFont;
        foreach(var h in headers)if(h!=null)h.Font=boldFont;
        old?.Dispose();
    }

    int row;
    void AddWide(Control control,int top,int bottom)
    {
        control.Dock=DockStyle.Top;
        control.Margin=new Padding(0,top,0,bottom);
        table.RowCount=row+1;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control,0,row++);
    }

    static Control Pair(RButton left,RButton right)
    {
        var p=Grid("FrequencyActions",50,50);
        p.RowCount=1;
        p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        foreach(var (button,col) in new[]{(left,0),(right,1)})
        {
            button.AutoSize=true;
            button.Dock=DockStyle.Top;
            button.Padding=new Padding(2,2,2,2);
            button.Margin=col==0?new Padding(0,0,3,0):new Padding(3,0,0,0);
            p.Controls.Add(button,col,0);
        }
        return p;
    }

    void SwitchSource(FrequencySource next)
    {
        if(source==next||!ConfirmDiscard())return;
        source=next;LoadEditor();
    }
    bool ConfirmDiscard() => !dirty || MessageBox.Show(this,"Discard unsaved frequency edits?","CPU frequency limits",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
    internal bool CanLeave()=>ConfirmDiscard();
    internal void DiscardEdits(){dirty=false;LoadEditor();}
    int SelectedMode=>FrequencyPresets.Profiles[selected].Id;
    void LoadEditor()
    {
        loading=true;
        var target=backend.Get(SelectedMode,source);
        if (!target.HasValue && SelectedMode==backend.CurrentMode)
            try { target=backend.ReadWindows(source); } catch { }
        var values=target??default;
        for(int i=0;i<3;i++)fields[i].Text=values.At(i).ToString();
        dirty=false; loading=false;
        ac.Activated=source==FrequencySource.AC;
        dc.Activated=source==FrequencySource.DC;
        reset.Text=source==FrequencySource.AC?"Reset all AC":"Reset all DC";
        RefreshReadings();
    }

    static string FormatStatus(string raw)
    {
        string[] pieces=raw.Split('|',StringSplitOptions.TrimEntries);
        if(pieces.Length==4 && !pieces[0].StartsWith("Applying ",StringComparison.Ordinal) &&
            pieces[3].StartsWith("fixes ",StringComparison.Ordinal))
            return pieces[2]+"  •  "+pieces[3]+Environment.NewLine+pieces[1];
        return raw;
    }

    void RefreshReadings()
    {
        Color header=RForm.buttonSecond.IsEmpty?SystemColors.ControlLight:WindowThemes.Get(this,3,RForm.buttonSecond);
        Color highlighted=RForm.borderMain.IsEmpty?SystemColors.ControlLight:WindowThemes.Get(this,5,RForm.borderMain);
        Color regular=RForm.buttonMain.IsEmpty?BackColor:WindowThemes.Get(this,2,RForm.buttonMain);
        foreach(var h in headers)h.BackColor=header;
        separator.BackColor=statusSeparator.BackColor=highlighted;
        for(int r=0;r<3;r++)
        {
            var target=backend.Get(FrequencyPresets.Profiles[r].Id,source);
            for(int c=0;c<4;c++)
            {
                if(c!=0)cells[r,c].Text=target.HasValue?target.Value.At(c-1).ToString():"—";
                cells[r,c].BackColor=r==selected?highlighted:regular;
            }
        }
        active.Text="Active: "+backend.CurrentName+" • "+backend.CurrentSource;
        try { windows.Text="Windows "+source+": "+backend.ReadWindows(source).Display; }
        catch { windows.Text="Windows "+source+": unavailable"; }
        status.Text=FormatStatus(backend.Status);
        import.Visible=backend.CanImport;
        save.Enabled=reset.Enabled=backend.CanEdit;
        import.Enabled=save.Enabled;
    }
    void DoSave()
    {
        try
        {
            var limits=FrequencyLimits.Parse(string.Join(",",fields.Select(f=>f.Text)));
            backend.Save(SelectedMode,source,limits);
            LoadEditor();
        }
        catch(Exception ex){ShowError(ex);}
    }
    void DoReset()
    {
        if(!ConfirmDiscard()||MessageBox.Show(this,$"Set all three {source} presets to 0 (unlimited)?","Reset limits",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        try { backend.Reset(source);LoadEditor(); }
        catch(Exception ex){ShowError(ex);}
    }
    void DoImport()
    {
        if(!ConfirmDiscard())return;
        if(MessageBox.Show(this,"Fill missing AC and battery presets from Power Profile Manager? Saved limits stay unchanged. Imported presets enable monitoring. Disable the old app's Windows startup and quit it first.","Import presets",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        try { backend.Import();LoadEditor(); }
        catch(Exception ex){ShowError(ex);}
    }
    void ShowError(Exception ex)=>MessageBox.Show(this,ex.Message,"Frequency limits",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    protected override void Dispose(bool disposing)
    {
        if(disposing)timer.Dispose();
        base.Dispose(disposing);
        if(disposing)boldFont?.Dispose();
    }
}
