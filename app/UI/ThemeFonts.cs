using System.Runtime.CompilerServices;

namespace GHelper.UI;

internal static class ThemeFonts
{
    // Do not touch form/container fonts: changing those could trigger automatic layout scaling.
    // Preserve each control's original point size and style, including bold labels.
    private sealed class State
    {
        internal readonly Font Original;
        internal Font? Applied;
        internal string? Family;
        internal State(Control control)
        {
            Original=control.Font;
            control.Disposed+=(_,_)=>Applied?.Dispose();
        }
    }
    private static readonly ConditionalWeakTable<Control,State> states=new();
    private static string[]? installed;
    internal static string[] Installed=>installed??=FontFamily.Families.Select(f=>f.Name)
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).ToArray();
    internal static Font? Create(string? name,Font original)
    {
        if(name==null || !Installed.Contains(name,StringComparer.OrdinalIgnoreCase))return null;
        try
        {
            using var family=new FontFamily(name);
            var style=original.Style;
            if(!family.IsStyleAvailable(style))
            {
                if(family.IsStyleAvailable(FontStyle.Regular))style=FontStyle.Regular;
                else return null;
            }
            return new Font(family,original.Size,style,original.Unit,original.GdiCharSet,original.GdiVerticalFont);
        }
        catch(ArgumentException){return null;}
    }
    static IEnumerable<Control> TextControls(Control root)
    {
        foreach(Control child in root.Controls)
        {
            if(child is ButtonBase or Label or ComboBox or TextBoxBase or NumericUpDown)
                yield return child;
            foreach(var descendant in TextControls(child))yield return descendant;
        }
    }
    internal static void Apply(RForm form)
    {
        var family=WindowThemes.Book.Fonts.GetValueOrDefault(form.GetType().Name);
        if(family!=null && !Installed.Contains(family,StringComparer.OrdinalIgnoreCase))family=null;
        foreach(var control in TextControls(form).ToArray())
        {
            if(family==null && !states.TryGetValue(control,out _))continue;
            var state=states.GetValue(control,c=>new State(c));
            if(state.Family==family)continue;
            var font=Create(family,state.Original);
            var old=state.Applied;
            control.Font=font??state.Original;
            state.Applied=font;
            state.Family=family;
            old?.Dispose();
        }
    }
}
