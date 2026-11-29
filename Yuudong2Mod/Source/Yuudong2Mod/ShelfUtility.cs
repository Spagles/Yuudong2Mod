using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yuudong2Mod
{
    // 선반 기능 두 개(이동 감속 제거, 보관 제한 제거)가 어떤 보관 가구에 걸리는지 정한다.
    // 정의를 다 읽은 뒤(부모 정의에서 물려받은 값까지 채워진 뒤) 고르므로, Neat Storage처럼 선반 태그를 부모에서 물려받는 가구도 찾는다.
    public static class ShelfUtility
    {
        public const string ShelfGroupTag = "Shelf";

        private static readonly System.Type AdaptiveStorageClass = HarmonyLib.AccessTools.TypeByName("AdaptiveStorage.ThingClass");

        // 우리 모드의 Gloomy 선반. 선반 태그가 없어 따로 적는다.
        private static readonly HashSet<string> GloomyShelves = new HashSet<string> { "GL_Shelf", "GL_Small_Shelf" };

        // Neat Storage(Adaptive Storage Framework) 가구 중 일반 보관용. 무기 거치대·옷걸이·금고처럼 받는 물건이 정해진 전용 가구는 넣지 않는다.
        private static readonly HashSet<string> AdaptiveGeneralStorage = new HashSet<string>
        {
            "sbz_DisplayShelf", "sbz_TwoTierDisplayShelf", "sbz_SmallDisplayShelf", "sbz_OpenShelf", "sbz_TallDisplayShelf", "sbz_NarrowTallDisplayShelf",
            "sbz_TallCrate", "sbz_Crate", "sbz_MidCrate", "sbz_SmallCrate", "sbz_Pallet", "sbz_HalfPallet", "sbz_MiniPallet",
        };

        public static bool IsAdaptiveStorage(ThingDef def)
        {
            return AdaptiveStorageClass != null && def.thingClass != null && AdaptiveStorageClass.IsAssignableFrom(def.thingClass);
        }

        private static bool IsStorage(ThingDef def)
        {
            return def.building != null && def.thingClass != null && typeof(Building_Storage).IsAssignableFrom(def.thingClass);
        }

        // 선반 묶음에 드는 보관 가구(바닐라 선반, 다른 모드 선반, Neat Storage 가구 전부)와 Gloomy 선반.
        public static bool IsShelfLike(ThingDef def)
        {
            return IsStorage(def) && (def.building.storageGroupTag == ShelfGroupTag || GloomyShelves.Contains(def.defName));
        }

        // 보관 제한 제거 대상: 선반 묶음 가구 중 Neat Storage 가구는 일반 보관용만.
        public static bool AcceptsAll(ThingDef def)
        {
            return IsShelfLike(def) && (!IsAdaptiveStorage(def) || AdaptiveGeneralStorage.Contains(def.defName));
        }

        public static List<ThingDef> NoSlowdownTargets()
        {
            return DefDatabase<ThingDef>.AllDefsListForReading.Where(d => IsShelfLike(d) && d.passability == Traversability.PassThroughOnly).ToList();
        }

        public static List<ThingDef> AcceptAllTargets()
        {
            return DefDatabase<ThingDef>.AllDefsListForReading.Where(d => AcceptsAll(d) && d.building.fixedStorageSettings?.filter != null).ToList();
        }

        // 지나갈 때 느려지지 않고, 소집한 폰이 그 위에 설 수 있다. 원래 지나갈 수 없게 만든 가구는 건드리지 않는다.
        public static void RemoveShelfPathCosts()
        {
            foreach (ThingDef def in NoSlowdownTargets())
            {
                def.pathCost = 0;
                def.pathCostIgnoreRepeat = false;
                def.passability = Traversability.Standable;
            }
        }

        // 비축 구역처럼 보관할 수 있는 물건을 모두 받는다(덩어리, 식물, 포장된 가구, 폐기물팩, 큰 시체 포함). 받을 물건은 가구의 보관 설정에서 고른다.
        public static void AcceptEverything()
        {
            foreach (ThingDef def in AcceptAllTargets())
            {
                ThingFilter filter = def.building.fixedStorageSettings.filter;
                filter.SetAllow(ThingCategoryDefOf.Root, true);
                foreach (SpecialThingFilterDef special in DefDatabase<SpecialThingFilterDef>.AllDefsListForReading)
                {
                    filter.SetAllow(special, true);
                }
            }
        }
    }
}
