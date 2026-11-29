using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Yuudong2Mod.SurgeryManager
{
    // 재료 칸을 누르면 부족한 부품을 작업대에서 만들게 한다.
    // 누를 때마다 새 지시서를 만들면 작업대가 지저분해지므로, 그 물건을 만드는 지시서가 이미 맵에 있으면 그것을 고쳐 쓴다.
    // 새로 만들 때는 "목표 개수까지" 지시서 하나를 만든다. 개수가 차면 멈추고, 계획이 늘어 다시 누르면 목표만 올린다.
    public static class SurgeryCrafting
    {
        public enum Outcome
        {
            Created,
            Raised,
            Resumed,
            AlreadyEnough,
            NoRecipe,
            NoBench,
        }

        public struct Result
        {
            public Outcome outcome;
            public Bill_Production bill;
            public Building bench;
        }

        public static IEnumerable<RecipeDef> RecipesMaking(ThingDef item)
        {
            return DefDatabase<RecipeDef>.AllDefsListForReading.Where(r => r.products != null && r.products.Any(p => p.thingDef == item) && !r.IsSurgery);
        }

        private static IEnumerable<Building> Benches(Map map)
        {
            return map.listerBuildings.allBuildingsColonist.Where(b => b.Spawned && b is IBillGiver giver && giver.BillStack != null);
        }

        // 그 물건을 만드는 지시서. 맵의 작업대 어디든 이미 있으면 그것을 쓴다.
        public static Bill_Production ExistingBill(Map map, ThingDef item, out Building bench)
        {
            foreach (Building b in Benches(map))
            {
                foreach (Bill bill in ((IBillGiver)b).BillStack.Bills)
                {
                    if (bill is Bill_Production production && !production.deleted && production.recipe.products != null && production.recipe.products.Any(p => p.thingDef == item))
                    {
                        bench = b;
                        return production;
                    }
                }
            }
            bench = null;
            return null;
        }

        // 한 번에 여러 개를 만드는 레시피도 있어, 모자란 개수를 채우는 제작 횟수로 바꾼다.
        private static int CraftsFor(RecipeDef recipe, ThingDef item, int missing)
        {
            int perCraft = recipe.products.FirstOrDefault(p => p.thingDef == item)?.count ?? 1;
            return missing <= 0 ? 0 : (missing + perCraft - 1) / System.Math.Max(1, perCraft);
        }

        public static Result Order(Map map, ThingDef item, int target)
        {
            Bill_Production existing = ExistingBill(map, item, out Building existingBench);
            if (existing != null)
            {
                bool resumed = existing.suspended || existing.paused;
                existing.suspended = false;
                existing.paused = false;
                bool raised = false;
                if (existing.repeatMode == BillRepeatModeDefOf.TargetCount && existing.targetCount < target)
                {
                    existing.targetCount = target;
                    raised = true;
                }
                else if (existing.repeatMode == BillRepeatModeDefOf.RepeatCount)
                {
                    int crafts = CraftsFor(existing.recipe, item, target - SurgeryPlanner.CountOnMap(map, item));
                    if (existing.repeatCount < crafts)
                    {
                        existing.repeatCount = crafts;
                        raised = true;
                    }
                }
                Outcome outcome = raised ? Outcome.Raised : resumed ? Outcome.Resumed : Outcome.AlreadyEnough;
                return new Result { outcome = outcome, bill = existing, bench = existingBench };
            }

            List<RecipeDef> recipes = RecipesMaking(item).Where(r => r.AvailableNow).ToList();
            if (recipes.Count == 0)
            {
                return new Result { outcome = Outcome.NoRecipe };
            }

            // 그 레시피를 쓰는 작업대 중 지시서가 적은 곳.
            Building bench = null;
            RecipeDef recipe = null;
            foreach (Building b in Benches(map).OrderBy(b => ((IBillGiver)b).BillStack.Count))
            {
                recipe = recipes.FirstOrDefault(r => b.def.AllRecipes.Contains(r));
                if (recipe != null)
                {
                    bench = b;
                    break;
                }
            }
            if (bench == null)
            {
                return new Result { outcome = Outcome.NoBench };
            }

            Bill_Production created = (Bill_Production)recipe.MakeNewBill();
            if (recipe.WorkerCounter.CanCountProducts(created))
            {
                created.repeatMode = BillRepeatModeDefOf.TargetCount;
                created.targetCount = target;
            }
            else
            {
                created.repeatMode = BillRepeatModeDefOf.RepeatCount;
                created.repeatCount = System.Math.Max(1, CraftsFor(recipe, item, target - SurgeryPlanner.CountOnMap(map, item)));
            }
            ((IBillGiver)bench).BillStack.AddBill(created);
            return new Result { outcome = Outcome.Created, bill = created, bench = bench };
        }
    }
}
