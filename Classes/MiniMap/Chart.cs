using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlotsamMod
{
    // WorldMapFogOfWar.GenerateMesh builds two triangles per cell. Sample
    // the live mesh colors just as the map does, including the tile offset.
    internal sealed class FogGrid
    {
        internal float X, Z, StepX, StepZ;
        internal int Columns, Rows;
        internal Color[] Colors;

        internal float Sample(float x, float z)
        {
            float u = (x - X) / StepX, v = (z - Z) / StepZ;
            if (!(u >= 0 && v >= 0 && u < Columns - 1 && v < Rows - 1)) return 1;
            int i = (int)u + (int)v * Columns;
            u -= (int)u;
            v -= (int)v;
            float b = Colors[i+1].a, c = Colors[i+Columns].a;
            if (u + v <= 1) return (1-u-v)*Colors[i].a + u*b + v*c;
            return (u+v-1)*Colors[i+Columns+1].a + (1-v)*b + (1-u)*c;
        }
    }

    internal sealed class Chart
    {
        internal const int Width = 320, Height = 296, CX = 160, CY = 133;
        private const int Radius = 110;
        internal float Units = 5f;
        internal float Reach => 110f*Units;
        internal readonly ChartData Data = new ChartData();
        private readonly int[] above = new int[Width];
        // Epic 1.0.1f10 WorldRegionType, from None through PollutionBelt.
        private static readonly int[] Water = { 0x23acd4, 0x27bdd0, 0x409cdc, 0x587fbc,
            0x489789, 0x26acac, 0x46cde4, 0x6279ad, 0x40afdc, 0x7776a1 };
        internal readonly List<FogGrid> Grids = new List<FogGrid>();
        internal readonly Color32[] Pixels = new Color32[Width*Height];
        internal float NorthX, NorthY;
        internal string Heading;
        private float x, z, fx, fz;
        private static readonly string[] Bearings = {"N","NE","E","SE","S","SW","W","NW"};
        private static readonly Color32 Ink = Paint(0x19223d), Foam = Paint(0xb6efe4),
            White = Paint(0xfff9e6), Gold = Paint(0xffcb52), Red = Paint(0xff6347);
        private static Color32 Paint(int c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);

        internal float Fog(float wx, float wz)
        {
            float a = 1;
            // Adjacent tiles overlap at the padded edges. Only reveal water
            // that has actually been cleared on a live, non-padding mesh.
            for (int i=0; i<Grids.Count; i++)
            {
                a = Math.Min(a, Grids[i].Sample(wx,wz));
                if (a <= 0) return 0;
            }
            return a;
        }

        internal void Orient(float wx, float wz, float forwardX, float forwardZ, float northX, float northZ)
        {
            x = wx; z = wz;
            float length = (float)Math.Sqrt(forwardX*forwardX + forwardZ*forwardZ);
            fx = forwardX/length; fz = forwardZ/length;
            // Boat up. Positive screen Y goes down, positive headings turn right.
            double angle = Math.Atan2(fx,fz) - Math.Atan2(northX,northZ);
            NorthX = -(float)Math.Sin(angle);
            NorthY = -(float)Math.Cos(angle);
            int degrees = ((int)Math.Round(angle*180/Math.PI)+360)%360;
            Heading = Bearings[((degrees+22)/45)%8] + "  " + degrees.ToString("000") + "°";
        }

        internal IEnumerable<int> Background()
        {
            Data.SetSpacing(Units);
            Array.Clear(above,0,Width);
            float ring=272.5f/Units;
            for (int row = 0; row < Height; row++)
            {
                if ((row & 3)==0) yield return row;
                int dy = row-CY, left = 0;
                for (int col = 0; col < Width; col++)
                {
                    int dx = col-CX;
                    int inset = Math.Min(col,Width-1-col), edge = Math.Min(row,Height-1-row);
                    int a = Math.Max(0,16-inset), b = Math.Max(0,16-edge);
                    int corner = a*a+b*b;
                    var color = corner > 256 ? default(Color32) : corner > 169 ? Ink :
                        corner > 100 ? Foam : Paint(0x183752);
                    int d = dx*dx + dy*dy;
                    if (d <= Radius*Radius)
                    {
                        float wx = x + (dx*fz - dy*fx)*Units;
                        float wz = z + (-dx*fx - dy*fz)*Units;
                        float fog = Fog(wx,wz);
                        int grid = Math.Abs(wx%100)<3 || Math.Abs(wz%100)<3 ? 12 : 0;
                        int shade = 18*d/(Radius*Radius);
                        int kind = fog < .98f ? Data.Biome(wx,wz) : 0;
                        bool border = kind > 0 && ((left > 0 && left != kind) ||
                            (above[col] > 0 && above[col] != kind));
                        left = above[col] = kind;
                        var sea = Paint(Water[kind >= 0 && kind < Water.Length ? kind : 0]);
                        color = new Color32((byte)((sea.r+grid)*(1-fog)+193*fog),
                            (byte)((sea.g+grid-shade)*(1-fog)+219*fog),
                            (byte)((sea.b+grid-shade)*(1-fog)+236*fog),255);
                        if (d > 108*108) color = Foam;
                        else if (border) color = White;
                        else if (d >= (ring-.5f)*(ring-.5f) && d < (ring+.5f)*(ring+.5f)) color = Paint(0x689fb9);
                    }
                    else above[col] = left = 0;
                    Pixels[(Height-1-row)*Width+col] = color;
                }
            }
            for (int i=0; i<36; i++)
            {
                double t = i*Math.PI/18;
                Disc(CX+(int)Math.Round(113*Math.Cos(t)), CY+(int)Math.Round(113*Math.Sin(t)),1,Foam);
            }
        }

        private void Disc(int cx, int cy, int r, Color32 color)
        {
            for (int j=-r;j<=r;j++)
                for (int i=-r;i<=r;i++)
                    if (i*i+j*j<=r*r) Pixels[(Height-1-cy-j)*Width+cx+i]=color;
        }

        internal sealed class Marker
        {
            internal float X,Z;
            internal ChartData.Pin Pin;
            internal IslandJournal.Note Island;
            internal int ScreenX,ScreenY;
            internal bool Drawn;
        }

        internal void Redraw(Marker marker)
        {
            marker.Drawn=false;
            float dx = marker.X-x, dz = marker.Z-z;
            if (dx*dx+dz*dz > 10000f*Units*Units || Fog(marker.X,marker.Z) >= .98f) return;
            int col = CX+(int)Math.Round((dx*fz-dz*fx)/Units);
            int row = CY-(int)Math.Round((dx*fx+dz*fz)/Units);
            var pin = marker.Pin;
            if (pin == null)
            {
                Symbol(col,row,true);
                marker.ScreenX=col; marker.ScreenY=row; marker.Drawn=true;
                if (marker.Island!=null) Badge(col+8,row-7,marker.Island.State);
                return;
            }
            pin.X=col;
            pin.Y=row;
            Data.Pins.Add(pin);
            Disc(col,row,10,pin.Polluted ? Red : Foam);
            Disc(col,row,8,Ink);
        }

        // Outline and shape distinguish states even on yellow sand or green water.
        private void Badge(int x,int y,IslandJournal.Status state)
        {
            Disc(x,y,7,Ink);
            switch (state)
            {
                case IslandJournal.Status.Viewed:
                    Disc(x,y,5,Paint(0x52bcff));
                    Disc(x,y,2,White);
                    break;
                case IslandJournal.Status.Partial:
                    Disc(x,y,5,Paint(0xffe335));
                    for (int i=-3;i<=3;i++) Disc(x+i,y,1,Ink);
                    break;
                case IslandJournal.Status.Tools:
                    Disc(x,y,5,Paint(0xff8624));
                    for (int i=-3;i<=0;i++) Disc(x,y+i,1,Ink);
                    Disc(x,y+3,1,Ink);
                    break;
                case IslandJournal.Status.Complete:
                    Disc(x,y,6,Paint(0x30e481));
                    for (int i=0;i<=3;i++) Disc(x-4+i,y+i,1,Ink);
                    for (int i=0;i<=5;i++) Disc(x-1+i,y+3-i,1,Ink);
                    break;
            }
        }

        private void Symbol(int col,int row,bool land)
        {
            if (land)
            {
                Disc(col,row,9,Ink);
                Disc(col,row,7,Gold);
                Disc(col,row-1,5,Paint(0x279973));
                Disc(col-1,row-3,3,Paint(0xb6ed78));
            }
            else
            {
                for (int j=-7;j<=7;j++)
                    for (int i=-7;i<=7;i++)
                    {
                        int dist = Math.Abs(i)+Math.Abs(j);
                        if (dist<=7) Pixels[(Height-1-row-j)*Width+col+i]=dist>5 ? Ink : White;
                    }
            }
        }

        internal void Finish()
        {
            Symbol(23,273,true);
            Symbol(231,273,false);
            // Gold bow and white cabin. The compass turns around the ship.
            for (int j=-15;j<=11;j++)
            {
                int half = Math.Min(9,(j+16)*2/3);
                for (int i=-half;i<=half;i++)
                    Pixels[(Height-1-CY-j)*Width+CX+i] = Math.Abs(i)>=half-2 || j>=9 ? Ink : Gold;
            }
            Disc(CX,CY+1,6,Ink);
            Disc(CX,CY+1,4,White);
            Disc(CX,CY+1,2,Red);
            Disc(CX+(int)Math.Round(109*NorthX), CY+(int)Math.Round(109*NorthY),6,Ink);
            Disc(CX+(int)Math.Round(109*NorthX), CY+(int)Math.Round(109*NorthY),4,Red);
        }
    }
}
