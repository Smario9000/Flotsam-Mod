using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace FlotsamMod
{
    // No dependency on the game's DLL at build time. Unknown runtime state vetoes a retry.
    internal sealed class StoryProbe
    {
        internal static Assembly Game;
        const string Narrative="PajamaLlama.Flotsam.Narrative.";
        const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly|
                                 BindingFlags.Instance|BindingFlags.Static;
        static Type T(string name)=>Game.GetType(name,true);
        internal static object Read(object owner,string name)
        {
            var target=owner is Type ? null : owner;
            var type=owner as Type ?? owner.GetType();
            for(var t=type;t!=null;t=t.BaseType)
            {
                var f=t.GetField(name,Flags);
                if(f!=null) return f.GetValue(target);
                var p=t.GetProperty(name,Flags);
                if(p!=null) return p.GetValue(target);
            }
            throw new MissingMemberException(type.Name,name);
        }
        static object Manager(string key)=>Read(T("GameManager"),key);
        static object Check(object o,string name)=>o.GetType().GetMethod(name,Type.EmptyTypes).Invoke(o,null);
        static IEnumerable<object> Items(object list)=>((IEnumerable)list).Cast<object>();
        static string Label(object o)
        {
            if(o==null) return "none";
            try { return Read(o,"name").ToString(); } catch { return o.GetType().Name; }
        }

        // Inspect runtime listeners without dispatching an event or rebuilding Unity's call list.
        static bool Listening(string key, object target,string method)
        {
            var events=(IDictionary)Read(Read(T("GameEventDispatcher"),"_instance"),"GameEvents");
            var id=Enum.Parse(T("GameEventType"),key);
            if(!events.Contains(id)) return false;
            foreach(var call in Items(Read(Read(events[id],"m_Calls"),"m_RuntimeCalls")))
            {
                var handler=(Delegate)Read(call,"Delegate");
                foreach(var d in handler.GetInvocationList())
                    if(ReferenceEquals(d.Target,target) && d.Method.Name==method) return true;
            }
            return false;
        }

        internal readonly List<string> Lines=new List<string>();
        internal object Scenario, Trigger;
        internal bool CanRetry;
        internal string Status="Retry unavailable. Check the report.";
        internal string State="";
        void Section(string title,Action inspect)
        {
            try { inspect(); }
            catch(Exception e) { Lines.Add(title+" unavailable • "+e.GetBaseException().Message); }
        }

        internal static StoryProbe Capture(bool details=true)
        {
            var p=new StoryProbe();
            p.Section("Story",()=>p.Story(details));
            return p;
        }

        void Story(bool details)
        {
            if(Game==null || (bool)Read(T("LoadingScreen"),"IsLoading") || Manager("StoryManager")==null)
            { Lines.Add("Load a town and wait for loading to finish."); return; }
            var story=Manager("StoryManager");
            Scenario=Read(story,"_scenarioInstance");
            if(Scenario==null) { Lines.Add("No active scenario."); return; }
            Lines.Add(Scenario.GetType().Name+" • "+Label(Scenario));
            bool starting=Scenario.GetType()==T(Narrative+"StartingScenario");
            bool restored=(bool)Read(Scenario,"Restored");
            bool tower=false, fired=false, repeat=false, indexMatches=false;
            if(starting)
            {
                int index=(int)Read(Scenario,"_triggerIndex");
                var list=(IList)Read(Scenario,"_triggerables");
                Trigger=Read(Scenario,"_currentTriggerable");
                indexMatches=index>=0 && index<list.Count && Trigger!=null && ReferenceEquals(Trigger,list[index])
                    && Equals(Read(Scenario,"_triggerIndexToRestore"),index);
                Lines.Add("Index "+index+" (zero-based) • "+list.Count+" entries • restored "+restored);
                if(Trigger!=null)
                {
                    tower=Trigger.GetType()==T(Narrative+"TriggerableScoutTowerReveal");
                    fired=(bool)Read(Trigger,"WasTriggered");
                    repeat=(bool)Read(Trigger,"IsRetriggerable");
                    Lines.Add(Trigger.GetType().Name+" • fired "+fired+" • repeatable "+repeat);
                    State=Scenario.GetType().Name+" "+index+" "+Trigger.GetType().Name+" fired="+fired;
                }
            }
            bool? regionListener=null, dialogueListener=null;
            if(tower) Section("Listeners",()=>{
                regionListener=Listening("RegionEntered",Scenario,"OnRegionEntered");
                dialogueListener=Listening("DialogueEnded",Scenario,"OnTriggerableScoutTowerRevealDialogueEnded");
                Lines.Add("Listening for region entry "+regionListener+" • dialogue end "+dialogueListener);
                State+=" regionHook="+regionListener+" endHook="+dialogueListener;
            });
            bool idle=false;
            Section("Dialogue",()=>{
                var ui=Manager("UIManager");
                object[] args={Enum.Parse(T("PanelID"),"DialoguePanel"),null};
                if(!(bool)ui.GetType().GetMethod("TryGetPanel",Flags).Invoke(ui,args))
                    throw new Exception("No dialogue panel");
                var active=Read(args[1],"_currentDialogue");
                var queued=(int)Read(Read(args[1],"_queuedDialogueRequests"),"Count");
                Lines.Add("Dialogue "+(active==null?"none":Label(Read(active,"DialogueProperties")))+" • queued "+queued);
                State+=" active="+(active!=null)+" queued="+queued;
                idle=active==null && queued==0;
            });
            bool mapReady=false;
            Section("Map",()=>{
                var wm=Manager("WorldManager");
                var map=Read(Manager("WorldMapManager"),"WorldMap");
                bool enabled=(bool)Read(map,"isActiveAndEnabled");
                bool busy=(bool)Read(Read(map,"Townheart"),"IsMoving") || (bool)Read(map,"_isChangingState") || Read(map,"_revealLandmarkEvent")!=null ||
                    (int)Read(Read(map,"_movementBlockers"),"Count")!=0;
                Lines.Add("Map open "+enabled+" • busy "+busy);
                Section("Position",()=>{
                    var world=Read(wm,"World");
                    var town=Read(world,"TownheartWorldPosition");
                    double x=Convert.ToDouble(Read(town,"x")), z=Convert.ToDouble(Read(town,"z"));
                    double origin=Convert.ToDouble(Read(world,"FirstTileOffsetX"));
                    Lines.Add($"Town local X {x:F2} • Z {z:F2}");
                    Lines.Add($"Origin X {origin:F2} • global X {origin+x:F2}");
                    Lines.Add("Retained tiles "+string.Join(", ",Items(Read(world,"Tiles")).Select(t=>Read(t,"Index").ToString())));
                });
                var region=Read(wm,"_region");
                if(region!=null) Section("Current tile",()=>Lines.Add("Current tile "+Read(Read(region,"WorldTile"),"Index")));
                var args=new object[1];
                bool found=(bool)T("PajamaLlama.Flotsam.World.IWorldRegion").GetMethod("TryReturnScoutingLandmark").Invoke(region,args);
                Lines.Add("Region "+Read(region,"Flags")+" • scouting landmark "+(found?Read(args[0],"ScoutingState").ToString():"none"));
                State+=" landmark="+found;
                mapReady=enabled && !busy;
            });
            if(!details) { Status="Monitoring"; return; }
            Section("Research",Research);
            Section("Quests",()=>{
                foreach(string name in new[]{"_activeQuests","_pendingQuests","_pendingDistressSignals","_activeDistressSignalQuests","_completedQuests","_failedQuests","_restartedQuests"})
                {
                    var entries=(ICollection)Read(story,name);
                    Lines.Add(name.Substring(1)+" • "+entries.Count);
                    foreach(var q in entries is IDictionary dict?dict.Values:entries)
                        Lines.Add("  "+Label(Read(q,"Properties")));
                }
            });
            if(!starting) { Status="Outside StartingScenario. No retry needed here."; return; }
            Section("Sequence",()=>{
                foreach(var item in Items(Read(Scenario,"_triggerables")))
                    Lines.Add((ReferenceEquals(item,Trigger)?"Current • ":"")+item.GetType().Name+" • fired "+Read(item,"WasTriggered"));
                Lines.Add("Next scenario • "+Label(Read(Scenario,"_nextScenario")));
                if(Trigger==null) return;
                var tests=Items(Read(Trigger,"_conditions")).ToList();
                Lines.Add("Current conditions • "+tests.Count);
                foreach(var test in tests)
                    Lines.Add(test.GetType().Name+" • met "+Check(test,"IsMet"));
                if(tower) foreach(string key in new[]{"_prePanDialogue","_postPanDialogue"})
                {
                    var dialog=Read(Trigger,key);
                    Lines.Add(key.Substring(1)+" • "+(dialog==null?"none":"ended "+Read(dialog,"EndOfDialogueReceived")+" • once "+Read(dialog,"TriggerOnlyOnce")));
                }
            });
            if(!tower) Status="Current step is not a tower reveal.";
            else if(dialogueListener==true) Status="Waiting for dialogue to finish. Retry blocked.";
            else if(!fired) Status="Reveal has not fired. Enter a region with a scouting landmark.";
            else if(!restored || !indexMatches || repeat || regionListener!=true || dialogueListener!=false)
                Status="Cannot verify a stalled restored reveal. Retry blocked.";
            else if(!idle || !mapReady) Status="Open Map View and wait for movement and dialogue to finish.";
            else if((bool)Read(Manager("PersistenceManager"),"IsSaving") ||
                    (bool)Read(Manager("PersistenceManager"),"IsLoadingSave")) Status="Wait for saving or loading to finish.";
            else
            {
                Status="Possible missed dialogue. Back up this save before retrying.";
                CanRetry=true;
            }
        }

        void Research()
        {
            var settings=Manager("Settings");
            var radio=Manager("RadioMessagesManager");
            Lines.Add("Radio built day "+Read(radio,"RadioBuiltDay")+" • state "+Read(radio,"State"));
            Lines.Add("Knowledge available • "+Read(T("ExpertiseManager"),"ResearchPoints"));
            var profile=Read(Read(settings,"GameplaySettings"),"RadioTechnician");
            var background=Read(profile,"PastBackground");
            var agents=Items(Read(Read(T("Community"),"PlayerCommunity"),"Agents"));
            Lines.Add("Radio Technician profile in crew • "+agents.Any(a=>ReferenceEquals(Read(Read(a,"Descriptor"),"AgentProfile"),profile)));
            int matches=0;
            foreach(var node in Items(Read(Read(settings,"TechTree"),"Nodes")))
            {
                if(node==null || Read(node,"_requirements")==null) continue;
                var reqs=Items(Read(node,"Requirements") ?? new object[0]).ToList();
                if(!Label(node).ToLowerInvariant().Contains("radio") &&
                   !Read(node,"Name").ToString().ToLowerInvariant().Contains("radio") &&
                   !reqs.Any(r=>r is object && r.GetType().Name=="BackgroundRequirement" && background!=null &&
                       ReferenceEquals(Read(r,"Background"),background))) continue;
                matches++;
                Lines.Add(Read(node,"Name")+" • unlocked "+Check(node,"IsUnlocked")+" • researchable "+Check(node,"IsResearchable"));
                foreach(var dep in Items(Read(node,"Dependencies")))
                    Lines.Add("Requires "+Read(dep,"Name")+" • unlocked "+Check(dep,"IsUnlocked"));
                foreach(var req in reqs)
                {
                    string label=req.GetType().Name;
                    if(label=="BackgroundRequirement") label=Label(Read(req,"Background"));
                    if(label=="KnowledgeRequirement") label=Read(node,"Cost")+" Knowledge";
                    Lines.Add(label+" • met "+Check(req,"IsMet"));
                }
            }
            if(matches==0) Lines.Add("Radio research node could not be identified.");
        }

        internal bool Retry()
        {
            if(!CanRetry) return false;
            CanRetry=false;
            var fresh=Capture();
            if(!fresh.CanRetry || !ReferenceEquals(Scenario,fresh.Scenario) || !ReferenceEquals(Trigger,fresh.Trigger)) return false;
            // Only clear the current one-shot marker. Let real gameplay run all conditions.
            T(Narrative+"ScenarioTriggerableBase").GetMethod("Reset",Flags).Invoke(Trigger,null);
            return Equals(Read(Trigger,"WasTriggered"),false);
        }
    }
}
