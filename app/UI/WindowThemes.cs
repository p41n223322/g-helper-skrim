using System.Text.Json;
using System.Text.RegularExpressions;

namespace GHelper.UI;

internal sealed class ThemeBook
{
    internal static readonly Dictionary<string,string> Windows = new()
    {
        ["SettingsForm"]="GHelper", ["Fans"]="Fans + Power", ["Extra"]="Extra",
        ["Updates"]="Updates", ["Matrix"]="AniMe Matrix", ["Slash"]="Slash Lighting",
        ["OverlayConfig"]="Overlay settings", ["Handheld"]="Handheld",
        ["AsusKeyboardSettings"]="Keyboard", ["AsusMouseSettings"]="Mouse",
        ["AsusHeadsetSettings"]="Headset"
    };
    internal static readonly string[] Names = ["Window", "Text", "Buttons", "Secondary", "Borders", "Selection", "Chart", "Grid", "Accent"];
    public int Version { get; set; } = 1;
    public Dictionary<string,string[]> Items { get; set; } = new();
    public string[]? Palette { get; set; }
    internal static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    internal static bool Valid(string? s) => s!=null && Regex.IsMatch(s,@"\A#[0-9A-Fa-f]{6}\z");
    internal static Color ColorAt(string[] colors,int index) => ColorTranslator.FromHtml(colors[index]);
    internal static string[] Default => new[]{RForm.formBack,RForm.foreMain,RForm.buttonMain,RForm.buttonSecond,
        RForm.borderMain,RForm.borderSecond,RForm.chartMain,RForm.chartGrid,RForm.colorStandard}.Select(Hex).ToArray();
    internal ThemeBook With(string? key, string[]? colors)
    {
        var next = new ThemeBook { Items = new(Items) };
        foreach(var id in Windows.Keys)
        {
            if(key!=null && key!=id) continue;
            if(colors==null) next.Items.Remove(id);
            else next.Items[id]=(string[])colors.Clone();
        }
        return next;
    }
    void Validate(bool single)
    {
        static bool Good(string[]? p) => p?.Length==Names.Length && p.All(Valid);
        if(Version!=1 || Items==null || (single ? !Good(Palette) || Items.Count!=0 : Palette!=null) ||
           Items.Any(pair=>!Windows.ContainsKey(pair.Key)|| !Good(pair.Value)))
            throw new InvalidDataException("Invalid theme or wrong file type.");
    }
    internal static ThemeBook Read(string path,bool single=false)
    {
        if(new FileInfo(path).Length>65536) throw new InvalidDataException("Theme is too large.");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("Version",out _) ||
           !root.TryGetProperty(single?"Palette":"Items",out _)) throw new InvalidDataException("Invalid theme file.");
        var result=root.Deserialize<ThemeBook>(new JsonSerializerOptions{UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow})!;
        result.Validate(single);
        return result;
    }
    internal void Write(string path)
    {
        Validate(Palette!=null);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
            File.Move(temp,path,true);
        }
        finally { File.Delete(temp); }
    }
}

internal static class WindowThemes
{
    internal static string StorageFolder { get; set; } =Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"GHelper","Themes");
    static string Active=>Path.Combine(StorageFolder,"active.json");
    internal static string Backup=>Path.Combine(StorageFolder,"before-all.json");
    static ThemeBook? current;
    internal static ThemeBook Book => current ??= Load();
    static ThemeBook Load()
    {
        try { if(File.Exists(Active))return ThemeBook.Read(Active); }
        catch(Exception ex){ Logger.WriteLine("Theme load failed: "+ex.Message); }
        return new ThemeBook();
    }
    internal static void Commit(ThemeBook next,bool all)
    {
        if(all) Book.Write(Backup);
        if(File.Exists(Active))File.Copy(Active,Active+".bak",true);
        next.Write(Active);
        var previous=Book;
        current=next;
        foreach(var form in Application.OpenForms.OfType<RForm>().ToArray())
            if(!form.IsDisposed && ThemeBook.Windows.ContainsKey(form.GetType().Name))
            {
                string id=form.GetType().Name;
                if(!all && (previous.Items.GetValueOrDefault(id)??Array.Empty<string>())
                    .SequenceEqual(next.Items.GetValueOrDefault(id)??Array.Empty<string>()))continue;
                ControlHelper.Adjust(form);
                form.Invalidate(true);
            }
    }
    internal static string[]? For(Control control)
    {
        var form=control as Form ?? control.FindForm();
        return form==null ? null : Book.Items.GetValueOrDefault(form.GetType().Name);
    }
    internal static Color Get(Control control,int index,Color fallback) =>
        For(control) is {} colors ? ThemeBook.ColorAt(colors,index) : fallback;

    internal static void Attach(RForm form)
    {
        string key=form.GetType().Name;
        if(!ThemeBook.Windows.ContainsKey(key) || form.Controls.ContainsKey("ThemeBar"))return;
        var keyboard=key=="SettingsForm"?form.Controls["panelKeyboard"]:null;
        bool main=keyboard!=null;
        int size=form.Font.Height+10;
        var bar=new Panel {Name="ThemeBar", Dock=main?DockStyle.Top:DockStyle.Bottom,Height=main?size+6:size,
            Padding=main?new Padding(keyboard!.Padding.Left,5,keyboard.Padding.Right,0):Padding.Empty};
        var open=new RButton {Name="ThemeLauncher",Text=main?"★  Themes":"★",AccessibleName="Edit window theme",
            Dock=main?DockStyle.Left:DockStyle.Right,Width=main?TextRenderer.MeasureText("★  Themes",form.Font).Width+24:size,Secondary=true};
        var tip=new ToolTip();
        tip.SetToolTip(open,"Edit window theme");
        open.Disposed+=(_,_)=>tip.Dispose();
        open.Click+=(_,_)=>ThemeEditor.Open(form,key);
        bar.Controls.Add(open);
        form.SuspendLayout();
        if(!form.AutoSize)form.ClientSize=new Size(form.ClientSize.Width,form.ClientSize.Height+bar.Height);
        form.Controls.Add(bar);
        if(main)form.Controls.SetChildIndex(bar,form.Controls.GetChildIndex(keyboard!));
        else bar.SendToBack();
        form.ResumeLayout(true);
    }
}
