using System.Collections.Generic;
using UnityEngine;

namespace CardGames.Audio
{
    /// <summary>Музыка и звуки. Настройки вкл/выкл сохраняются в PlayerPrefs.</summary>
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        AudioSource music, sfx;
        AudioClip menuClip, gameClip;
        readonly Dictionary<string, AudioClip> sfxClips = new Dictionary<string, AudioClip>();

        public static bool MusicOn
        {
            get => PlayerPrefs.GetInt("musicOn", 1) == 1;
            set { PlayerPrefs.SetInt("musicOn", value ? 1 : 0); if (Instance) Instance.ApplyVolumes(); }
        }

        public static bool SfxOn
        {
            get => PlayerPrefs.GetInt("sfxOn", 1) == 1;
            set { PlayerPrefs.SetInt("sfxOn", value ? 1 : 0); if (Instance) Instance.ApplyVolumes(); }
        }

        public static void Create(GameObject host)
        {
            if (Instance) return;
            Instance = host.AddComponent<SoundManager>();
        }

        void Awake()
        {
            Instance = this;
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            menuClip = Synth.MenuMusic();
            gameClip = Synth.GameMusic();
            ApplyVolumes();
        }

        void ApplyVolumes()
        {
            music.volume = MusicOn ? 0.35f : 0f;
            sfx.volume = SfxOn ? 0.8f : 0f;
        }

        public static void PlayMusic(bool inGame)
        {
            if (!Instance) return;
            var clip = inGame ? Instance.gameClip : Instance.menuClip;
            if (Instance.music.clip == clip && Instance.music.isPlaying) return;
            Instance.music.clip = clip;
            Instance.music.Play();
        }

        public static void Play(string key)
        {
            if (!Instance || !SfxOn) return;
            if (!Instance.sfxClips.TryGetValue(key, out var clip))
            {
                clip = Synth.Sfx(key);
                Instance.sfxClips[key] = clip;
            }
            Instance.sfx.PlayOneShot(clip);
        }
    }
}
