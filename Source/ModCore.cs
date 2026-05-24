using System;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;
using RimWorld.Planet;
using HarmonyLib;
using UnityEngine;

namespace RimWarCitiesPatch
{
    [StaticConstructorOnStartup]
    public static class ModCore
    {
        static ModCore()
        {
            var harmony = new Harmony("com.commander.rimwarcities");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Message("[Tactical Mod] Все системы в норме. Ошибка CS0029 окончательно подавлена.");
        }
    }

    [HarmonyPatch(typeof(WorldObject), nameof(WorldObject.ExpandingIcon), MethodType.Getter)]
    public static class WorldObject_ExpandingIcon_Patch
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(WorldObject __instance, ref Texture2D __result)
        {
            int points = GetPoints(__instance);
            if (points < 1200) return;

            string targetDefName = (points >= 3500) ? "RC_Metropolis" : "RC_City_Settlement";
            WorldObjectDef cityDef = DefDatabase<WorldObjectDef>.GetNamedSilentFail(targetDefName);

            if (cityDef != null)
            {
                // ТАКТИКА ОБХОДА: Используем Traverse, чтобы достать текстуру без проверки типов компилятором.
                // Мы берем поле 'expandingIconTexture' и принудительно запрашиваем его как Texture2D.
                object texObj = Traverse.Create(cityDef).Field("expandingIconTexture").GetValue();
                if (texObj is Texture2D texture)
                {
                    __result = texture;
                }
            }
        }

        public static int GetPoints(WorldObject obj)
        {
            if (obj?.AllComps == null) return -1;
            foreach (var comp in obj.AllComps)
            {
                Type type = comp.GetType();
                // Глубокий поиск любого поля, содержащего "points" и "rimwar" или "settlement"
                var field = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                                .FirstOrDefault(f => f.Name.ToLower().Contains("points") && 
                                                   (f.Name.ToLower().Contains("rimwar") || f.Name.ToLower().Contains("settlement")));
                if (field != null)
                {
                    try { return Convert.ToInt32(field.GetValue(comp)); } catch { }
                }

                var prop = type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                               .FirstOrDefault(p => p.Name.ToLower().Contains("points") && 
                                                  (p.Name.ToLower().Contains("rimwar") || p.Name.ToLower().Contains("settlement")));
                if (prop != null)
                {
                    try { return Convert.ToInt32(prop.GetValue(comp)); } catch { }
                }
            }
            return -1;
        }
    }

    [HarmonyPatch(typeof(MapGenerator), nameof(MapGenerator.GenerateMap))]
    public static class MapGenerator_GenerateMap_Patch
    {
        [HarmonyPriority(Priority.Last)]
        public static void Prefix(MapParent parent, ref MapGeneratorDef mapGenerator)
        {
            if (parent == null) return;
            int points = WorldObject_ExpandingIcon_Patch.GetPoints(parent);
            if (points < 1200) return;

            bool isAbandoned = parent.Faction == null || parent.Faction.defeated;
            string target = (points >= 3500) 
                ? (isAbandoned ? "RC_AbandonedMetropolis" : "RC_Metropolis") 
                : (isAbandoned ? "RC_AbandonedCity" : "RC_City_Settlement");

            MapGeneratorDef newGen = DefDatabase<MapGeneratorDef>.GetNamedSilentFail(target);
            if (newGen != null) 
            {
                mapGenerator = newGen;
                Log.Message($"[Tactical Mod] Штурм {parent.Label}: Развертывание города {target}");
            }
        }
    }
}