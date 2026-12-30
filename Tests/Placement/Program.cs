using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using FlotsamMod;

// Small managed stand-ins for the three game methods. Exercise the actual
// transpiler, including argument order and the two later row-stride reads.
class Buildable { public object Properties {get;set;} }
class DecorationSlots
{
    public int Width {get;set;}
    public int Height {get;set;}
    public bool Allowed=true;
    public int Distance;
    public int Occupied=-1;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Initialize(Buildable owner,bool restored=false) { GC.KeepAlive(owner); }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool ReturnCanPlaceDecoration(DecorationProperties item) =>
        Allowed && item.Width<=Width && item.Depth<=Height;
}
class PlaceableProperties
{
    public int Width {get;set;}
    public int Depth {get;set;}
}
class DecorationProperties : PlaceableProperties
{
    public int TurnToRotation(DecorationCursorProperties.Turns turn) => 90*(int)turn;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool ReturnCanPlaceOnSlots(DecorationSlots grid) =>
        Width<=grid.Width && Depth<=grid.Height;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool ReturnCanPlaceOnSlot(DecorationSlots grid,int index,int turn)
    {
        if(grid.Width<Width || grid.Height<Depth) return false;
        int x=index%grid.Width,y=index/grid.Width;
        return Fits(grid,x,y,turn%2==0?Width:Depth,turn%2==0?Depth:Width);
    }
    static bool Fits(DecorationSlots g,int x,int y,int w,int d)
    {
        if(x+w>g.Width || y+d>g.Height) return false;
        for(int j=y;j<y+d;j++) for(int i=x;i<x+w;i++)
            if(j*g.Width+i==g.Occupied) return false;
        return true;
    }
}
class Program
{
    static void Check(bool ok) { if(!ok) throw new Exception("Placement regression"); }
    static void Main(string[] args)
    {
        AutosaveTests.Run(args);
        var h=new HarmonyLib.Harmony("test.plazas");
        var asset=new object();
        PlazaPlacement.Install(h,Assembly.GetExecutingAssembly(),a=>a==asset);
        DecorationCursorProperties.Test(asset);
        int checks=0;
        foreach(var s in PlazaSize.All())
        {
            var g=new DecorationSlots{Width=s.Width,Height=s.Depth};
            g.Initialize(new Buildable{Properties=asset},true);
            for(int w=1;w<=6;w++) for(int d=1;d<=6;d++)
            {
                var item=new DecorationProperties{Width=w,Depth=d};
                bool possible=Math.Min(w,d)<=s.Width && Math.Max(w,d)<=s.Depth;
                Check(g.ReturnCanPlaceDecoration(item)==possible && item.ReturnCanPlaceOnSlots(g)==possible);
                for(int turn=0;turn<4;turn++) for(int i=0;i<s.Width*s.Depth;i++)
                {
                    int dx=turn%2==0?w:d,dy=turn%2==0?d:w;
                    bool expected=i%s.Width+dx<=s.Width && i/s.Width+dy<=s.Depth;
                    Check(item.ReturnCanPlaceOnSlot(g,i,turn)==expected);
                    if(expected) {
                        g.Occupied=i+(dy-1)*s.Width+dx-1;
                        Check(!item.ReturnCanPlaceOnSlot(g,i,turn));
                        g.Occupied=-1;
                    }
                    checks++;
                }
            }
            var wide=new DecorationProperties{Width=s.Depth,Depth=s.Width};
            g.Allowed=false;
            Check(!g.ReturnCanPlaceDecoration(wide));
            g.Allowed=true;
            g.Initialize(new Buildable());
            Check(!g.ReturnCanPlaceDecoration(wide) && !wide.ReturnCanPlaceOnSlots(g));
            g.Width=g.Height;
            Check(g.ReturnCanPlaceDecoration(wide));
        }
        Console.WriteLine("PASS "+checks+" simulated placements with HarmonyX patches");
    }
}
