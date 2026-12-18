using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Json = System.Collections.Generic.Dictionary<string,object>;

class Meter {
    public double left;
    public long reset;
    public bool Valid {get {return reset > DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
    public string Label {get {return Valid ? Math.Round(left,MidpointRounding.AwayFromZero)+"%" : "—";}}
}
class Usage {
    public Meter[] values = new Meter[2];
    public DateTime seen;
    public static string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static string Data = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"),"QuotaBar");
    public static string Cache = Path.Combine(Data,"claude.json");
    public static Json Parse(string s) {return new JavaScriptSerializer().Deserialize<Json>(s);}
    static object Get(Json j,string k) {object o; return j!=null && j.TryGetValue(k,out o)?o:null;}
    static Meter Read(Json j,string field) {
        if(Get(j,field)==null || Get(j,"resets_at")==null) return null;
        double used=Convert.ToDouble(j[field]);
        long end=Convert.ToInt64(j["resets_at"]);
        if(!(used>=0 && used<=100) || end<=0 || end>253402300799L) return null;
        return new Meter{left=100-used,reset=end};
    }
    public static Usage Claude(string input) {
        Json q=Get(Parse(input),"rate_limits") as Json;
        return new Usage{seen=DateTime.Now,values=new[]{
            Read(Get(q,"five_hour") as Json,"used_percentage"),
            Read(Get(q,"seven_day") as Json,"used_percentage")}};
    }
    public static Usage Codex(string line) {
        Json root=Parse(line), p=Get(root,"payload") as Json;
        if(!Equals(Get(root,"type"),"event_msg") || !Equals(Get(p,"type"),"token_count")) return null;
        Json q=Get(p,"rate_limits") as Json;
        if(q==null || (Get(q,"limit_id")!=null && !Equals(q["limit_id"],"codex"))) return null;
        Usage u=new Usage();
        if(!DateTime.TryParse(Get(root,"timestamp") as string,out u.seen)) return null;
        foreach(string key in new[]{"primary","secondary"}) {
            Json w=Get(q,key) as Json;
            int minutes=Convert.ToInt32(Get(w,"window_minutes"));
            if(minutes==300 || minutes==10080) u.values[minutes==300?0:1]=Read(w,"used_percent");
        }
        return u.values.Any(m=>m!=null)?u:null;
    }
    // Scan backwards in blocks. Skip oversized chat records and incomplete JSON.
    static Usage Tail(FileInfo file) {
        using(var f=file.Open(FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
            long pos=f.Length, stop=Math.Max(0,pos-16777216);
            byte[] buf=new byte[65536];
            string carry="";
            while(pos>stop) {
                int n=(int)Math.Min(pos,buf.Length);
                f.Position=pos-=n;
                if(f.Read(buf,0,n)!=n) break;
                string[] lines=(Encoding.UTF8.GetString(buf,0,n)+carry).Split('\n');
                for(int i=lines.Length-1;i>=(pos==0?0:1);--i) {
                    if(lines[i].Length>65536 || !lines[i].Contains("\"token_count\"")) continue;
                    try {var u=Codex(lines[i]); if(u!=null) return u;} catch(Exception) {}
                }
                carry=lines[0].Length<=65536?lines[0]:"";
            }
        }
        return null;
    }
    static readonly Dictionary<string,Tuple<long,Usage>> memo=new Dictionary<string,Tuple<long,Usage>>();
    public static Usage Latest() {
        var dir=new DirectoryInfo(Path.Combine(Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Home,".codex"),"sessions"));
        Usage best=new Usage();
        if(!dir.Exists) return best;
        foreach(var file in dir.EnumerateFiles("*.jsonl",SearchOption.AllDirectories).OrderByDescending(x=>x.LastWriteTimeUtc).Take(12)) {
            if(file.LastWriteTime<best.seen) break;
            try {
                Tuple<long,Usage> hit;
                long stamp=file.LastWriteTimeUtc.Ticks;
                if(!memo.TryGetValue(file.FullName,out hit)||hit.Item1!=stamp)
                    memo[file.FullName]=hit=Tuple.Create(stamp,Tail(file));
                if(hit.Item2!=null && hit.Item2.seen>best.seen) best=hit.Item2;
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        return best;
    }
    public static Usage Cached(){
        return File.Exists(Cache)?new JavaScriptSerializer().Deserialize<Usage>(File.ReadAllText(Cache)):new Usage();
    }
    public static void Collect(){
        var u=Claude(Console.In.ReadToEnd());
        if(!u.values.Any(m=>m!=null)) return;
        Directory.CreateDirectory(Data);
        string tmp=Cache+Guid.NewGuid();
        try {
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(u));
            if(File.Exists(Cache)) File.Replace(tmp,Cache,null); else File.Move(tmp,Cache);
        } finally {File.Delete(tmp);}
        Console.WriteLine("Claude | 5h "+Show(u.values[0])+" | 7j "+Show(u.values[1])+" restants");
    }
    public static string Show(Meter m){return m==null?"—":m.Label;}
}

