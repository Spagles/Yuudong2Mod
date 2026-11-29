using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Yuudong2Mod
{
    // 품질이 최대 내구도를 바꾼다. 보통은 그대로이고, 한 단계 오르거나 내릴 때마다 정한 비율만큼 늘거나 준다.
    // 최대 내구도가 바뀌면 남은 내구도도 같은 비율로 맞춰서, 새 물건은 가득 찬 채로, 상한 물건은 상한 정도 그대로 둔다.
    public static class QualityDurabilityUtility
    {
        public const int MaxStepPercent = 50;

        public static bool Active => Yuudong2Mod.AppliedFeatures.Contains(Features.QualityDurability);

        // 지금 적용되어야 하는 한 단계당 비율(%). 기능이 꺼져 있으면 0이다.
        public static int EffectiveStep => Active ? Mathf.Clamp(Yuudong2Settings.Current.qualityDurabilityStep, 0, MaxStepPercent) : 0;

        public static float Factor(QualityCategory quality, int stepPercent)
        {
            return Mathf.Max(0.1f, 1f + stepPercent / 100f * ((int)quality - (int)QualityCategory.Normal));
        }

        public static void AddStatPart()
        {
            StatPartUtility.Add(StatDefOf.MaxHitPoints, new StatPart_QualityDurability());
        }

        public static void Rescale(Thing thing, float oldFactor, float newFactor)
        {
            if (!thing.def.useHitPoints || Mathf.Approximately(oldFactor, newFactor))
            {
                return;
            }
            // 최대 내구도는 200이 넘으면 5 단위로 반올림되므로, 비율로 맞춘 값이 새 최대값을 살짝 넘을 수 있다.
            int max = Mathf.RoundToInt(thing.GetStatValue(StatDefOf.MaxHitPoints));
            thing.HitPoints = Mathf.Clamp(Mathf.RoundToInt(thing.HitPoints * newFactor / oldFactor), 1, Mathf.Max(1, max));
        }

        // 비율을 바꾸거나 기능을 켜고 끈 뒤, 품질 있는 모든 물건의 남은 내구도를 새 최대값에 맞춘다.
        public static int RescaleAll(int oldStep, int newStep)
        {
            HashSet<Thing> seen = new HashSet<Thing>();
            List<Thing> things = new List<Thing>();
            void Visit(IThingHolder holder)
            {
                ThingOwnerUtility.GetAllThingsRecursively(holder, things, false);
                foreach (Thing thing in things)
                {
                    if (seen.Add(thing) && thing.TryGetQuality(out QualityCategory quality))
                    {
                        Rescale(thing, Factor(quality, oldStep), Factor(quality, newStep));
                    }
                }
            }
            foreach (Map map in Find.Maps)
            {
                Visit(map);
            }
            Visit(Find.World);
            foreach (Pawn pawn in Find.WorldPawns.AllPawnsAliveOrDead)
            {
                Visit(pawn);
            }
            return seen.Count;
        }

        public static void DrawSettings(Rect rect, Yuudong2Settings s)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(rect);
            listing.Label("Yuudong2.QualityDurability.Step".Translate(s.qualityDurabilityStep), -1f, "Yuudong2.QualityDurability.Step.Desc".Translate());
            s.qualityDurabilityStep = Mathf.RoundToInt(listing.Slider(s.qualityDurabilityStep, 0f, MaxStepPercent));
            string line = string.Join("  ", new[] { QualityCategory.Awful, QualityCategory.Poor, QualityCategory.Normal, QualityCategory.Good, QualityCategory.Excellent, QualityCategory.Masterwork, QualityCategory.Legendary }
                .Select(q => $"{q.GetLabel()} x{Factor(q, s.qualityDurabilityStep):0.##}"));
            listing.Label(line);
            listing.End();
        }
    }

    public class StatPart_QualityDurability : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.HasThing && req.Thing.TryGetQuality(out QualityCategory quality))
            {
                val *= QualityDurabilityUtility.Factor(quality, QualityDurabilityUtility.EffectiveStep);
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.HasThing && req.Thing.TryGetQuality(out QualityCategory quality))
            {
                float factor = QualityDurabilityUtility.Factor(quality, QualityDurabilityUtility.EffectiveStep);
                if (!Mathf.Approximately(factor, 1f))
                {
                    return "Yuudong2.QualityDurability.Explanation".Translate(quality.GetLabel(), factor.ToStringByStyle(ToStringStyle.FloatMaxTwo));
                }
            }
            return null;
        }
    }

    // 맞춰 둔 비율을 저장해 두고, 설정이 바뀌었거나 기능을 켜고 끈 채로 불러오면 남은 내구도를 다시 맞춘다. 기능이 꺼져 있어도 돌아서 되돌린다.
    public class GameComponent_QualityDurability : GameComponent
    {
        private const int CheckInterval = 250;

        private int appliedStep;

        public GameComponent_QualityDurability(Game game)
        {
        }

        public override void LoadedGame()
        {
            Sync();
        }

        public override void StartedNewGame()
        {
            appliedStep = QualityDurabilityUtility.EffectiveStep;
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % CheckInterval == 0)
            {
                Sync();
            }
        }

        public void Sync()
        {
            int step = QualityDurabilityUtility.EffectiveStep;
            if (step != appliedStep)
            {
                QualityDurabilityUtility.RescaleAll(appliedStep, step);
                appliedStep = step;
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref appliedStep, "appliedStep", 0);
        }
    }

    // 물건은 품질이 정해지기 전에(가장 낮은 품질로) 내구도가 가득 찬다. 품질이 정해지거나 바뀌면 남은 내구도를 새 최대값 비율에 맞춘다.
    [HarmonyPatchCategory(Features.QualityDurability)]
    [HarmonyPatch(typeof(CompQuality), nameof(CompQuality.SetQuality))]
    internal static class CompQuality_SetQuality_QualityDurability_Patch
    {
        private static void Prefix(CompQuality __instance, out QualityCategory __state)
        {
            __state = __instance.Quality;
        }

        private static void Postfix(CompQuality __instance, QualityCategory __state)
        {
            int step = QualityDurabilityUtility.EffectiveStep;
            QualityDurabilityUtility.Rescale(__instance.parent, QualityDurabilityUtility.Factor(__state, step), QualityDurabilityUtility.Factor(__instance.Quality, step));
        }
    }
}
