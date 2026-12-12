using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level sound: level 2's music (the main theme, variation 1) and level 2's hip-hop switch / flip / coin
    /// sounds, played straight from the clips (the game's GameAudio is not used, so nothing of it changes).
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveAudio : MonoBehaviour
    {
        public AudioClip music;
        public AudioClip[] rolls;
        public AudioClip flip;
        public AudioClip[] coins;
        public AudioClip death;
        [Range(0f, 1f)] public float musicVolume = 0.5f;
        [Range(0f, 1f)] public float sfxVolume = 0.7f;
        public float doubleTapWindow = 0.25f;

        AudioSource musicSource, sfxSource;
        int coinIndex;
        float lastRoll = -10f;

        void Awake()
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.clip = music;
            musicSource.volume = musicVolume;
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
        }

        void Start()
        {
            if (music != null) musicSource.Play();
        }

        public void Go()
        {
            if (music != null && !musicSource.isPlaying) musicSource.Play();
        }

        public void Roll()
        {
            float now = Time.time;
            bool second = now - lastRoll < doubleTapWindow;
            lastRoll = now;
            if (second && flip != null) { sfxSource.PlayOneShot(flip, sfxVolume); return; }
            if (rolls != null && rolls.Length > 0) sfxSource.PlayOneShot(rolls[Random.Range(0, rolls.Length)], sfxVolume * 0.8f);
        }

        public void Coin()
        {
            if (coins == null || coins.Length == 0) return;
            sfxSource.PlayOneShot(coins[coinIndex++ % coins.Length], sfxVolume);
        }

        public void Death()
        {
            if (death != null) sfxSource.PlayOneShot(death, sfxVolume);
        }
    }
}
