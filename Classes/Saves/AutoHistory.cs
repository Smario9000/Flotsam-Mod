using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;

namespace FlotsamMod
{
    internal static class AutoHistory
    {
        static string root;
        static Action<string> warn;

        internal static void Install(Assembly game,string saves,Action<string> warning)
        {
            root=Path.GetFullPath(saves).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            warn=warning;
            var run=game.GetType("PlayerRun",true);
            var info=game.GetType("PajamaLlama.Persistence.SaveInfo",true);
            var h=new HarmonyLib.Harmony("Smario9000.FlotsamMod.AutoHistory");
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(AutoHistory),name);
            h.Patch(AccessTools.DeclaredMethod(run,"OnAutosave"),transpiler:Hook(nameof(Unlimited)));
            h.Patch(AccessTools.DeclaredMethod(run,"PruneAutoSaves"),transpiler:Hook(nameof(Unlimited)));
            h.Patch(AccessTools.DeclaredMethod(run,"OnGameStart"),postfix:Hook(nameof(Existing)));
            h.Patch(AccessTools.DeclaredMethod(run,"Save",new[]{info}),prefix:Hook(nameof(Protect)));
            h.Patch(AccessTools.DeclaredMethod(run,"OnSaveTaskCompleted"),prefix:Hook(nameof(Completed)));
        }

        // Only the two automatic cleanup loops see an unlimited cap. Neither
        // player settings nor explicit deletion from the load screen change.
        static IEnumerable<CodeInstruction> Unlimited(IEnumerable<CodeInstruction> code)
        {
            int count=0;
            foreach(var op in code)
            {
                yield return op;
                if(op.opcode==OpCodes.Ldfld && op.operand is FieldInfo f &&
                   f.DeclaringType.Name=="GameplayPlayerData" && f.Name=="AutosaveLimit" && f.FieldType==typeof(int))
                {
                    count++;
                    yield return new CodeInstruction(OpCodes.Pop);
                    yield return new CodeInstruction(OpCodes.Ldc_I4,int.MaxValue);
                }
            }
            if(count!=1) throw new InvalidOperationException("Unexpected autosave limit reads: "+count);
        }

        static object Get(object obj,string name)=>AccessTools.Property(obj.GetType(),name).GetValue(obj);
        static void Existing(object __instance)
        {
            try
            {
                var folder=(string)AccessTools.Field(__instance.GetType(),"_autosavePath").GetValue(__instance);
                if(!Directory.Exists(folder)) return;
                foreach(var file in Directory.EnumerateFiles(folder,"*.fs"))
                {
                    try { Archive(file); }
                    catch(Exception e) { warn("Existing autosave backup failed. "+e.Message); }
                }
            }
            catch(Exception e) { warn("Autosave scan failed. "+e.Message); }
        }

        // Replaying a day reuses its filename even with pruning disabled.
        static bool Protect(object __0)
        {
            try
            {
                if(Get(__0,"Type").ToString()!="Autosave") return true;
                var path=(string)Get(__0,"Path");
                if(File.Exists(path)) Archive(path);
                return true;
            }
            catch(Exception e)
            {
                warn("Skipped autosave overwrite because the previous copy could not be secured. "+e.Message);
                return false;
            }
        }

        static void Completed(object __0)
        {
            try
            {
                if(__0==null || __0.GetType().Name!="AsyncSaveEvent") return;
                var task=Get(__0,"SaveTask");
                if(!(bool)Get(task,"Success")) return;
                var info=Get(task,"SaveInfo");
                if(Get(info,"Type").ToString()=="Autosave") Archive((string)Get(info,"Path"));
            }
            catch(Exception e) { warn("Autosave archive failed. Check storage space and permissions. "+e.Message); }
        }

        static void Archive(string file)
        {
            var source=new FileInfo(file);
            var folder=source.Directory;
            var town=folder.Parent;
            if(!string.Equals(folder.Name,"Autosaves",StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(town.Parent.FullName,root,StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(source.Extension,".fs",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unexpected autosave location: "+file);
            string destination=Path.Combine(Path.GetDirectoryName(root),"AutosaveHistory",town.Name);
            using(var input=source.Open(FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var hash=SHA256.Create())
            {
                if(input.Length==0) throw new InvalidDataException("Empty autosave");
                var digest=BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
                Directory.CreateDirectory(destination);
                string name=Path.GetFileNameWithoutExtension(source.Name)+" - "+digest.Substring(0,16);
                string final=Path.Combine(destination,name+".fs");
                if(File.Exists(final))
                {
                    using(var previous=File.OpenRead(final))
                        if(BitConverter.ToString(hash.ComputeHash(previous)).Replace("-","")==digest) return;
                    final=Path.Combine(destination,name+"-"+Guid.NewGuid().ToString("N")+".fs");
                }
                string temp=Path.Combine(destination,Guid.NewGuid().ToString("N")+".tmp");
                try
                {
                    input.Position=0;
                    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        input.CopyTo(output);
                        output.Flush(true);
                    }
                    File.Move(temp,final);
                }
                finally { if(File.Exists(temp)) File.Delete(temp); }
            }
        }
    }
}
