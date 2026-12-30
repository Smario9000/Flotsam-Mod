// Minimal reflection fixture. No Unity installation or player files required.
using System;
using System.Collections.Generic;
using FlotsamMod;
using PajamaLlama.Flotsam.Narrative;
using PajamaLlama.Flotsam.World;

namespace PajamaLlama.Flotsam.Narrative
{
    class ScenarioTriggerableBase
    {
        public bool WasTriggered=true, IsRetriggerable=false;
        public object[] _conditions=Array.Empty<object>();
        protected void Reset()=>WasTriggered=false;
    }
    class TriggerableScoutTowerReveal:ScenarioTriggerableBase
    {
        public object _prePanDialogue=null,_postPanDialogue=null;
    }
    class StartingScenario
    {
        public bool Restored=true;
        public int _triggerIndex=2,_triggerIndexToRestore=2;
        public object _nextScenario=null;
        public ScenarioTriggerableBase[] _triggerables={new ScenarioTriggerableBase(),new ScenarioTriggerableBase(),new TriggerableScoutTowerReveal()};
        public ScenarioTriggerableBase _currentTriggerable;
        public StartingScenario()=>_currentTriggerable=_triggerables[2];
        public void OnRegionEntered() {}
        public void OnTriggerableScoutTowerRevealDialogueEnded() {}
    }
}
namespace PajamaLlama.Flotsam.World
{
    interface IWorldRegion { bool TryReturnScoutingLandmark(out object value); }
    class Region:IWorldRegion
    {
        public int Flags=3;
        public bool TryReturnScoutingLandmark(out object value) { value=null; return false; }
    }
}
enum GameEventType {RegionEntered,DialogueEnded}
enum PanelID {DialoguePanel}
class GameEventDispatcher
{
    public static GameEventDispatcher _instance=new GameEventDispatcher();
    public Dictionary<GameEventType,object> GameEvents=new Dictionary<GameEventType,object>();
    public static object Listener(Action action)=>new {m_Calls=new {m_RuntimeCalls=new[]{new {Delegate=action}}}};
}
class LoadingScreen { public static bool IsLoading=false; }
class UI
{
    public Queue<object> queue=new Queue<object>();
    public bool TryGetPanel(PanelID id,out object value)
    { value=new {_currentDialogue=(object)null,_queuedDialogueRequests=queue}; return true; }
}
class GameManager
{
    public static StartingScenario scenario=new StartingScenario();
    public static object StoryManager=>new {_scenarioInstance=scenario};
    public static UI UIManager=new UI();
    public static bool saving=false,open=true;
    public static object PersistenceManager=>new {IsSaving=saving,IsLoadingSave=false};
    public static object WorldManager=>new {World=new {TownheartMapPosition="0,0"},_region=new Region()};
    public static object WorldMapManager=>new {WorldMap=new {isActiveAndEnabled=open,Townheart=new {IsMoving=false},
        _movementBlockers=new List<object>(),_revealLandmarkEvent=(object)null,_isChangingState=false}};
}
class Program
{
    static void Assert(bool value,string why) { if(!value) throw new Exception(why); }
    static void Main()
    {
        StoryProbe.Game=typeof(Program).Assembly;
        var s=GameManager.scenario;
        var events=GameEventDispatcher._instance.GameEvents;
        void Block(string reason)
        {
            var p=StoryProbe.Capture();
            Assert(!p.CanRetry && !p.Retry(),reason);
        }
        Block("missing entry listener");
        events[GameEventType.RegionEntered]=GameEventDispatcher.Listener(s.OnRegionEntered);
        var initial=StoryProbe.Capture();
        Assert(initial.CanRetry && s._currentTriggerable.WasTriggered,string.Join("\n",initial.Lines));
        events[GameEventType.DialogueEnded]=GameEventDispatcher.Listener(s.OnTriggerableScoutTowerRevealDialogueEnded);
        Block("normal dialogue wait");
        Assert(!initial.Retry(),"state changed after confirmation");
        events.Clear();
        events[GameEventType.RegionEntered]=GameEventDispatcher.Listener(s.OnRegionEntered);
        GameManager.UIManager.queue.Enqueue(new object()); Block("queued dialogue"); GameManager.UIManager.queue.Clear();
        GameManager.open=false; Block("closed map"); GameManager.open=true;
        GameManager.saving=true; Block("saving"); GameManager.saving=false;
        LoadingScreen.IsLoading=true; Block("loading"); LoadingScreen.IsLoading=false;
        s.Restored=false; Block("new game"); s.Restored=true;
        s._triggerIndex=1; Block("different step"); s._triggerIndex=2;
        s._currentTriggerable.IsRetriggerable=true; Block("repeatable"); s._currentTriggerable.IsRetriggerable=false;
        Assert(StoryProbe.Capture().Retry(),"eligible replay");
        Assert(s._triggerIndex==2 && s._triggerables[0].WasTriggered && s._triggerables[1].WasTriggered && !s._triggerables[2].WasTriggered,"isolated reset");
        Block("duplicate replay");
        Console.WriteLine("PASS simulated restored reveal, isolated reset and rejection checks");
    }
}
