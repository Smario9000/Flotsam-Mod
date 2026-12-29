using System;
using System.Collections.Generic;

namespace FlotsamMod
{
    internal sealed class PlazaSize
    {
        internal const string ResearchId="8c4ea9a76375472c8a954afb720a0000";
        internal readonly int Width, Depth;
        internal string Id => ResearchId.Substring(0,30)+Width+Depth;
        internal string Label => "Wood Plaza "+Width+"×"+Depth;
        internal float Ratio => (float)Width/Depth;

        private PlazaSize(int width,int depth) { Width=width; Depth=depth; }
        internal static IEnumerable<PlazaSize> All()
        {
            for(int w=1;w<=4;w++)
                for(int d=w+1;d<=5;d++)
                    yield return new PlazaSize(w,d);
        }

        // Keep the game's row-major ordering within ONE decoration container.
        internal int SourceIndex(int index)
        {
            if(index<0 || index>=Width*Depth) throw new ArgumentOutOfRangeException(nameof(index));
            return (index/Width)*Depth+index%Width;
        }
        // All custom grids have width < depth. The native second comparison
        // still checks item depth, and the footprint routines check the actual turn.
        internal static int CandidateWidth(int width,int height,int itemDepth,bool custom) =>
            custom && itemDepth<=width && width<height ? height : width;
        internal int Cost(int squareAmount) => (squareAmount*Width+Depth-1)/Depth;
    }
}
