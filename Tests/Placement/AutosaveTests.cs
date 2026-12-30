using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using FlotsamMod;
using PajamaLlama.Persistence;

namespace PajamaLlama.Persistence
{
    class SaveInfo
    {
        public string Type { get;set; }="Autosave";
        public string Path { get;set; }
    }
}
class GameplayPlayerData { public int AutosaveLimit=5; }
class AsyncSaveEvent
{
    public object SaveTask {get;set;}
}
class PlayerRun
{
    public string _autosavePath;
    public GameplayPlayerData settings=new GameplayPlayerData();
    public int count=20;
    public int writes;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnAutosave() { if(count>settings.AutosaveLimit) count--; }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void PruneAutoSaves() { if(count>settings.AutosaveLimit) count--; }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnGameStart() { GC.KeepAlive(this); }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Save(SaveInfo info) { writes++; }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnSaveTaskCompleted(AsyncSaveEvent e) { GC.KeepAlive(e); }
}
static class AutosaveTests
{
    static void Require(bool b) { if(!b) throw new Exception("Autosave regression"); }
    internal static void Run(string[] args)
    {
        string temp=Directory.CreateTempSubdirectory().FullName;
        try
        {
            string root=Path.Combine(temp,"Saves");
            string folder=Directory.CreateDirectory(Path.Combine(root,"Town","Autosaves")).FullName;
            string archive=Path.Combine(temp,"AutosaveHistory","Town");
            var run=new PlayerRun { _autosavePath=folder };
            int warnings=0;
            AutoHistory.Install(typeof(PlayerRun).Assembly,root,s=>warnings++);
            run.OnAutosave(); run.PruneAutoSaves();
            Require(run.count==20 && run.settings.AutosaveLimit==5);
            if(args.Length>0)
                foreach(var path in Directory.GetFiles(args[0],"*.fs"))
                    File.Copy(path,Path.Combine(folder,Path.GetFileName(path)));
            else File.WriteAllText(Path.Combine(folder,"Autosave Day 1.fs"),"first");
            var files=Directory.GetFiles(folder);
            run.OnGameStart(); run.OnGameStart();
            int Count()=>Directory.GetFiles(archive,"*.fs").Length;
            Require(files.Length>0 && Count()==files.Length && warnings==0);
            foreach(string file in files)
                Require(Directory.GetFiles(archive).Any(p=>File.ReadAllBytes(p).SequenceEqual(File.ReadAllBytes(file))));
            var save=new SaveInfo{ Path=files[0] };
            File.WriteAllText(save.Path,"second");
            run.Save(save);
            Require(Count()==files.Length+1 && run.writes==1);
            File.WriteAllText(save.Path,"third");
            void Complete(bool success)=>run.OnSaveTaskCompleted(new AsyncSaveEvent{ SaveTask=new {Success=success,SaveInfo=save} });
            Complete(false); Require(Count()==files.Length+1);
            Complete(true); Require(Count()==files.Length+2);
            save.Type="Manual"; File.WriteAllText(save.Path,"manual"); run.Save(save); Complete(true);
            Require(Count()==files.Length+2 && run.writes==2 && warnings==0);
            save.Type="Autosave";
            using(var locked=File.Open(save.Path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) run.Save(save);
            Require(warnings==1 && run.writes==2);
            Console.WriteLine("PASS both retention hooks, "+files.Length+" byte-identical backups, duplicate, overwrite, lock and manual cases");
        }
        finally { Directory.Delete(temp,true); }
    }
}
