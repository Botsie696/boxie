using CurveLevel.Quest;
using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level sound: level 2's music (the main theme, variation 1) and level 2's hip-hop switch / flip / coin
    /// sounds, played straight from the clips (the game's GameAudio is not used, so nothing of it changes). The rescue
    /// quest adds: letters on a rising marimba scale, diamonds, the slow-motion drop (music pitch + muffle), the cage smash,
    /// the reveal, a tick for the last 10 %. The player's MUSIC / SOUND settings are respected (through CurveQuestHost).
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveAudio : MonoBehaviour
    {
        public AudioClip music;
        public AudioClip[] rolls;
        public AudioClip flip;
        public AudioClip[] coins;
        public AudioClip death;
        [Header("Rescue quest")]
        public AudioClip[] marimba;
        public AudioClip diamond, word, slowIn, smash, unlock, reward, tick, go, tap;
        [Range(0f, 1f)] public float musicVolume = 0.5f;
        [Range(0f, 1f)] public float sfxVolume = 0.7f;
        public float doubleTapWindow = 0.25f;

        AudioSource musicSource, sfxSource;
        AudioLowPassFilter muffle;
        int coinIndex;
        float lastRoll = -10f;
        float pitchTarget = 1f, cutTarget = 22000f, duck = 1f;

        static bool MusicOn => CurveQuestHost.MusicOn == null || CurveQuestHost.MusicOn();
        static bool SoundOn => CurveQuestHost.SoundOn == null || CurveQuestHost.SoundOn();

        void Awake()
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.clip = music;
            musicSource.volume = musicVolume;
            muffle = gameObject.AddComponent<AudioLowPassFilter>();
            muffle.cutoffFrequency = 22000f;
            // the low-pass sits on this object: a second object keeps the sound effects clear of it
            var fx = new GameObject("Sfx");
            fx.transform.SetParent(transform, false);
            sfxSource = fx.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
        }

        void Start()
        {
            if (music != null && MusicOn) musicSource.Play();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            musicSource.pitch = Mathf.MoveTowards(musicSource.pitch, pitchTarget, dt * 0.8f);
            muffle.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(muffle.cutoffFrequency), Mathf.Log(cutTarget), 1f - Mathf.Exp(-dt * 6f)));
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, MusicOn ? musicVolume * duck : 0f, dt * 1.5f);
        }

        public void Go()
        {
            if (music != null && MusicOn && !musicSource.isPlaying) musicSource.Play();
            One(go, 0.8f);
        }

        /// <summary>Slow motion: the music drops in pitch and goes under water (1 = normal).</summary>
        public void SlowMo(float amount01)
        {
            pitchTarget = Mathf.Lerp(1f, 0.78f, amount01);
            cutTarget = Mathf.Lerp(22000f, 900f, amount01);
        }

        public void Duck(float level) { duck = Mathf.Clamp01(level); }

        void One(AudioClip c, float vol = 1f, float pitch = 1f)
        {
            if (c == null || !SoundOn) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(c, sfxVolume * vol);
        }

        public void Roll()
        {
            float now = Time.time;
            bool second = now - lastRoll < doubleTapWindow;
            lastRoll = now;
            if (second && flip != null) { One(flip); return; }
            if (rolls != null && rolls.Length > 0) One(rolls[Random.Range(0, rolls.Length)], 0.8f);
        }

        public void Coin()
        {
            if (coins == null || coins.Length == 0) return;
            One(coins[coinIndex++ % coins.Length]);
        }

        public void Death() => One(death);

        /// <summary>The i-th letter of the word: each one a step up the scale.</summary>
        public void Letter(int i)
        {
            if (marimba == null || marimba.Length == 0) return;
            One(marimba[Mathf.Clamp(3 + i * 2, 0, marimba.Length - 1)], 1f);
        }

        public void Diamond() => One(diamond, 0.9f, 1.15f);
        public void Word() => One(word, 1f);
        public void SlowIn() => One(slowIn, 0.9f);
        public void Smash() { One(smash, 1f); One(unlock, 0.9f); }
        public void Reward() => One(reward, 1f);
        public void Tick() => One(tick, 0.55f, 1.2f);
        public void Tap() => One(tap, 0.7f);
    }
}
