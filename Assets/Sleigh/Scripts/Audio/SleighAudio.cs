using System.Collections.Generic;
using UnityEngine;

namespace Sleigh
{
    public sealed class SleighAudio : MonoBehaviour
    {
        public static SleighAudio Instance;
        public SleighAudioBank bank;
        [Tooltip("Two prebuilt pairs: intro A / loop A / intro B / loop B.")]
        public AudioSource[] musicSources;
        public AudioSource[] effectVoices;
        [Range(0, 1)] public float master = .8f, musicVolume = .45f, effectsVolume = .8f;
        public bool mute;
        readonly Dictionary<string, SleighAudioBank.Effect> effects = new Dictionary<string, SleighAudioBank.Effect>();
        readonly Dictionary<string, SleighAudioBank.Song> songs = new Dictionary<string, SleighAudioBank.Song>();
        readonly Dictionary<string, double> last = new Dictionary<string, double>();
        readonly float[] gains = new float[2], from = new float[2], to = new float[2], fadeTime = new float[2], fadeDuration = new float[2];
        readonly bool[] scheduled = new bool[2];
        string song;
        int channel = -1, voice;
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
            foreach (var e in bank.effects) effects[e.id] = e;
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
            song = null; channel = -1; voice = 0; duck = duckTarget = 1;
            effects.Clear(); songs.Clear(); last.Clear();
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
            float volume = mute ? 0 : master;
            float musicA = gains[0] * musicVolume * volume * duck, musicB = gains[1] * musicVolume * volume * duck, effectsLevel = volume * effectsVolume;
            if (musicA != appliedMusicA || musicB != appliedMusicB)
            {
                for (int i = 0; i < musicSources.Length; i++) if (musicSources[i]) musicSources[i].volume = i < 2 ? musicA : musicB;
                appliedMusicA = musicA; appliedMusicB = musicB;
            }
            if (effectsLevel != appliedEffects)
            {
                if (effectVoices != null) foreach (var source in effectVoices) if (source) source.volume = effectsLevel;
                appliedEffects = effectsLevel;
            }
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
            duck = Mathf.Lerp(duck, duckTarget, 1 - Mathf.Exp(-10 * dt));
            if (Mathf.Abs(duck - duckTarget) < .001f) duck = duckTarget;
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
            gains[channel] = from[channel] = 0; Fade(channel, 1, .5f); SetVolumes();
        }
        public void StrikeSound(ImpactBeat beat, bool release)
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
                if (beat.broken) PlayEffect("clink", 0, 1.22f, .85f);
            }
            if (beat.blocked) return;
            PlayEffect(beat.loss > 0 ? "hit" : "whiff", beat.loss, pitch, gain);
            if (beat.loss <= 0) return;
            if (beat.heavy && beat.last) PlayEffect("crit", 0, beat.final ? .82f : .94f, .78f);
            switch (beat.ink)
            {
                case FestivalBattleEffects.Style.Firecracker: PlayEffect("firecracker", 0, pitch, gain * .64f); break;
                case FestivalBattleEffects.Style.Gong: PlayEffect("bell", 79, pitch, .76f); break;
                case FestivalBattleEffects.Style.Lightning: PlayEffect("firecracker", 0, pitch * 1.52f, gain * .53f); break;
                case FestivalBattleEffects.Style.Venom: PlayEffect("pop", 0, pitch * .76f, gain * .73f); break;
                case FestivalBattleEffects.Style.Flame: PlayEffect("fire", 0, pitch * 1.13f, gain * .62f); break;
                case FestivalBattleEffects.Style.Frost: PlayEffect("clink", 0, pitch * 1.15f, .68f); break;
                case FestivalBattleEffects.Style.Sweep: if (beat.last) PlayEffect("thud", 0, pitch * .89f, .62f); break;
            }
        }
        public void Paper(int order, bool landing = false)
        {
            // Separate paper flick and quiet contact. Both share the SFX gate and mixer.
            PlayEffect(landing ? "pick" : "draw", 0, (landing ? .88f : .96f) + .031f * (order % 5), landing ? .24f : .78f);
        }
        public void Play(string name, int value = 0) => PlayEffect(name, value, 1, 1);
        void PlayEffect(string name, int value, float pitch, float gain)
        {
            if (!Application.isPlaying || !enabled || mute || string.IsNullOrEmpty(name)) return;
            switch (name)
            {
                case "gift": name = "play"; break; case "blocked": name = "blockHit"; break;
                case "cookies": name = "coin"; break; case "victory": name = "win"; break; case "defeat": name = "lose"; break;
                case "attack": name = "windup"; break; case "cast": name = "buff"; break; case "ready": name = "spirit"; break;
                case "soft": name = "charm"; break; case "pips": name = "pop"; break;
            }
            // Unknown visual events are silent, never a generic replacement beep.
            if (!effects.TryGetValue(name, out var effect) || effect.clips.Length == 0) return;
            double now = AudioSettings.dspTime;
            if (last.TryGetValue(name, out var previous) && now - previous < effect.gateSeconds) return;
            last[name] = now;
            int variant = name == "play" || name == "cardHover" ? Mathf.Clamp(value, 0, effect.clips.Length - 1)
                : name == "hit" ? value <= 3 ? 0 : value <= 9 ? 1 : value <= 18 ? 2 : 3
                : name == "bell" ? value == 79 ? 0 : value == 96 ? 2 : 1 : Random.Range(0, effect.clips.Length);
            var clip = effect.clips[Mathf.Clamp(variant, 0, effect.clips.Length - 1)]; if (!clip) return;
            int chosen = -1;
            for (int i = 0; i < effectVoices.Length; i++) { int n = (voice + i) % effectVoices.Length; if (!effectVoices[n].isPlaying) { chosen = n; break; } }
            if (chosen < 0) chosen = voice;
            voice = (chosen + 1) % effectVoices.Length; var source = effectVoices[chosen];
            source.Stop(); source.loop = false; source.pitch = pitch;
            source.volume = master * effectsVolume * gain; source.clip = clip; source.Play();
        }
    }
}
