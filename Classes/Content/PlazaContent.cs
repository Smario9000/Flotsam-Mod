using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using U=UnityEngine.Object;

namespace FlotsamMod
{
    internal static class PlazaContent
    {
        const string Title="Rectangular Wood Plazas";
        static Assembly game;
        static Action<string> report;
        static object research, parent;
        static readonly Dictionary<object,string> titles=new Dictionary<object,string>();
        static FieldInfo Field(object o,string k) =>
            AccessTools.Field(o.GetType(),k) ?? throw new MissingFieldException(o.GetType().Name,k);
        static object F(object o,string k) => Field(o,k).GetValue(o);
        static void Set(object o,string k,object v) => Field(o,k).SetValue(o,v);
        static object P(object o,string k) => AccessTools.Property(o.GetType(),k).GetValue(o);
        static Type T(string name) => game.GetType(name,true);
        static IEnumerable<object> Each(object o) => ((IEnumerable)o).Cast<object>();
        static Array Append(Array old,List<object> extras)
        {
            var result=Array.CreateInstance(old.GetType().GetElementType(),old.Length+extras.Count);
            Array.Copy(old,result,old.Length);
            for(int i=0;i<extras.Count;i++) result.SetValue(extras[i],old.Length+i);
            return result;
        }

        internal static void Install(Assembly assembly,Action<string> log)
        {
            game=assembly;
            report=log;
            var h=new HarmonyLib.Harmony("Smario9000.FlotsamMod.Plazas");
            void Hook(string type,string method,string handler,bool prefix=false)
            {
                var patch=new HarmonyMethod(typeof(PlazaContent),handler);
                h.Patch(AccessTools.DeclaredMethod(T(type),method),
                    prefix:prefix?patch:null,postfix:prefix?null:patch);
            }
            try
            {
                Hook("TechTreeNode","get_Name",nameof(Name));
                Hook("TechTreeNode","GetNameUnknownified",nameof(Name));
                Hook("TechTreePanelEdge","Initialize",nameof(NorthArrow));
                Hook("PlaceableProperties","get_Name",nameof(Name));
                Hook("TechTreePanel","Awake",nameof(PositionBranch),true);
                PlazaPlacement.Install(h,game,asset=>asset!=null && titles.ContainsKey(asset),log);
                Hook("GameManager","InitializeReferences",nameof(Register));
            }
            catch { h.UnpatchSelf(); throw; }
        }

        static void Name(object __instance,ref string __result)
        {
            if(titles.TryGetValue(__instance,out var label)) __result=label;
        }

        // Native connectors run from the right edge to the left. Re-anchor
        // just this edge after the panel has created the ordinary link.
        static void NorthArrow(object __instance,object __0,object __1)
        {
            if (research==null || !ReferenceEquals(P(__1,"Node"),research) ||
                !ReferenceEquals(P(__0,"Node"),parent)) return;
            try
            {
                var from=(RectTransform)((Component)__0).transform;
                var to=(RectTransform)((Component)__1).transform;
                var edge=(RectTransform)((Component)__instance).transform;
                Vector2 start=from.anchoredPosition+new Vector2(from.rect.center.x,from.rect.yMax);
                Vector2 end=to.anchoredPosition+new Vector2(to.rect.center.x,to.rect.yMin);
                if(end.y<=start.y) return;
                edge.anchoredPosition=start;
                edge.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,(end-start).magnitude);
                edge.localRotation=Quaternion.Euler(0,0,90);
                Set(__instance,"<Vector>k__BackingField",end-start);
            }
            catch(Exception e) { report("Using default plaza arrow. "+e.GetBaseException().Message); }
        }

        // TechTreePanel computes bounds before creating nodes and arrows.
        static void PositionBranch(object __instance)
        {
            if(research==null) return;
            try
            {
                object ui=F(__instance,"_panelNodePrefab");
                Vector2 axis=(Vector2)F(ui,"_axisMultiplier")*(float)F(ui,"_positionMultiplier");
                if(Math.Abs(axis.y)<.001f) return;
                var origin=(Vector2)F(parent,"Position");
                var rect=((RectTransform)((Component)ui).transform).rect;
                float step=Math.Max(rect.height*2.4f,140f)/Math.Abs(axis.y);
                // Start one row north. Leave native nodes where they are.
                foreach(int i in Enumerable.Range(1,100))
                {
                    var target=origin+new Vector2(0,Math.Sign(axis.y)*step*i);
                    if(Each(P(F(Settings(),"TechTree"),"Nodes")).Any(n=>{
                        if(ReferenceEquals(n,research)) return false;
                        var delta=(Vector2)F(n,"Position")-target;
                        return Math.Abs(delta.x*axis.x)<rect.width+10 && Math.Abs(delta.y*axis.y)<step*Math.Abs(axis.y)*.9f;
                    })) continue;
                    Set(research,"Position",target);
                    break;
                }
            }
            catch(Exception e) { report("Plaza branch layout fallback. "+e.GetBaseException().Message); }
        }
        static object Settings() => T("GameManager").GetProperty("Settings").GetValue(null);

        static string Key(object asset)
        {
            var term=F(F(asset,"_name"),"mTerm");
            var names=((U)asset).name+" "+term;
            // Localization may still be starting during GameManager.Awake.
            try { names+=" "+P(asset,"Name"); } catch(TargetInvocationException) {}
            return new string(names.Where(char.IsLetter).ToArray()).ToLowerInvariant();
        }

        static void Register()
        {
            var owned=new List<U>();
            try
            {
                var settings=Settings();
                var registry=F(settings,"BuildableSettings");
                var buildables=(Array)F(registry,"_buildables");
                var tree=F(settings,"TechTree");
                var nodes=(IList)P(tree,"Nodes");
                if(research!=null && nodes.Contains(research)) return;
                if(Each(nodes).Any(n=>(string)F(n,"Guid")==PlazaSize.ResearchId))
                    throw new Exception("Duplicate plaza research GUID");
                var source=Each(nodes).Single(n=>Key(n).Contains("simpledecor"));
                var squares=new Dictionary<int,object>();
                foreach(var asset in buildables)
                {
                    if(!(asset is U obj) || !obj || !(bool)P(asset,"ShowToggle")) continue;
                    int size=(int)P(asset,"Depth");
                    if(size<2 || size>5 || (int)P(asset,"Width")!=size) continue;
                    var prefab=(Component)F(asset,"Prefab");
                    if(!prefab || !prefab.GetComponentInChildren(T("DecorationSlots"),true)) continue;
                    report("Plaza candidate "+obj.name+" "+size+"×"+size+" "+Key(asset));
                    var key=Key(asset);
                    if(key.Contains("plaza") || key.Contains("woodpark") || key.Contains("woodenpark"))
                        squares.Add(size,asset);
                }
                if(squares.Count!=4) throw new Exception("Expected four square donors (2–5). Found "+string.Join(",",squares.Keys));
                var manager=AccessTools.Field(T("GameManager"),"PersistenceManager").GetValue(null);
                var references=F(manager,"_persistentPropertiesReferences");
                var entries=(Array)F(references,"_persistentReferences");
                var stage=new GameObject("FlotsamMod • Plaza templates");
                stage.SetActive(false);
                U.DontDestroyOnLoad(stage);
                owned.Add(stage);
                var extra=new List<object>();
                var saves=new List<object>();
                var labels=new Dictionary<object,string>();
                foreach(var size in PlazaSize.All())
                {
                    if(Each(entries).Any(r=>r!=null && (string)F(r,"Guid")==size.Id) ||
                       Each(buildables).Any(b=>b!=null && (string)P(b,"Guid")==size.Id))
                        throw new Exception("Duplicate plaza ID "+size.Id);
                    var donor=squares[size.Depth];
                    var asset=U.Instantiate((U)donor);
                    owned.Add(asset);
                    asset.name="FlotsamMod_Plaza_"+size.Width+"x"+size.Depth;
                    Set(asset,"_originalAsset",null);
                    Set(asset,"_guid",size.Id);
                    Set(asset,"_assetGuid",size.Id);
                    Set(asset,"_width",size.Width);
                    Set(asset,"_depth",size.Depth);
                    Set(asset,"_footprintString",null);
                    Set(asset,"_fallbackName",size.Label);
                    Set(asset,"IsDefaultBuildable",false);
                    Set(asset,"_weight",(float)F(donor,"_weight")*size.Ratio);
                    Set(asset,"_beautyScore",Mathf.RoundToInt((int)F(donor,"_beautyScore")*size.Ratio));
                    foreach(var cost in Each(F(asset,"_requiredResources")))
                        Set(cost,"Amount",size.Cost((int)F(cost,"Amount")));
                    MakePrefab(asset,size,stage.transform);
                    labels.Add(asset,size.Label);
                    extra.Add(asset);
                    var row=Activator.CreateInstance(entries.GetType().GetElementType(),true);
                    Set(row,"Reference",asset);
                    Set(row,"Name",asset.name);
                    Set(row,"Type","BuildableProperties");
                    Set(row,"Guid",size.Id);
                    saves.Add(row);
                }
                var node=U.Instantiate((U)source);
                owned.Add(node);
                node.name="FlotsamMod_RectangularWoodPlazas";
                Set(node,"Guid",PlazaSize.ResearchId);
                Set(node,"_firstSelected",false);
                var icon=F(extra[0],"ResearchSprite") as Sprite;
                if(icon) Set(node,"_icon",icon);
                Set(node,"Position",(Vector2)F(source,"Position")+Vector2.up);
                if (ReferenceEquals(F(source,"_dependencies"),F(node,"_dependencies")) ||
                    ReferenceEquals(F(source,"_unlockables"),F(node,"_unlockables")) ||
                    ReferenceEquals(P(source,"Requirements"),P(node,"Requirements")))
                    throw new Exception("Shared research lists");
                var deps=(IList)F(node,"_dependencies");
                deps.Clear(); deps.Add(source);
                var unlocks=(IList)F(node,"_unlockables");
                unlocks.Clear();
                foreach(var b in extra) unlocks.Add(b);
                var requirements=(IList)P(node,"Requirements");
                var knowledge=U.Instantiate((U)Each(requirements).Single(r=>r.GetType().Name=="KnowledgeRequirement"));
                owned.Add(knowledge);
                Set(knowledge,"_amount",5);
                requirements.Clear(); requirements.Add(knowledge);
                labels.Add(node,Title);
                var expanded=Append(buildables,extra);
                var refs=Append(entries,saves);
                var index=F(references,"_persistentReferencesByType");
                try
                {
                    Set(references,"_persistentReferences",refs);
                    Set(references,"_persistentReferencesByType",null);
                    AccessTools.Method(references.GetType(),"Initialize").Invoke(references,null);
                    Set(registry,"_buildables",expanded);
                    nodes.Add(node);
                }
                catch
                {
                    nodes.Remove(node);
                    Set(registry,"_buildables",buildables);
                    Set(references,"_persistentReferences",entries);
                    Set(references,"_persistentReferencesByType",index);
                    throw;
                }
                parent=source;
                research=node;
                titles.Clear();
                foreach(var kv in labels) titles.Add(kv.Key,kv.Value);
                owned.Clear();
                report("Registered Rectangular Wood Plazas • 10 designs, 5 Knowledge.");
            }
            catch(Exception e)
            {
                foreach(var obj in owned) if(obj) U.Destroy(obj);
                report("Plazas unavailable. Do not overwrite a plaza save. "+e.GetBaseException());
            }
        }

        static Vector2[] Narrow(Vector2[] points,float ratio)
        {
            if(points==null) return null;
            return points.Select(v=>new Vector2(v.x*ratio,v.y)).ToArray();
        }

        static void MakePrefab(object asset,PlazaSize size,Transform stage)
        {
            var building=U.Instantiate((Component)F(asset,"Prefab"),stage,false);
            Set(building,"_properties",asset);
            Set(asset,"Prefab",building);
            Set(asset,"Outline",Narrow((Vector2[])F(asset,"Outline"),size.Ratio));
            var polygons=F(asset,"PathfindingOutlines") as Array;
            if(polygons!=null) for(int i=0;i<polygons.Length;i++)
            {
                var polygon=polygons.GetValue(i);
                Set(polygon,"Vertices",Narrow((Vector2[])F(polygon,"Vertices"),size.Ratio));
                polygons.SetValue(polygon,i);
            }
            var grid=building.GetComponentInChildren(T("DecorationSlots"),true);
            if((int)P(grid,"Width")!=size.Depth || (int)P(grid,"Height")!=size.Depth)
                throw new Exception("Unexpected decoration grid on "+building.name);
            Set(grid,"_width",size.Width);
            Set(grid,"_height",size.Depth);
            var explicitSlots=F(grid,"_decorationSlots") as Array;
            bool assigned=explicitSlots!=null && explicitSlots.Length>0;
            if(assigned) Set(grid,"_decorationSlots",Trim(explicitSlots,building.transform,size,stage));

            var inline=F(building,"_visualPrefab") as Component;
            if(inline) ResizeVisual(inline,size,stage,assigned);
            var visuals=(Array)F(asset,"Visuals");
            if(!inline && (visuals==null || visuals.Length==0))
                throw new Exception("No plaza visual on "+building.name);
            if(visuals!=null) for(int i=0;i<visuals.Length;i++)
            {
                var visual=U.Instantiate((Component)visuals.GetValue(i),stage,false);
                ResizeVisual(visual,size,stage,assigned);
                visuals.SetValue(visual,i);
            }
            // Only change colliders on the clone outside the resized visual.
            foreach(var box in building.GetComponentsInChildren<BoxCollider>(true))
            {
                if(inline && box.transform.IsChildOf(inline.transform)) continue;
                if(box.GetComponentInParent(T("DecorationSlot"))) continue;
                box.size=Vector3.Scale(box.size,new Vector3(size.Ratio,1,1));
                box.center=Vector3.Scale(box.center,new Vector3(size.Ratio,1,1));
            }
        }

        static Array Trim(Array original,Transform root,PlazaSize size,Transform stage)
        {
            if(original.Length!=size.Depth*size.Depth)
                throw new Exception("Unexpected slot count on "+root.name+" • "+original.Length);
            var result=Array.CreateInstance(T("DecorationSlot"),size.Width*size.Depth);
            var slots=Each(original).Cast<Component>().ToArray();
            if(slots.Any(c=>!c || c.transform==root || !c.transform.IsChildOf(root)))
                throw new Exception("External decoration slot on "+root.name);
            var stride=slots[1].transform.position-slots[0].transform.position;
            if(stride.sqrMagnitude<.000001f) throw new Exception("No spacing between plaza slots");
            var shift=stride*((size.Depth-size.Width)*.5f);
            for(int i=0;i<result.Length;i++)
            {
                var cell=slots[size.SourceIndex(i)];
                cell.transform.position+=shift;
                result.SetValue(cell,i);
            }
            // Detach unused columns so GetComponentsInChildren(true) cannot resurrect them.
            for(int i=0;i<slots.Length;i++)
                if(i%size.Depth>=size.Width) slots[i].transform.SetParent(stage,true);
            return result;
        }

        static void ResizeVisual(Component visual,PlazaSize size,Transform stage,bool assigned)
        {
            var root=visual.transform;
            if(!assigned)
                Trim(visual.GetComponentsInChildren(T("DecorationSlot"),true),root,size,stage);
            // VisualPrefab.Randomize resets root scale. Narrow the art beneath
            // it, keeping the slot transforms and their occupants unscaled.
            var slots=visual.GetComponentsInChildren(T("DecorationSlot"),true);
            foreach(var slot in slots)
            {
                slot.transform.SetParent(root,true);
                slot.transform.SetAsLastSibling();
            }
            var art=new GameObject("Rectangular deck").transform;
            art.SetParent(root,false);
            for(int i=root.childCount-1;i>=0;i--)
            {
                var child=root.GetChild(i);
                if(child!=art && !child.GetComponent(T("DecorationSlot")))
                    child.SetParent(art,false);
            }
            art.localScale=new Vector3(size.Ratio,1,1);
        }
    }
}
