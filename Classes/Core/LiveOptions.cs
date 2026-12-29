using System;
using System.Collections.Generic;
using System.IO;

namespace FlotsamMod
{
    internal static class LiveOptions
    {
        internal const int DefaultBonus=125;
        internal static bool ValidBonus(int value) => value>=0 && value<=1000;
        internal static float Extend(float native,int count,int bonus) =>
            native + Math.Max(0,count-1)*(float)bonus;

        internal static bool BlockPlain(bool ctrl,bool shift,bool menu) => menu || (ctrl && shift);

        // Change recognized values only, preserving other mods' keys and comments.
        internal static string Edit(string text,IDictionary<string,string> changes,bool console)
        {
            var pending=new HashSet<string>(changes.Keys,StringComparer.OrdinalIgnoreCase);
            var nl=text.Contains("\r\n")?"\r\n":"\n";
            var lines=text.Split('\n');
            string prefix="";
            for(int i=0;i<lines.Length;i++)
            {
                var line=lines[i];
                var raw=line.Split('#')[0].Trim();
                if(console && raw.StartsWith("["))
                    prefix=raw.Equals("[ConsoleLogging.Config]",StringComparison.OrdinalIgnoreCase)?"Config.":"";
                int equals=raw.IndexOf('=');
                if(equals<1) continue;
                var key=prefix+raw.Substring(0,equals).Trim();
                if(!changes.TryGetValue(key,out string val)) continue;
                int comment=line.IndexOf('#');
                lines[i]=line.Substring(0,line.IndexOf('=')+1)+" "+val+
                    (comment<0 ? (line.EndsWith("\r")?"\r":"") : " "+line.Substring(comment));
                pending.Remove(key);
            }
            var updated=string.Join("\n",lines);
            foreach(var key in pending)
            {
                if(console) throw new IOException("Console file changed. Reload before saving.");
                if(!updated.EndsWith("\n")) updated+=nl;
                updated+=key+" = "+changes[key]+nl;
            }
            return updated;
        }

        internal static void Save(string path,IDictionary<string,string> changes,bool console=false)
        {
            string text=File.ReadAllText(path);
            string updated=Edit(text,changes,console);
            if(text==updated) return;
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,updated);
                File.Replace(temp,path,null);
            }
            finally { if(File.Exists(temp)) File.Delete(temp); }
        }
    }
}
