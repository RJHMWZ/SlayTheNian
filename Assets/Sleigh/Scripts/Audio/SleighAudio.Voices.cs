using System.Collections.Generic;
using UnityEngine;

namespace Sleigh
{
    public sealed partial class SleighAudio
    {
        // These are budgets, not separate sets of AudioSources. Quiet sounds
        // borrow idle voices and give way to higher priority transients.
        public const int MaxEffects = 10;
        enum Bus { Detail, Cards, Combat, Accent, Signal }
        static readonly int[] Limits = { 2, 4, 6, 3, 2 };

        sealed class Cue
        {
            public readonly SleighAudioBank.Effect effect;
            public readonly Bus bus;
            public readonly int priority;
            public readonly float level;
            public int previous = -1;
            public double last = double.NegativeInfinity;

            public Cue(SleighAudioBank.Effect effect)
            {
                this.effect = effect;
                level = 1;
                switch (effect.id)
                {
                    case "type": case "fire": case "tick": case "count":
                    case "hover": case "heartbeat": case "cardHover":
                        bus = Bus.Detail; priority = 1; break;
                    case "click": case "toggle": case "error":
                        bus = Bus.Detail; priority = 3; break;
                    case "draw": case "discard": case "seat": case "page":
                        bus = Bus.Cards; priority = effect.id == "seat" ? 1 : 2; break;
                    case "pick": case "grab": case "burn": case "shuffle": case "unwrap":
                        bus = Bus.Cards; priority = 3; break;
                    case "play": case "spend":
                        bus = Bus.Cards; priority = 5; break;
                    case "windup": case "whoosh": case "whiff": case "pop": case "edge": case "spark":
                    case "thud": case "clink": case "firecracker":
                        bus = Bus.Combat; priority = 3; break;
                    case "blockHit": case "hit": case "hurt": case "shatter": case "crit":
                        bus = Bus.Combat; priority = 7; break;
                    case "bossLand": case "bossRise": case "bossFall": case "transform":
                    case "win": case "lose": case "rare": case "relic":
                        bus = Bus.Signal; priority = 8; break;
                    default:
                        bus = Bus.Accent; priority = 5; break;
                }
                switch (effect.id)
                {
                    case "win": case "lose": level = .58f; break;
                    case "heartbeat": level = .58f; break;
                    case "type": case "click": case "hover": level = .76f; break;
                    case "draw": case "discard": level = .58f; break;
                    case "shuffle": level = .75f; break;
                    case "hit": case "hurt": level = 1.37f; break;
                    case "shatter": case "crit": case "death": level = 1.17f; break;
                    case "coin": case "rare": case "spend": level = 1.19f; break;
                    case "whoosh": case "windup": level = 1.09f; break;
                }
            }
        }
        struct Voice
        {
            public Cue cue;
            public int frame;
            public double start;
            public float gain;
        }
        Voice[] voices;
        readonly Dictionary<string, Cue> effects = new Dictionary<string, Cue>(72);
        // Sound must not advance an encounter, visual or deck random stream.
        readonly System.Random variation = new System.Random();
        float Jitter(float radius) => (float)(variation.NextDouble() * 2 - 1) * radius;

        int SelectTake(Cue cue, int value)
        {
            int count = cue.effect.clips.Length;
            switch (cue.effect.id)
            {
                case "play": case "cardHover": return Mathf.Max(0, value) % count;
                case "hit": return Mathf.Min(count - 1, value <= 3 ? 0 : value <= 9 ? 1 : value <= 18 ? 2 : 3);
                case "bell": return Mathf.Min(count - 1, value == 79 ? 0 : value == 96 ? 2 : 1);
            }
            if (count <= 1) return 0;
            if (cue.previous < 0) return variation.Next(count);
            int take = variation.Next(count - 1);
            return take >= cue.previous ? take + 1 : take;
        }
        int Weaker(int a, int b)
        {
            if (a < 0) return b;
            int priority = voices[a].cue.priority - voices[b].cue.priority;
            return priority > 0 || priority == 0 && voices[b].start < voices[a].start ? b : a;
        }
        int Reserve(Cue cue, int frame)
        {
            int free = -1, weakest = -1, local = -1, count = 0;
            for (int i = 0; i < voices.Length; i++)
            {
                ref Voice v = ref voices[i];
                if (v.cue == null || v.frame != frame && !effectVoices[i].isPlaying)
                {
                    if (free < 0) free = i;
                    continue;
                }
                weakest = Weaker(weakest, i);
                if (v.cue.bus != cue.bus) continue;
                local = Weaker(local, i);
                count++;
            }
            int candidate = count >= Limits[(int)cue.bus] ? local : free >= 0 ? free : weakest;
            if (candidate < 0 || candidate == free) return candidate;
            ref Voice old = ref voices[candidate];
            if (old.cue.priority > cue.priority || old.frame == frame && old.cue.priority == cue.priority) return -1;
            return candidate;
        }
        public void Play(string name, int value = 0) => PlayEffect(name, value, 1, 1);
        void PlayEffect(string name, int value, float pitch, float gain)
        {
            if (!Application.isPlaying || !enabled || mute || appliedEffects <= 0 || string.IsNullOrEmpty(name)) return;
            switch (name)
            {
                case "gift": name = "play"; break; case "blocked": name = "blockHit"; break;
                case "cookies": name = "coin"; break; case "victory": name = "win"; break; case "defeat": name = "lose"; break;
                case "attack": name = "windup"; break; case "cast": name = "buff"; break; case "ready": name = "spirit"; break;
                case "soft": name = "charm"; break; case "pips": name = "pop"; break;
            }
            if (!effects.TryGetValue(name, out var cue) || cue.effect.clips.Length == 0) return;
            double now = AudioSettings.dspTime;
            if (now >= cue.last && now - cue.last < cue.effect.gateSeconds) return;
            int frame = Time.frameCount;
            int index = Reserve(cue, frame);
            if (index < 0) return;
            int take = SelectTake(cue, value);
            var clip = cue.effect.clips[take];
            if (!clip) return;
            cue.previous = take; cue.last = now;
            if (cue.bus != Bus.Signal)
            {
                bool tuned = name == "play" || name == "cardHover" || name == "bell" || cue.bus == Bus.Accent;
                pitch *= 1 + Jitter(tuned ? .007f : .037f);
                gain *= 1 + Jitter(.062f);
            }
            var source = effectVoices[index];
            voices[index] = new Voice { cue = cue, frame = frame, start = now, gain = gain * cue.level };
            source.Stop(); source.loop = false; source.pitch = pitch;
            source.volume = Mathf.Min(1, appliedEffects * voices[index].gain);
            source.clip = clip;
            source.Play();
            switch (name)
            {
                case "crit": case "shatter": Emphasize(.71f, .105f); break;
                case "bossRise": case "bossLand": case "bossFall": Emphasize(.48f, .42f); break;
                case "win": case "lose": Emphasize(.42f, name == "win" ? 3.1f : 2.7f); break;
                case "relic": case "rare": Emphasize(.68f, .33f); break;
            }
        }
    }
}
