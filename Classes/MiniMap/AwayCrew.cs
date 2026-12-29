using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace FlotsamMod
{
    // Read only live occupants. A reservation or a passenger manifest can
    // include people who have not yet reached the dock.
    internal sealed class AwayCrew
    {
        internal sealed class Pin
        {
            internal float X, Y;
            internal bool Edge, Fishing;
            internal string Description;
            internal int Count;
        }

        private readonly PropertyInfo player, agents, name, mooring, town;
        private readonly FieldInfo vessel, captain, kind;
        private readonly Dictionary<object,Pin> boats = new Dictionary<object,Pin>();
        internal readonly List<Pin> Pins = new List<Pin>();

        internal AwayCrew(Assembly game)
        {
            var community=game.GetType("Community",true);
            var agent=game.GetType("Agent",true);
            var boat=game.GetType("Boat",true);
            player=community.GetProperty("PlayerCommunity");
            agents=community.GetProperty("Agents");
            name=agent.GetProperty("Name");
            vessel=agent.GetField("Boat");
            captain=agent.GetField("IsCaptain");
            kind=boat.GetField("Type");
            mooring=boat.GetProperty("CurrentMooringPoint");
            town=game.GetType("MooringPointBase",true).GetProperty("IsInTown");
            if (player==null || agents==null || name==null || vessel==null || captain==null ||
                kind==null || mooring==null || town==null)
                throw new MissingMemberException("Crew or boat API changed");
        }

        internal void Refresh(float units, Func<object,bool> alive, Func<object,float[]> position)
        {
            Pins.Clear();
            boats.Clear();
            object community=player.GetValue(null);
            if (community==null || !(units>0)) return;
            var list=agents.GetValue(community) as IEnumerable;
            if (list==null) return;
            foreach (object agent in list)
            {
                if (!alive(agent)) continue;
                var boat=vessel.GetValue(agent);
                if (!alive(boat)) continue;
                if (!boats.TryGetValue(boat,out Pin pin))
                {
                    var dock=mooring.GetValue(boat);
                    if (alive(dock) && (bool)town.GetValue(dock)) continue;
                    string type=kind.GetValue(boat).ToString();
                    if (type!="FishingBoat" && type!="SalvagingBoat") continue;
                    // Local horizontal displacement already uses the Townheart's heading.
                    var p=position(boat);
                    double distance=Math.Sqrt((double)p[0]*p[0]+(double)p[1]*p[1]);
                    if (double.IsNaN(distance) || double.IsInfinity(distance)) continue;
                    double divisor=Math.Max(units,distance/98);
                    pin=new Pin {
                        X=(float)(p[0]/divisor), Y=(float)(-p[1]/divisor),
                        Edge=distance>110*units, Fishing=type=="FishingBoat",
                        Description=(type=="FishingBoat"?"Fishing":"Salvage")+" boat · "+
                            distance.ToString("0")+" units from Townheart"
                    };
                    boats.Add(boat,pin);
                    Pins.Add(pin);
                }
                pin.Count++;
                pin.Description+="\n"+((bool)captain.GetValue(agent)?"Captain · ":"Crew · ")+name.GetValue(agent);
            }
            boats.Clear();
        }
    }
}
