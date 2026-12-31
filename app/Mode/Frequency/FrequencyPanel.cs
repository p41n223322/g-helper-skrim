using GHelper.UI;

namespace GHelper.Mode.Frequency;

internal sealed class FrequencyPanel : UserControl
{
    readonly RButton ac = new() { Text="AC", AccessibleName="AC adapter" };
    readonly RButton dc = new() { Text="Battery", AccessibleName="Battery DC" };
    readonly RComboBox profiles = new() { DropDownStyle=ComboBoxStyle.DropDownList };
    readonly Label[,] cells = new Label[3,3];
    readonly RTextBox[] fields = [new(),new(),new()];
    readonly Label active = new() { AutoSize=true };
    readonly Label windows = new() { AutoSize=true };
    readonly Label status = new() { AutoSize=true };
    readonly Label heading = new() { Text="CPU frequency limits (MHz)", AutoSize=true };
    readonly RButton import = new() { Text="Import existing presets" };
    readonly RButton save = new() { Text="Save / Apply" };
    readonly RButton reset = new() { Text="Reset all AC" };
    readonly System.Windows.Forms.Timer timer = new() { Interval=1500 };
    readonly TableLayoutPanel table = new() { AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink, ColumnCount=4, Dock=DockStyle.Top };
    FrequencySource source = FrequencySource.AC;
    int selected;
    bool loading;
    bool dirty;
    internal FrequencyPanel(Action back)
    {
        AutoSize = false;
        AutoScroll = true;
        Dock = DockStyle.Fill;
        Padding = new Padding(6);
        for (int i=0;i<4;i++) table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,i==0?31:23));
        Controls.Add(table);
        AddWide(heading);
        var tabs = Pair(ac,dc);
        AddWide(tabs);
        Cell("Profile",0); Cell("MAX",1); Cell("MAX1",2); Cell("MAX2",3,true);
        for (int r=0;r<3;r++)
        {
            Cell(FrequencyPresets.Profiles[r].Name,0);
            for (int c=0;c<3;c++)
            {
                cells[r,c] = new Label { AutoSize=true, Text="—" };
                Add(cells[r,c],c);
            }
            Next();
        }
        AddWide(active);
        AddWide(windows);
        AddWide(new Label{Text="Edit preset • 0 = unlimited",AutoSize=true});
        AddWide(profiles);
        for(int i=0;i<3;i++)
        {
            Cell(i==0?"MAX":"MAX"+i,0);
            var f=fields[i];
            f.Dock=DockStyle.Top;
            f.AccessibleName=i==0?"PROCFREQMAX":"PROCFREQMAX"+i;
            f.MaxLength=5;
            f.TextChanged+=(_,_)=>{if(!loading)dirty=true;};
            Add(f,1,3);
            Next();
        }
        AddWide(Pair(save,reset));
        AddWide(import);
        var refresh = new RButton {Text="Refresh"};
        var close = new RButton {Text="Back to CPU"};
        AddWide(Pair(refresh,close));
        AddWide(status);
        status.MaximumSize=windows.MaximumSize=active.MaximumSize=new Size(220,0);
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
        SizeChanged+=(_,_)=> {
            var max = new Size(Math.Max(100,Width-Padding.Horizontal-8),0);
            status.MaximumSize=windows.MaximumSize=active.MaximumSize=max;
        };
        selected=Math.Max(0,Array.FindIndex(FrequencyPresets.Profiles,p=>p.Id==Modes.GetCurrent()));
        loading=true; profiles.SelectedIndex=selected; loading=false;
        LoadEditor();
    }

    int row;
    void Add(Control control,int col,int span=1)
    {
        control.Margin = new Padding(2,2,2,2);
        table.Controls.Add(control,col,row);
        if(span>1)table.SetColumnSpan(control,span);
    }
    void Next()=>row++;
    void AddWide(Control control) { control.Dock=DockStyle.Top; Add(control,0,4); Next(); }
    void Cell(string text,int col,bool end=false) { Add(new Label{Text=text,AutoSize=true},col); if(end)Next(); }
    static Control Pair(RButton left,RButton right)
    {
        var p=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,Dock=DockStyle.Top,Margin=Padding.Empty};
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        foreach(var b in new[]{left,right}) { b.AutoSize=true;b.Dock=DockStyle.Top;b.Margin=new Padding(2);p.Controls.Add(b); }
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
        var target=FrequencyMonitor.Presets.Get(SelectedMode,source);
        if (!target.HasValue && SelectedMode==Modes.GetCurrent())
            try { target=FrequencyMonitor.Read(FrequencyPower.GetActive(),source); } catch { }
        var values=target??default;
        for(int i=0;i<3;i++)fields[i].Text=values.At(i).ToString();
        dirty=false; loading=false;
        ac.Activated=source==FrequencySource.AC;
        dc.Activated=source==FrequencySource.DC;
        reset.Text=source==FrequencySource.AC?"Reset all AC":"Reset all DC";
        RefreshReadings();
    }
    void RefreshReadings()
    {
        for(int r=0;r<3;r++)
        {
            var target=FrequencyMonitor.Presets.Get(FrequencyPresets.Profiles[r].Id,source);
            for(int c=0;c<3;c++)cells[r,c].Text=target.HasValue?target.Value.At(c).ToString():"—";
        }
        active.Text="Active: "+Modes.GetCurrentName()+" "+(SystemInformation.PowerStatus.PowerLineStatus switch { PowerLineStatus.Online=>"AC", PowerLineStatus.Offline=>"DC", _=>"?" });
        try { windows.Text="Windows "+source+": "+FrequencyMonitor.Read(FrequencyPower.GetActive(),source).Display; }
        catch { windows.Text="Windows "+source+": unavailable"; }
        status.Text=FrequencyMonitor.Status;
        import.Visible=File.Exists(FrequencyMonitor.LegacyFile);
        save.Enabled=reset.Enabled=FrequencyMonitor.Presets.Error==null;
        import.Enabled=save.Enabled;
    }
    void DoSave()
    {
        try
        {
            if(FrequencyMonitor.LegacyRunning()) throw new InvalidOperationException("Exit the old Power Profile Manager first.");
            var limits=FrequencyLimits.Parse(string.Join(",",fields.Select(f=>f.Text)));
            FrequencyMonitor.Presets.Save(SelectedMode,source,limits);
            if(SelectedMode==Modes.GetCurrent())FrequencyMonitor.Changed();
            LoadEditor();
        }
        catch(Exception ex){ShowError(ex);}
    }
    void DoReset()
    {
        if(!ConfirmDiscard()||MessageBox.Show(this,$"Set all three {source} presets to 0 (unlimited)?","Reset limits",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        try
        {
            if(FrequencyMonitor.LegacyRunning()) throw new InvalidOperationException("Exit the old Power Profile Manager first.");
            FrequencyMonitor.Presets.Reset(source);FrequencyMonitor.Changed();LoadEditor();
        }
        catch(Exception ex){ShowError(ex);}
    }
    void DoImport()
    {
        if(!ConfirmDiscard())return;
        if(MessageBox.Show(this,"Import all saved AC and DC targets from Power Profile Manager? This replaces the frequency presets here and starts monitoring. Disable the old app's Windows startup and quit it first.","Import presets",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        try
        {
            if(FrequencyMonitor.LegacyRunning()) throw new InvalidOperationException("Exit the old Power Profile Manager first.");
            FrequencyMonitor.Presets.Import(FrequencyMonitor.LegacyFile);FrequencyMonitor.Changed();LoadEditor();
        }
        catch(Exception ex){ShowError(ex);}
    }
    void ShowError(Exception ex)=>MessageBox.Show(this,ex.Message,"Frequency limits",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
}
