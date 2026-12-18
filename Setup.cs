using System;
using System.IO;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Windows;
using F=System.Windows.Forms;

class Setup {
    public static bool Configure(bool remove){
        string root=Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR")??Path.Combine(Usage.Home,".claude");
        string path=Path.Combine(root,"settings.json");
        string exe=F.Application.ExecutablePath.Replace('\\','/');
        if(exe.IndexOfAny(new[]{'$','\x60','"'})>=0)throw new Exception("Chemin incompatible avec le shell Claude.");
        string cmd="\""+exe+"\" --claude";
        bool exists=File.Exists(path);
        string text=exists?File.ReadAllText(path):"{}";
        var obj=Usage.Parse(text);
        var js=new JavaScriptSerializer();
        string result;
        if(obj.ContainsKey("statusLine")){
            var line=obj["statusLine"] as Dictionary<string,object>;
            if(line==null || !line.ContainsKey("command") || !Equals(line["command"],cmd))return false;
            if(!remove)return true;
            obj.Remove("statusLine");
            result=js.Serialize(obj);
        }else{
            if(remove)return true;
            result=text.Insert(text.IndexOf('{')+1,"\"statusLine\":"+js.Serialize(new{type="command",command=cmd})+(obj.Count==0?"":","));
        }
        Usage.Parse(result);
        Directory.CreateDirectory(root);
        string tmp=path+Guid.NewGuid();
        try{
            File.WriteAllText(tmp,result);
            if(exists){
                if(File.ReadAllText(path)!=text)throw new Exception("Configuration modifiée pendant l’installation.");
                File.Replace(tmp,path,path+".quotabar-"+DateTime.Now.Ticks+".bak");
            }else File.Move(tmp,path);
        }finally{File.Delete(tmp);}
        return true;
    }
    public static int Run(bool remove){
        try{
            if(!Configure(remove)){
                MessageBox.Show("Ta ligne de statut Claude existante est conservée. Consulte le README pour y intégrer QuotaBar.","QuotaBar");
                return 2;
            }
            return 0;
        }catch(Exception e){MessageBox.Show(e.Message,"Configuration Claude Code");return 1;}
    }
}
