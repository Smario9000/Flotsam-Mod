using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

// Reads metadata only. The game and Unity are never loaded into the test process.
static class GameApi
{
    internal static void Check(string path)
    {
        using var stream=File.OpenRead(path);
        using var pe=new PEReader(stream);
        var r=pe.GetMetadataReader();
        int count=0;
        void Verify(string name,string expected,string ns="")
        {
            var t=r.TypeDefinitions.Select(h=>r.GetTypeDefinition(h))
                .Single(d=>r.GetString(d.Name)==name && r.GetString(d.Namespace)==ns);
            var members=t.GetFields().Select(h=>r.GetString(r.GetFieldDefinition(h).Name))
                .Concat(t.GetMethods().Select(h=>r.GetString(r.GetMethodDefinition(h).Name))).ToHashSet();
            foreach(var item in expected.Split(' '))
            {
                if(!members.Contains(item)) throw new MissingMemberException(name,item);
                count++;
            }
        }
        const string narrative="PajamaLlama.Flotsam.Narrative";
        Verify("StartingScenario","_triggerIndex _triggerIndexToRestore _triggerables _currentTriggerable _nextScenario OnRegionEntered OnTriggerableScoutTowerRevealDialogueEnded",narrative);
        Verify("ScenarioBase","get_Restored",narrative);
        Verify("ScenarioTriggerableBase","_conditions get_WasTriggered get_IsRetriggerable Reset",narrative);
        Verify("TriggerableScoutTowerReveal","_prePanDialogue _postPanDialogue",narrative);
        Verify("IWorldRegion","TryReturnScoutingLandmark get_Flags get_WorldTile","PajamaLlama.Flotsam.World");
        Verify("GameManager","StoryManager PersistenceManager WorldManager WorldMapManager UIManager RadioMessagesManager");
        Verify("StoryManager","_scenarioInstance _activeQuests _pendingQuests _pendingDistressSignals _activeDistressSignalQuests _completedQuests _failedQuests _restartedQuests");
        Verify("WorldMapManager","WorldMap");
        Verify("WorldMap","_isChangingState _revealLandmarkEvent _movementBlockers get_Townheart OnRevealLandmark OnRevealSpawnerRoutineCompleted");
        Verify("WorldMapTownheart","get_IsMoving");
        Verify("RevealSpawnerEvent","get_OpenMapIfInactive");
        Verify("WorldManager","get_World _region");
        Verify("World","get_TownheartMapPosition");
        Verify("World","get_FirstTileOffsetX get_TownheartWorldPosition get_Tiles");
        Verify("WorldTile","get_Index get_Offset");
        Verify("LandmarkSpawner","get_WorldTile get_TilePosition get_WorldPosition");
        Verify("LandmarkSpawner","get_ScoutingState");
        Verify("PersistenceManager","get_IsSaving get_IsLoadingSave");
        Verify("LoadingScreen","get_IsLoading");
        Verify("UIManager","TryGetPanel");
        Verify("PanelID","DialoguePanel");
        Verify("DialoguePanel","_currentDialogue _queuedDialogueRequests");
        Verify("DialogueTrigger","get_EndOfDialogueReceived get_TriggerOnlyOnce");
        Verify("GameEventDispatcher","_instance GameEvents");
        Verify("GameEventType","RegionEntered DialogueEnded");
        Verify("RadioMessagesManager","get_RadioBuiltDay get_State");
        Verify("ExpertiseManager","get_ResearchPoints");
        Verify("GameSettings","GameplaySettings");
        Verify("GameplaySettings","get_RadioTechnician");
        Verify("AgentProfile","get_PastBackground");
        Verify("TechTreeNode","get_Requirements get_Dependencies get_Cost IsUnlocked IsResearchable");
        Verify("WorldMap","UpdateScouting _watchFOWRange _defaultFOWRange ReturnTileSpawningRange");
        Verify("WorldMapManager","ReturnTileSpawningRange");
        Verify("WatchTower","IsEnabled _instances");
        Verify("PlayerRun","OnAutosave PruneAutoSaves Save OnGameStart OnSaveTaskCompleted _autosavePath");
        Verify("GameplayPlayerData","AutosaveLimit");
        Verify("AsyncSaveEvent","get_SaveTask");
        Verify("SaveInfo","get_Type get_Path","PajamaLlama.Persistence");
        Verify("GameManager","InitializeReferences PersistenceManager get_Settings");
        Verify("GameSettings","BuildableSettings TechTree");
        Verify("BuildableSettings","_buildables");
        Verify("PersistenceManager","_persistentPropertiesReferences");
        Verify("PersistentPropertiesReferences","_persistentReferences _persistentReferencesByType Initialize");
        Verify("PersistentProperties","_originalAsset");
        Verify("Unlockable","_guid _assetGuid get_Guid");
        Verify("TechTree","get_Nodes");
        Verify("TechTreePanel","Awake _panelNodePrefab");
        Verify("TechTreePanelNode","_axisMultiplier _positionMultiplier get_Node");
        Verify("TechTreePanelEdge","Initialize <Vector>k__BackingField");
        Verify("TechTreeNode","_name get_Name GetNameUnknownified Guid Position _dependencies _firstSelected _unlockables get_Requirements _icon");
        Verify("KnowledgeRequirement","_amount");
        Verify("PlaceableProperties","get_Name _name _weight _footprintString _fallbackName _width _depth get_ShowToggle get_Depth get_Width _beautyScore _requiredResources");
        Verify("BuildableProperties","Prefab Visuals ResearchSprite IsDefaultBuildable Outline PathfindingOutlines");
        Verify("Buildable","_properties _visualPrefab get_Properties");
        Verify("CountedItemProperty","Amount");
        Verify("Vector2Polygon","Vertices");
        Verify("DecorationSlots","Initialize TryPopulateClosestSlotIndices _width _height _decorationSlots get_Width get_Height ReturnCanPlaceDecoration");
        Verify("DecorationCursorProperties","TryReturnClosestAvailableSlots _turn _rotation _decorationProperties");
        Verify("DecorationProperties","TurnToRotation ReturnCanPlaceOnSlot ReturnCanPlaceOnSlots FitsFootprintHorizontal FitsFootprintVertical");
        Console.WriteLine("PASS "+count+" game API member names");
    }
}
