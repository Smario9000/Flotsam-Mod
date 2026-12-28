using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FlotsamMod
{
    internal sealed class ChartData
    {
        internal sealed class Pin
        {
            internal int X, Y;
            internal string Code, Description;
            internal bool Polluted;
        }
        internal readonly List<Pin> Pins = new List<Pin>();
        private object auditor, world;
        private MethodInfo reset, count;
        // Int64.GetHashCode XORs both coordinates on Mono. Nearby grid
        // cells can form long collision chains as more water is explored.
        // One slot per cell in a rolling square, with full coordinate tags
        // so wrapping at negative coordinates can never alias another biome.
        private readonly long[] keys = new long[256*256];
        private readonly int[] samples = new int[256*256];
        private readonly List<object> tiles = new List<object>();
        private readonly List<Region> regions = new List<Region>();
        private sealed class Region
        {
            internal Rect Bounds;
            internal Func<Vector2,bool> Contains;
            internal int Kind;
        }

        // Cache world-space samples across chart rotations. WorldTile checks
        // Bounds then ReturnContainsPosition in world coordinates, even on
        // tiles with a nonzero offset. A screen-sized grid would swim on turns.
        internal void Begin(object current, IEnumerable active)
        {
            // Keep hover targets until the replacement texture is ready.
            bool changed = !ReferenceEquals(world,current);
            int n = 0;
            foreach (var tile in active)
            {
                if (n >= tiles.Count || !ReferenceEquals(tiles[n],tile)) changed = true;
                n++;
            }
            if (!changed && n == tiles.Count) return;
            tiles.Clear();
            Array.Clear(samples,0,samples.Length);
            regions.Clear();
            world = current;
            auditor = null;
            foreach (var tile in active)
            {
                tiles.Add(tile);
                var list = AccessTools.Property(tile.GetType(),"Regions")?.GetValue(tile) as IEnumerable;
                if (list == null) continue;
                foreach (var r in list)
                {
                    if (r == null) continue;
                    var contract = r.GetType().Assembly.GetType("IRegion");
                    if (contract == null) continue;
                    regions.Add(new Region {
                        Kind = Convert.ToInt32(contract.GetProperty("Type").GetValue(r)),
                        Bounds = (Rect)contract.GetProperty("Bounds").GetValue(r),
                        Contains = (Func<Vector2,bool>)contract.GetMethod("ReturnContainsPosition")
                            .CreateDelegate(typeof(Func<Vector2,bool>), r)
                    });
                }
            }
        }

        // Keep the visible circle inside the rolling 256-cell cache at every
        // zoom. Previously opposite shores evicted each other on every turn.
        private float spacing=5;
        internal void SetSpacing(float units)
        {
            float step=Math.Max(5,units);
            if (step==spacing) return;
            spacing=step;
            Array.Clear(samples,0,samples.Length);
        }

        internal int Biome(float x,float z)
        {
            if (regions.Count == 0) return 0;
            int i = (int)Math.Round(x/spacing), j = (int)Math.Round(z/spacing);
            long key = ((long)i<<32) | (uint)j;
            int index = (i & 255) | ((j & 255) << 8);
            if (samples[index] != 0 && keys[index] == key) return samples[index]-1;
            int kind = 0;
            var point = new Vector2(i*spacing,j*spacing);
            foreach (var region in regions)
                if (region.Bounds.Contains(point) && region.Contains(point))
                { kind = region.Kind; break; }
            keys[index] = key;
            samples[index] = kind + 1;
            return kind;
        }

        private static object Field(object value,string name) =>
            AccessTools.Field(value.GetType(),name).GetValue(value);

        private static string Code(string name)
        {
            if (name.Contains("flound")) return "F";
            if (name.Contains("gobl") || name.Contains("gobbl")) return "G";
            if (name.Contains("nibbl")) return "N";
            if (name.Contains("seaweed") || name.Contains("algae")) return "S";
            if (name.Contains("plastic")) return "P";
            if (name.Contains("wood")) return name.Contains("wet") ? "W" : "L";
            if (name.Contains("fish")) return "Fi";
            return "?";
        }

        internal Pin Read(object spawner, int x, int y)
        {
            // Keep our own auditor. Resetting InventoryAuditor.Global while
            // the HUD counts food is a good way to start a tiny panic.
            if (auditor == null)
            {
                var type = spawner.GetType().Assembly.GetType("InventoryAuditor",true);
                auditor = Activator.CreateInstance(type);
                reset = type.GetMethod("Reset");
                count = spawner.GetType().GetMethod("CountItems",new[]{type});
            }
            reset.Invoke(auditor,null);
            count.Invoke(spawner,new[]{auditor});
            var entries = (IEnumerable)auditor.GetType().GetProperty("CountedItems").GetValue(auditor);
            var pin = new Pin { X=x, Y=y };
            int most = 0;
            foreach (var entry in entries)
            {
                // Reset retains previously seen entries with zero counts.
                int amount = (int)Field(entry,"UnreservedCount") + (int)Field(entry,"ReservedCount");
                if (amount <= 0) continue;
                var props = Field(entry,"ItemProperties");
                string title = (string)AccessTools.Property(props.GetType(),"LocalizedName").GetValue(props);
                string asset = (props as UnityEngine.Object)?.name;
                if (string.IsNullOrWhiteSpace(title)) title = asset ?? "Resource";
                string id = (title+" "+asset).ToLowerInvariant();
                bool polluted = (int)Field(props,"ConsumptionPollution")>0 ||
                    (float)Field(props,"SalvagePollution")>0 || (id.Contains("polluted") && !id.Contains("unpolluted") && !id.Contains("nonpolluted"));
                pin.Polluted |= polluted;
                if (most < amount) { pin.Code = Code(id); most = amount; }
                if (pin.Description != null) pin.Description += "\n";
                pin.Description += title + " × " + amount + (polluted ? " · Polluted" : " · Clean");
            }
            return most == 0 ? null : pin;
        }
    }
}
