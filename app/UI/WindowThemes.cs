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
    internal static readonly string[] Names = ["Window", "Text", "Buttons", "Secondary", "Borders", "Selection", "Chart", "Grid", "Accent", "Checkbox border", "Checked fill", "Checkmark"];
    internal const int CheckboxBorder = 9, CheckboxFill = 10, Checkmark = 11;
    public int Version { get; set; } = 2;
    public Dictionary<string,string[]> Items { get; set; } = new();
    public string[]? Palette { get; set; }
    public Dictionary<string,string> Fonts { get; set; } = new();
    public string? FontFamily { get; set; }
    internal static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    internal static bool Valid(string? s) => s!=null && Regex.IsMatch(s,@"\A#[0-9A-Fa-f]{6}\z");
    internal static Color ColorAt(string[] colors,int index) => ColorTranslator.FromHtml(colors[index]);
    internal static string[] Default => ExpandLegacy(new[]{RForm.formBack,RForm.foreMain,RForm.buttonMain,RForm.buttonSecond,
        RForm.borderMain,RForm.borderSecond,RForm.chartMain,RForm.chartGrid,RForm.colorStandard}.Select(Hex).ToArray());
    internal static string[] ExpandLegacy(string[] colors)
    {
        var accent=ColorAt(colors,8);
        var mark=(accent.R*299+accent.G*587+accent.B*114)>=150000?Color.Black:Color.White;
        return [..colors,colors[8],colors[8],Hex(mark)];
    }
    internal ThemeBook With(string? key, string[]? colors, string? font=null)
    {
        var next = new ThemeBook { Items = new(Items), Fonts = new(Fonts) };
        foreach(var id in Windows.Keys)
        {
            if(key!=null && key!=id) continue;
            if(colors==null) next.Items.Remove(id);
            else next.Items[id]=(string[])colors.Clone();
            if(font==null)next.Fonts.Remove(id);
            else next.Fonts[id]=font;
        }
        return next;
    }
    void Validate(bool single)
    {
        bool Good(string[]? p) => p?.Length==(Version==1?9:Names.Length) && p.All(Valid);
        static bool GoodFont(string? value)=>!string.IsNullOrWhiteSpace(value) && value.Length<=128 && !value.Any(char.IsControl);
        if(Version is not (1 or 2) || Items==null || Fonts==null ||
           (single ? !Good(Palette) || Items.Count!=0 || Fonts.Count!=0 : Palette!=null || FontFamily!=null) ||
           Items.Any(pair=>!Windows.ContainsKey(pair.Key)|| !Good(pair.Value)) ||
           Fonts.Any(pair=>!Windows.ContainsKey(pair.Key)||!GoodFont(pair.Value)) ||
           (FontFamily!=null && !GoodFont(FontFamily)))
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
        if(result.Version==1)
        {
            foreach(var key in result.Items.Keys.ToArray())result.Items[key]=ExpandLegacy(result.Items[key]);
            if(result.Palette!=null)result.Palette=ExpandLegacy(result.Palette);
            result.Version=2;
        }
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
        var previous=Book;
        next.Write(Active);
        current=next;
        foreach(var form in Application.OpenForms.OfType<RForm>().ToArray())
            if(!form.IsDisposed && ThemeBook.Windows.ContainsKey(form.GetType().Name))
            {
                string id=form.GetType().Name;
                if(!all && (previous.Items.GetValueOrDefault(id)??Array.Empty<string>())
                    .SequenceEqual(next.Items.GetValueOrDefault(id)??Array.Empty<string>()) &&
                    previous.Fonts.GetValueOrDefault(id)==next.Fonts.GetValueOrDefault(id))continue;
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
        if(!ThemeBook.Windows.ContainsKey(key) || form.Controls.Find("ThemeBar",true).Length!=0)return;
        var keyboard=key=="SettingsForm"?form.Controls["panelKeyboard"]:null;
        var row=keyboard?.Controls["tableLayoutKeyboard"];
        var extra=row?.Controls["buttonKeyboard"];
        bool main=keyboard!=null && row!=null && extra!=null;
        int size=form.Font.Height+10;
        int gap=main?Math.Max(2,extra!.Margin.Top):0;
        var bar=new Panel {Name="ThemeBar", Dock=main?DockStyle.Top:DockStyle.Bottom,Height=size+gap,
            Padding=main?new Padding(0,gap,row!.Padding.Right+extra!.Margin.Right,0):Padding.Empty};
        var open=new RButton {Name="ThemeLauncher",Text="★",AccessibleName="Edit window theme",
            Dock=DockStyle.Right,Width=size,Secondary=true};
        var tip=new ToolTip();
        tip.SetToolTip(open,"Edit window theme");
        open.Disposed+=(_,_)=>tip.Dispose();
        open.Click+=(_,_)=>ThemeEditor.Open(form,key);
        bar.Controls.Add(open);
        form.SuspendLayout();
        if(main)
        {
            keyboard!.SuspendLayout();
            keyboard.Controls.Add(bar);
            keyboard.Controls.SetChildIndex(bar,keyboard.Controls.GetChildIndex(row!));
            keyboard.ResumeLayout(true);
        }
        else
        {
            if(!form.AutoSize)form.ClientSize=new Size(form.ClientSize.Width,form.ClientSize.Height+bar.Height);
            form.Controls.Add(bar);
            bar.SendToBack();
        }
        form.ResumeLayout(true);
    }
}
