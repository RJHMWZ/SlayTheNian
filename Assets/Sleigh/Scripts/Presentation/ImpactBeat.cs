using UnityEngine;
using Fx = Sleigh.FestivalBattleEffects.Style;

namespace Sleigh
{
    // One value per contact, derived exclusively from the recorded sequence.
    // The simulation may already be a turn ahead of what is on screen.
    public struct ImpactBeat
    {
        public Fx ink;
        public int order, contactIndex, nextIndex;
        public int loss, absorbed;
        public bool area, first, last, final, heavy, lethal, broken, blocked;
        public float force, side;
        public bool Follow => order > 0;
        public bool Middle => nextIndex >= 0 && !area;
        public bool ContinueWave => area && !last;
        public float Pitch => final ? .87f : Mathf.Min(1.22f, (heavy ? .91f : 1) + order * .072f);
        public float Hold => (blocked ? .022f : lethal ? .091f : heavy ? .069f : .033f)
            * (ContinueWave ? .44f : Middle ? .72f : 1);
        public float Flight => (area ? .12f : ink == Fx.Lightning ? .205f : ink == Fx.Venom ? .165f : ink == Fx.Pierce ? .069f : ink == Fx.Frost || ink == Fx.Seal ? .154f : .104f)
            * (Follow && !final ? .78f : 1);
        public float Pace => area ? Follow ? .60f : 1 : !Follow ? 1 : final ? .87f : Mathf.Max(.45f, .74f - .1f * order);

        static int Next(BattleCue[] cues, int index)
        {
            for (int j = index + 1; j < cues.Length; j++)
            {
                switch (cues[j].kind)
                {
                    case "attack": return cues[j].unit == cues[index].unit ? j : -1;
                    case "hit": case "blocked": case "wrapBreak": case "death":
                    case "ready": case "cookies": case "say": case "draw": case "energy":
                    case "heal": case "shuffle": break;
                    default: return -1;
                }
            }
            return -1;
        }
        public static ImpactBeat Read(BattleCue[] cues, int index, ImpactBeat previous, Fx ink, bool weight)
        {
            var start = cues[index];
            int next = Next(cues, index), contact = -1;
            for (int j = index + 1; j < (next < 0 ? cues.Length : next); j++)
            {
                var item = cues[j];
                if (item.kind == "attack") break;
                if (item.unit == start.target && (item.kind == "hit" || item.kind == "blocked"))
                { contact = j; break; }
            }
            bool linked = index != 0 && previous.nextIndex == index;
            int order = linked ? previous.order + 1 : 0;
            bool area = start.wave >= 0;
            bool end = !area || next < 0 || cues[next].wave != start.wave;
            bool finale = next < 0 && (area ? start.wave > 0 : order > 0);
            float side = start.frame.IsPlayer || start.frame.Charmed ? 1 : -1;
            var beat = Contact(contact < 0 ? null : cues[contact], ink, side, weight, finale);
            beat.first = !area || !linked || previous.last;
            beat.last = end; beat.area = area;
            beat.order = order; beat.nextIndex = next; beat.contactIndex = contact;
            return beat;
        }
        public static ImpactBeat Contact(BattleCue result, Fx ink, float side, bool weight = false, bool final = false)
        {
            int loss = result?.n ?? 0, absorbed = result?.absorbed ?? 0;
            var target = result?.frame;
            bool blocked = result?.kind == "blocked";
            bool broken = absorbed > 0 && target != null && target.Block == 0;
            bool lethal = loss > 0 && target != null && target.Hp <= 0;
            bool exposed = target != null && target.S("brittle") > 0;
            bool heavy = weight || ink == Fx.Gong || loss + absorbed >= 14 || final || lethal;
            float force = .55f + Mathf.Min(28, loss + absorbed * .45f) * .031f
                + (heavy ? .21f : 0) + (exposed ? .09f : 0) + (broken ? .12f : 0) + (final ? .21f : 0);
            return new ImpactBeat
            {
                ink = ink, side = side, loss = loss, absorbed = absorbed, nextIndex = -1, contactIndex = -1,
                blocked = blocked, broken = broken, heavy = heavy, final = final, lethal = lethal,
                first = true, last = true, force = Mathf.Clamp(force * (blocked ? .64f : 1), .45f, 1.78f)
            };
        }
    }
}
