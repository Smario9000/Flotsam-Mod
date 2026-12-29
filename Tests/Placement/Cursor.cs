using System;
using System.Runtime.CompilerServices;
using FlotsamMod;

class DecorationCursorProperties
{
    public enum Turns { Full,Quarter,Half,ThreeQuarter }
    public Turns _turn;
    public int _rotation;
    public DecorationProperties _decorationProperties;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public bool TryReturnClosestAvailableSlots(out DecorationSlots selected,DecorationSlots[] grids,int range)
    {
        selected=null;
        foreach(var grid in grids)
        {
            if(!grid.ReturnCanPlaceDecoration(_decorationProperties)) continue;
            if(!_decorationProperties.ReturnCanPlaceOnSlot(grid,0,(int)_turn)) continue;
            if(grid.Distance>=range) continue;
            selected=grid;
            range=grid.Distance;
        }
        return selected!=null;
    }

    public static void Test(object asset)
    {
        int checks=0;
        foreach(var s in PlazaSize.All())
        {
            var grid=new DecorationSlots{Width=s.Width,Height=s.Depth};
            grid.Initialize(new Buildable{Properties=asset});
            var square=new DecorationSlots{Width=s.Depth,Height=s.Depth,Distance=1};
            square.Initialize(new Buildable());
            var item=new DecorationProperties{Width=s.Depth,Depth=s.Width};
            var c=new DecorationCursorProperties{_decorationProperties=item};
            void Probe(DecorationSlots[] candidates,DecorationSlots winner,int turn,int expected)
            {
                c._turn=(Turns)turn;
                c._rotation=90*turn;
                bool ok=c.TryReturnClosestAvailableSlots(out var found,candidates,10);
                if(ok!=(winner!=null) || found!=winner || (int)c._turn!=expected || c._rotation!=90*expected)
                    throw new Exception("Cursor mismatch on "+s.Label);
                checks++;
            }
            var only=new[]{grid};
            for(int turn=0;turn<4;turn++)
            {
                Probe(only,grid,turn,turn|1);
                grid.Occupied=1;
                Probe(only,null,turn,turn);
                grid.Occupied=-1;
                grid.Distance=11;
                Probe(only,null,turn,turn);
                grid.Distance=2;
                Probe(new[]{grid,square},square,turn,turn);
                grid.Distance=0;
                Probe(new[]{square,grid},grid,turn,turn|1);
                item.Width=s.Width;
                item.Depth=s.Depth;
                Probe(only,grid,turn,(turn+(turn&1))%4);
                item.Width=s.Depth;
                item.Depth=s.Width;
            }
            item.Width=s.Depth+1;
            Probe(only,null,0,0);
            item.Width=item.Depth=1;
            Probe(only,grid,3,3);
        }
        Console.WriteLine("PASS "+checks+" cursor selection and rotation checks");
    }
}
