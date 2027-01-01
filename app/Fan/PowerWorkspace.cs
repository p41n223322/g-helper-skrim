using GHelper.Fan;
using GHelper.Mode;
using GHelper.Mode.Frequency;
using GHelper.UI;

namespace GHelper;

public partial class Fans
{
    readonly RButton coolingTab=new(){Text="Fans",Name="CoolingTab",BorderColor=colorEco,Secondary=true};
    readonly RButton monitorTab=new(){Text="Monitoring",Name="MonitorTab",BorderColor=colorStandard,Secondary=true};
    readonly Panel coolingPage=new(){Dock=DockStyle.Fill,Visible=false,AutoScroll=true,Name="CoolingPage"};
    readonly Panel monitorPage=new(){Dock=DockStyle.Fill,Visible=false,AutoScroll=true,Name="MonitorPage"};
    readonly Label powerState=new(){Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(6,7,0,4)};
    readonly Label sensorStatus=new(){Dock=DockStyle.Top,AutoSize=true,Padding=new Padding(6)};
    readonly Dictionary<string,Label> readings=new();
    readonly System.Windows.Forms.Timer sampleTimer=new(){Interval=2000};
    bool sampling;

    // Hardware-free layout fixture for Windows CI.
    internal Fans(IFrequencyPanelBackend fixture)
    {
        InitializeComponent();
        frequencyPanel=new FrequencyPanel(()=>ToggleNavigation(0),fixture){Visible=false};
        panelSliders.Controls.Add(frequencyPanel);
        frequencyPanel.BringToFront();
        FrequencyPanel.AddLauncher(panelPower,panelApplyPower,()=>ToggleNavigation(3));
        buttonAdvanced.Visible=panelCPU.Visible=panelFast.Visible=panelCPUTemp.Visible=false;
        panelCrossLoad.Visible=panelGPUtoCPU.Visible=panelHysteresis.Visible=false;
        labelLeftTotal.Text="PL1 (CPU sustained)";
        labelLeftSlow.Text="PL2 (CPU long boost)";
        labelTotal.Text="65W";labelSlow.Text="90W";
        buttonCPU.Click+=ButtonCPU_Click;
        buttonGPU.Click+=ButtonGPU_Click;
        BuildWorkspace(true);
        WindowThemes.Attach(this);
        AddCurveEditor();
        ControlHelper.Adjust(this);
        ToggleNavigation(0);
    }

    void BuildWorkspace(bool preview=false)
    {
        SuspendLayout();
        foreach(var page in new[]{panelPower,panelGPU})
        {
            page.AutoSize=false;
            page.AutoScroll=true;
            page.Dock=DockStyle.Fill;
        }
        Load+=(_,_)=>
        {
            int height=Math.Min(Screen.FromControl(this).WorkingArea.Height-20,620*DeviceDpi/96);
            MinimumSize=new Size(MinimumSize.Width,Math.Max(MinimumSize.Height,height));
        };
        Controls.Add(panelNav);
        panelNav.SendToBack();
        tableNav.SuspendLayout();
        tableNav.Controls.Clear();
        tableNav.ColumnStyles.Clear();
        tableNav.ColumnCount=5;
        RButton[] tabs=[buttonCPU,buttonGPU,coolingTab,monitorTab,buttonAdvanced];
        for(int i=0;i<tabs.Length;i++)
        {
            tableNav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            tabs[i].Dock=DockStyle.Fill;
            tabs[i].Margin=buttonCPU.Margin;
            tableNav.Controls.Add(tabs[i],i,0);
        }
        void ResizeNav()
        {
            for(int i=0;i<tabs.Length;i++)
            {
                bool hidden=(i==4||i==1)&&!tabs[i].Visible;
                var col=tableNav.ColumnStyles[i];
                col.SizeType=hidden?SizeType.Absolute:SizeType.Percent;
                col.Width=hidden?0:100;
            }
        }
        buttonAdvanced.VisibleChanged+=(_,_)=>ResizeNav();
        buttonGPU.VisibleChanged+=(_,_)=>ResizeNav();
        Shown+=(_,_)=>ResizeNav();
        tableNav.ResumeLayout(true);
        coolingTab.Click+=(_,_)=>ToggleNavigation(4);
        monitorTab.Click+=(_,_)=>ToggleNavigation(5);
        foreach(var page in new[]{coolingPage,monitorPage})
        {
            panelSliders.Controls.Add(page);
            page.BringToFront();
        }

        RButton Link(Panel parent,string title,Action click)
        {
            var b=new RButton{Text=title,Name=title,Dock=DockStyle.Top,AutoSize=true,Secondary=true,Padding=new Padding(3)};
            b.Click+=(_,_)=>click();
            parent.Controls.Add(b);b.BringToFront();
            return b;
        }
        void Heading(Panel parent,string heading)
        {
            var h=new Label{Text=heading,Dock=DockStyle.Top,AutoSize=true,Font=new Font(Font,FontStyle.Bold),Padding=new Padding(5,14,0,6)};
            parent.Controls.Add(h);h.BringToFront();
        }
        void Metric(Panel parent,string key,string title)
        {
            var row=new TableLayoutPanel{AutoSize=true,Dock=DockStyle.Top,ColumnCount=2,RowCount=1,Padding=new Padding(4,5,4,5)};
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
            row.Controls.Add(new Label{AutoSize=true,Text=title,Anchor=AnchorStyles.Left},0,0);
            var value=new Label{AutoSize=true,Text="—",Anchor=AnchorStyles.Right,Name=key};
            readings.Add(key,value);row.Controls.Add(value,1,0);
            parent.Controls.Add(row);row.BringToFront();
        }
        Link(panelPower,"Edit CPU limits && presets…",()=>OpenPower(false));
        panelPower.Controls.Add(powerState);powerState.BringToFront();
        void State()=>powerState.Text=checkApplyPower.Checked?"CPU limits  •  Enabled":"CPU limits  •  Off";
        checkApplyPower.CheckedChanged+=(_,_)=>State();State();
        Link(panelGPU,"Edit GPU limits && presets…",()=>OpenPower(true));
        Heading(coolingPage,"Cooling");
        Metric(coolingPage,"fanState","Fan curves");
        Metric(coolingPage,"fanCPU","CPU fan");
        Metric(coolingPage,"fanGPU","GPU fan");
        Metric(coolingPage,"fanMid","Mid fan");
        Heading(coolingPage,"Temperatures");
        Metric(coolingPage,"tempCPU","CPU");
        Metric(coolingPage,"tempGPU","GPU");
        Link(coolingPage,"Edit fan curves…",()=>OpenCurves());
        coolingPage.VisibleChanged+=(_,_)=>
        {
            if(Controls["ThemeBar"]?.Controls["CurveEditor"] is Button b)b.Visible=!coolingPage.Visible;
        };
        Heading(monitorPage,"CPU");
        Metric(monitorPage,"cpuTemp","Temperature");
        Metric(monitorPage,"cpuPower","Package power");
        Metric(monitorPage,"cpuClock","Clock");
        Metric(monitorPage,"cpuSet","PL1 / PL2 set");
        Metric(monitorPage,"cpuRead","ACPI A3 / A0");
        Heading(monitorPage,"GPU");
        Metric(monitorPage,"gpuTemp","Temperature");
        Metric(monitorPage,"gpuPower","Power draw");
        Metric(monitorPage,"gpuClock","Core clock");
        Metric(monitorPage,"gpuSet","Power + boost set");
        Metric(monitorPage,"gpuRead","Enforced limit");
        monitorPage.Controls.Add(sensorStatus);sensorStatus.BringToFront();
        sensorStatus.MaximumSize=new Size(panelSliders.Width-18,0);
        monitorPage.SizeChanged+=(_,_)=>sensorStatus.MaximumSize=new Size(Math.Max(100,monitorPage.Width-18),0);
        if(preview){sampleTimer.Dispose();ResumeLayout(true);return;}
        sampleTimer.Tick+=(_,_)=>Sample();
        void Schedule()
        {
            sampleTimer.Enabled=Visible&&(coolingPage.Visible||monitorPage.Visible);
            if(sampleTimer.Enabled)Sample();
        }
        coolingPage.VisibleChanged+=(_,_)=>Schedule();
        monitorPage.VisibleChanged+=(_,_)=>Schedule();
        Disposed+=(_,_)=>sampleTimer.Dispose();
        ResumeLayout(true);
    }

    internal PowerField[] Fields(bool gpu)
    {
        var fields=new List<PowerField>();
        void Add(TrackBar track,string key,string caption,string unit="W",int step=1,int offset=0)
        {
            if(track.Visible && track.Enabled)
                fields.Add(new(key,caption,unit,track.Minimum+offset,track.Maximum+offset,track.Value+offset,step));
        }
        if(gpu)
        {
            Add(trackGPUPower,"Power","GPU power",offset:gpuPowerBase);
            Add(trackGPUBoost,"Boost","Dynamic Boost");
            Add(trackGPUTemp,"Target","Temperature target","°C");
            Add(trackGPUClockLimit,"Clock","Core limit","MHz",5);
            Add(trackGPUCore,"Core","Core offset","MHz",5);
            Add(trackGPUMemory,"Memory","Memory offset","MHz",5);
        }
        else
        {
            Add(trackTotal,"Total",labelLeftTotal.Text);
            Add(trackSlow,"Slow",labelLeftSlow.Text);
            Add(trackFast,"Fast",labelLeftFast.Text);
            Add(trackCPU,"CPU",labelLeftCPU.Text);
            Add(trackCrossLoad,"Cross",labelLeftCrossLoad.Text);
            Add(trackGPUtoCPU,"Transfer",labelLeftGPUtoCPU.Text,"W",AsusACPI.StepGPUtoCPU);
            Add(trackCPUTemp,"Temperature",labelLeftCPUTemp.Text,"°C");
        }
        return fields.ToArray();
    }
    internal readonly record struct PowerContext(int Mode,Program.PowerSource Source,bool Enabled);
    PowerContext CurrentPowerContext()=>new(Modes.GetCurrent(),Program.currentSource,checkApplyPower.Checked);

    void OpenPower(bool gpu)
    {
        try
        {
            var before=Fields(gpu);
            if(before.Length==0){MessageBox.Show(this,"No supported limits available.");return;}
            var context=CurrentPowerContext();
            bool enabled=context.Enabled;
            using var editor=new PowerEditor(gpu?"GPU":"CPU",Modes.GetCurrentName(),before,WindowThemes.For(this)??ThemeBook.Default,
                gpu||enabled?"Save and apply":"Save to mode",gpu?"Maximum core limit means Default. Offsets affect stability.":
                enabled?"Apply Power Limits is on.":"Apply Power Limits is off. Saving leaves it off.");
            if(editor.ShowDialog(this)!=DialogResult.OK||IsDisposed)return;
            if(context!=CurrentPowerContext() || !Fields(gpu).SequenceEqual(before))
                throw new InvalidOperationException("Mode, source or limits changed. Reopen the editor.");
            var data=editor.Values;
            PowerEditor.Validate(before,data);
            bool Set(TrackBar t,string key,int offset=0)
            {
                if(!data.TryGetValue(key,out int value)||t.Value==value-offset)return false;
                t.Value=value-offset;return true;
            }
            if(!gpu)
            {
                if(Set(trackTotal,"Total")|Set(trackSlow,"Slow")|Set(trackFast,"Fast")|Set(trackCPU,"CPU")|
                    Set(trackCrossLoad,"Cross")|Set(trackGPUtoCPU,"Transfer")|Set(trackCPUTemp,"Temperature"))
                {
                    SavePower();
                    if(enabled)TrackPower_MouseUp(null,null!);
                }
                return;
            }
            bool watts=Set(trackGPUPower,"Power",gpuPowerBase)|Set(trackGPUBoost,"Boost")|Set(trackGPUTemp,"Target");
            bool limit=Set(trackGPUClockLimit,"Clock");
            bool offsets=Set(trackGPUCore,"Core")|Set(trackGPUMemory,"Memory");
            if(watts)trackGPUPower_Scroll(null,EventArgs.Empty);
            if(limit)trackGPUClockLimit_Scroll(null,EventArgs.Empty);
            if(offsets)trackGPU_Scroll(trackGPUCore,EventArgs.Empty);
            if(watts)modeControl.SetGPUPower();
            if(limit||offsets)modeControl.SetGPUClocks(true);
        }
        catch(Exception ex){MessageBox.Show(this,ex.Message,"Power limits",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
}
