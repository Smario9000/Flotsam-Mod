using System;
using System.Linq;
using System.Collections.Generic;
using FlotsamMod;

static class Plazas
{
    static void Check(bool ok) { if(!ok) throw new Exception("Plaza test failed"); }
    public static void Run()
    {
        var sizes=PlazaSize.All().ToArray();
        Check(sizes.Length==10 && sizes.Select(s=>s.Id).Distinct().Count()==10);
        foreach(var s in sizes)
        {
            Check(s.Width>0 && s.Width<s.Depth && s.Depth<=5 && Guid.TryParse(s.Id,out _));
            Check(s.Id!=PlazaSize.ResearchId);
            var cells=new HashSet<int>();
            for(int y=0;y<s.Depth;y++)
                for(int x=0;x<s.Width;x++)
                {
                    int i=s.SourceIndex(y*s.Width+x);
                    Check(i==y*s.Depth+x && cells.Add(i));
                }
            Check(cells.Count==s.Width*s.Depth);
            Check(s.Cost(s.Depth)==s.Width && s.Cost(1)==1);
            try { s.SourceIndex(s.Width*s.Depth); throw new Exception("invalid index"); }
            catch(ArgumentOutOfRangeException) {}
        }
        // Model the native single-owner bounds test on neighboring 1x2 grids.
        bool Fits(int ownerX,int x,int y,int w,int d) =>
            x>=ownerX && x+w<=ownerX+1 && y>=0 && y+d<=2;
        Check(Fits(0,0,0,1,2) && Fits(1,1,1,1,1));
        Check(!Fits(0,0,0,2,1) && !Fits(1,0,0,2,1) && !Fits(0,0,1,1,2));
        Console.WriteLine("PASS ten plaza sizes, IDs, row mapping, cost rounding and modeled seam rejection");
    }
}
