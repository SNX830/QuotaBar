using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Json = System.Collections.Generic.Dictionary<string,object>;

class Meter {
    public double left;
    public long reset; // Unix seconds, 0 when no window is running.
    static long Now {get {return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
    // Once the reset time has passed, the whole quota is available again.
    public bool Elapsed {get {return reset>0 && reset<=Now;}}
    public double Left {get {return Elapsed?100:left;}}
    public string Label {get {return Math.Round(Left,MidpointRounding.AwayFromZero)+"%";}}
    public string When {get {
        if(Elapsed) return "Réinitialisé";
        if(reset==0) return "Fenêtre non entamée";
        return DateTimeOffset.FromUnixTimeSeconds(reset).ToLocalTime().ToString("'↻ 'dd/MM' à 'HH:mm");
    }}
}
class Usage {
    public Meter[] values = new Meter[2];
    public DateTime seen;
    public bool live;
    public string note;
    public static string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public static string Data = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"),"QuotaBar");
    public static string Cache = Path.Combine(Data,"claude.json");
    public static string ClaudeRoot = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")??Path.Combine(Home,".claude");
    public static string CodexRoot = Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(Home,".codex");
    public bool Any {get {return values.Any(m=>m!=null);}}
    public static Json Parse(string s) {return new JavaScriptSerializer().Deserialize<Json>(s);}
    static object Get(Json j,string k) {object o; return j!=null && j.TryGetValue(k,out o)?o:null;}
    static Meter Make(object used,long end) {
        if(used==null) return null;
        double u=Convert.ToDouble(used,CultureInfo.InvariantCulture);
        if(!(u>=0 && u<=100) || end<0 || end>253402300799L) return null;
        return new Meter{left=100-u,reset=end};
    }
    static long Epoch(object o) {
        if(o==null) return 0;
        string s=o as string;
        if(s==null) return Convert.ToInt64(o,CultureInfo.InvariantCulture);
        long n; if(long.TryParse(s,out n)) return n;
        return DateTimeOffset.Parse(s,CultureInfo.InvariantCulture).ToUnixTimeSeconds();
    }
    static Meter Read(Json j,string field) {
        if(Get(j,field)==null || Get(j,"resets_at")==null) return null;
        return Make(j[field],Epoch(j["resets_at"]));
    }

    // ---------- Live sources ----------
    static string Http(string method,string url,string body,params string[] headers) {
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.Method=method; req.Timeout=req.ReadWriteTimeout=12000;
        req.Accept="application/json"; req.UserAgent="QuotaBar/1.1";
        for(int i=0;i+1<headers.Length;i+=2) req.Headers[headers[i]]=headers[i+1];
        if(body!=null){
            req.ContentType="application/json";
            byte[] b=Encoding.UTF8.GetBytes(body);
            using(var s=req.GetRequestStream()) s.Write(b,0,b.Length);
        }
        using(var res=(HttpWebResponse)req.GetResponse())
        using(var r=new StreamReader(res.GetResponseStream(),Encoding.UTF8)) return r.ReadToEnd();
    }
    static int Status(WebException e) {
        var r=e.Response as HttpWebResponse; return r==null?0:(int)r.StatusCode;
    }

    // Codex: same endpoint the Codex app uses, with the token it keeps in auth.json.
    public static Usage CodexApi(string json) {
        Json q=Get(Parse(json),"rate_limit") as Json;
        var u=new Usage{seen=DateTime.Now,live=true};
        foreach(string key in new[]{"primary_window","secondary_window"}) {
            Json w=Get(q,key) as Json;
            if(w==null) continue;
            long secs=Convert.ToInt64(Get(w,"limit_window_seconds")??0);
            int slot=secs==18000?0:secs==604800?1:-1;
            if(slot>=0) u.values[slot]=Make(Get(w,"used_percent"),Epoch(Get(w,"reset_at")));
        }
        return u;
    }
    static Usage CodexLive() {
        string path=Path.Combine(CodexRoot,"auth.json");
        if(!File.Exists(path)) return new Usage{note="Non connecté"};
        Json t=Get(Parse(File.ReadAllText(path)),"tokens") as Json;
        string token=Get(t,"access_token") as string, account=Get(t,"account_id") as string;
        if(String.IsNullOrEmpty(token)) return new Usage{note="Non connecté"};
        try {
            var h=new List<string>{"Authorization","Bearer "+token};
            if(!String.IsNullOrEmpty(account)) h.AddRange(new[]{"ChatGPT-Account-Id",account});
            return CodexApi(Http("GET","https://chatgpt.com/backend-api/wham/usage",null,h.ToArray()));
        } catch(WebException e) {
            int s=Status(e);
            return new Usage{note=s==401||s==403?"Ouvre Codex pour te reconnecter":s==0?"Hors ligne":"Erreur "+s};
        }
    }

    // Claude: same endpoint Claude Code uses for /usage, with the terminal login in .credentials.json.
    public static Usage ClaudeApi(string json) {
        Json root=Parse(json);
        var u=new Usage{seen=DateTime.Now,live=true};
        string[] keys={"five_hour","seven_day"};
        for(int i=0;i<2;i++) {
            Json w=Get(root,keys[i]) as Json;
            if(w!=null) u.values[i]=Make(Get(w,"utilization")??0,Epoch(Get(w,"resets_at")));
        }
        return u;
    }
    const string ClaudeClient="9d1c250a-e61b-44d9-88ed-5944d1962f5e";
    static readonly object claudeLock=new object();
    static Usage ClaudeLive() {
        lock(claudeLock) {
            string path=Path.Combine(ClaudeRoot,".credentials.json");
            if(!File.Exists(path)) return new Usage{note="Non connecté"};
            string text=File.ReadAllText(path);
            Json all=Parse(text), o=Get(all,"claudeAiOauth") as Json;
            string token=Get(o,"accessToken") as string;
            if(String.IsNullOrEmpty(token)) return new Usage{note="Non connecté"};
            long expires=Convert.ToInt64(Get(o,"expiresAt")??0L);
            try {
                if(expires>0 && expires<DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+120000) token=RefreshClaude(path,text,all,o);
                return ClaudeApi(Http("GET","https://api.anthropic.com/api/oauth/usage",null,
                    "Authorization","Bearer "+token,"anthropic-beta","oauth-2025-04-20"));
            } catch(WebException e) {
                int s=Status(e);
                return new Usage{note=s==401||s==403||s==400?"Session expirée":s==429?"Trop de requêtes":s==0?"Hors ligne":"Erreur "+s};
            }
        }
    }
    // Refresh the access token like Claude Code does, then write the rotated tokens back.
    static string RefreshClaude(string path,string text,Json all,Json o) {
        string refresh=Get(o,"refreshToken") as string;
        if(String.IsNullOrEmpty(refresh)) throw new WebException("no refresh token",WebExceptionStatus.ProtocolError);
        var js=new JavaScriptSerializer();
        Json r=Parse(Http("POST","https://platform.claude.com/v1/oauth/token",
            js.Serialize(new{grant_type="refresh_token",refresh_token=refresh,client_id=ClaudeClient})));
        string token=(string)r["access_token"];
        o["accessToken"]=token;
        if(Get(r,"refresh_token") is string) o["refreshToken"]=r["refresh_token"];
        if(Get(r,"expires_in")!=null) o["expiresAt"]=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+Convert.ToInt64(r["expires_in"])*1000;
        string tmp=path+Guid.NewGuid();
        try {
            File.WriteAllText(tmp,js.Serialize(all));
            if(File.ReadAllText(path)==text) File.Replace(tmp,path,null);
        } finally {File.Delete(tmp);}
        return token;
    }

    // ---------- Polling with fallbacks ----------
    public static int interval=60; // seconds, set from the menu
    static Usage[] last={null,null};
    static DateTime[] next={DateTime.MinValue,DateTime.MinValue};
    static Usage Poll(int i,Func<Usage> live,Func<Usage> local) {
        if(last[i]!=null && DateTime.Now<next[i]) return last[i];
        Usage u;
        try {u=live();} catch(Exception) {u=new Usage{note="Erreur de lecture"};}
        // Chosen interval between server calls (a little less, to match the timer), at least 5 min after an error.
        next[i]=DateTime.Now.AddSeconds(u.Any?interval-2:Math.Max(interval,300));
        if(!u.Any) {
            Usage old=last[i]!=null && last[i].Any ? last[i] : null;
            Usage fallback=null;
            try {fallback=local();} catch(Exception) {}
            if(fallback!=null && fallback.Any && (old==null || fallback.seen>old.seen)) old=fallback;
            if(old!=null) {old.note=u.note; old.live=false; u=old;}
        }
        return last[i]=u;
    }
    public static Usage ClaudeNow() {return Poll(0,ClaudeLive,Cached);}
    public static Usage CodexNow() {return Poll(1,CodexLive,Latest);}
    public static void Invalidate() {next[0]=next[1]=DateTime.MinValue;}

    // ---------- Local fallbacks ----------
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
        return u.Any?u:null;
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
        var dir=new DirectoryInfo(Path.Combine(CodexRoot,"sessions"));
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
        if(!u.Any) return;
        Directory.CreateDirectory(Data);
        string tmp=Cache+Guid.NewGuid();
        try {
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(u));
            if(File.Exists(Cache)) File.Replace(tmp,Cache,null); else File.Move(tmp,Cache);
        } finally {File.Delete(tmp);}
        Console.WriteLine("Claude | 5h "+Show(u.values[0])+" | 7j "+Show(u.values[1])+" restants");
    }
    public static string Show(Meter m){return m==null?"—":m.Label;}

    // Finds a Claude Code executable: on PATH, or the copy bundled with the desktop app.
    public static string ClaudeExe() {
        foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')) {
            try {string p=Path.Combine(dir.Trim(),"claude.exe"); if(File.Exists(p)) return p;} catch(ArgumentException) {}
        }
        string local=Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string own=Path.Combine(Home,@".local\bin\claude.exe");
        if(File.Exists(own)) return own;
        try {
            return new DirectoryInfo(local).EnumerateDirectories("Claude-Data*")
                .SelectMany(d=>{try{return d.EnumerateFiles("claude.exe",SearchOption.AllDirectories).ToArray();}catch(Exception){return new FileInfo[0];}})
                .OrderByDescending(f=>f.LastWriteTimeUtc).Select(f=>f.FullName).FirstOrDefault();
        } catch(Exception) {return null;}
    }
}
