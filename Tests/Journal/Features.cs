using System;
using System.Collections.Generic;
using FlotsamMod;

class Community
{
    public static Community PlayerCommunity { get; set; }
    public List<Agent> Agents { get; } = new List<Agent>();
}
class MooringPointBase { public bool IsInTown { get; set; } }
class Boat
{
    public string Type;
    public MooringPointBase CurrentMooringPoint { get; set; }
    public float[] Position;
}
class Agent
{
    public Boat Boat, ReservedBoat;
    public bool IsCaptain;
    public string Name { get; set; }
}
class ItemProperties { public int Id { get; set; } }
class ItemSettings { public ItemProperties[] ItemProperties; }
class GameSettings { public ItemSettings ItemSettings=new ItemSettings(); }
class GameManager { public static GameSettings Settings { get; set; } }

static class Features
{
    static void Expect(bool ok,string test) { if (!ok) throw new Exception(test); }
    internal static void Run()
    {
        var asm=typeof(Features).Assembly;
        var crew=new AwayCrew(asm);
        var home=new MooringPointBase{IsInTown=true};
        var fishing=new Boat{Type="FishingBoat",Position=new float[]{30,40},CurrentMooringPoint=home};
        var salvage=new Boat{Type="SalvagingBoat",Position=new float[]{-500,0}};
        var a=new Agent{Name="A",ReservedBoat=fishing,IsCaptain=true};
        var b=new Agent{Name="B",Boat=fishing};
        Community.PlayerCommunity=new Community();
        var agents=Community.PlayerCommunity.Agents;
        agents.AddRange(new[]{a,b});
        void Update(float scale=1) => crew.Refresh(scale,o=>o!=null,o=>((Boat)o).Position);
        Update();
        Expect(crew.Pins.Count==0,"town");
        fishing.CurrentMooringPoint=null;
        Update();
        Expect(crew.Pins[0].Count==1,"ignore reservation");
        a.Boat=fishing;
        Update(2);
        var pin=crew.Pins[0];
        Expect(crew.Pins.Count==1 && pin.Count==2 && pin.Fishing && pin.X==15 && pin.Y==-20 &&
            pin.Description.Contains("50 units") && pin.Description.Contains("Captain · A") &&
            pin.Description.Contains("Crew · B"),"group and zoom");
        fishing.CurrentMooringPoint=new MooringPointBase();
        b.Boat=salvage;
        Update();
        Expect(crew.Pins.Count==2 && !crew.Pins[1].Fishing && crew.Pins[1].Edge && crew.Pins[1].X==-98,"landmark and edge");
        b.Boat=null;
        fishing.CurrentMooringPoint=home;
        Update();
        Expect(crew.Pins.Count==0,"return");
        a.Boat=salvage;
        Update();
        Community.PlayerCommunity=new Community();
        Update();
        Expect(crew.Pins.Count==0,"save change");
        Console.WriteLine("PASS crew lifecycle and projection (simulated game)");
        Expect(ItemCatalog.Read(asm)==null,"loading");
        GameManager.Settings=new GameSettings();
        var item=new ItemProperties{Id=8};
        GameManager.Settings.ItemSettings.ItemProperties=new[]{item,new ItemProperties{Id=2},null,new ItemProperties{Id=2}};
        var catalog=ItemCatalog.Read(asm);
        Expect(catalog.Count==2 && catalog.Missing==1 && catalog.RepeatedIds==1 && catalog.Resolve(8)==item,"catalog");
        foreach (int id in new[]{2,3})
        {
            try { catalog.Resolve(id); throw new Exception("unsafe ID"); }
            catch (InvalidOperationException) {}
        }
        Console.WriteLine("PASS item catalog lookup and ambiguous IDs (simulated game)");
    }
}
