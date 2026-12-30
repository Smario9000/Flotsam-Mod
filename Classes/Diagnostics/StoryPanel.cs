using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace FlotsamMod
{
    internal static class StoryPanel
    {
        static StoryProbe current, confirming;
        static readonly List<string> trace=new List<string>();
        static float next, until, monitor;
        static Vector2 scroll;
        static string message="";
        static object owner;

        static bool observing;
        static void Observe()
        {
            if(observing || StoryProbe.Game==null) return;
            observing=true;
            try
            {
                var h=new HarmonyLib.Harmony("Smario9000.FlotsamMod.StoryTrace");
                void Watch(string type,string method,string handler)
                {
                    var original=HarmonyLib.AccessTools.DeclaredMethod(StoryProbe.Game.GetType(type,true),method);
                    h.Patch(original,prefix:new HarmonyLib.HarmonyMethod(typeof(StoryPanel),handler));
                }
                const string start="PajamaLlama.Flotsam.Narrative.StartingScenario";
                Watch(start,"OnRegionEntered",nameof(Entered));
                Watch(start,"OnTriggerableScoutTowerRevealDialogueEnded",nameof(Ended));
                Watch("WorldMap","OnRevealLandmark",nameof(Reveal));
                Watch("WorldMap","OnRevealSpawnerRoutineCompleted",nameof(Completed));
                Record("Event tracing enabled");
            }
            catch(Exception e) { Record("Partial trace • "+e.GetBaseException().Message); }
        }

        // Passive observers only. Do not dispatch, cancel or replace game events.
        static void Entered(object __0) => Record(__0==null?"Scenario initialization":"Region entry received");
        static void Ended() => Record("Tower dialogue end received");
        static void Completed(bool __1) => Record("Reveal routine finished • interrupted="+__1);
        static void Reveal(object __instance,object __0)
        {
            try
            {
                Record("Reveal received • map active="+StoryProbe.Read(__instance,"isActiveAndEnabled")+
                    " transitioning="+StoryProbe.Read(__instance,"_isChangingState")+
                    " auto-open="+StoryProbe.Read(__0,"OpenMapIfInactive"));
            }
            catch(Exception) { Record("Reveal received • map state unavailable"); }
        }

        internal static void Clear()
        {
            confirming=null; current=null; next=0; message=""; scroll=Vector2.zero;
        }

        static void Record(string line)
        {
            if(trace.Count>=60) trace.RemoveAt(0);
            trace.Add(DateTime.UtcNow.ToString("HH:mm:ss")+" UTC  "+line);
        }

        internal static void Tick(bool visible)
        {
            float now=Time.realtimeSinceStartup;
            if(visible) Observe();
            if(!visible) confirming=null;
            if(!visible && now>=monitor) { current=null; owner=null; next=0; message=""; return; }
            if(now<next) return;
            next=now+1;
            var fresh=StoryProbe.Capture(visible);
            if(!ReferenceEquals(owner,fresh.Scenario))
            {
                confirming=null;
                owner=fresh.Scenario;
                Record(owner==null?"No scenario":owner.GetType().Name);
            }
            if(current==null || current.State!=fresh.State) Record(fresh.State+" "+fresh.Status);
            if(!fresh.CanRetry || now>until || !ReferenceEquals(confirming?.Trigger,fresh.Trigger)) confirming=null;
            current=fresh;
        }

        static string Export(string data,StoryProbe probe)
        {
            var file="Story-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".txt";
            using(var output=new StreamWriter(new FileStream(Path.Combine(data,file),FileMode.CreateNew,FileAccess.Write)))
            {
                output.WriteLine("FlotsamMod "+Main.ReleaseName+" • "+Application.version+" • "+DateTime.UtcNow.ToString("u"));
                output.WriteLine(probe.Status);
                foreach(var line in probe.Lines) output.WriteLine(line);
                output.WriteLine("\nRecent observations across this session (sampled)");
                foreach(var line in trace) output.WriteLine(line);
            }
            return file;
        }

        internal static void Draw(string data)
        {
            if(current==null) { GUI.Label(new Rect(22,85,470,30),"Reading story…"); return; }
            GUI.Label(new Rect(22,77,478,40),current.Status);
            var style=new GUIStyle(GUI.skin.label){wordWrap=true,richText=false};
            string body=string.Join("\n",current.Lines);
            var area=new Rect(0,0,450,style.CalcHeight(new GUIContent(body),450)+10);
            scroll=GUI.BeginScrollView(new Rect(22,112,477,238),scroll,area);
            GUI.Label(area,body,style);
            GUI.EndScrollView();
            bool enabled=GUI.enabled;
            try
            {
                if(GUI.Button(new Rect(22,359,165,31),"Export report"))
                {
                    confirming=null;
                    message="Saved in UserData / "+Export(data,StoryProbe.Capture());
                }
                GUI.enabled=enabled && current.CanRetry;
                if(GUI.Button(new Rect(198,359,300,31),confirming==null?"Re-arm tower reveal…":"I have a backup • Re-arm now"))
                {
                    if(confirming==null) { confirming=current; until=Time.realtimeSinceStartup+15; }
                    else
                    {
                        var request=confirming;
                        confirming=null;
                        Export(data,request);
                        if(request.Retry())
                        {
                            Record("Manual re-arm verified. Waiting for a real region crossing.");
                            message="Re-armed. Close this menu and cross into a region with a scouting landmark in Map View. Finish the dialogue.";
                            monitor=Time.realtimeSinceStartup+300;
                            current=StoryProbe.Capture();
                        }
                        else message="Retry could not be verified. Review the live state.";
                        next=0;
                    }
                }
            }
            catch(Exception e) { confirming=null; message="Check status • "+e.GetBaseException().Message; }
            finally { GUI.enabled=enabled; }
            GUI.Label(new Rect(22,397,475,80),confirming!=null?
                "Use a separate save copy. This clears the current reveal flag in memory. Autosaves can keep the change. Close to cancel.":
                message==""?"Read-only until you confirm a retry. Reports go to UserData.":message,style);
        }
    }
}
