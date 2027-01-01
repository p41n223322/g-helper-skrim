using PawnIO;
using GHelper.Helpers;
using GHelper.Mode;
using GHelper.Mode.Frequency;

namespace GHelper;

public partial class Fans
{
    static Dictionary<string,string> ReadWorkspace(bool monitor)
    {
        string Temp(float? t)=>t>0?TempHelper.FormatTemp(t.Value):"—";
        string Watts(float? p)=>p>=0?$"{p:0.#} W":"—";
        string Clock(int? mhz)=>mhz>0?$"{mhz} MHz":"—";
        string Acpi(uint id)
        {
            int w=Program.acpi.DeviceGet(id);
            return w>0 && w<=AsusACPI.MaxTotal?w+" W":"—";
        }
        var values=new Dictionary<string,string>();
        if(!monitor)
        {
            values["fanCPU"]=HardwareControl.cpuFan??"—";
            values["fanGPU"]=HardwareControl.gpuFan??"—";
            values["fanMid"]=AppConfig.Is("mid_fan")?HardwareControl.midFan??"—":"—";
            values["tempCPU"]=Temp(HardwareControl.cpuTemp);
            values["tempGPU"]=Temp(HardwareControl.gpuTemp);
            return values;
        }
        bool nvidia=HardwareControl.GpuControl?.IsNvidia==true;
        values["cpuTemp"]=Temp(HardwareControl.cpuTemp);
        values["gpuTemp"]=Temp(HardwareControl.gpuTemp);
        if(!HardwareControl.readPower)HardwareControl.InitCPUPowerAsync();
        values["cpuPower"]=Watts(HardwareControl.readPower?HardwareControl.cpuPower:HardwareControl.GetCPUPower());
        values["gpuPower"]=Watts(HardwareControl.readPower?HardwareControl.gpuPower:HardwareControl.GetGPUPower());
        values["cpuClock"]=Clock(HardwareControl.readClocks?HardwareControl.cpuClock:HardwareControl.GetCPUClock());
        try { values["gpuClock"]=Clock(HardwareControl.readClocks?HardwareControl.gpuClock:HardwareControl.GpuControl?.GetGpuClock()); }
        catch { values["gpuClock"]="—"; }
        values["gpuRead"]=nvidia?Watts(NvmlHelper.EnforcedLimit()):"—";
        values["cpuRead"]=!CpuInfo.IsAMD && Program.acpi.IsSupported(AsusACPI.PPT_APUA0)
            ?Acpi(AsusACPI.PPT_APUA3)+" / "+Acpi(AsusACPI.PPT_APUA0):"—";
        return values;
    }

    async void Sample()
    {
        if(sampling||!Visible||IsDisposed)return;
        sampling=true;
        bool monitor=monitorPage.Visible;
        try
        {
            int mode=Modes.GetCurrent();
            bool refresh=Program.settingsForm is { Visible:false } && !AppConfig.Is("sensors_always");
            var data=await Task.Run(()=>
            {
                if(refresh)HardwareControl.ReadSensors();
                return ReadWorkspace(monitor);
            });
            if(IsDisposed||!Visible||monitor!=monitorPage.Visible||mode!=Modes.GetCurrent())return;
            foreach(var pair in data)readings[pair.Key].Text=pair.Value;
            readings["fanState"].Text=checkApplyFans.Checked || (checkApplyPower.Checked && AppConfig.IsFanRequired())?"Custom":"Automatic";
            readings["cpuSet"].Text=!checkApplyPower.Checked?"Off":CpuInfo.IsAMD?"—":$"{trackTotal.Value} / {trackSlow.Value} W";
            readings["gpuSet"].Text=gpuVisible && isGPUPower?$"{gpuPowerBase+trackGPUPower.Value} + {trackGPUBoost.Value} W":"—";
            sensorStatus.Text=$"{Modes.GetCurrentName()}   •   {DateTime.Now:HH:mm:ss}\n—  Unavailable\n"+FrequencyMonitor.Status;
        }
        catch(Exception ex)
        {
            if(IsDisposed)return;
            foreach(var label in readings.Values)label.Text="—";
            sensorStatus.Text="Sensors unavailable";
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        finally {sampling=false;}
    }
}
