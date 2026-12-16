using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

public class Entry {
    public string Name;
    public int Start=-1, End=-1, Estimate;
    public int Advance;
    public bool Scheduled(){return Start>=0 && End>Start;}
    public int Minutes(){return Estimate>0?Estimate:Scheduled()?End-Start:0;}
    public bool Done, Sent;
}

public class Reminder {
    public string Name;
    public bool Enabled=true;
    public int First,Last,Interval,Sent=-1;
    public int Next(int minute){
        if(minute<First || Interval==0)return First;
        int next=First+((minute-First)/Interval+1)*Interval;
        return next<=Last?next:First;
    }
    public bool Due(int m){
        return Enabled && Sent!=m && (m==First ||
            (Interval>0 && m>First && m<=Last && (m-First)%Interval==0));
    }
}

public class Plan {
    public List<Reminder> Custom=new List<Reminder>();
    public DateTime Day;
    public List<Entry> Today = new List<Entry>(), Yesterday = new List<Entry>();
    public int Theme, Lunch = 770, Dinner = 1120, Delay = 15;
    public bool Water, Stand, Meals, Tasks=true, Sound=true, Startup=true;
    public double X = -99999, Y;
    public int Answered = -1, Prompt = -1, LastBreak = -1;
    public DateTime Retry;
    public static string Time(int minutes) {
        minutes %= 1440;
        return (minutes/60).ToString("00")+":"+(minutes%60).ToString("00");
    }
    public static int Parse(string s) {
        DateTime t;
        if (!DateTime.TryParseExact(s.Trim().Replace('：',':'), new[]{"H:mm","HH:mm","HHmm"},
            CultureInfo.InvariantCulture,DateTimeStyles.None,out t)) return -1;
        return t.Hour*60+t.Minute;
    }
    public bool Roll(DateTime now) {
        if (Day == now.Date) return false;
        Yesterday = Day == now.Date.AddDays(-1) ? Today.Where(e=>!e.Done).ToList() : new List<Entry>();
        Today = new List<Entry>();
        Day = now.Date;
        Answered = Prompt = LastBreak = -1;
        foreach(var r in Custom)r.Sent=-1;
        Retry = DateTime.MinValue;
        return true;
    }
    public int Meal(DateTime now) {
        int m = now.Hour*60+now.Minute;
        return !Meals ? -1 : m>=Dinner ? 1 : m>=Lunch ? 0 : -1;
    }
    public bool Due(DateTime now) {
        int meal = Meal(now);
        return meal>Answered && (Prompt!=meal || now>=Retry);
    }
    public void Respond(int meal,bool later,DateTime now) {
        Prompt=meal;
        if(later) Retry=now.AddMinutes(Delay);
        else Answered=meal;
    }
    public List<string> Notices(DateTime now) {
        var result=new List<string>();
        int m=now.Hour*60+now.Minute;
        if(m%30==0 && LastBreak!=m) {
            bool stand=Stand && m%60==0;
            if(Water || stand) {
                result.Add(stand ? (Water ? "起来走走，顺便喝杯水吧" : "起来走走，伸个懒腰吧") : "休息一下，喝点水吧");
                LastBreak=m;
            }
        }
        foreach(var r in Custom.Where(r=>r.Due(m))){
            result.Add(r.Name);r.Sent=m;
        }
        if(Tasks) foreach(var e in Today.Where(e=>e.Scheduled() && !e.Done && !e.Sent && e.Advance>=0 && e.Start-e.Advance==m)) {
            result.Add((e.Advance==0?"该开始了":e.Advance+" 分钟后开始")+" · "+e.Name);
            e.Sent=true;
        }
        return result;
    }
}

static class Storage {
    public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JinRiXiaoJian");
    static string FileName {get{return Path.Combine(Folder,"plan.json");}}
    static JavaScriptSerializer json=new JavaScriptSerializer();
    public static Plan Read() {
        if(!File.Exists(FileName)) return new Plan();
        var plan=json.Deserialize<Plan>(File.ReadAllText(FileName));
        plan.Day=plan.Day.ToLocalTime();
        plan.Retry=plan.Retry.ToLocalTime();
        return plan;
    }
    public static void Save(Plan p) {
        Directory.CreateDirectory(Folder);
        string f=FileName;
        File.WriteAllText(f+".tmp",json.Serialize(p));
        if(File.Exists(f)) File.Replace(f+".tmp",f,f+".bak");
        else File.Move(f+".tmp",f);
    }
}
