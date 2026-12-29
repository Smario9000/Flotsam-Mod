using System;
using System.Collections.Generic;
using System.Reflection;

namespace FlotsamMod
{
    // Inspect the loaded definitions before selecting a new item ID.
    // No assets, tag caches, inventories or saves are mutated here.
    internal sealed class ItemCatalog
    {
        private readonly Dictionary<int,object> items=new Dictionary<int,object>();
        internal int Count => items.Count;
        internal int RepeatedIds { get; private set; }
        internal int Missing { get; private set; }

        internal object Resolve(int id)
        {
            if (!items.TryGetValue(id,out var item) || item==null)
                throw new InvalidOperationException("Missing or ambiguous item ID "+id);
            return item;
        }

        internal static ItemCatalog Read(Assembly game)
        {
            var settings=game.GetType("GameManager",true).GetProperty("Settings").GetValue(null);
            if (settings==null) return null;
            var config=settings.GetType().GetField("ItemSettings").GetValue(settings);
            if (config==null) return null;
            var definitions=config.GetType().GetField("ItemProperties").GetValue(config) as Array;
            if (definitions==null || definitions.Length==0) return null;
            var id=game.GetType("ItemProperties",true).GetProperty("Id");
            var result=new ItemCatalog();
            foreach (var definition in definitions)
            {
                if (definition==null) { result.Missing++; continue; }
                int key=(int)id.GetValue(definition);
                if (result.items.ContainsKey(key))
                {
                    result.RepeatedIds++;
                    result.items[key]=null;
                }
                else result.items.Add(key,definition);
            }
            return result;
        }
    }
}
