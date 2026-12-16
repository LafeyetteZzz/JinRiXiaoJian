using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using Path=System.IO.Path;

partial class Note : Window {
    const string TitleText="今日小笺";
    static string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
    static string[][] palettes={
        new[]{"晴空白","#FFFFFF","#EDF5FF","#3878CC","#24374E","#687D96","#E4ECF5","#91C3FF","☁"},
        new[]{"抹茶森林","#F5FAF1","#E2F0DC","#437952","#273F32","#627A63","#D6E6D1","#85B78B","☘"},
        new[]{"蜜桃粉","#FFF7F8","#FFE6EC","#BC526F","#583441","#966776","#F5DDE3","#F6A7B9","ฅ^•ﻌ•^ฅ"},
        new[]{"奶油便签","#FFFBE9","#FFF0BF","#93611F","#503D24","#88704A","#F2E4BA","#F0BB55","✎"},
        new[]{"静谧夜晚","#20283D","#303D59","#A5C8FF","#F2F5FF","#A8B6D1","#39465F","#91AFF5","☾"}
    };
    Plan p;
    int theme;
    string[] colors {get{return palettes[theme];}}
    static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    Brush C(int i){return Paint(colors[i]);}
    int Radius {get{return new[]{17,20,26,8,16}[theme];}}
    bool preview,fold,oldOpen,quitting,locked,dirty;
    StackPanel body;
    Forms.NotifyIcon tray;
    DispatcherTimer timer=new DispatcherTimer();
    Window mealCard,notice;
    int asking=-1;
    DateTime minute;
    
    static Mutex mutex;

    [STAThread] static void Main(string[] args){
        if(args.Contains("--test")) { Tests.Run();return; }
        bool first;
        mutex=new Mutex(true,@"Local\JinRiXiaoJianMutex",out first);
        
        using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\JinRiXiaoJianShow")){
            if(!first){signal.Set();return;}
            try {
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                var win=new Note(Storage.Read(),false);
                ThreadPool.RegisterWaitForSingleObject(signal,delegate(object s,bool t){win.Dispatcher.BeginInvoke(new Action(win.Reveal));},null,-1,false);
                app.Run(win);
            } catch(Exception e){MessageBox.Show(e.Message,TitleText);}
            finally {mutex.ReleaseMutex();}
        }
    }

    public Note(Plan plan,bool testing){
        preview=testing;p=plan;theme=p.Theme;
        Title=TitleText;
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Width=376;SizeToContent=SizeToContent.Height;
        UseLayoutRounding=true;FontFamily=new FontFamily("Microsoft YaHei UI");
        Rect area=SystemParameters.WorkArea;
        Left=p.X == -99999 ? area.Right-Width-12 : p.X;
        Top=p.X == -99999 ? area.Top+12 : p.Y;
        if(!preview) p.Roll(DateTime.Now);
        Draw();
        if(preview)return;
        Loaded+=delegate{
            Fit();
            SetupTray();
            try {Startup(p.Startup);} catch(Exception e){p.Startup=false;MessageBox.Show(e.Message,"开机启动设置失败");}
            Save();
            SystemEvents.SessionSwitch+=Session;
            SystemEvents.DisplaySettingsChanged+=Display;
            timer.Interval=TimeSpan.FromSeconds(1);
            timer.Tick+=delegate{Tick();};timer.Start();Tick();
        };
        Closing+=(s,e)=>{if(!quitting){e.Cancel=true;Hide();}};
        Closed+=delegate{
            timer.Stop();SystemEvents.SessionSwitch-=Session;SystemEvents.DisplaySettingsChanged-=Display;
            if(tray!=null)tray.Dispose();
        };
        SizeChanged+=delegate{Fit();};
    }
    void Session(object s,SessionSwitchEventArgs e){
        Dispatcher.BeginInvoke(new Action(delegate{
            if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.RemoteDisconnect){
                locked=true;ClearMeal();if(notice!=null)notice.Close();
            }
            if(e.Reason==SessionSwitchReason.SessionUnlock || e.Reason==SessionSwitchReason.RemoteConnect){
                locked=false;Tick();
            }
        }));
    }
    void Display(object s,EventArgs e){Dispatcher.BeginInvoke(new Action(delegate{Draw();Fit();}));}
    void Fit(){
        Rect r=SystemParameters.WorkArea;
        Left=Math.Max(r.Left,Math.Min(Left,r.Right-Width));
        Top=Math.Max(r.Top,Math.Min(Top,r.Bottom-ActualHeight));
    }
    void SetupTray(){
        tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(exe),Text=TitleText,Visible=true};
        tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Reveal();};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("显示今日小笺",null,delegate{Reveal();});
        menu.Items.Add("设置与主题",null,delegate{Reveal();Settings();});
        menu.Items.Add("退出并停止提醒",null,delegate{quitting=true;Close();});
        tray.ContextMenuStrip=menu;
    }
    void Reveal(){fold=false;Draw();Show();Activate();}
    static void Startup(bool enabled){
        using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
            if(enabled)key.SetValue("JinRiXiaoJian","\""+exe+"\"");
            else key.DeleteValue("JinRiXiaoJian",false);
        }
    }
    void Save(){
        if(preview)return;
        try { Storage.Save(p);dirty=false; }
        catch(Exception e){if(!dirty){dirty=true;MessageBox.Show("暂时无法保存，将自动重试。\n"+e.Message,TitleText);}}
    }
    TextBlock Text(string str,double size=13,int color=3,bool bold=false){
        return new TextBlock{Text=str,Foreground=C(color),FontSize=size,VerticalAlignment=VerticalAlignment.Center,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
    static DockPanel Line(UIElement left,UIElement right,UIElement middle=null){
        var panel=new DockPanel();
        if(right!=null){DockPanel.SetDock(right,Dock.Right);panel.Children.Add(right);}
        if(left!=null)panel.Children.Add(left);
        if(middle!=null)panel.Children.Add(middle);
        return panel;
    }
    Border Box(UIElement child,int color,double pad=0,double radius=10){
        return new Border{Child=child,Background=C(color),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad)};
    }
    Border Shell(UIElement content){
        var b=Box(content,1,0,Radius);
        b.Margin=new Thickness(12);b.BorderBrush=C(6);b.BorderThickness=new Thickness(1);
        b.Effect=new DropShadowEffect{Color=Color.FromRgb(36,55,85),BlurRadius=16,ShadowDepth=3,Direction=270,Opacity=.17};
        return b;
    }
    Button Btn(object value,Action action,int bg=1,int fg=3,double size=13,double x=9,double y=6,string tip=null){
        var b=new Button{Content=value is string ? (object)Text((string)value,size,fg,true):value,Cursor=Cursors.Hand,ToolTip=tip,
             Background=C(bg),Padding=new Thickness(x,y,x,y),HorizontalContentAlignment=HorizontalAlignment.Center};
        var root=new FrameworkElementFactory(typeof(Border));
        root.SetValue(Border.CornerRadiusProperty,new CornerRadius(theme==3?4:theme==2?16:9));
        root.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
        root.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
        var cp=new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty,new TemplateBindingExtension(Button.HorizontalContentAlignmentProperty));
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
        root.AppendChild(cp);b.Template=new ControlTemplate(typeof(Button)){VisualTree=root};
        b.MouseEnter+=delegate{b.Background=C(bg==2?6:2);};b.MouseLeave+=delegate{b.Background=C(bg);};
        b.Click+=delegate{action();};return b;
    }
    static void Put(Panel panel,FrameworkElement item,double top=0,double bottom=0){
        item.Margin=new Thickness(0,top,0,bottom);panel.Children.Add(item);
    }
    void Rule(Panel panel,double top=0,double bottom=0){
        Put(panel,new Border{Height=1,Background=C(6)},top,bottom);
    }
    string Length(int mins){return (mins>=60?mins/60+"小时":"")+(mins%60>0?mins%60+"分":"");}
    void Drag(object sender,MouseButtonEventArgs e){
        if(e.LeftButton!=MouseButtonState.Pressed)return;
        DragMove();Fit();p.X=Left;p.Y=Top;Save();
    }
    public void Draw(){
        body=new StackPanel{Margin=new Thickness(19,13,19,16)};
        var top=Row();
        top.Children.Add(Btn("⚙",Settings,1,5,16,7,3,"设置与主题"));
        top.Children.Add(Btn(fold?"＋":"−",delegate{fold=!fold;Draw();},1,5,17,7,3,fold?"展开":"折叠"));
        top.Children.Add(Btn("×",Hide,1,5,18,6,3,"隐藏到托盘，提醒继续"));
        var heading=Row();
        var mark=Text(colors[8],theme==2?13:21,3,true);
        mark.Margin=new Thickness(0,0,7,0);heading.Children.Add(mark);
        heading.Children.Add(Text(TitleText,16,4,true));
        var header=Line(heading,top);header.Background=Brushes.Transparent;header.MouseLeftButtonDown+=Drag;
        Put(body,header);
        var done=p.Today.Count(e=>e.Done);
        int total=p.Today.Count;
        if(fold){Put(body,Text("今日进度   "+done+" / "+total,12,3),4);Content=Shell(body);return;}
        var date=Text(p.Day.ToString("M月d日  dddd",new System.Globalization.CultureInfo("zh-CN")),12,5);
        date.MouseLeftButtonDown+=Drag;Put(body,date,1,14);
        var summary=new StackPanel();
        Put(summary,Line(Text("今日计划",15,4,true),Text(done+" / "+total,14,3,true)));
        var track=Box(null,1,0,4);track.Height=6;
        var fill=Box(null,7,0,4);fill.HorizontalAlignment=HorizontalAlignment.Left;
        track.Child=fill;track.SizeChanged+=delegate{fill.Width=total==0?0:track.ActualWidth*done/total;};
        Put(summary,track,10,8);
        int minutes=p.Today.Sum(e=>e.Minutes());
        Put(summary,Text(total==0?"新的一天，给自己定个小目标吧":done==total?"今天的计划全部完成啦！":"已完成 "+(100*done/total)+"%"+(minutes>0?"    ·    预计用时 "+Length(minutes):""),12,5));
        if(theme==1 || theme==2 || theme==4){
            string[] art={"","☘","ฅ^•ﻌ•^ฅ","","☾ ⋆"};
            var stamp=Text(art[theme],theme==2?14:25,7,true);
            stamp.Margin=new Thickness(6,0,6,0);
            var card=theme==1?Line(stamp,null,summary):Line(null,stamp,summary);
            Put(body,Box(card,2,12,Radius-3));
        }else Put(body,Box(summary,2,14,Radius-3));
        var list=new StackPanel();
        if(total==0){
            var blank=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            var art=Text(colors[8],theme==2?24:40,7);art.HorizontalAlignment=HorizontalAlignment.Center;
            Put(blank,art,16,4);
            Put(blank,Text("今天想完成什么？",14,4,true),0,5);
            Put(blank,Text("先写下要做的事，时间可以稍后安排",12,5),0,20);
            foreach(FrameworkElement child in blank.Children)child.HorizontalAlignment=HorizontalAlignment.Center;
            Put(list,blank);
        }
        foreach(var e in p.Today.OrderBy(t=>t.Scheduled()?t.Start:1440)){
            var check=Btn(e.Done?"✓":"",delegate{e.Done=!e.Done;Save();Draw();},e.Done?7:1,4,12,0,0,e.Done?"取消完成":"标记完成");
            check.Width=19;check.Height=19;
            var ring=Box(check,1,0,theme==3?4:9);ring.BorderBrush=C(7);ring.BorderThickness=new Thickness(1.5);ring.VerticalAlignment=VerticalAlignment.Center;
            var label=new StackPanel();
            var title=Text(e.Name,14,e.Done?5:4,true);
            if(e.Done)title.TextDecorations=TextDecorations.Strikethrough;
            var slot=Text((e.Scheduled()?Plan.Time(e.Start)+" – "+Plan.Time(e.End)+"    ":"")+
                (e.Estimate>0?"预计用时 ":"")+Length(e.Minutes()),11.5,5);
            if(e.Minutes()==0)Put(label,title,5,5);
            else if(theme==3){Put(label,slot);Put(label,title,2);}
            else {Put(label,title);Put(label,slot,3);}
            var edit=Btn(label,delegate{Editor(e,false);},1,4,13,10,9,e.Name+" · 点击编辑");
            edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var line=Line(ring,Btn("›",delegate{Editor(e,false);},1,5,18,6,4,"编辑或删除"),edit);
            if(theme==2 || theme==4){
                var tile=Box(line,1,4,14);tile.BorderBrush=C(6);tile.BorderThickness=new Thickness(1);
                Put(list,tile,5);
            }else{Put(list,line);Rule(list);}
        }
        var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(95,Math.Min(305,SystemParameters.WorkArea.Height-385))};
        Put(body,scroll,5);
        Put(body,Btn("＋  添加今日计划",delegate{Editor(null,false);},2,3,14,8,10),8);
        if(p.Yesterday.Count>0){
            Put(body,Btn((oldOpen?"▾":"▸")+"  昨日未完成  ("+p.Yesterday.Count+")",delegate{oldOpen=!oldOpen;Draw();},1,5),5);
            if(oldOpen){
                var old=new StackPanel();
                foreach(var e in p.Yesterday)Put(old,Line(Text(e.Name),Btn("排进今天",delegate{Editor(e,true);},2,3,12)),2);
                Put(body,new ScrollViewer{Content=old,MaxHeight=85,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            }
        }
        var now=DateTime.Now;int m=now.Hour*60+now.Minute;
        string meal=p.Due(now)?"待确认":Plan.Time(m<p.Lunch?p.Lunch:m<p.Dinner?p.Dinner:p.Lunch);
        if(p.Meal(now)>p.Answered && !p.Due(now))meal=p.Retry.ToString("HH:mm");
        var foot=new System.Windows.Controls.Primitives.UniformGrid();
        Action<string,string> add=(label,time)=>{
            var cell=new StackPanel{Width=88,ToolTip=label};
            Put(cell,Text(label,11,5));Put(cell,Text(time,13,3,true),2);
            foreach(TextBlock child in cell.Children)child.TextAlignment=TextAlignment.Center;
            foot.Children.Add(Btn(cell,Settings,1,3,12,0,3,"管理提醒 · "+label));
        };
        if(p.Water)add("喝水",Plan.Time(m-m%30+30));
        if(p.Stand)add("起立",Plan.Time(m-m%60+60));
        if(p.Meals)add("饭后吃药",meal);
        foreach(var r in p.Custom.Where(x=>x.Enabled))add(r.Name,Plan.Time(r.Next(m)));
        if(foot.Children.Count>0){
            Rule(body,12,6);
            foot.Columns=Math.Min(3,foot.Children.Count);
            Put(body,new ScrollViewer{Content=foot,MaxHeight=98,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        }
        Content=Shell(body);
    }

    Window Dialog(string title,StackPanel panel){
        var w=new Window{Owner=this,Title=title,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=344,SizeToContent=SizeToContent.Height,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
            ResizeMode=ResizeMode.NoResize,FontFamily=FontFamily,UseLayoutRounding=true};
        panel.Margin=new Thickness(19);
        Put(panel,Line(Text(title,17,4,true),Btn("×",w.Close,1,5,17)),0,12);
        w.Content=Shell(new ScrollViewer{MaxHeight=SystemParameters.WorkArea.Height-35,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=panel});
        w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)w.Close();};
        w.SizeChanged+=delegate{
            if(w.IsLoaded)w.Top=Math.Max(SystemParameters.WorkArea.Top,Math.Min(w.Top,SystemParameters.WorkArea.Bottom-w.ActualHeight));
        };
        w.Loaded+=delegate{
            var a=SystemParameters.WorkArea;
            w.Top=Math.Max(a.Top,Math.Min(w.Top,a.Bottom-w.ActualHeight));
            w.Left=Math.Max(a.Left,Math.Min(w.Left,a.Right-w.Width));
        };
        return w;
    }
    TextBox Input(string value,double width=0){
        var t=new TextBox{Text=value,Background=C(2),BorderBrush=C(6),Foreground=C(4),FontSize=14,Padding=new Thickness(7,6,7,6),CaretBrush=C(3)};
        if(width>0)t.Width=width;
        t.GotKeyboardFocus+=delegate{t.SelectAll();};
        return t;
    }
    ComboBox TimePicker(int value){
        var box=new ComboBox{IsEditable=true,IsTextSearchEnabled=false,Width=118,FontSize=14,
            Padding=new Thickness(6),MaxDropDownHeight=210};
        for(int i=0;i<1440;i+=15)box.Items.Add(Plan.Time(i));
        box.Text=Plan.Time(value);
        box.DropDownOpened+=delegate{
            int m=Plan.Parse(box.Text);
            if(m>=0){
                var row=box.ItemContainerGenerator.ContainerFromIndex(m/15) as ComboBoxItem;
                if(row!=null)row.BringIntoView();
            }
        };
        return box;
    }
    void Editor(Entry entry,bool fromOld){
        var panel=new StackPanel();var day=p.Day;
        var w=Dialog(entry==null?"添加今日计划":fromOld?"排进今天":"编辑计划",panel);
        var name=Input(entry==null?"":entry.Name);name.MaxLength=120;
        Put(panel,Text("要完成的事",12,5),0,5);Put(panel,name,0,15);
        int start=Math.Min(22*60,(int)(DateTime.Now.TimeOfDay.TotalMinutes/15+1)*15);
        bool scheduled=entry!=null && entry.Scheduled();
        var a=TimePicker(scheduled?entry.Start:start);
        var b=TimePicker(scheduled?entry.End:start+60);
        Put(panel,Text("时间安排（选填，可多选）",12,5),0,3);
        var choices=Row();
        var useEstimate=Option("预计用时",entry!=null && entry.Estimate>0);
        var useRange=Option("预计完成时间段",scheduled);
        useEstimate.Margin=new Thickness(0,6,24,6);
        choices.Children.Add(useEstimate);choices.Children.Add(useRange);
        Put(panel,choices,0,6);
        var duration=new StackPanel();
        var mins=Input((entry!=null && entry.Minutes()>0?entry.Minutes():30).ToString(),75);
        Put(duration,Line(mins,null,Text("   分钟",13,4)));
        var presets=Row();
        foreach(int n in new[]{15,30,45,60,90}){
            var quick=Btn(n+"分",delegate{mins.Text=n.ToString();},2,3,12,9,6);
            quick.Margin=new Thickness(0,0,5,0);presets.Children.Add(quick);
        }
        Put(duration,presets,8);Put(panel,duration,0,10);
        var range=new StackPanel();
        Put(range,Text("开始时间                       结束时间",12,5),0,5);
        var dash=Text("—",13,5);dash.HorizontalAlignment=HorizontalAlignment.Center;
        var fields=Row();dash.Width=44;dash.TextAlignment=TextAlignment.Center;
        fields.Children.Add(a);fields.Children.Add(dash);fields.Children.Add(b);Put(range,fields);Put(panel,range);
        int advance=entry==null?0:entry.Advance;
        var notify=Option("提醒",advance>=0);
        var lead=Input(Math.Max(0,advance).ToString(),54);
        var timing=Row();timing.Children.Add(notify);timing.Children.Add(Text("    提前 ",12,4));
        timing.Children.Add(lead);timing.Children.Add(Text(" 分钟（0 为准时）",12,4));
        notify.Unchecked+=delegate{lead.IsEnabled=false;};notify.Checked+=delegate{lead.IsEnabled=true;};
        lead.IsEnabled=advance>=0;
        Put(range,timing,8);
        var msg=Text("",12,5);Put(panel,msg,6,14);
        Action hint=delegate{
            msg.Text=useRange.IsChecked==true
                ? (!p.Tasks?"任务提醒总开关已关闭，可在设置中开启":useEstimate.IsChecked==true?"总用时只计预计用时":"按整个时间段计算用时")
                : (useEstimate.IsChecked==true?"可选常用时长或自填分钟数，不设提醒":"只记录事项，稍后可以补充时间");
        };
        name.TextChanged+=delegate{hint();};
        mins.TextChanged+=delegate{hint();};
        foreach(var picker in new[]{a,b})
            picker.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,new TextChangedEventHandler(delegate{hint();}),true);
        Action refresh=delegate{
            duration.Visibility=useEstimate.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
            range.Visibility=useRange.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
            hint();
        };
        foreach(var option in new[]{useEstimate,useRange}){
            option.Checked+=delegate{refresh();};
            option.Unchecked+=delegate{refresh();};
        }
        refresh();
        Action save=delegate{
            int low=-1,high=-1,estimate=0;
            if(day!=DateTime.Today){msg.Text="已跨天，请关闭后重新打开。";return;}
            if(name.Text.Trim()==""){msg.Text="先写下要做的事吧";return;}
            if(useRange.IsChecked==true){
                low=Plan.Parse(a.Text);high=Plan.Parse(b.Text);
                if(low<0||high<=low){msg.Text="请填写有效时间，结束需晚于开始";return;}
            }
            if(useEstimate.IsChecked==true && (!int.TryParse(mins.Text,out estimate)||estimate<1||estimate>1440)){
                msg.Text="请填写 1 到 1440 之间的整数分钟";return;
            }
            int earlier=-1;
            if(low>=0 && notify.IsChecked==true && (!int.TryParse(lead.Text,out earlier)||earlier<0||earlier>low)){
                msg.Text="提前分钟数须为非负整数，不能跨到昨天";return;
            }
            var item=entry==null||fromOld ? new Entry():entry;
            if(item.Start!=low || item.Advance!=earlier)item.Sent=false;
            item.Advance=low<0?0:earlier;
            item.Start=low;item.End=high;item.Estimate=estimate;item.Name=name.Text.Trim();
            if(fromOld)p.Yesterday.Remove(entry);
            if(entry==null||fromOld)p.Today.Add(item);
            Save();Draw();w.Close();
        };
        var ok=Btn("保存计划",save,2,3,14,16,8);ok.IsDefault=true;
        if(entry!=null&&!fromOld){
            var del=Btn("删除",delegate{
                if(MessageBox.Show(w,"确定删除这条计划吗？",TitleText,MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                    p.Today.Remove(entry);Save();Draw();w.Close();
                }
            },1,5);
            Put(panel,Line(del,ok));
        }else Put(panel,ok);
        w.Loaded+=delegate{name.Focus();};w.ShowDialog();
    }
    CheckBox Option(string title,bool value){
        return new CheckBox{Content=title,IsChecked=value,Foreground=C(4),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,0,6)};
    }
    Reminder EditReminder(Window owner,Reminder existing){
        var panel=new StackPanel();
        var w=Dialog(existing==null?"添加自定义提醒":"编辑自定义提醒",panel);
        w.Owner=owner;
        var name=Input(existing==null?"":existing.Name);name.MaxLength=60;
        Put(panel,Text("提醒内容，例如「休息一下眼睛」",12,5),0,5);Put(panel,name);
        var first=TimePicker(existing==null?540:existing.First);
        Put(panel,Line(Text("每天首次提醒",13,4),first),12);
        var repeat=Option("按间隔重复",existing!=null && existing.Interval>0);
        Put(panel,repeat,12,8);
        var extra=new StackPanel();
        var interval=Input((existing!=null && existing.Interval>0?existing.Interval:30).ToString(),118);
        var end=TimePicker(existing!=null && existing.Interval>0?existing.Last:1080);
        Put(extra,Line(Text("间隔（分钟）",13,4),interval));
        Put(extra,Line(Text("每天截止时间",13,4),end),8);
        Put(panel,extra);
        Action update=delegate{extra.Visibility=repeat.IsChecked==true?Visibility.Visible:Visibility.Collapsed;};
        repeat.Checked+=delegate{update();};repeat.Unchecked+=delegate{update();};update();
        var info=Text("可选择或输入时间，保存设置后生效",12,5);
        Put(panel,info,10,10);
        Reminder result=null;
        Put(panel,Btn("确定",delegate{
            int start=Plan.Parse(first.Text),last=start,step=0;
            if(name.Text.Trim()==""){info.Text="请填写提醒内容";return;}
            if(start<0){info.Text="请填写有效的首次提醒时间";return;}
            if(repeat.IsChecked==true){
                last=Plan.Parse(end.Text);
                if(last<=start){info.Text="截止时间须晚于首次提醒，不能跨天";return;}
                if(!int.TryParse(interval.Text,out step)||step<1||step>last-start){info.Text="间隔应为 1 至 "+(last-start)+" 分钟";return;}
            }
            result=new Reminder{Name=name.Text.Trim(),First=start,Last=last,Interval=step,
                Enabled=existing==null||existing.Enabled,Sent=existing==null?-1:existing.Sent};
            w.Close();
        },2,3,14,8,9));
        w.ShowDialog();return result;
    }
    void Settings(){
        if(!IsEnabled)return;
        var panel=new StackPanel();
        var w=Dialog("设置与主题",panel);
        int chosen=theme;
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        var frames=new Border[5];
        for(int i=0;i<5;i++){
            int n=i;var pal=palettes[i];
            var label=Text(pal[8]+"  "+pal[0],12,3,true);label.Foreground=Paint(pal[3]);
            var b=Btn(label,delegate{
                frames[chosen].BorderBrush=Brushes.Transparent;chosen=n;
                frames[n].BorderBrush=Paint(pal[7]);
                theme=n;Draw();theme=p.Theme;
            },1,3,12,0,10);
            b.MouseLeave+=delegate{b.Background=Paint(pal[2]);};b.Background=Paint(pal[2]);
            frames[i]=new Border{Child=b,CornerRadius=new CornerRadius(11),Margin=new Thickness(2),BorderThickness=new Thickness(2),BorderBrush=i==chosen?Paint(pal[7]):Brushes.Transparent};
            grid.Children.Add(frames[i]);
        }
        Put(panel,grid);
        Rule(panel,12,8);
        var opts=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        var checks=new[]{Option("喝水提醒",p.Water),Option("起立提醒",p.Stand),Option("任务提醒",p.Tasks),Option("饭后吃药提醒",p.Meals),Option("提示音",p.Sound),Option("登录自启动",p.Startup)};
        foreach(var c in checks)opts.Children.Add(c);
        Put(panel,opts);Rule(panel,8,10);
        var lunch=Input(Plan.Time(p.Lunch),90);var dinner=Input(Plan.Time(p.Dinner),90);var delay=Input(p.Delay.ToString(),90);
        var meals=new StackPanel();
        Put(meals,Line(Text("午饭询问",13,4),lunch),3);
        Put(meals,Line(Text("晚饭询问",13,4),dinner),6);
        Put(meals,Line(Text("还没吃完，几分钟后再问",13,4),delay),6);
        Rule(meals,10,8);Put(panel,meals);
        Action showMeals=delegate{meals.Visibility=checks[3].IsChecked==true?Visibility.Visible:Visibility.Collapsed;};
        checks[3].Checked+=delegate{showMeals();};checks[3].Unchecked+=delegate{showMeals();};showMeals();
        var custom=p.Custom.Select(r=>new Reminder{Name=r.Name,First=r.First,Last=r.Last,Interval=r.Interval,Enabled=r.Enabled,Sent=r.Sent}).ToList();
        var rows=new StackPanel();
        Action redraw=null;
        redraw=delegate{
            rows.Children.Clear();
            foreach(var r in custom){
                var active=Option("",r.Enabled);
                active.Click+=delegate{r.Enabled=active.IsChecked==true;};
                var caption=new StackPanel{Width=178};
                Put(caption,Text(r.Name,13,4,true));
                Put(caption,Text(r.Interval==0?"每天 "+Plan.Time(r.First):Plan.Time(r.First)+"–"+Plan.Time(r.Last)+"   每 "+r.Interval+" 分钟",11,5),2);
                var edit=Btn(caption,delegate{
                    var change=EditReminder(w,r);
                    if(change!=null){custom[custom.IndexOf(r)]=change;redraw();}
                },1,3,12,4,5,r.Name+" · 编辑");
                var remove=Btn("删除",delegate{custom.Remove(r);redraw();},1,5,12,5,5);
                Put(rows,Line(active,remove,edit));
            }
        };
        Put(panel,Line(Text("自定义提醒",14,4,true),Btn("＋ 添加提醒",delegate{
            var created=EditReminder(w,null);
            if(created!=null){custom.Add(created);redraw();}
        },2,3)));
        Put(panel,new ScrollViewer{Content=rows,MaxHeight=148,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},5);
        redraw();
        var info=Text("勾选的提醒会显示在首页底部",12,5);Put(panel,info,10,10);
        Put(panel,Btn("保存设置",delegate{
            int l=Plan.Parse(lunch.Text),d=Plan.Parse(dinner.Text),retry;
            if(checks[3].IsChecked!=true){l=p.Lunch;d=p.Dinner;delay.Text=p.Delay.ToString();}
            if(l<0||d<=l){info.Text="请检查午饭和晚饭时间的先后顺序";return;}
            if(!int.TryParse(delay.Text,out retry)||retry<1||retry>180){info.Text="再次询问间隔请填 1 至 180 分钟";return;}
            try{if(!preview)Startup(checks[5].IsChecked==true);}catch(Exception e){MessageBox.Show(e.Message);return;}
            foreach(var r in custom){
                var original=p.Custom.FirstOrDefault(x=>x.Name==r.Name && x.First==r.First && x.Interval==r.Interval);
                if(original!=null)r.Sent=original.Sent;
            }
            p.Custom=custom;
            p.Water=checks[0].IsChecked==true;p.Stand=checks[1].IsChecked==true;p.Tasks=checks[2].IsChecked==true;
            p.Meals=checks[3].IsChecked==true;p.Sound=checks[4].IsChecked==true;p.Startup=checks[5].IsChecked==true;
            p.Lunch=l;p.Dinner=d;p.Delay=retry;p.Theme=chosen;theme=chosen;
            Save();w.Close();
        },2,3,14,8,9),4);
        w.ShowDialog();theme=p.Theme;Draw();Tick();
    }

    Window Popup(StackPanel panel,bool interactive){
        var w=new Window{Title=TitleText,Topmost=true,ShowActivated=false,ShowInTaskbar=false,Width=336,
            WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
            ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,FontFamily=FontFamily};
        panel.Margin=new Thickness(17,14,17,16);
        w.Content=Shell(panel);
        w.Loaded+=delegate{
            var a=SystemParameters.WorkArea;
            w.Left=a.Right-w.Width-4;
            w.Top=a.Bottom-w.ActualHeight-4-(interactive||mealCard==null?0:mealCard.ActualHeight);
        };
        return w;
    }
    void ShowNotice(string message){
        if(notice!=null)notice.Close();
        var panel=new StackPanel();var w=Popup(panel,false);notice=w;
        Put(panel,Line(Text("今日小笺",12,3,true),Btn("×",w.Close,1,5,14,5,0)));
        var t=Text(message,15,4,true);t.TextWrapping=TextWrapping.Wrap;
        Put(panel,new ScrollViewer{Content=t,MaxHeight=180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},7);
        var close=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
        close.Tick+=delegate{w.Close();};
        w.Closed+=delegate{close.Stop();notice=null;};
        w.Show();close.Start();
    }
    void ClearMeal(){if(mealCard!=null)mealCard.Close();}
    void Ask(int meal){
        ClearMeal();asking=meal;
        var panel=new StackPanel();var w=Popup(panel,true);mealCard=w;
        w.Closed+=delegate{mealCard=null;asking=-1;};
        Put(panel,Text("今日小笺  ·  饭后提醒",12,3,true));
        Put(panel,Text(meal==0?"午饭吃完了吗？":"晚饭吃完了吗？",18,4,true),9,13);
        Action<bool> answer=later=>{
            var now=DateTime.Now;
            if(now.Date!=p.Day||p.Meal(now)!=meal){w.Close();Tick();return;}
            p.Respond(meal,later,now);Save();Draw();w.Close();
        };
        var actions=Row();
        actions.Children.Add(Btn("吃完啦",delegate{
            if(DateTime.Today!=p.Day||p.Meal(DateTime.Now)!=meal){w.Close();Tick();return;}
            answer(false);
            var note=new StackPanel();var med=Popup(note,true);mealCard=med;asking=2;
            med.Closed+=delegate{mealCard=null;asking=-1;};
            Put(note,Text("今日小笺  ·  "+(meal==0?"午饭后":"晚饭后"),12,3,true));
            Put(note,Text("饭后记得吃药哦",18,4,true),10,14);
            Put(note,Btn("知道了",med.Close,2,3));med.Show();
        },2,3,13,15,8));
        actions.Children.Add(Btn("还没有",delegate{answer(true);},1,4,13,14,8));
        actions.Children.Add(Btn("跳过本餐",delegate{answer(false);},1,5,12,8,8));
        Put(panel,actions);w.Show();
    }
    void Tick(){
        if(locked)return;
        var now=DateTime.Now;
        bool rolled=p.Roll(now);
        if(rolled){ClearMeal();oldOpen=false;fold=false;Save();if(!IsVisible)Show();}
        if(asking>=0 && asking<2 && (!p.Due(now)||asking!=p.Meal(now)))ClearMeal();
        if(asking==2 && (!p.Meals || p.Meal(now)>p.Answered))ClearMeal();
        bool ask=p.Due(now)&&mealCard==null;
        var messages=p.Notices(now);
        if(messages.Count>0||dirty)Save();
        if(ask)Ask(p.Meal(now));
        if(messages.Count>0)ShowNotice(string.Join("\n",messages));
        if((ask||messages.Count>0)&&p.Sound)System.Media.SystemSounds.Asterisk.Play();
        var m=now.Date.AddHours(now.Hour).AddMinutes(now.Minute);
        if(rolled||minute!=m){minute=m;if(IsEnabled)Draw();}
    }
}
