using System;
using System.IO.MemoryMappedFiles;
using System.Text;
using GHelper.Mode.Frequency;
internal static class FrequencyTests
{
    static int checks;
    static void Check(bool v,string name) { if(!v) throw new Exception(name); Console.WriteLine("OK "+name); checks++; }
    static ClockSample Sample(long stamp,double mhz) { return new ClockSample { Stamp=stamp,MHz=mhz,Count=24 }; }
    static void Put(MemoryMappedViewAccessor m,int off,string s) { var b=Encoding.ASCII.GetBytes(s); m.WriteArray(off,b,0,b.Length); }
    internal static void Run()
    {
        var g=new LimitGuard();
        Check(g.Check(1,true,4200,4200,new ClockSample())==null,"single drift ignored");
        Check(g.Check(2,true,4200,4200,new ClockSample())=="WINDOWS","two plan mismatches without sensors");
        g.Reset();
        Check(g.Check(3,false,4200,4200,Sample(1,5200))==null && g.Check(4,false,4200,4200,Sample(1,5200))==null && g.Check(5,false,4200,4200,Sample(1,5200))==null,"duplicates ignored");
        Check(g.Check(6,false,4200,4200,Sample(2,4100))==null,"short spike cleared");
        for(int i=3;i<8;i++) Check(g.Check(i+4,false,4200,4200,Sample(i,4350))==null,"tolerance "+i);
        Check(g.Check(12,false,4200,4200,Sample(8,5200))==null && g.Check(14,false,4200,4200,Sample(9,5200))==null && g.Check(16,false,4200,4200,Sample(10,5200))=="CLOCK","sustained drift with correct Windows plan");
        g.Written(16,true);
        Check(g.Check(18,false,4200,4200,Sample(11,5200))==null && g.Check(20,false,4200,4200,Sample(12,5200))==null && g.Check(22,false,4200,4200,Sample(13,5200))==null,"backoff");
        Check(g.Check(26,false,4200,4200,Sample(14,5200))=="CLOCK","retry after backoff");
        g.Reset();
        for(int i=1;i<7;i++) if(g.Check(i,false,0,0,Sample(i,5200))!=null) throw new Exception("unlimited");
        Check(g.Check(7,false,4000,4200,Sample(7,5200))==null,"different limits and unlimited");
        g.Check(20,false,4200,4200,Sample(7,5200));
        Check(g.Stale,"stale sensor");
        using(var map=MemoryMappedFile.CreateNew(null,16384))
        using(var m=map.CreateViewAccessor())
        {
           m.Write(0,0x48576953);m.Write(12,1234L);m.Write(20,48);m.Write(24,392);m.Write(28,2);
           m.Write(32,1024);m.Write(36,460);m.Write(40,5);
           Put(m,56,"CPU [#0]: Intel Core Ultra 9 275HX"); Put(m,448,"GPU [#0]");
           string[] names={"P-core 0 Clock","E-core 4 Takt","P-core 0 Effective Clock","Core 0 Clock","Ring/LLC Clock"};
           double[] values={4100,3500,5444,6200,5500};
           for(int i=0;i<5;i++){
               int off=1024+i*460;m.Write(off,6);m.Write(off+4,i==3?1:0);Put(m,off+12,names[i]);
               Put(m,off+268,"MHz");m.Write(off+284,values[i]);m.Write(off+300,5900.0);
           }
           var snap=ClockSample.Decode(m);
           Check(snap.Count==2 && snap.MHz==4100 && snap.Stamp==1234,"current core clocks, excluding historic max, GPU, ring and effective clocks");
           m.Write(40,10000000);Check(ClockSample.Decode(m).Count==0,"invalid memory bounds");
        }
        CheckPresets();
        Console.WriteLine(checks+" frequency checks passed");
    }
    static void CheckPresets()
    {
        string path=Path.Combine(Path.GetTempPath(),"frequency-test-"+Guid.NewGuid());
        Directory.CreateDirectory(path);
        try
        {
            string file=Path.Combine(path,"frequency-limits.json");
            var p=new FrequencyPresets(file);
            Check(!p.HasAny && p.Get(0,FrequencySource.AC)==null,"no default writes");
            p.Save(0,FrequencySource.AC,new(4200,4200,0));
            Check(p.Get(0,FrequencySource.DC)==null,"independent source");
            p=new FrequencyPresets(file);
            Check(p.Error==null && p.Get(0,FrequencySource.AC)==new FrequencyLimits(4200,4200,0),"persist and reload");
            string legacy="Silent.AC=3200,3200,0\nSilent.DC=2000,2000,0\nBalanced.AC=4200,4200,0\nBalanced.DC=3000,3000,0\nTurbo.AC=0,0,0\nTurbo.DC=3500,3500,0";
            string ini=Path.Combine(path,"presets.ini");
            Check(!p.CanImport(ini),"no import without legacy file");
            File.WriteAllText(ini,legacy.Replace("Balanced.AC=4200,4200,0","Balanced.AC=5300,5300,0"));
            p.Save(1,FrequencySource.DC,default);
            Check(p.CanImport(ini),"partial presets allow migration");
            p.Import(ini);
            p=new FrequencyPresets(file);
            Check(!p.CanImport(ini),"complete migration stays hidden on restart");
            Check(p.Get(0,FrequencySource.AC)==new FrequencyLimits(4200,4200,0) && p.Get(1,FrequencySource.DC)==default(FrequencyLimits),"preserve customized and unlimited limits");
            var before=File.ReadAllText(file);
            p.Import(ini);
            Check(File.ReadAllText(file)==before,"repeat import leaves presets intact");
            Check(p.Get(2,FrequencySource.AC)==new FrequencyLimits(3200,3200,0) && p.Get(0,FrequencySource.DC)==new FrequencyLimits(3000,3000,0),"legacy profile mapping");
            p.Reset(FrequencySource.AC);
            Check(p.Get(2,FrequencySource.AC)==default(FrequencyLimits) && p.Get(0,FrequencySource.DC)==new FrequencyLimits(3000,3000,0),"reset only selected source");
            File.WriteAllText(ini,legacy.Replace("3200,3200,0","99,3200,0"));
            bool rejected=false;
            try { p.Import(ini); } catch(FormatException){rejected=true;}
            Check(rejected && p.Get(0,FrequencySource.DC)==new FrequencyLimits(3000,3000,0),"reject bad legacy without changing targets");
            File.WriteAllText(file,"broken");
            p=new FrequencyPresets(file);
            Check(p.Error!=null && !p.HasAny && !p.CanImport(ini),"corrupt file is not applied");
        }
        finally {Directory.Delete(path,true);}
    }
}