using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    internal static class MiniMap
    {
        private static Type manager, ui, loading, tooltip;
        private static Behaviour overview;
        private static Behaviour[] buttons;
        private static PropertyInfo selected, scout, position, enabled, located;
        private static object scouted;
        private static Action<string> warn;
        private static Texture2D image;
        private static readonly Chart chart = new Chart();
        private static float next, nextWarning, retry, nextScan;
        private static float lastScanX,lastScanZ;
        private static Vector3 lastCenter, lastForward;
        private static readonly System.Collections.Generic.List<Chart.Marker> markers =
            new System.Collections.Generic.List<Chart.Marker>();
        private static bool ready, visible;
        private static object lastWorld;
        private static readonly Vector3[] corners = new Vector3[4];

        internal static void Install(Assembly game, Action<string> logger)
        {
            warn = logger;
            try { crew = new AwayCrew(game); }
            catch (Exception e) { warn("Crew markers unavailable. "+e.Message); }
            manager = game.GetType("GameManager", true);
            ui = game.GetType("UIManager", true);
            loading = game.GetType("LoadingScreen", true);
            tooltip = game.GetType("TooltipPanel", true);
            var spawner = game.GetType("ISpawner", true);
            scout = spawner.GetProperty("ScoutingState");
            scouted = Enum.Parse(scout.PropertyType, "Scouted");
            position = spawner.GetProperty("WorldPosition");
            enabled = game.GetType("LandmarkSpawner", true).GetProperty("Enabled");
            located = game.GetType("PointOfInterestSpawner", true).GetProperty("HasPosition");
            new HarmonyLib.Harmony("Smario9000.FlotsamMod.Map").Patch(
                AccessTools.DeclaredMethod(game.GetType("DrifterOverview", true), "Awake"),
                postfix: new HarmonyMethod(typeof(MiniMap), nameof(OverviewReady)));
            var hooks=new HarmonyLib.Harmony("Smario9000.FlotsamMod.ChartInput");
            try
            {
                var ray=game.GetType("WorldMap")?.GetMethod("TryReturnRaycastLandmark");
                if (ray!=null) hooks.Patch(ray,postfix:new HarmonyMethod(typeof(IslandJournal),nameof(IslandJournal.Hit)));
            }
            catch (Exception e) { warn("Map cursor fallback unavailable. "+e.Message); }
            try
            {
                var tower=game.GetType("WatchTower",true);
                var worldMap=game.GetType("WorldMap",true);
                baseRange=worldMap.GetField("_defaultFOWRange",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
                towerRange=worldMap.GetField("_watchFOWRange",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
                towers=AccessTools.Field(tower,"_instances");
                enabledTower=tower.GetMethod("IsEnabled");
                hooks.Patch(AccessTools.DeclaredMethod(game.GetType("CameraZoomController",true),"ZoomControls"),
                    prefix:new HarmonyMethod(typeof(MiniMap),nameof(Wheel)));
            }
            catch (Exception e) { warn("Minimap zoom unavailable. "+e.Message); }
            ready = true;
        }

        private static FieldInfo towers;
        private static MethodInfo enabledTower;
        private static int zoom,limit,wheelFrame=-1;
        private static Rect paintedArea;
        private static object zoomWorld;
        private static string zoomLabel="0/+3";
        private static float sight=500;
        private static FieldInfo baseRange,towerRange;
        private static void SetZoom(int requested,int count)
        {
            int step=Math.Max(-3,Math.Min(3+count,requested));
            // 100 pixels of sight plus the last ten pixels for the fog margin.
            float units=sight/100f*(step<0 ? 1f/(1-step*.25f) : 1+step*.25f);
            if (step==zoom && limit==count && units==chart.Units) return;
            zoom=step;
            limit=count;
            chart.Units=units;
            zoomLabel=(step>0?"+":"")+step+"/+"+(count+3);
            nextScan=next=0;
        }

        private static void CountTowers(object world,object map)
        {
            if (towers==null || enabledTower==null) return;
            int count=0;
            if (towers.GetValue(null) is IEnumerable list)
                foreach (var tower in list)
                    if (tower is Component live && live && (bool)enabledTower.Invoke(tower,null)) count++;
            var source=count>0 ? towerRange : baseRange;
            sight=source?.GetValue(map) is float range && range>0 ? range : 500;
            SetZoom(ReferenceEquals(world,zoomWorld)?zoom:0,count);
            zoomWorld=world;
        }

        // CameraZoomController.Update passes Rewired input to ZoomControls
        // before interpolating. Consume only a wheel event on the visible HUD.
        // Swallow it even at a limit so the town camera never takes over there.
        private static void Wheel(ref float __0)
        {
            if (!Settings.TownMiniMap || DebugMenu.Open || !visible || !Application.isFocused) return;
            float delta=Input.mouseScrollDelta.y;
            if (delta==0) return;
            var mouse=Input.mousePosition;
            if (!paintedArea.Contains(new Vector2(mouse.x,Screen.height-mouse.y))) return;
            __0=0;
            if (wheelFrame==Time.frameCount) return;
            wheelFrame=Time.frameCount;
            float magnitude=Math.Abs(delta);
            int ticks=Math.Max(1,(int)Math.Round(magnitude>=120 ? magnitude/120 : magnitude));
            int previous=zoom;
            SetZoom(zoom+(delta>0?-ticks:ticks),limit);
            if (zoom!=previous) work=null;
        }

        private static object Field(object o,string name) =>
            AccessTools.Field(o as Type ?? o.GetType(),name).GetValue(o is Type ? null : o);
        private static object Get(object o,string name) =>
            AccessTools.Property(o as Type ?? o.GetType(),name).GetValue(o is Type ? null : o);

        // DrifterOverview.Minimized stays true in this build. Filter defaults
        // to Morale even before a click. Use the actual Toggle states instead.
        private static void OverviewReady(Behaviour __instance)
        {
            try
            {
                overview = __instance;
                var entries = (Array)Field(overview, "_toggles");
                buttons = new Behaviour[entries.Length];
                for (int i=0; i<entries.Length; ++i)
                {
                    var toggle = (Behaviour)Field(entries.GetValue(i),"Toggle");
                    buttons[i] = toggle;
                    if (toggle) selected = AccessTools.Property(toggle.GetType(),"isOn");
                }
            }
            catch (Exception e) { ready = false; warn("Indicator detection failed. " + e.GetBaseException()); }
        }

        private static bool Overlap(Transform element, Canvas canvas, Rect area)
        {
            if (!(element is RectTransform rect) || !element.gameObject.activeInHierarchy) return false;
            rect.GetWorldCorners(corners);
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var lo = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            var hi = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return area.Overlaps(new Rect(lo.x, Screen.height-hi.y, hi.x-lo.x, hi.y-lo.y));
        }

        private static bool IndicatorsOpen()
        {
            if (!overview || !overview.isActiveAndEnabled || buttons == null) return true;
            foreach (var button in buttons)
                if (button && button.gameObject.activeInHierarchy && (bool)selected.GetValue(button)) return true;
            return false;
        }

        private static bool Clear(Canvas canvas, Rect area)
        {
            if (IndicatorsOpen()) return false;
            foreach (var button in buttons)
                if (button && button.gameObject.activeInHierarchy &&
                    Overlap(button.transform, canvas, area)) return false;
            var panel = Get(tooltip,"Instance") as Behaviour;
            if (panel && panel.isActiveAndEnabled)
            {
                var tip = Field(panel,"_tooltipObject") as GameObject;
                if (tip && Overlap(tip.transform,canvas,area)) return false;
            }
            return true;
        }

        private static bool CanShow(object map, object hud)
        {
            return map is Behaviour view && view && !view.isActiveAndEnabled &&
                !(bool)Get(loading,"IsLoading") && Get(ui,"State").ToString()=="Normal" &&
                !(bool)Field(map,"_isChangingState") && ((ICollection)Get(hud,"OpenPanels")).Count==0;
        }

        // Unity objects stay on the main thread. Keep the last published
        // texture and hover positions intact until a complete redraw is ready.
        private static IEnumerator work;
        private static object workWorld;
        private static long deadline;
        private static bool Due => System.Diagnostics.Stopwatch.GetTimestamp()>=deadline;
        private static readonly System.Collections.Generic.List<Chart.Marker> shown = new System.Collections.Generic.List<Chart.Marker>();
        private static float shownNorthX,shownNorthY;
        private static string shownHeading;

        internal static void Draw()
        {
            if (!Settings.TownMiniMap || DebugMenu.Open) { visible=false; work=null; return; }
            if (!ready || Event.current.type != EventType.Repaint || Time.unscaledTime < retry) return;
            try
            {
                var hud = Field(manager,"UIManager") as Behaviour;
                var controller = Field(manager,"WorldMapManager") as Behaviour;
                if (!hud || !controller || !controller.isActiveAndEnabled) { visible=false; work=null; return; }
                var map = Field(controller,"WorldMap");
                if (map is Behaviour full && full.isActiveAndEnabled)
                {
                    visible=false; work=null;
                    var tip=IslandJournal.MapTip();
                    if (tip!=null) Tooltip(tip,Event.current.mousePosition,1f,Screen.width);
                    return;
                }
                if (!CanShow(map,hud)) { visible=false; work=null; return; }
                var canvas = (Canvas)Get(hud,"Canvas");
                if (!canvas || !canvas.isActiveAndEnabled) { visible=false; work=null; return; }
                float s = Mathf.Min(Screen.width/1920f,Screen.height/1080f);
                float margin = Mathf.Max(52*s, 48*canvas.scaleFactor);
                var area = new Rect(Screen.width-330*s,Screen.height-margin-Chart.Height*s,320*s,Chart.Height*s);
                if (!Clear(canvas,area)) { visible=false; work=null; return; }
                var world = Field(map,"_world");
                if (world == null) { visible=false; work=null; return; }
                if (!ReferenceEquals(workWorld,world)) { work=null; visible=false; workWorld=world; }
                if (work!=null || !visible || !image || Time.unscaledTime >= next)
                {
                    long started=System.Diagnostics.Stopwatch.GetTimestamp();
                    deadline=started+System.Diagnostics.Stopwatch.Frequency/500;
                    if (work==null) work=Refresh(map,world);
                    if (!work.MoveNext())
                    {
                        work=null;
                        lastWorld=world;
                        next=Time.unscaledTime+.1f;
                        visible=true;
                    }
                    Meter.Sample((float)((System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0 /
                        System.Diagnostics.Stopwatch.Frequency));
                }
                if (!visible || !image) return;
                paintedArea=area;
                Paint(area,s);
            }
            catch (Exception e)
            {
                visible=false; work=null;
                retry = Time.unscaledTime + 1;
                if (Time.unscaledTime < nextWarning) return;
                nextWarning = Time.unscaledTime + 30;
                warn("Minimap hidden. " + e.GetBaseException());
            }
        }

        private static IEnumerator Refresh(object map, object world)
        {
            if (crew!=null)
            {
                try { crew.Refresh(chart.Units, Alive, BoatPosition); }
                catch (Exception e)
                {
                    crew.Pins.Clear();
                    if (Time.unscaledTime>=crewWarning)
                    {
                        crewWarning=Time.unscaledTime+30;
                        warn("Crew markers skipped. "+e.GetBaseException().Message);
                    }
                }
            }
            var center = (Vector3)Get(world,"TownheartWorldPosition");
            var forward = (Quaternion)Get(world,"TownheartRotation") * Vector3.forward;
            bool scan = Math.Abs(center.x-lastScanX)>90 || Math.Abs(center.z-lastScanZ)>90 ||
                !visible || !ReferenceEquals(lastWorld,world) || Time.unscaledTime >= nextScan;
            // No water to repaint between inventory checks when at anchor.
            if (!scan && center.x==lastCenter.x && center.z==lastCenter.z &&
                forward.x==lastForward.x && forward.z==lastForward.z) yield break;
            lastCenter=center;
            lastForward=forward;
            // WorldMapCompassPoint.LateUpdate applies this serialized world
            // rotation. Reading transform.forward alone can pick up camera yaw.
            var northPoint = Field(Get(map,"Compass"),"_north") as Component;
            // WorldMapBorder places the northern edge at world Z maximum.
            var north = northPoint ? (Quaternion)Field(northPoint,"_rotation") * Vector3.forward : Vector3.forward;
            chart.Orient(center.x,center.z,forward.x,forward.z,north.x,north.z);
            if (scan)
            {
                CountTowers(world,map);
                float bounds=chart.Reach+100;
                chart.Grids.Clear();
                foreach (var tile in Stable((IEnumerable)Field(map,"_tiles")))
                {
                    if (Due) yield return null;
                    var fog = Field(tile,"_fogOfWar") as Behaviour;
                    if (!fog || (bool)Field(fog,"_isPadding")) continue;
                    var vertices = (Vector3[])Field(fog,"_vertices");
                    var colors = (Color[])Field(fog,"_colors");
                    if (vertices == null || vertices.Length == 0 || colors == null || colors.Length != vertices.Length) continue;
                    var origin = (Vector3)Field(fog,"_position") + vertices[0];
                    var grid = new FogGrid { X=origin.x, Z=origin.z,
                        Columns=(int)Field(fog,"_vertexColumnCount"), Rows=(int)Field(fog,"_vertexRowCount"),
                        StepX=(int)Get(fog,"TileSizeX"), StepZ=(int)Get(fog,"TileSizeZ"), Colors=colors };
                    // Eliminate distant meshes once per scan instead of
                    // sampling them for all 38,000 pixels inside the compass.
                    if (grid.StepX>0 && grid.StepZ>0 &&
                        (origin.x>center.x+bounds || origin.z>center.z+bounds ||
                        origin.x+(grid.Columns-1)*grid.StepX<center.x-bounds ||
                        origin.z+(grid.Rows-1)*grid.StepZ<center.z-bounds)) continue;
                    chart.Grids.Add(grid);
                }
                if (chart.Grids.Count == 0) throw new InvalidOperationException("Waiting for map fog data");
                chart.Data.Begin(world,(IEnumerable)Get(world,"Tiles"));
                markers.Clear();
                foreach (var tile in Stable((IEnumerable)Get(world,"Tiles")))
                {
                    foreach (var pause in Markers((IEnumerable)Get(tile,"PointsOfInterest"),false)) yield return pause;
                    foreach (var pause in Markers((IEnumerable)Get(tile,"Landmarks"),true)) yield return pause;
                }
                lastScanX=center.x;
                lastScanZ=center.z;
                nextScan=Time.unscaledTime+.5f;
            }
            foreach (int row in chart.Background()) if (Due) yield return null;
            if (Due) yield return null;
            shownNorthX=chart.NorthX;
            shownNorthY=chart.NorthY;
            shownHeading=chart.Heading;
            shown.Clear();
            shown.AddRange(markers);
            chart.Data.Pins.Clear();
            foreach (var marker in markers) chart.Redraw(marker);
            chart.Finish();
            if (!image)
                image = new Texture2D(Chart.Width,Chart.Height,TextureFormat.RGBA32,false)
                    { hideFlags=HideFlags.HideAndDontSave, wrapMode=TextureWrapMode.Clamp };
            image.SetPixels32(chart.Pixels);
            image.Apply(false,false);
        }

        // The game can add or remove entries while a redraw is suspended.
        // Never keep a live collection enumerator across a frame boundary.
        private static IEnumerable Stable(IEnumerable source)
        {
            if (source is IList list)
            {
                int count=list.Count;
                for (int i=0;i<count && i<list.Count;i++) yield return list[i];
            }
            else
            {
                var copy=new ArrayList();
                foreach (var entry in source) copy.Add(entry);
                foreach (var entry in copy) yield return entry;
            }
        }

        private static IEnumerable Markers(IEnumerable spawners,bool land)
        {
            foreach (var item in Stable(spawners))
            {
                if (Due) yield return null;
                if (item == null || !scouted.Equals(scout.GetValue(item)) ||
                    !(bool)(land ? enabled : located).GetValue(item)) continue;
                var p = (Vector3)position.GetValue(item);
                try
                {
                    float dx=p.x-lastCenter.x, dz=p.z-lastCenter.z;
                    if (dx*dx+dz*dz>(100*chart.Units+90)*(100*chart.Units+90) || chart.Fog(p.x,p.z)>=.98f) continue;
                    var pin = land ? null : chart.Data.Read(item,0,0);
                    if (land || pin!=null) markers.Add(new Chart.Marker { X=p.x,Z=p.z,Pin=pin,Island=land ? IslandJournal.Lookup(item) : null });
                }
                catch (Exception e)
                {
                    if (Time.unscaledTime < nextWarning) continue;
                    nextWarning = Time.unscaledTime + 30;
                    warn("Minimap marker skipped. " + e.GetBaseException());
                }
            }
        }

        private static GUIStyle label;
        private static readonly string[] directions = {"N","E","S","W"};
        private static void Paint(Rect area,float s)
        {
            // Draw only on repaint. No invisible button over the town.
            GUI.DrawTexture(area,image);
            if (label == null) label = new GUIStyle(GUI.skin.label)
                { alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold, padding=new RectOffset() };
            var mouse = Event.current.mousePosition;
            float mx = (mouse.x-area.x)/s, my = (mouse.y-area.y)/s;
            string details = null;
            foreach (var pin in chart.Data.Pins)
            {
                float dx=pin.X-mx, dy=pin.Y-my;
                if (dx*dx+dy*dy <= 121)
                    details = details == null ? pin.Description : details+"\n"+pin.Description;
                if (Math.Abs(pin.X-Chart.CX)>10 || pin.Y-Chart.CY < -15 || pin.Y-Chart.CY > 11)
                    Text(area,s,pin.X,pin.Y,pin.Code,13,pin.Polluted);
            }
            string islandText=null;
            float nearest=17*17;
            foreach (var marker in shown)
            {
                if (!marker.Drawn || marker.Island==null) continue;
                float dx=marker.ScreenX-mx,dy=marker.ScreenY-my;
                float distance=dx*dx+dy*dy;
                if (distance<=nearest) { nearest=distance; islandText=marker.Island.Text; }
            }
            if (islandText!=null) details=details==null ? islandText : islandText+"\n\n"+details;
            string riders=null;
            if (crew!=null) foreach (var pin in crew.Pins)
            {
                float xBoat=Chart.CX+pin.X, yBoat=Chart.CY+pin.Y;
                DrawBoat(area,s,xBoat,yBoat,pin);
                if (Math.Abs(mx-xBoat)<=12 && Math.Abs(my-yBoat)<=13)
                    riders=(riders==null ? "" : riders+"\n\n")+pin.Description;
            }
            if (riders!=null) details=riders+(details==null ? "" : "\n\n"+details);
            if (details!=null) Tooltip(details,mouse,s,area.x);
            float x=shownNorthX, y=shownNorthY;
            for (int i=0;i<4;i++)
            {
                Text(area,s,Chart.CX+122*x,Chart.CY+122*y,directions[i],15,i==0);
                float old=x; x=-y; y=old;
            }
            Text(area,s,71,273,"Landmark",14,false);
            Text(area,s,160,273,shownHeading,17,false);
            Text(area,s,273,273,zoomLabel,13,false);
        }

        private static AwayCrew crew;
        private static float crewWarning;
        private static bool Alive(object value) => value is UnityEngine.Object o && o;
        private static float[] BoatPosition(object value)
        {
            var p=((Component)value).transform.position;
            return new[]{p.x,p.z};
        }

        private static void DrawBoat(Rect area,float scale,float x,float y,AwayCrew.Pin pin)
        {
            var previous=GUI.color;
            var ink=new Color(.06f,.11f,.2f);
            var fill=pin.Fishing ? new Color(.36f,1,.86f) : new Color(1,.76f,.32f);
            void Block(float dx,float dy,float w,float h,Color c)
            {
                GUI.color=c;
                GUI.DrawTexture(new Rect(area.x+(x+dx)*scale,area.y+(y+dy)*scale,
                    w*scale,h*scale),Texture2D.whiteTexture);
            }
            Block(-11,-8,22,14,ink);
            Block(-8,6,16,2,ink);
            Block(-7,6,14,1.5f,fill);
            if (pin.Fishing)
            {
                Block(-8,-13,2,6,ink);
                Block(-6,-12,6,3,fill);
            }
            else
            {
                Block(-8,-12,16,4,ink);
                Block(-6,-11,12,3,fill);
            }
            if (pin.Edge)
                Block(pin.X*.117f-2,pin.Y*.117f-2,4,4,fill);
            GUI.color=previous;
            Text(area,scale,x,y-1,pin.Count.ToString(),12,false);
        }

        private static GUIStyle tipStyle;
        private static void Tooltip(string details,Vector2 mouse,float scale,float right)
        {
            if (tipStyle==null) tipStyle=new GUIStyle(GUI.skin.label)
                { alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold, padding=new RectOffset(),richText=false };
            tipStyle.fontSize=Mathf.Max(11,Mathf.RoundToInt(15*scale));
            tipStyle.normal.textColor=Color.white;
            var content=new GUIContent(details);
            var size=tipStyle.CalcSize(content);
            float w=Mathf.Min(right-10,size.x+24),h=Mathf.Min(Screen.height,size.y+16);
            float x=right-w-6;
            if (right==Screen.width)
                x=mouse.x+w+20<right ? mouse.x+16 : Mathf.Max(0,mouse.x-w-16);
            var box=new Rect(x,Mathf.Clamp(mouse.y-h/2,0,Screen.height-h),w,h);
            var old=GUI.color;
            GUI.color=new Color(.07f,.13f,.23f,.97f);
            GUI.DrawTexture(box,Texture2D.whiteTexture);
            GUI.color=old;
            GUI.Label(box,content,tipStyle);
        }

        private static void Text(Rect area,float scale,float x,float y,string text,int size,bool north)
        {
            label.fontSize = Mathf.Max(9,Mathf.RoundToInt(scale*size));
            label.normal.textColor = north ? new Color(1,.51f,.36f) : Color.white;
            GUI.Label(new Rect(area.x+(x-44)*scale,area.y+(y-12)*scale,88*scale,24*scale),text,label);
        }
    }
}
