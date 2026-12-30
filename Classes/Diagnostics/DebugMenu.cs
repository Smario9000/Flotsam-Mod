using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace FlotsamMod
{
    internal static class DebugMenu
    {
        static string data, message="", bonus, coast, crew, food, water;
        static bool map, steering, fps, advanced, female;
        static Dictionary<string,bool> flags;
        static readonly string[] pages={"Play","Crew","Console","Config logs","Story"};
        static int page;
        static readonly CultureInfo culture=CultureInfo.InvariantCulture;
        internal static bool Open { get; private set; }
        static bool Ctrl => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        internal static bool BlockPlain => LiveOptions.BlockPlain(Ctrl,Shift,Open);
        internal static void Initialize(string directory) => data=directory;

        internal static void Tick()
        {
            if(data==null || !Application.isFocused) return;
            StoryPanel.Tick(Open && page==4);
            if(Ctrl && Shift && Input.GetKeyDown(KeyCode.F8))
            {
                Open=!Open;
                CoastPanel.Open=false;
                if(Open) { Snapshot(); message="Apply saves this tab. Close discards unsaved edits."; }
            }
        }

        static void Snapshot()
        {
            bonus=Settings.TowerBonus.ToString();
            coast=CoastPanel.Seconds.ToString(culture);
            map=Settings.TownMiniMap;
            steering=Settings.TownViewArrowKeys;
            fps=Meter.Show;
            advanced=Meter.Advanced;
            female=Settings.FemaleOnly;
            crew=Settings.StartingCharacters.ToString();
            food=Settings.FoodPerExtraDrifter.ToString();
            water=Settings.FreshWaterPerExtraDrifter.ToString();
            flags=ConsoleInfo.Snapshot();
        }

        static void Save()
        {
            var changes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if(page==0)
            {
                if(!int.TryParse(bonus,out int radius) || !LiveOptions.ValidBonus(radius) ||
                   !CoastPanel.Parse(coast,out float seconds))
                { message="Radius must be 0–1000 and coast time 0.1–10."; return; }
                changes["ExtraTowerRadius"]=radius.ToString();
                changes["CoastSeconds"]=seconds.ToString(culture);
                changes["TownMiniMap"]=map.ToString();
                changes["TownViewArrowKeys"]=steering.ToString();
                changes["ShowFPS"]=fps.ToString();
                changes["AdvancedFPS"]=advanced.ToString();
            }
            else if(page==1)
            {
                if(!int.TryParse(crew,out int n) || n<3 || n>100 ||
                   !int.TryParse(food,out int f) || f<0 || f>100 ||
                   !int.TryParse(water,out int w) || w<0 || w>100)
                { message="Crew must be 3–100 and both supplies 0–100."; return; }
                changes["StartingCharacters"]=n.ToString();
                changes["FoodPerExtraDrifter"]=f.ToString();
                changes["FreshWaterPerExtraDrifter"]=w.ToString();
                changes["FemaleOnly"]=female.ToString();
            }
            else
            {
                foreach(var item in flags)
                    if(OnPage(item.Key)) changes[item.Key]=item.Value.ToString();
            }
            if(page<2)
            {
                LiveOptions.Save(CoastPanel.FilePath,changes);
                bool sessionFps=Meter.Show;
                Settings.Read(data);
                if(page==1) Meter.Show=sessionFps;
            }
            else
            {
                LiveOptions.Save(Path.Combine(data,"FlotsamMod.Console.cfg"),changes,true);
                ConsoleInfo.Reload(data);
            }
            message=page==1?"Saved. Reopen New Game to refresh the crew preview.":"Saved and applied.";
        }

        static bool OnPage(string key) => key.StartsWith("Config.",StringComparison.OrdinalIgnoreCase)==(page==3);
        static string Edit(int y,string title,string value)
        {
            GUI.Label(new Rect(24,y,357,26),title);
            return GUI.TextField(new Rect(390,y,102,25),value,10);
        }
        static bool Toggle(int y,string title,bool value) =>
            GUI.Toggle(new Rect(24,y,472,25),value,title);

        static void Panel(int window)
        {
            if(GUI.Button(new Rect(448,6,60,23),"Close")) { Open=false; GUI.FocusControl(null); }
            int tab=GUI.Toolbar(new Rect(20,42,480,29),page,pages);
            if(tab!=page) StoryPanel.Clear();
            if(tab!=page) { page=tab; GUI.FocusControl(null); message="Apply saves this tab. Close discards unsaved edits."; }
            if(page==4) { StoryPanel.Draw(data); return; }
            if(page==0)
            {
                bonus=Edit(88,"Radius per tower after the first  (0–1000)",bonus);
                GUI.Label(new Rect(24,120,475,26),int.TryParse(bonus,out int r) && LiveOptions.ValidBonus(r)
                    ? TowerDetection.Preview(r) : "Enter a valid radius.");
                GUI.Label(new Rect(24,149,475,46),"0 keeps the original range. Zoom and landmark inspection stay unchanged. Explored water remains visible.");
                coast=Edit(204,"Coasting time in seconds  (0.1–10)",coast);
                steering=Toggle(245,"Town steering with arrow keys",steering);
                map=Toggle(278,"Town minimap",map);
                fps=Toggle(311,"Show FPS",fps);
                advanced=Toggle(344,"Detailed performance statistics",advanced);
            }
            else if(page==1)
            {
                crew=Edit(94,"Starting drifters  (3–100)",crew);
                food=Edit(138,"Food per extra drifter  (0–100)",food);
                water=Edit(182,"Fresh water per extra drifter  (0–100)",water);
                female=Toggle(231,"Female-only drifters",female);
                GUI.Label(new Rect(24,275,470,105),"Crew and supplies apply to new games. Reopen the crew selector after editing. Female-only applies when generating or loading drifters. Existing characters stay as they are until then.");
            }
            else
            {
                int i=0;
                foreach(string key in new List<string>(flags.Keys))
                {
                    if(!OnPage(key)) continue;
                    int x=24+240*(i%2), y=95+36*(i/2);
                    flags[key]=GUI.Toggle(new Rect(x,y,235,28),flags[key],page==3?key.Substring(7):key);
                    i++;
                }
                GUI.Label(new Rect(24,327,470,55),"These switches control console messages. Warnings and errors remain visible.");
            }

            GUI.Label(new Rect(20,390,480,42),message);
            try
            {
                if(GUI.Button(new Rect(20,438,150,32),"Apply and save")) { GUI.FocusControl(null); Save(); }
                if(GUI.Button(new Rect(184,438,150,32),"Reload files"))
                {
                    GUI.FocusControl(null);
                    Settings.Read(data);
                    ConsoleInfo.Reload(data);
                    Snapshot();
                    message="Reloaded both configuration files.";
                }
                if(GUI.Button(new Rect(348,438,150,32),"Tab defaults"))
                {
                    GUI.FocusControl(null);
                    if(page==0) { bonus="125"; coast="2.3"; map=steering=fps=advanced=true; }
                    else if(page==1) { crew="3"; food=water="2"; female=true; }
                    else foreach(var k in new List<string>(flags.Keys))
                        if(OnPage(k)) flags[k]=page==3 || k=="MainMod" || k=="Update";
                    message="Defaults staged. Apply to save.";
                }
            }
            catch(Exception e) { message="Configuration error. Check Latest.log."; MelonLoader.MelonLogger.Warning(e.Message); }
        }

        internal static void Draw()
        {
            if(!Open) return;
            var old=GUI.matrix;
            int depth=GUI.depth;
            try
            {
                GUI.depth=-1000;
                float scale=Mathf.Min(1.5f,Mathf.Min(Screen.width/540f,Screen.height/510f));
                if(scale<=0) return;
                GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
                var rect=new Rect((Screen.width/scale-520)/2,(Screen.height/scale-490)/2,520,490);
                GUI.Window(628134,rect,Panel,"FlotsamMod   /   Debug settings    Ctrl + Shift + F8");
            }
            finally { GUI.matrix=old; GUI.depth=depth; }
        }
    }
}
