using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace FlotsamMod
{
    internal static class PlazaPlacement
    {
        static readonly ConditionalWeakTable<object,object> rectangles=new ConditionalWeakTable<object,object>();
        static Func<object,bool> registered;
        static MethodInfo properties,width,height,depth;

        internal static void Install(HarmonyLib.Harmony h, Assembly game, Func<object,bool> isRegistered, Action<string> log=null)
        {
            registered=isRegistered;
            report=log;
            Type grid=game.GetType("DecorationSlots",true);
            Type item=game.GetType("DecorationProperties",true);
            MethodInfo Getter(Type t,string name) => AccessTools.PropertyGetter(t,name)
                ?? throw new MissingMemberException(t.Name,name);
            properties=Getter(game.GetType("Buildable",true),"Properties");
            width=Getter(grid,"Width");
            height=Getter(grid,"Height");
            depth=Getter(item,"Depth");
            itemWidth=Getter(item,"Width");
            var cursor=game.GetType("DecorationCursorProperties",true);
            FieldInfo CursorField(string key) => AccessTools.Field(cursor,key)
                ?? throw new MissingFieldException(cursor.Name,key);
            cursorTurn=CursorField("_turn");
            cursorRotation=CursorField("_rotation");
            cursorItem=CursorField("_decorationProperties");
            toRotation=AccessTools.DeclaredMethod(item,"TurnToRotation",new[]{cursorTurn.FieldType});
            if(toRotation==null || toRotation.ReturnType!=cursorRotation.FieldType ||
               Enum.GetUnderlyingType(cursorTurn.FieldType)!=typeof(int))
                throw new InvalidOperationException("Unexpected cursor rotation API");
            h.Patch(AccessTools.DeclaredMethod(cursor,"TryReturnClosestAvailableSlots"),
                postfix:new HarmonyMethod(typeof(PlazaPlacement),nameof(AlignWinner)),
                transpiler:new HarmonyMethod(typeof(PlazaPlacement),nameof(Search)));
            h.Patch(AccessTools.DeclaredMethod(grid,"Initialize"),
                postfix:new HarmonyMethod(typeof(PlazaPlacement),nameof(Track)));
            foreach(var method in new[]{
                AccessTools.DeclaredMethod(grid,"ReturnCanPlaceDecoration"),
                AccessTools.DeclaredMethod(item,"ReturnCanPlaceOnSlots"),
                AccessTools.DeclaredMethod(item,"ReturnCanPlaceOnSlot")})
                h.Patch(method,transpiler:new HarmonyMethod(typeof(PlazaPlacement),nameof(AllowRotation)));
        }

        static FieldInfo cursorTurn,cursorItem,cursorRotation;
        static MethodInfo itemWidth,toRotation;
        static Action<string> report;
        static readonly HashSet<int> reported=new HashSet<int>();
        static void Trace(int stage,int w,int d,int columns,int rows,int turn)
        {
            if(report==null || !reported.Add((((stage*16+w)*16+d)*16+columns)*16+rows)) return;
            report($"Plaza cursor {(stage==0?"candidate":"snap")} • item {w}x{d}, grid {columns}x{rows}, turn {turn*90} degrees");
        }

        // Called for each candidate in the native nearest-slot search. Leave the
        // cursor itself alone until the game has picked an in-range winner.
        static int Aim(int turn,object grid,object item) => Resolve(turn,grid,item,0);

        static int Resolve(int turn,object grid,object item,int stage)
        {
            if(grid==null || !rectangles.TryGetValue(grid,out _)) return turn;
            int w=(int)itemWidth.Invoke(item,null), d=(int)depth.Invoke(item,null);
            if(w==1 && d==1) return turn;
            int x=(turn&1)==0?w:d, y=(turn&1)==0?d:w;
            int columns=(int)width.Invoke(grid,null), rows=(int)height.Invoke(grid,null);
            if((x>columns || y>rows) && y<=columns && x<=rows) turn=(turn+1)&3;
            Trace(stage,w,d,columns,rows,turn);
            return turn;
        }

        // __0 is the winning out DecorationSlots. Update both the preview
        // quaternion and the turn used by AddDecoration in the same frame.
        static void AlignWinner(object __instance,object __0,bool __result)
        {
            if(!__result || __0==null || !rectangles.TryGetValue(__0,out _)) return;
            var item=cursorItem.GetValue(__instance);
            int old=Convert.ToInt32(cursorTurn.GetValue(__instance));
            int next=Resolve(old,__0,item,1);
            if(old==next) return;
            var value=Enum.ToObject(cursorTurn.FieldType,next);
            var rotation=toRotation.Invoke(item,new[]{value});
            cursorRotation.SetValue(__instance,rotation);
            cursorTurn.SetValue(__instance,value);
        }

        static IEnumerable<CodeInstruction> Search(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var locals=__originalMethod.GetMethodBody().LocalVariables;
            int index=-1,reads=0;
            foreach(var local in locals)
            {
                if(local.LocalType!=width.DeclaringType) continue;
                if(index>=0) throw new InvalidOperationException("Ambiguous decoration grid local");
                index=local.LocalIndex;
            }
            if(index<0) throw new InvalidOperationException("Missing decoration grid local");
            foreach(var op in instructions)
            {
                // The game's short branch over the slot search is near its size limit.
                if(op.opcode==OpCodes.Brfalse_S) op.opcode=OpCodes.Brfalse;
                yield return op;
                if(op.opcode!=OpCodes.Ldfld || !Equals(op.operand,cursorTurn)) continue;
                reads++;
                yield return new CodeInstruction(OpCodes.Ldloc,(short)index);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldfld,cursorItem);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PlazaPlacement),nameof(Aim)));
            }
            if(reads!=1) throw new InvalidOperationException("Unexpected cursor turn reads");
        }

        // Initialize runs for new and restored buildings. Do not retain unloaded grids.
        static void Track(object __instance,object __0)
        {
            rectangles.Remove(__instance);
            if(__0!=null && registered(properties.Invoke(__0,null)))
                rectangles.Add(__instance,__instance);
        }

        static int Limit(int w,int h,int d,object grid) =>
            PlazaSize.CandidateWidth(w,h,d,rectangles.TryGetValue(grid,out _));

        // Only the first width read is the early size rejection. The subsequent
        // remainder and division must use the real row stride, even on quarter turns.
        static IEnumerable<CodeInstruction> AllowRotation(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            bool gridFirst=__originalMethod.DeclaringType==width.DeclaringType;
            var grid=gridFirst?OpCodes.Ldarg_0:OpCodes.Ldarg_1;
            var item=gridFirst?OpCodes.Ldarg_1:OpCodes.Ldarg_0;
            int reads=0;
            foreach(var op in instructions)
            {
                yield return op;
                if(!op.Calls(width) || ++reads!=1) continue;
                yield return new CodeInstruction(grid);
                yield return new CodeInstruction(OpCodes.Callvirt,height);
                yield return new CodeInstruction(item);
                yield return new CodeInstruction(OpCodes.Callvirt,depth);
                yield return new CodeInstruction(grid);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(PlazaPlacement),nameof(Limit)));
            }
            if(reads!=(__originalMethod.Name=="ReturnCanPlaceOnSlot"?3:1))
                throw new InvalidOperationException("Unexpected plaza dimensions in "+__originalMethod.Name);
        }
    }
}
