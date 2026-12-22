using System.Collections.Generic;
using UnityEngine;

namespace Sleigh
{
    public sealed partial class SleighAudio : MonoBehaviour
    {
        public static SleighAudio Instance;
        public SleighAudioBank bank;
        [Tooltip("Two prebuilt pairs: intro A / loop A / intro B / loop B.")]
        public AudioSource[] musicSources;
        public AudioSource[] effectVoices;
        [Range(0, 1)] public float master = .8f, musicVolume = .45f, effectsVolume = .8f;
        public bool mute;
        readonly Dictionary<string, SleighAudioBank.Song> songs = new Dictionary<string, SleighAudioBank.Song>();
        readonly float[] gains = new float[2], from = new float[2], to = new float[2], fadeTime = new float[2], fadeDuration = new float[2];
        readonly bool[] scheduled = new bool[2];
        string song;
        int channel = -1;
        float accent = 1;
        double accentEnd;
        // Track trims match the measured integrated levels of the five supplied masters.
        static float Trim(string id)
        {
            switch (id)
            {
                case "menu": return .71f;
                case "battle": return .68f;
                case "boss": return .62f;
                case "end": return .83f;
                default: return 1;
            }
        }
        // Retain the saved/default gains. Spread the quiet end over more slider travel.
        static float Level(float slider) => Mathf.Clamp01(slider) * Mathf.Clamp01(slider / .4f);
        float duck = 1, duckTarget = 1;
        float appliedMusicA = float.NaN, appliedMusicB = float.NaN, appliedEffects = float.NaN;
        public string CurrentSong => song;
        public int RuntimeGeneratedClipCount => 0;
        void Awake()
        {
            Instance = this;
            if (!bank) bank = Resources.Load<SleighAudioBank>("Sleigh/Audio/AudioBank");
            if (!bank || musicSources == null || musicSources.Length != 4 || effectVoices == null || effectVoices.Length == 0)
            { Debug.LogError("Sleigh audio was not baked into the scene. Run Sleigh/Bake Scene and Presentation.", this); enabled = false; return; }
            voices = new Voice[Mathf.Min(MaxEffects, effectVoices.Length)];
            foreach (var e in bank.effects) effects[e.id] = new Cue(e);
            foreach (var m in bank.music) songs[m.id] = m;
            master = PlayerPrefs.GetFloat("Sleigh.Master", .8f); musicVolume = PlayerPrefs.GetFloat("Sleigh.Music", .45f);
            effectsVolume = PlayerPrefs.GetFloat("Sleigh.SFX", .8f); mute = PlayerPrefs.GetInt("Sleigh.Mute", 0) != 0;
            foreach (var s in musicSources) Configure(s); foreach (var s in effectVoices) Configure(s); Apply();
        }
        static void Configure(AudioSource s)
        { s.playOnAwake = false; s.spatialBlend = 0; s.dopplerLevel = 0; s.pitch = 1; s.panStereo = 0; }
#if UNITY_EDITOR
        void OnEnable()
        {
            if (!Application.isPlaying || Instance) return;
            // Reloaded scene AudioSources can still hold scheduled clips from the old domain.
            if (musicSources != null) foreach (var source in musicSources) if (source) source.Stop();
            if (effectVoices != null) foreach (var source in effectVoices) if (source) source.Stop();
            song = null; channel = -1; duck = duckTarget = accent = 1; accentEnd = 0;
            appliedMusicA = appliedMusicB = appliedEffects = float.NaN;
            effects.Clear(); songs.Clear();
            for (int i = 0; i < 2; i++)
            { scheduled[i] = false; gains[i] = from[i] = to[i] = fadeTime[i] = fadeDuration[i] = 0; }
            Awake();
        }
#endif
        void OnDestroy() { if (Instance == this) Instance = null; }
        public void Apply()
        {
            PlayerPrefs.SetFloat("Sleigh.Master", master); PlayerPrefs.SetFloat("Sleigh.Music", musicVolume);
            PlayerPrefs.SetFloat("Sleigh.SFX", effectsVolume); PlayerPrefs.SetInt("Sleigh.Mute", mute ? 1 : 0); SetVolumes();
        }
        void SetVolumes()
        {
            if (musicSources == null || musicSources.Length != 4) return;
            float volume = mute ? 0 : Level(master), bed = Level(musicVolume) * volume * duck;
            float musicA = gains[0] * bed, musicB = gains[1] * bed, effectsLevel = volume * Level(effectsVolume);
            if (musicA != appliedMusicA || musicB != appliedMusicB)
            {
                for (int i = 0; i < musicSources.Length; i++) if (musicSources[i]) musicSources[i].volume = i < 2 ? musicA : musicB;
                appliedMusicA = musicA; appliedMusicB = musicB;
            }
            if (effectsLevel != appliedEffects)
            {
                for (int i = 0; i < voices.Length; i++)
                {
                    var source = effectVoices[i];
                    source.volume = Mathf.Min(1, effectsLevel * voices[i].gain);
                    if (effectsLevel <= 0) { source.Stop(); voices[i] = default; }
                }
                if (effectsLevel <= 0) { accent = 1; accentEnd = 0; }
                appliedEffects = effectsLevel;
            }
        }
        void Emphasize(float level, float hold)
        {
            double now = AudioSettings.dspTime;
            if (now < accentEnd && level > accent) return;
            accentEnd = now + hold;
            accent = level;
        }
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < 2; i++)
            {
                fadeTime[i] += dt; gains[i] = Mathf.Lerp(from[i], to[i], fadeDuration[i] <= 0 ? 1 : Mathf.Clamp01(fadeTime[i] / fadeDuration[i]));
                if (scheduled[i] && to[i] == 0 && gains[i] <= 0 && musicSources != null && musicSources.Length == 4)
                { musicSources[i * 2].Stop(); musicSources[i * 2 + 1].Stop(); scheduled[i] = false; }
            }
            // A short impact dip cannot cancel an active phase transition or alter the saved slider.
            if (AudioSettings.dspTime >= accentEnd) accent = 1;
            float target = Mathf.Min(duckTarget, accent);
            duck = Mathf.Lerp(duck, target, 1 - Mathf.Exp((target < duck ? -64 : -5.8f) * dt));
            if (Mathf.Abs(duck - target) < .001f) duck = target;
            SetVolumes();
        }
        void Fade(int group, float target, float seconds)
        { from[group] = gains[group]; to[group] = target; fadeTime[group] = 0; fadeDuration[group] = seconds; }
        public void Duck(float value) => duckTarget = Mathf.Clamp01(value);
        public void Music(string name)
        {
            if (!Application.isPlaying || !enabled || song == name) return;
            if (channel >= 0) Fade(channel, 0, string.IsNullOrEmpty(name) ? .4f : .6f);
            song = name; if (string.IsNullOrEmpty(name) || !songs.TryGetValue(name, out var entry) || !entry.loop) return;
            channel = (channel + 1) % 2;
            var intro = musicSources[channel * 2]; var loop = musicSources[channel * 2 + 1]; intro.Stop(); loop.Stop();
            intro.clip = entry.intro; loop.clip = entry.loop; intro.loop = false; loop.loop = true;
            double start = AudioSettings.dspTime + .04;
            if (entry.intro)
            {
                intro.PlayScheduled(start);
                double join = start + entry.intro.samples / (double)entry.intro.frequency;
                intro.SetScheduledEndTime(join); loop.PlayScheduled(join);
            }
            else loop.PlayScheduled(start);
            scheduled[channel] = true;
            gains[channel] = from[channel] = 0; Fade(channel, Trim(name), .5f); SetVolumes();
        }
        public void StrikeSound(ImpactBeat beat, bool release, bool playerHit = false)
        {
            float pitch = beat.Pitch;
            float gain = beat.ContinueWave ? .58f : beat.Middle ? .8f : 1;
            if (release)
            {
                if (beat.first) PlayEffect("whoosh", 0, pitch * (beat.heavy ? .83f : 1.12f), gain * .65f);
                return;
            }
            if (beat.absorbed > 0)
            {
                PlayEffect("blockHit", 0, pitch, beat.blocked ? .97f : .61f);
                if (beat.broken) PlayEffect("shatter", 0, pitch, gain);
            }
            if (beat.blocked) return;
            PlayEffect(beat.loss <= 0 ? "whiff" : playerHit ? "hurt" : "hit", beat.loss, pitch, gain);
            if (beat.loss <= 0) return;
            if (beat.heavy && beat.last) PlayEffect("crit", 0, beat.final ? .82f : .94f, .78f);
            switch (beat.ink)
            {
                case FestivalBattleEffects.Style.Firecracker: PlayEffect("firecracker", 0, pitch, gain * .64f); break;
                case FestivalBattleEffects.Style.Slash: PlayEffect("edge", 0, pitch, gain * .86f); break;
                case FestivalBattleEffects.Style.Pierce: PlayEffect("edge", 0, pitch * 1.25f, gain * .66f); break;
                case FestivalBattleEffects.Style.Gong: PlayEffect("bell", 79, pitch, .76f); break;
                case FestivalBattleEffects.Style.Lightning: PlayEffect("spark", 0, pitch, gain * .83f); break;
                case FestivalBattleEffects.Style.Venom: PlayEffect("pop", 0, pitch * .76f, gain * .73f); break;
                case FestivalBattleEffects.Style.Flame: PlayEffect("burn", 0, pitch * 1.13f, gain * .62f); break;
                case FestivalBattleEffects.Style.Frost: PlayEffect("clink", 0, pitch * 1.15f, .68f); break;
                case FestivalBattleEffects.Style.Sweep: if (beat.last) PlayEffect("thud", 0, pitch * .89f, .62f); break;
            }
        }
        public void Paper(int order, bool landing = false)
        {
            // Separate paper flick and quiet contact. Both share the SFX gate and mixer.
            PlayEffect(landing ? "seat" : "draw", 0, (landing ? .88f : .96f) + .031f * (order % 5), landing ? .72f : 1);
        }
    }
}
