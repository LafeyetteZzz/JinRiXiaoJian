using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using Path=System.IO.Path;

static class Tests {
    static List<string> log=new List<string>();
    static void Check(bool good,string name){
        if(!good)throw new Exception(name);
        log.Add("PASS "+name);
    }
    public static void Run(){
        try{
            var day=new DateTime(2026,12,16);
            var p=new Plan{Water=true,Stand=true,Meals=true};
            p.Roll(day);
            Check(Plan.Parse("9：45")==585 && Plan.Parse("0930")==570 && Plan.Parse("24:01")==-1,"time input");
            var nine=day.AddHours(9);
            p.Today.Add(new Entry{Name="英语听力",Start=540,End=585});
            Check(p.Notices(nine).Count==2 && p.Notices(nine).Count==0,"combined break, scheduled task and dedupe");
            Check(p.Notices(nine.AddMinutes(30)).Count==1,"half-hour water");
            Check(p.Notices(nine.AddMinutes(62)).Count==0,"no late break");
            var lunch=day.AddMinutes(770);
            Check(!p.Due(lunch.AddSeconds(-1)) && p.Due(lunch),"12:50 lunch");
            p.Respond(0,true,lunch);
            Check(!p.Due(lunch.AddMinutes(14))&&p.Due(lunch.AddMinutes(15)),"15 minute snooze");
            p.Respond(0,false,lunch.AddMinutes(15));
            var dinner=day.AddMinutes(1120);
            Check(!p.Due(dinner.AddSeconds(-1))&&p.Due(dinner),"18:40 dinner");
            var missed=new Plan{Meals=true};
            Check(missed.Meal(day.AddHours(23))==1 && missed.Due(day.AddHours(23)),"latest meal only");
            p.Respond(1,false,dinner);
            Storage.Folder=Path.GetFullPath("checks");
            var fresh=new Plan();
            fresh.Roll(day);
            Check(!fresh.Due(dinner) && !fresh.Notices(nine).Any(),"new install opt-in");
            fresh.Custom.Add(new Reminder{Name="远眺",First=540,Last=600,Interval=20});
            fresh.Custom.Add(new Reminder{Name="散步",First=540});
            fresh.Custom.Add(new Reminder{Name="关闭",First=540,Enabled=false});
            fresh.Today.Add(new Entry{Name="开会",Start=550,End=600,Advance=10});
            fresh.Today.Add(new Entry{Name="静音",Start=540,End=600,Advance=-1});
            Check(fresh.Notices(nine).Count==3,"simultaneous reminders and advance");
            Storage.Save(fresh);fresh=Storage.Read();
            Check(!fresh.Notices(nine).Any() && fresh.Notices(nine.AddMinutes(20)).Single()=="远眺","restart and interval");
            Check(fresh.Notices(nine.AddMinutes(60)).Count==1 && !fresh.Notices(nine.AddMinutes(80)).Any(),"end boundary");
            Check(fresh.Custom[0].Next(560)==580 && fresh.Custom[0].Next(600)==540,"footer next occurrence");
            fresh.Roll(day.AddDays(1));
            Check(fresh.Notices(nine.AddDays(1)).Count==2,"daily reset");
            Storage.Save(p);Storage.Save(p);p=Storage.Read();
            Check(!p.Due(dinner.AddHours(1)) && p.Today[0].Sent && p.Day==day,"save and restart");
            p.Today.Add(new Entry{Name="整理会议记录",Start=600,End=630,Done=true});
            var app=new Application();
            for(int i=0;i<6;i++){
                var model=i==5?new Plan{Day=day}:p;
                model.Theme=i%5;
                var note=new Note(model,true);
                var view=(FrameworkElement)note.Content;
                view.Measure(new Size(376,double.PositiveInfinity));
                int h=(int)Math.Ceiling(view.DesiredSize.Height);
                view.Arrange(new Rect(0,0,376,h));view.UpdateLayout();
                Check(h>300 && h<800,"layout "+i);
                var bmp=new RenderTargetBitmap(376,h,96,96,PixelFormats.Pbgra32);bmp.Render(view);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var stream=File.Create("checks/theme"+i+".png"))encoder.Save(stream);
            }
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            Note.Exercise(Check);
            p.Roll(day.AddDays(1));
            Check(p.Yesterday.Count==1 && p.Today.Count==0 && !p.Due(day.AddDays(1)),"roll day and filter finished");
            p.Roll(day.AddDays(3));
            Check(p.Yesterday.Count==0,"older tasks expire");
        }catch(Exception e){log.Add(e.ToString());Environment.ExitCode=1;}
        File.WriteAllLines("test.log",log);
    }
}

partial class Note {
    static void Capture(Window w,string name){
        w.UpdateLayout();
        var view=(FrameworkElement)w.Content;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth),(int)Math.Ceiling(view.ActualHeight),96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create("checks/"+name+".png"))png.Save(file);
    }
    static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
        if(root is T)yield return (T)root;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    static void Press(Window win,string caption){
        win.UpdateLayout();
        var b=Find<Button>(win).First(x=>Find<TextBlock>(x).Any(t=>t.Text==caption));
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    public static void Exercise(Action<bool,string> check){
        var model=new Plan{Day=DateTime.Today,Meals=false,Sound=false};
        var n=new Note(model,true){Left=-4000,Top=-4000,ShowActivated=false};
        n.Show();
        Exception failure=null;
        Action<string,Action<Window>> whenOpen=(title,action)=>{
            n.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate{
                var w=n.OwnedWindows.Cast<Window>().First();
                try{check(w.Title==title,title);action(w);}
                catch(Exception e){failure=e;}
                finally{if(w.IsVisible)w.Close();}
            }));
        };
        whenOpen("添加今日计划",w=>{
            Find<TextBox>(w).First().Text="测试任务";
            Find<CheckBox>(w).First(x=>x.Content.ToString()=="预计完成时间段").IsChecked=true;
            w.UpdateLayout();
            var inputs=Find<ComboBox>(w).ToArray();
            inputs[0].Text="10:00";inputs[1].Text="09:00";
            Press(w,"保存计划");check(model.Today.Count==0,"reject reversed times");
            inputs[1].SelectedItem="11:30";Capture(w,"range");Press(w,"保存计划");
        });
        Press(n,"＋  添加今日计划");
        if(failure!=null)throw failure;
        check(model.Today.Single().End==690,"add via dialog");
        Press(n,"");check(model.Today[0].Done,"check");
        Press(n,"✓");check(!model.Today[0].Done,"uncheck");
        whenOpen("编辑计划",w=>{Find<TextBox>(w).First().Text="编辑成功";Press(w,"保存计划");});
        Press(n,"›");if(failure!=null)throw failure;
        check(model.Today[0].Name=="编辑成功","edit via dialog");
        whenOpen("编辑计划",w=>{
            var modes=Find<CheckBox>(w).ToArray();
            check(modes[1].IsChecked==true && modes[0].IsChecked==false,"restore scheduled");
            modes[0].IsChecked=true;w.UpdateLayout();
            Find<TextBox>(w).ElementAt(1).Text="0";Press(w,"保存计划");
            check(w.IsVisible,"invalid minutes");
            Press(w,"60分");
            var clocks=Find<ComboBox>(w).ToArray();
            clocks[0].Text="14:00";clocks[1].Text="17:00";
            Find<TextBox>(w).First().Text="整理读书笔记";
            Press(w,"保存计划");
        });
        Press(n,"›");if(failure!=null)throw failure;
        Storage.Save(model);
        var combo=Storage.Read();
        combo.Water=combo.Stand=false;
        var item=combo.Today.Single();
        check(item.Start==840 && item.End==1020 && item.Minutes()==60,"one hour inside 14-17");
        check(combo.Notices(DateTime.Today.AddHours(14)).Count==1 && combo.Notices(DateTime.Today.AddHours(15)).Count==0,"only at window start");
        whenOpen("编辑计划",w=>{
            var modes=Find<CheckBox>(w).ToArray();
            check(modes.Take(2).All(x=>x.IsChecked==true),"restore both");
            Find<TextBox>(w).First().Select(0,0);
            Capture(w,"combined");
            modes[1].IsChecked=false;
            Press(w,"45分");Press(w,"保存计划");
        });
        Press(n,"›");if(failure!=null)throw failure;
        check(model.Today[0].Minutes()==45 && !model.Today[0].Scheduled(),"duration preset");
        whenOpen("添加今日计划",w=>{
            check(Find<CheckBox>(w).Take(2).All(x=>x.IsChecked==false),"default no time");
            Find<TextBox>(w).First().Text="任意时间";Press(w,"保存计划");
        });
        Press(n,"＋  添加今日计划");if(failure!=null)throw failure;
        Storage.Save(model);var saved=Storage.Read();
        saved.Stand=saved.Water=false;
        check(saved.Today.Count==2 && saved.Today.Sum(x=>x.Minutes())==45 && saved.Today[1].Minutes()==0,"optional time persistence");
        check(saved.Notices(DateTime.Today).Count==0 && saved.Notices(DateTime.Today.AddHours(10)).Count==0,"no unwanted alerts");
        whenOpen("编辑计划",w=>{
            var modes=Find<CheckBox>(w).ToArray();
            check(modes[0].IsChecked==true && modes[1].IsChecked==false,"restore duration");
            Capture(w,"duration");
            modes[0].IsChecked=false;Press(w,"保存计划");
        });
        Press(n,"›");if(failure!=null)throw failure;
        check(model.Today[0].Minutes()==0,"clear duration");
        Press(n,"−");check(n.fold,"fold");Press(n,"＋");check(!n.fold,"expand");
        whenOpen("设置与主题",w=>{Press(w,"☾  静谧夜晚");check(n.IsVisible,"preview theme");w.Close();});
        Press(n,"⚙");if(failure!=null)throw failure;
        check(n.theme==0,"cancel preview");
        Action<Window,string,Action<Window>> nested=(settings,title,act)=>{
            settings.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(delegate{
                var dialog=settings.OwnedWindows.Cast<Window>().First();
                try{check(dialog.Title==title,title);act(dialog);}
                catch(Exception e){failure=e;}
                finally{if(dialog.IsVisible)dialog.Close();}
            }));
        };
        whenOpen("设置与主题",w=>{
            nested(w,"添加自定义提醒",d=>{
                Find<TextBox>(d).First().Text="休息一下眼睛";
                Find<CheckBox>(d).First().IsChecked=true;
                d.UpdateLayout();
                Capture(d,"custom");
                Press(d,"确定");
            });
            Press(w,"＋ 添加提醒");
            Find<CheckBox>(w).First(x=>x.Content.ToString()=="喝水提醒").IsChecked=true;
            Capture(w,"settings");
            Press(w,"保存设置");
        });
        Press(n,"⚙");if(failure!=null)throw failure;
        check(model.Custom.Single().Interval==30 && model.Water,"custom and built-in saved");
        Capture(n,"footer");
        check(Find<TextBlock>(n).Any(t=>t.Text=="休息一下眼睛") && !Find<TextBlock>(n).Any(t=>t.Text=="起立"),"footer filters");
        whenOpen("设置与主题",w=>{
            nested(w,"编辑自定义提醒",d=>{
                Find<TextBox>(d).First().Text="拉伸";
                Find<CheckBox>(d).First().IsChecked=false;
                Press(d,"确定");
            });
            Press(w,"休息一下眼睛");Press(w,"保存设置");
        });
        Press(n,"⚙");if(failure!=null)throw failure;
        check(model.Custom.Single().Interval==0 && model.Custom.Single().Name=="拉伸","edit recurrence");
        whenOpen("设置与主题",w=>{
            Press(w,"删除");
            Find<CheckBox>(w).First(x=>x.Content.ToString()=="喝水提醒").IsChecked=false;
            Press(w,"保存设置");
        });
        Press(n,"⚙");if(failure!=null)throw failure;
        n.UpdateLayout();
        check(!model.Custom.Any() && !Find<System.Windows.Controls.Primitives.UniformGrid>(n).Any(),"empty footer hidden");
        n.Hide();n.Reveal();check(n.IsVisible,"restore");
        model.Meals=true;model.Lunch=0;model.Dinner=1440;
        n.Ask(0);Press(n.mealCard,"还没有");
        check(n.mealCard==null && !model.Due(DateTime.Now),"snooze via card");
        model.Retry=DateTime.MinValue;
        n.Ask(0);Press(n.mealCard,"吃完啦");
        check(n.asking==2 && model.Answered==0,"meal confirmation opens medicine card");
        Press(n.mealCard,"知道了");n.Tick();
        check(n.mealCard==null,"dismiss once");
        n.Close();
    }
}
