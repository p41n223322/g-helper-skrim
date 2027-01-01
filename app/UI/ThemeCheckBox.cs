using System.Drawing.Drawing2D;

namespace GHelper.UI;

// Retain CheckBox input, accessibility and state events; only its paint changes.
public class ThemeCheckBox : CheckBox
{
    internal static void DrawGlyph(Graphics g, Rectangle bounds, CheckState state,
        Color border, Color fill, Color mark, Color background, bool enabled=true)
    {
        if(bounds.Width<4 || bounds.Height<4)return;
        Color Tone(Color c)=>enabled?c:Color.FromArgb(
            (c.R+background.R)/2,(c.G+background.G)/2,(c.B+background.B)/2);
        var saved=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float unit=bounds.Width/13f;
        using var shape=RComboBox.RoundedRect(
            new Rectangle(bounds.X,bounds.Y,bounds.Width-1,bounds.Height-1),
            Math.Max(1,(int)Math.Round(2*unit)),Math.Max(1,(int)Math.Round(2*unit)));
        using var brush=new SolidBrush(Tone(state==CheckState.Unchecked?background:fill));
        using var edge=new Pen(Tone(border),Math.Max(1,unit));
        g.FillPath(brush,shape);
        g.DrawPath(edge,shape);
        if(state!=CheckState.Unchecked)
        {
            using var tick=new Pen(Tone(mark),Math.Max(1.5f,1.8f*unit))
                {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            float x=bounds.X,y=bounds.Y,w=bounds.Width,h=bounds.Height;
            if(state==CheckState.Indeterminate)
                g.DrawLine(tick,x+w*.25f,y+h*.5f,x+w*.72f,y+h*.5f);
            else
                g.DrawLines(tick,new PointF[]{new(x+w*.23f,y+h*.48f),new(x+w*.42f,y+h*.67f),new(x+w*.75f,y+h*.3f)});
        }
        g.Restore(saved);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var colors=WindowThemes.For(this);
        if(colors==null || Appearance!=Appearance.Normal)
        {
            base.OnPaint(e);
            return;
        }

        e.Graphics.Clear(BackColor);
        // All normal checkboxes use the actual control padding and check alignment.
        var area=new Rectangle(Padding.Left,Padding.Top,
            Math.Max(0,ClientSize.Width-Padding.Horizontal),Math.Max(0,ClientSize.Height-Padding.Vertical));
        int size=Math.Min(Math.Min(area.Width,area.Height),Math.Max(13,(int)Math.Round(13*e.Graphics.DpiX/96)));
        if(size<4)return;
        bool rtl=RightToLeft==RightToLeft.Yes;
        bool right=CheckAlign is ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight;
        bool centered=CheckAlign is ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter;
        if(rtl && !centered)right=!right;
        bool top=CheckAlign is ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight;
        bool bottom=CheckAlign is ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight;
        int x=centered?area.Left+(area.Width-size)/2:right?area.Right-size:area.Left;
        int y=top?area.Top:bottom?area.Bottom-size:area.Top+(area.Height-size)/2;
        var glyph=new Rectangle(x,y,size,size);
        DrawGlyph(e.Graphics,glyph,CheckState,ThemeBook.ColorAt(colors,ThemeBook.CheckboxBorder),
            ThemeBook.ColorAt(colors,ThemeBook.CheckboxFill),ThemeBook.ColorAt(colors,ThemeBook.Checkmark),BackColor,Enabled);
        int gap=Math.Max(3,(int)Math.Round(3*e.Graphics.DpiX/96));
        var text=area;
        if(centered)
        {
            if(top)text=Rectangle.FromLTRB(area.Left,glyph.Bottom+gap,area.Right,area.Bottom);
            else if(bottom)text=Rectangle.FromLTRB(area.Left,area.Top,area.Right,glyph.Top-gap);
            else text=Rectangle.FromLTRB(glyph.Right+gap,area.Top,area.Right,area.Bottom);
        }
        else if(right)text=Rectangle.FromLTRB(area.Left,area.Top,glyph.Left-gap,area.Bottom);
        else text=Rectangle.FromLTRB(glyph.Right+gap,area.Top,area.Right,area.Bottom);
        if(text.Width<=0 || text.Height<=0 || string.IsNullOrEmpty(Text))return;
        TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPadding;
        if(TextAlign is ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter)flags|=TextFormatFlags.HorizontalCenter;
        else if(TextAlign is ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight)flags|=TextFormatFlags.Right;
        if(TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight)flags|=TextFormatFlags.VerticalCenter;
        else if(TextAlign is ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight)flags|=TextFormatFlags.Bottom;
        if(rtl)flags|=TextFormatFlags.RightToLeft;
        if(!UseMnemonic)flags|=TextFormatFlags.NoPrefix;
        else if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
        TextRenderer.DrawText(e.Graphics,Text,Font,text,Enabled?ForeColor:SystemColors.GrayText,flags);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,text,ForeColor,BackColor);
    }
}
