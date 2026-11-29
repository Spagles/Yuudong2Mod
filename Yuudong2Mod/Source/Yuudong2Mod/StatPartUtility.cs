using RimWorld;
using Verse;

namespace Yuudong2Mod
{
    public static class StatPartUtility
    {
        // 게임은 시작할 때 부가 규칙이 없는 능력치를 "바뀌지 않음"으로 표시하고, 물건마다 처음 계산한 값을 계속 쓴다.
        // 나중에 규칙을 붙이면 그 표시를 풀어야 규칙이 반영된다.
        public static void Add(StatDef stat, StatPart part)
        {
            stat.parts = stat.parts ?? new System.Collections.Generic.List<StatPart>();
            if (stat.parts.Exists(p => p.GetType() == part.GetType()))
            {
                return;
            }
            part.parentStat = stat;
            stat.parts.Add(part);
            if (stat.immutable)
            {
                stat.immutable = false;
                stat.Worker.SetCacheability(false);
            }
        }
    }
}
