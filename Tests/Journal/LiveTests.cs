using System;
using System.Collections.Generic;
using System.IO;
using static FlotsamMod.LiveOptions;

static class LiveTests
{
    static void Check(bool ok) { if(!ok) throw new Exception("Live settings test failed"); }
    internal static void Run()
    {
        Check(Extend(375,0,DefaultBonus)==375 && Extend(750,1,DefaultBonus)==750);
        Check(Extend(750,2,DefaultBonus)==875 && Extend(750,10,DefaultBonus)==1875);
        Check(Extend(810,3,12)==834 && Extend(810,3,0)==810);
        Check(!ValidBonus(-1) && ValidBonus(0) && ValidBonus(1000) && !ValidBonus(1001));
        for(int i=0;i<8;i++) Check(BlockPlain((i&1)!=0,(i&2)!=0,i>=4)==(i>=3));
        var edits=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
            ["ShowFPS"]="False", ["ExtraTowerRadius"]="150" };
        string path=Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,"# comment\r\nshowfps = true # fps\r\nOther=5\r\nShowFPS=true\r\n");
            Save(path,edits);
            Save(path,edits);
            Check(File.ReadAllText(path)=="# comment\r\nshowfps = False # fps\r\nOther=5\r\nShowFPS= False\r\nExtraTowerRadius = 150\r\n");
        }
        finally { File.Delete(path); }
        edits.Clear();
        edits["Config.Update"]="False";
        Check(Edit("Update=True\n[ConsoleLogging.Config]\nUpdate=True",edits,true) ==
            "Update=True\n[ConsoleLogging.Config]\nUpdate= False");
        try { Edit("",edits,true); throw new Exception("Missing console key accepted"); }
        catch(IOException) {}
        Console.WriteLine("Live range, modifier and config tests passed.");
    }
}
