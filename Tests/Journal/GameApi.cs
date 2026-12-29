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
        void Verify(string name,string expected)
        {
            var t=r.TypeDefinitions.Select(h=>r.GetTypeDefinition(h))
                .Single(d=>r.GetString(d.Name)==name && r.GetString(d.Namespace)=="");
            var members=t.GetFields().Select(h=>r.GetString(r.GetFieldDefinition(h).Name))
                .Concat(t.GetMethods().Select(h=>r.GetString(r.GetMethodDefinition(h).Name))).ToHashSet();
            foreach(var item in expected.Split(' '))
            {
                if(!members.Contains(item)) throw new MissingMemberException(name,item);
                count++;
            }
        }
        Verify("WorldMap","UpdateScouting _watchFOWRange _defaultFOWRange ReturnTileSpawningRange");
        Verify("WorldMapManager","ReturnTileSpawningRange");
        Verify("WatchTower","IsEnabled _instances");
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
