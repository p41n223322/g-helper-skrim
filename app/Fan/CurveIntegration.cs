using GHelper.Fan;
using GHelper.Mode;
using GHelper.UI;
using System.Windows.Forms.DataVisualization.Charting;

namespace GHelper;

public partial class Fans
{
    Dictionary<AsusFan,Chart> FanCharts()
    {
        var charts=new Dictionary<AsusFan,Chart>{{AsusFan.CPU,chartCPU},{AsusFan.GPU,chartGPU}};
        if(AppConfig.Is("mid_fan"))charts.Add(AsusFan.Mid,chartMid);
        if(AppConfig.Is("xgm_fan"))charts.Add(AsusFan.XGM,chartXGM);
        return charts;
    }
    void AddCurveEditor()
    {
        var open=new RButton{Text="Edit fan curves…",Name="CurveEditor",Dock=DockStyle.Left,
            Width=TextRenderer.MeasureText("Edit fan curves…",Font).Width+36,Secondary=true};
        Controls["ThemeBar"]!.Controls.Add(open);
        open.Click+=(_,_)=>OpenCurves();
    }
    void OpenCurves()
    {
            try { EditCurves(); }
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Fan curves",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void StyleCurves(bool active)
    {
        var colors=CurveDraft.Colors();
        foreach(var (f,chart) in FanCharts())
        {
            Color C(int i)=>ColorTranslator.FromHtml(colors[f][i]);
            var line=chart.Series[0];
            line.Color=active?C(0):Color.Gray;
            line.MarkerColor=active?C(1):Color.Gray;
            line.BorderWidth=2;
            if(chart.Series.Count>1)
            {
                var floor=chart.Series[1];
                floor.BorderColor=C(2);floor.BorderWidth=1;floor.BorderDashStyle=ChartDashStyle.Dash;
                floor.Color=Color.FromArgb(58,C(3));
            }
        }
    }
    void EditCurves()
    {
        int mode=Modes.GetCurrent();
        var charts=FanCharts();
        var initial=charts.Keys.ToDictionary(f=>f,AppConfig.GetFanConfig);
        if(initial.Values.Any(p=>p.Length!=16))throw new InvalidDataException("Wait for the fan profiles to finish loading.");
        var floors=charts.Where(pair=>pair.Value.Series.Count>1).ToDictionary(pair=>pair.Key,
            pair=>pair.Value.Series[1].Points.Take(8).Select(p=>(byte)p.YValues[0]).ToArray());
        var enabled=AppConfig.IsApplyFans();
        using var editor=new CurveEditor(Modes.GetCurrentName(),initial,floors,
            (f,p)=>CurveDraft.Rpm(p,FanSensorControl.GetFanMin(f),FanSensorControl.GetFanMax(f)),
            clampFanDots,enabled,WindowThemes.For(this)??ThemeBook.Default);
        bool save=editor.ShowDialog(this)==DialogResult.OK;
        if(IsDisposed)return;
        StyleCurves(AppConfig.IsApplyFans()||AppConfig.IsApplyPower()&&AppConfig.IsFanRequired());
        if(!save)return;
        if(mode!=Modes.GetCurrent() || enabled!=AppConfig.IsApplyFans() ||
            !charts.Keys.ToHashSet().SetEquals(FanCharts().Keys) ||
            initial.Any(pair=>!pair.Value.SequenceEqual(AppConfig.GetFanConfig(pair.Key))))
            throw new InvalidOperationException("The mode or curves changed while editing. Reopen the editor to use current settings.");
        bool changed=false;
        foreach(var (f,data) in editor.Draft)
        {
            if(data.SequenceEqual(initial[f]))continue;
            AppConfig.SetFanConfig(f,data);
            var points=charts[f].Series[0].Points;
            points.Clear();
            for(int i=0;i<8;i++)points.AddXY(data[i],data[i+8]);
            changed=true;
        }
        if(changed && enabled)modeControl.AutoFans();
    }
}
