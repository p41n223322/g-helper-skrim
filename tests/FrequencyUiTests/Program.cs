using GHelper.Fan;
using GHelper.Mode.Frequency;
using GHelper.UI;
using System.Drawing.Imaging;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var output=args.Length>0?args[0]:Path.Combine(AppContext.BaseDirectory,"previews");
        Directory.CreateDirectory(output);
        WindowThemes.StorageFolder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        CheckThemes(output);
        CheckCurves(output);
        CheckPower(output);
        foreach (bool dark in new[]{true,false})
        {
            foreach (var (width, fontPoints) in new[]{(250,9f),(290,9f),(360,12f),(500,14f)})
            {
                using var font = new Font("Segoe UI",fontPoints);
                using var form = new RForm { darkTheme=dark,Font=font,AutoScaleMode=AutoScaleMode.None, ClientSize=new Size(width,780),Text="Frequency layout test" };
                RForm.InitColors(dark);
                CheckLauncher(form, width);
                var fixture=new Fixture();
                using var panel=new FrequencyPanel(()=>{},fixture);
                form.Controls.Add(panel);
                form.Show();
                ControlHelper.Adjust(form);
                Application.DoEvents();
                var grid=Find<TableLayoutPanel>(panel,"FrequencyPresets");
                CheckGrid(grid,fixture,FrequencySource.AC);
                var selector=Find<RComboBox>(panel,"FrequencyProfile");
                Check(selector.SelectedIndex==1,"Initial Balanced selection");
                Check(selector.ItemHeight>=selector.Font.Height,"Dropdown text fits vertically");
                var import=Find<RButton>(panel,"FrequencyImport");
                Check(import.Height>=import.Font.Height+6,"Import action text fits vertically");
                Find<RButton>(panel,"FrequencyDC").PerformClick();
                Application.DoEvents();
                CheckGrid(grid,fixture,FrequencySource.DC);
                Check(Find<RTextBox>(panel,"FrequencyMAX").Text=="3000","Battery profile values");
                selector.SelectedIndex=0;
                Application.DoEvents();
                Check(Find<RTextBox>(panel,"FrequencyMAX").Text=="64000","Independent editor selection");
                Check(fixture.CurrentMode==0 && fixture.Writes==0,"Selecting presets does not activate or write");
                selector.SelectedIndex=1;
                Find<RButton>(panel,"FrequencyAC").PerformClick();
                Application.DoEvents();
                CheckGrid(grid,fixture,FrequencySource.AC);
                Check(Find<RTextBox>(panel,"FrequencyMAX").Text=="4200","AC values restored");
                Check(import.Visible,"Migration offered for incomplete presets");
                fixture.CanImport=false;
                int previousTop=Find<Label>(panel,"FrequencyStatus").Top;
                Find<RButton>(panel,"FrequencyDC").PerformClick();
                Find<RButton>(panel,"FrequencyAC").PerformClick();
                Application.DoEvents();
                Check(!import.Visible && Find<Label>(panel,"FrequencyStatus").Top<previousTop,"Completed migration frees space");
                Check(fixture.Writes==0,"Refreshing migration state does not write settings");
                var layout=Find<TableLayoutPanel>(panel,"FrequencyLayout");
                Check(layout.Width<=panel.ClientSize.Width,"Panel has no horizontal clipping");
                using var image=new Bitmap(panel.ClientSize.Width,Math.Min(panel.ClientSize.Height,layout.Height+panel.Padding.Vertical));
                panel.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                image.Save(Path.Combine(output,$"frequency-{(dark?"dark":"light")}-{width}-{fontPoints}.png"),ImageFormat.Png);
                Console.WriteLine($"PASS {width}px / {fontPoints}pt / {(dark?"dark":"light")}: grid bounds {grid.Bounds}, layout {layout.Size}");
                form.Close();
            }
        }
        Console.WriteLine("Frequency layout and AC/DC editor checks passed");
    }

    static void CheckPower(string output)
    {
        RForm.InitColors(true);
        var context=new GHelper.Fans.PowerContext(0,GHelper.Program.PowerSource.Barrel,true);
        Check(context!=(context with {Mode=1}) && context!=(context with {Source=GHelper.Program.PowerSource.Battery})
            && context!=(context with {Enabled=false}),"Power draft must match mode, source and enabled flag");
        PowerEditor.Folder=Path.Combine(WindowThemes.StorageFolder,"PowerTest");
        PowerField[] limits=[new("Total","PL1 (CPU sustained)","W",5,175,65),new("Slow","PL2 (CPU long boost)","W",5,175,90)];
        void Capture(Form f,string file)
        {
            Application.DoEvents();
            using var image=new Bitmap(f.Width,f.Height);
            f.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            image.Save(Path.Combine(output,file+".png"),ImageFormat.Png);
        }
        using(var editor=new PowerEditor("CPU","Balanced",limits,ThemeBook.Default,"Save and apply","Apply Power Limits is on."))
        {
            editor.Show();Application.DoEvents();
            Capture(editor,"power-initial");
            var pl1=Find<NumericUpDown>(editor,"Total");
            pl1.Value=95;
            Find<Button>(editor,"Save and apply").PerformClick();
            Check(editor.Visible && editor.DialogResult!=DialogResult.OK,"PL1 over PL2 blocked");
            pl1.Value=55;
            var names=Find<ComboBox>(editor,"Presets");names.Text="Quiet";
            Find<Button>(editor,"Save preset").PerformClick();
            Check(names.Items.Count==1 && limits[0].Value==65,$"Save keeps current values, count={names.Items.Count}, path={PowerEditor.Folder}, name={names.Text}, value={pl1.Value}, message={Find<Label>(editor,"Notice").Text}");
            Find<Button>(editor,"Reset edits").PerformClick();
            Check(pl1.Value==65,"Revert power");
            Find<Button>(editor,"Load").PerformClick();
            Check(pl1.Value==55,"Load power");
            Capture(editor,"power-editor");
            PowerField[] gpuFields=[new("Power","GPU power","W",95,150,125),new("Boost","Dynamic Boost","W",5,25,25),
                new("Target","Temperature target","°C",75,87,87),new("Clock","Core limit","MHz",400,3000,3000,5),
                new("Core","Core offset","MHz",-200,200,0,5),new("Memory","Memory offset","MHz",-200,200,0,5)];
            using(var gpu=new PowerEditor("GPU","Balanced",gpuFields,ThemeBook.Default,"Save and apply","Maximum core limit means Default. Offsets affect stability."))
            {
                gpu.Show();Application.DoEvents();
                Check(Find<ComboBox>(gpu,"Presets").Items.Count==0 && gpu.Values["Power"]==125 && gpu.Values["Boost"]==25
                    && gpu.Values["Clock"]==3000,"GPU controls and library isolation");
                Capture(gpu,"gpu-editor");
                Find<NumericUpDown>(gpu,"Core").Value=3;
                Find<Button>(gpu,"Save and apply").PerformClick();
                Check(gpu.DialogResult!=DialogResult.OK && Find<Label>(gpu,"Notice").Text.Contains("steps"),"Clock steps");
            }
            names.SelectedIndex=0;
            Find<Button>(editor,"Delete").PerformClick();
            Check(names.Items.Count==0,"Remove preset");
        }
        using var form=new GHelper.Fans(new Fixture());
        form.Show();Application.DoEvents();
        foreach(var (button,page) in new[]{("buttonCPU","panelPower"),("buttonGPU","panelGPU"),("CoolingTab","CoolingPage"),("MonitorTab","MonitorPage")})
        {
            var tab=Find<RButton>(form,button);
            tab.PerformClick();Application.DoEvents();
            var visible=Find<Panel>(form,page);
            Check(tab.Visible && tab.Width>70 && visible.Visible && visible.Height>150,"Workspace "+page);
            if(page=="panelPower"||page=="panelGPU")
            {
                var edit=visible.Controls.OfType<RButton>().Single(b=>b.Text.StartsWith("Edit "));
                Check(edit.Bottom<=visible.ClientSize.Height||visible.VerticalScroll.Visible,"Reach power editor on "+page);
            }
            Capture(form,page);
        }
        Console.WriteLine("Power workspace checks passed");
    }

    static void CheckCurves(string output)
    {
        CurveDraft.Folder=Path.Combine(WindowThemes.StorageFolder,"FanTests");
        byte[] cpu=[30,40,50,60,70,80,90,100,0,10,20,30,40,50,65,85];
        var curves=new Dictionary<AsusFan,byte[]>{{AsusFan.CPU,cpu},{AsusFan.GPU,cpu.ToArray()},{AsusFan.Mid,cpu.ToArray()}};
        void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("Invalid curve accepted");}
        Reject(()=>CurveDraft.FileFor("../test"));
        Reject(()=>CurveDraft.Validate([1,2]));
        foreach(var (i,v) in new[]{(1,30),(10,101),(11,5),(15,0),(7,120)})
        {
            var broken=cpu.ToArray();broken[i]=(byte)v;
            Reject(()=>CurveDraft.Validate(broken));
        }
        Check(CurveDraft.Rpm(0,18,58)==0 && CurveDraft.Rpm(100,18,58)==5800,"Estimated RPM");
        var floors=curves.Keys.ToDictionary(f=>f,f=>new byte[]{0,0,0,0,30,40,55,80});
        using var editor=new CurveEditor("Balanced",curves,floors,(f,p)=>CurveDraft.Rpm(p,18,f==AsusFan.Mid?68:58),true,true,ThemeBook.Default);
        editor.Show();Application.DoEvents();
        var first=Find<NumericUpDown>(editor,"Speed0");
        first.UpButton();
        Check(first.Value==1800,"First nonzero RPM");
        first.DownButton();
        Check(first.Value==0 && editor.Draft[AsusFan.CPU].SequenceEqual(cpu),"Off and untouched curve");
        var point=Find<NumericUpDown>(editor,"Speed2");
        Check(point.Value==2600 && point.Increment==200 && point.Maximum==5800,"CPU RPM scale");
        point.Value=2760;
        Check(point.Value==2800,"Snap to original chart");
        Check(cpu[10]==20 && editor.Draft[AsusFan.CPU][10]==25,"Draft isolated");
        var names=Find<ComboBox>(editor,"Presets");names.Text="Quiet";
        Find<Button>(editor,"Save preset").PerformClick();
        Reject(()=>CurveDraft.Load("Quiet",[AsusFan.CPU]));
        point.DownButton();
        Check(point.Value==2600,"RPM down");
        Find<Button>(editor,"Load").PerformClick();
        Check(editor.Draft[AsusFan.CPU][10]==25 && editor.Draft[AsusFan.GPU][10]==20,"Cooling preset round trip");
        Find<ComboBox>(editor,"Fan").SelectedItem=AsusFan.Mid;
        Check(point.Value==2800 && point.Maximum==6800 && editor.Draft[AsusFan.Mid].SequenceEqual(cpu),"Switch fan");
        editor.Colors[AsusFan.Mid][0]="#00AABB";
        Find<Button>(editor,"Save colors").PerformClick();
        Check(CurveDraft.Colors()[AsusFan.Mid][0]=="#00AABB","Saved graph colors");
        names.SelectedIndex=0;
        Find<Button>(editor,"Delete").PerformClick();
        Check(!File.Exists(CurveDraft.FileFor("Quiet")),"Preset deleted");
        using var bitmap=new Bitmap(editor.Width,editor.Height);
        editor.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
        bitmap.Save(Path.Combine(output,"fan-editor.png"),ImageFormat.Png);
        editor.Close();
        Console.WriteLine("Fan curve editor checks passed");
    }
    sealed class SettingsForm : RForm {}
    sealed class Fans : RForm {}
    sealed class Extra : RForm {}
    static void CheckThemes(string output)
    {
        RForm.InitColors(true);
        var original=WindowThemes.Book;
        var colors=ThemeBook.Default;
        colors[0]="#282139";
        colors[1]="#EEF2FF";
        colors[ThemeBook.CheckboxBorder]="#FF00FF";
        colors[ThemeBook.CheckboxFill]="#FF0000";
        colors[ThemeBook.Checkmark]="#00FF00";
        var a=new ThemeBook().With("Fans",colors);
        var b=a.With(null,colors);
        Check(a.Items.Count==1 && b.Items.Count==11,"Single and bulk themes");
        var temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string path=Path.Combine(temp,"test.json");
            a.Write(path);
            Check(ThemeBook.Read(path).Items["Fans"].SequenceEqual(colors),"Theme collection round trip");
            new ThemeBook{Palette=colors}.Write(path);
            Check(ThemeBook.Read(path,true).Palette!.SequenceEqual(colors),"Single palette round trip");
            File.WriteAllText(path,File.ReadAllText(path).Replace("#282139","invalid"));
            bool rejected=false;
            try{ThemeBook.Read(path,true);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Reject invalid colors");
            // Migrate old nine-color palette and collection without touching previously saved fields.
            new ThemeBook{Version=1,Palette=colors[..9]}.Write(path);
            var upgraded=ThemeBook.Read(path,true);
            Check(upgraded.Version==2 && upgraded.Palette!.Length==12 && upgraded.Palette[..9].SequenceEqual(colors[..9]),"Legacy palette upgraded");
            new ThemeBook{Version=1,Items=new(){{"Fans",colors[..9]}}}.Write(path);
            Check(ThemeBook.Read(path).Items["Fans"][..9].SequenceEqual(colors[..9]),"Legacy collection upgraded");

            using var main=new SettingsForm{Width=390,Height=330};
            var keyboard=new Panel{Name="panelKeyboard",Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(8)};
            var row=new TableLayoutPanel{Name="tableLayoutKeyboard",Dock=DockStyle.Top,Height=34,ColumnCount=3,RowCount=1};
            for(int i=0;i<3;i++)row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
            var extraButton=new RButton{Name="buttonKeyboard",Text="Extra",Dock=DockStyle.Fill,Margin=new Padding(4)};
            row.Controls.Add(extraButton,2,0);
            var note=new Label{Dock=DockStyle.Top,Height=20};
            keyboard.Controls.Add(note);
            keyboard.Controls.Add(row);
            var battery=new Panel{Dock=DockStyle.Top,Height=60};
            main.Controls.Add(battery);
            main.Controls.Add(keyboard);
            WindowThemes.Attach(main);
            WindowThemes.Attach(main);
            main.Show();
            Application.DoEvents();
            var bar=Find<Panel>(main,"ThemeBar");
            var launcher=Find<RButton>(main,"ThemeLauncher");
            Check(bar.Parent==keyboard && row.Bottom==bar.Top && bar.Bottom==note.Top,"Main launcher directly below keyboard row");
            Check(launcher.Text=="★" && launcher.Right+bar.Left==extraButton.Right+row.Left,"Main launcher aligned with Extra");
            main.Width=460;
            Application.DoEvents();
            Check(launcher.Right+bar.Left==extraButton.Right+row.Left,"Main alignment after resize");
            using var fans=new Fans {Width=380,Height=240,darkTheme=true};
            using var extra=new Extra {Width=380,Height=240,darkTheme=true};
            var fill=new Panel{Dock=DockStyle.Fill};
            fans.Controls.Add(fill);
            var check=new ThemeCheckBox{Text="Test checkbox",Checked=true,Size=new Size(220,32),Location=new Point(8,12)};
            fill.Controls.Add(check);
            var originalFont=check.Font;
            WindowThemes.Attach(fans);
            WindowThemes.Attach(fans);
            fans.Show();extra.Show();
            ControlHelper.Adjust(fans);
            ControlHelper.Adjust(extra);
            var untouched=extra.BackColor;
            WindowThemes.Commit(a,false);
            Check(fans.BackColor.ToArgb()==ThemeBook.ColorAt(colors,0).ToArgb() && extra.BackColor==untouched,"Independent windows");
            Check(fans.Controls.Find("ThemeBar",false).Length==1 && fill.Bottom<=fans.Controls["ThemeBar"].Top,"Theme button clear of content");
            Check(Find<RButton>(fans,"ThemeLauncher").Text=="★","Compact corner launcher");
            using(var checkImage=new Bitmap(check.Width,check.Height))
            {
                check.DrawToBitmap(checkImage,new Rectangle(Point.Empty,checkImage.Size));
                bool red=false,green=false;
                for(int y=0;y<checkImage.Height;y++)for(int x=0;x<checkImage.Width;x++)
                {
                    Color pixel=checkImage.GetPixel(x,y);
                    red|=pixel.R>200&&pixel.G<40&&pixel.B<40;
                    green|=pixel.G>180&&pixel.R<80&&pixel.B<80;
                }
                Check(red&&green,"Custom checkbox fill and mark rendered");
            }
            var font=ThemeFonts.Installed.First(n=>n=="Arial" || n=="Tahoma");
            WindowThemes.Commit(a.With("Fans",colors,font),false);
            Check(check.Font.FontFamily.Name==font && check.Font.Size==originalFont.Size,"Font family applied, size preserved");
            WindowThemes.Commit(b,true);
            Check(extra.BackColor.ToArgb()==fans.BackColor.ToArgb(),"Apply across open windows");
            Check(check.Font.FontFamily.Name==originalFont.FontFamily.Name,"Original font restored");
            WindowThemes.Commit(a,true);
            Check(extra.BackColor==RForm.formBack && WindowThemes.Book.Items.Count==1,"Restore isolated state");
            Check(!File.Exists(Path.Combine(WindowThemes.StorageFolder,"before-all.json")) &&
                !File.Exists(Path.Combine(WindowThemes.StorageFolder,"active.json.bak")),"No automatic backups");
            using var editor=new ThemeEditor("Fans");
            editor.Show();
            Application.DoEvents();
            var list=Find<ListBox>(editor,"ThemeWindows");
            Check(list.SelectedIndex==1 && list.Items.Count==11,"Editor opens on requested window");
            Check(Find<TextBox>(editor,"Color0").Text==colors[0],"Loads window color");
            list.SelectedIndex=0;
            Application.DoEvents();
            Check(Find<TextBox>(editor,"Color0").Text==ThemeBook.Default[0],"Switch to default window");
            var palettes=Find<ComboBox>(editor,"Palettes");
            Check(palettes.Items.Count==4,"Default palette list");
            Check(!Find<Button>(editor,"Delete palette").Enabled && !Find<Button>(editor,"Delete collection").Enabled,"Built-in palettes protected; empty collections disabled");
            palettes.SelectedItem="Violet";
            Check(Find<TextBox>(editor,"Color0").Text==ThemeBook.Default[0],"Selecting does not apply");
            Find<Button>(editor,"Load").PerformClick();
            Check(Find<TextBox>(editor,"Color0").Text=="#1B1726" && !WindowThemes.Book.Items.ContainsKey("SettingsForm"),"Load only edits draft");
            void SaveAs(string button,string name)
            {
                using var timer=new System.Windows.Forms.Timer{Interval=100};
                timer.Tick+=(_,_)=>{
                    if(Application.OpenForms["ThemeNameDialog"] is not Form d)return;
                    timer.Stop();
                    Find<TextBox>(d,"ThemeName").Text=name;
                    Find<Button>(d,"Save").PerformClick();
                };
                timer.Start();
                Find<Button>(editor,button).PerformClick();
                Check(!timer.Enabled,"Managed save prompt completed");
            }
            var fontList=Find<ComboBox>(editor,"Font family");
            fontList.SelectedItem=font;
            SaveAs("Save palette…","Night");
            SaveAs("Save all…","My windows");
            Check(palettes.Items.Contains("Night") && Find<ComboBox>(editor,"Collections").Items.Contains("My windows"),"Both library lists updated");
            Check(ThemeBook.Read(ThemeEditor.LibraryPath("My windows",false)).Items.Count==1,"Collection excludes draft");
            Find<Button>(editor,"Apply to this window").PerformClick();
            list.SelectedIndex=1;
            palettes.SelectedItem="Night";
            Find<Button>(editor,"Load").PerformClick();
            Check(Find<TextBox>(editor,"Color0").Text=="#1B1726" && Equals(fontList.SelectedItem,font),"Named palette and font loaded in another window");
            Find<Button>(editor,"Apply to all windows").PerformClick();
            Check(WindowThemes.Book.Items.Count==11 && WindowThemes.Book.Fonts.Count==11,"Apply all without prompts");
            Find<Button>(editor,"Delete palette").PerformClick();
            Check(!palettes.Items.Contains("Night") && !File.Exists(ThemeEditor.LibraryPath("Night",true)) && WindowThemes.Book.Items.Count==11,"Delete saved palette only");
            var collections=Find<ComboBox>(editor,"Collections");
            collections.SelectedItem="My windows";
            Find<Button>(editor,"Load all").PerformClick();
            Check(WindowThemes.Book.Items.Count==1 && WindowThemes.Book.Fonts.Count==0,"Load collection immediately");
            Find<Button>(editor,"Delete collection").PerformClick();
            Check(!collections.Items.Contains("My windows") && !File.Exists(ThemeEditor.LibraryPath("My windows",false)),"Delete selected collection");
            palettes.SelectedItem="GHelper default";
            Find<Button>(editor,"Load").PerformClick();
            Find<Button>(editor,"Apply to all windows").PerformClick();
            Check(WindowThemes.Book.Items.Count==0 && WindowThemes.Book.Fonts.Count==0,"Default palette resets all");
            Check(!File.Exists(Path.Combine(WindowThemes.StorageFolder,"before-all.json")) &&
                !File.Exists(Path.Combine(WindowThemes.StorageFolder,"active.json.bak")),"Bulk changes create no backups");
            Console.WriteLine("Named save/delete, font, checkbox, bulk actions and launcher positions passed");
            using var image=new Bitmap(editor.Width,editor.Height);
            editor.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
            image.Save(Path.Combine(output,"theme-editor.png"),ImageFormat.Png);
            editor.Close();
            WindowThemes.Commit(original,false);
            Console.WriteLine("Theme isolation, migration, file and editor checks passed");
        }
        finally {Directory.Delete(temp,true);}
    }
    static void CheckLauncher(RForm form,int width)
    {
        using var power=new Panel {Width=width,Height=400};
        var apply=new Panel {Dock=DockStyle.Top,Padding=new Padding(8),Height=48};
        var check=new CheckBox {Dock=DockStyle.Top,Text="Apply Power Limits"};
        apply.Controls.Add(check);
        power.Controls.Add(apply);
        power.Controls.Add(new Panel {Dock=DockStyle.Top,Height=90});
        int opened=0;
        FrequencyPanel.AddLauncher(power,apply,()=>opened++);
        form.Controls.Add(power);
        form.Show();
        apply.Padding=new Padding(width/32);
        Application.DoEvents();
        var button=Find<RButton>(power,"FrequencyLauncher");
        Check(button.Parent.Top>=apply.Bottom,"Launcher below power settings");
        Check(button.Left==check.Left && button.Width==check.Width,"Launcher matches checkbox edges");
        apply.Visible=false;
        Application.DoEvents();
        Check(button.Visible && button.Height>=button.Font.Height,"Launcher available without power controls");
        button.PerformClick();
        Check(opened==1,"Launcher opens editor exactly once");
        form.Controls.Remove(power);
    }

    static T Find<T>(Control parent,string name) where T:Control =>
        (T)parent.Controls.Find(name,true).Single();

    static void CheckGrid(TableLayoutPanel grid,Fixture fixture,FrequencySource source)
    {
        Check(grid.ColumnCount==4&&grid.RowCount==4&&grid.Controls.Count==16,"Exactly 4x4 grid");
        for(int r=0;r<4;r++)
        {
            int right=-1;
            for(int c=0;c<4;c++)
            {
                var cell=(Label)grid.GetControlFromPosition(c,r);
                Check(cell!=null,$"Cell {r},{c} exists");
                string expected=r==0?new[]{"Profile","MAX","MAX1","MAX2"}[c]:
                    c==0?FrequencyPresets.Profiles[r-1].Name:fixture.Get(FrequencyPresets.Profiles[r-1].Id,source)!.Value.At(c-1).ToString();
                Check(cell.Text==expected,$"Correct text at {r},{c}: {cell.Text} expected {expected}");
                Check(cell.Left>=right,"Cells do not overlap horizontally");
                right=cell.Right;
                var text=TextRenderer.MeasureText(cell.Text,cell.Font,new Size(4096,4096),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
                Check(text.Width<=cell.ClientSize.Width-cell.Padding.Horizontal,$"Text fits {cell.Text} ({text.Width} vs {cell.ClientSize.Width-cell.Padding.Horizontal})");
                Check(text.Height<=cell.ClientSize.Height,"Single-line cell fits vertically");
            }
        }
    }

    static void Check(bool success,string error){if(!success)throw new InvalidOperationException(error);}
    sealed class Fixture : IFrequencyPanelBackend
    {
        public int CurrentMode=>0;
        public string CurrentName=>"Balanced";
        public string CurrentSource=>"AC";
        public string Status=>"Balanced AC | HWiNFO 4090 MHz (24 cores) | Monitoring | fixes 0";
        public bool CanEdit=>true;
        public bool CanImport { get; set; } = true;
        public int Writes;
        public FrequencyLimits? Get(int mode, FrequencySource source)=>new(
            source==FrequencySource.AC?(mode==0?4200u:mode==1?5000u:3200u):(mode==0?3000u:mode==1?0u:64000u),
            source==FrequencySource.AC?4000u:3200u,0);
        public FrequencyLimits ReadWindows(FrequencySource source)=>new(4200,4200,0);
        public void Save(int mode,FrequencySource source,FrequencyLimits limits)=>Writes++;
        public void Reset(FrequencySource source)=>Writes++;
        public void Import()=>Writes++;
    }
}
