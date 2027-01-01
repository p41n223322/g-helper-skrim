using System.Text.Json;

namespace GHelper.Fan;

internal sealed class CurveDraft
{
    internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"GHelper","FanCurves");
    internal static string FileFor(string name)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Length>48||name!=name.Trim()||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new InvalidDataException("Choose a valid preset name (1–48 characters).");
        return Path.Combine(Folder,"curve-"+name+".json");
    }
    internal static void Write<T>(string path,T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { File.WriteAllText(tmp,JsonSerializer.Serialize(value)); File.Move(tmp,path,true); }
        finally { File.Delete(tmp); }
    }
    internal static T Read<T>(string path) where T:class
    {
        if(new FileInfo(path).Length>32768) throw new InvalidDataException("Preset too large.");
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path))??throw new InvalidDataException("Empty preset.");
    }
    internal static void Validate(byte[]? points,Func<int,int>? rpm=null)
    {
        string Speed(int d)=>rpm==null?d+"%":rpm(d)+" RPM";
        if(points?.Length!=16)throw new InvalidDataException("Expected eight points.");
        for(int i=0;i<8;i++)
        {
            int x=points[i],y=points[i+8];
            if(x<20||x>110||y>100||y*5<(x-70)*6 || i>0 && (x<=points[i-1]||y<points[i+7]))
                throw new InvalidDataException($"Point {i+1} needs increasing temperatures, non-decreasing speed and at least {Speed(Math.Max(0,(int)Math.Ceiling((x-70)*1.2)))} at {x} °C.");
        }
        if(points[7]<90 || points[15]<36)throw new InvalidDataException($"End at 90 °C or above with at least {Speed(36)}.");
    }
    internal static Dictionary<AsusFan,byte[]> Load(string name,IEnumerable<AsusFan> fans)
    {
        var data=Read<Dictionary<AsusFan,byte[]>>(FileFor(name));
        if(!data.Keys.ToHashSet().SetEquals(fans))throw new InvalidDataException("This preset uses a different set of fans.");
        foreach(var p in data.Values)Validate(p);
        return data;
    }
    internal static int Rpm(int speed,int min,int max)=>speed==0?0:(min*100+(max-min)*speed)/200*200;
    internal static string ColorsPath=>Path.Combine(Folder,"colors.json");
    internal static Dictionary<AsusFan,string[]> Colors()
    {
        var result=new Dictionary<AsusFan,string[]>();
        foreach(var f in Enum.GetValues<AsusFan>())
        {
            string c=f switch{AsusFan.CPU=>"#3AAEEF",AsusFan.GPU=>"#FF2033",AsusFan.Mid=>"#06B48A",_=>"#FFA500"};
            result[f]=[c,c,c,c];
        }
        try
        {
            if(File.Exists(ColorsPath))
                foreach(var pair in Read<Dictionary<AsusFan,string[]>>(ColorsPath))
                    if(result.ContainsKey(pair.Key)&&pair.Value?.Length==4&&pair.Value.All(UI.ThemeBook.Valid))result[pair.Key]=pair.Value;
        }
        catch(Exception ex){Logger.WriteLine("Fan colors: "+ex.Message);}
        return result;
    }
}
