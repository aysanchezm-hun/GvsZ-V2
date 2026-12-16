using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

namespace LabSW.Controller
{
    public class AudioManager : MonoBehaviour
    {
        [Header("Audio Mixer & Groups")]
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [SerializeField] private AudioMixerGroup uiGroup;

        [Header("Clips (Opcional: si están vacíos se generan tonos de respaldo)")]
        [SerializeField] private AudioClip backgroundMusicClip;
        [SerializeField] private AudioClip moveSFXClip;
        [SerializeField] private AudioClip selectSFXClip;
        [SerializeField] private AudioClip starRevealClip;
        [SerializeField] private AudioClip winClip;
        [SerializeField] private AudioClip uiClickClip;

        [Header("Parámetros de Mezcla y Ducking")]
        [SerializeField] private float duckingAmountDb = -9f;
        [SerializeField] private float duckFadeDuration = 0.25f;

        private AudioSource musicSource;
        private AudioSource sfxSource;
        private AudioSource stingerSource;
        private AudioSource uiSource;

        private float masterLinear = 0.85f;
        private float musicLinear = 0.55f;
        private float sfxLinear = 0.85f;
        private float uiLinear = 0.85f;

        private float currentDuckOffsetDb = 0f;
        private Coroutine duckRoutine;

        private void Awake()
        {
            SetupAudioSources();
            EnsureFallbackClips();
        }

        private void Start()
        {
            ApplyAllVolumes();
            PlayBackgroundMusic();
        }

        private void SetupAudioSources()
        {
            musicSource = CreateSource("MusicSource", musicGroup, loop: true, priority: 128);
            sfxSource = CreateSource("SFXSource", sfxGroup, loop: false, priority: 64);
            stingerSource = CreateSource("StingerSource", sfxGroup, loop: false, priority: 48);
            uiSource = CreateSource("UISource", uiGroup, loop: false, priority: 32);
        }

        private AudioSource CreateSource(string sourceName, AudioMixerGroup group, bool loop, int priority)
        {
            GameObject child = new GameObject(sourceName);
            child.transform.SetParent(transform);

            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f; // Audio 2D para tablero cenital
            src.priority = priority;
            if (group != null) src.outputAudioMixerGroup = group;

            return src;
        }

        private void EnsureFallbackClips()
        {
            if (moveSFXClip == null) moveSFXClip = CreateToneClip("Fallback_Move", 330f, 0.08f, 0.25f);
            if (selectSFXClip == null) selectSFXClip = CreateToneClip("Fallback_Select", 520f, 0.05f, 0.20f);
            if (starRevealClip == null) starRevealClip = CreateChordClip("Fallback_Star", new float[] { 523.25f, 659.25f, 783.99f }, 0.35f, 0.30f);
            if (winClip == null) winClip = CreateChordClip("Fallback_Win", new float[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.55f, 0.35f);
            if (uiClickClip == null) uiClickClip = CreateToneClip("Fallback_UI", 700f, 0.04f, 0.18f);
            if (backgroundMusicClip == null) backgroundMusicClip = CreateAmbientLoopClip("Fallback_Music", 4.0f, 0.08f);
        }

        public void PlayBackgroundMusic()
        {
            if (musicSource != null && backgroundMusicClip != null && !musicSource.isPlaying)
            {
                musicSource.clip = backgroundMusicClip;
                musicSource.Play();
            }
        }

        public void PlaySelectSFX()
        {
            if (sfxSource == null || selectSFXClip == null) return;
            sfxSource.pitch = 1.0f;
            sfxSource.PlayOneShot(selectSFXClip);
        }

        public void PlayMoveSFX()
        {
            if (sfxSource == null || moveSFXClip == null) return;
            // Variación aleatoria de pitch entre 0.95 y 1.05 para evitar repetición mecánica
            sfxSource.pitch = Random.Range(0.95f, 1.05f);
            sfxSource.PlayOneShot(moveSFXClip);
        }

        public void PlayStarRevealSFX()
        {
            if (stingerSource == null || starRevealClip == null) return;
            stingerSource.pitch = 1.0f;
            stingerSource.PlayOneShot(starRevealClip);
            TriggerDucking(1.2f);
        }

        public void PlayWinSFX()
        {
            if (stingerSource == null || winClip == null) return;
            stingerSource.pitch = 1.0f;
            stingerSource.PlayOneShot(winClip);
            TriggerDucking(1.8f);
        }

        public void PlayUIClickSFX()
        {
            if (uiSource == null || uiClickClip == null) return;
            uiSource.pitch = 1.0f;
            uiSource.PlayOneShot(uiClickClip);
        }

        public void ResetDucking()
        {
            if (duckRoutine != null)
            {
                StopCoroutine(duckRoutine);
                duckRoutine = null;
            }
            currentDuckOffsetDb = 0f;
            ApplyAllVolumes();
        }

        public void SetMasterVolume(float linear)
        {
            masterLinear = Mathf.Clamp01(linear);
            ApplyAllVolumes();
        }

        public void SetMusicVolume(float linear)
        {
            musicLinear = Mathf.Clamp01(linear);
            ApplyAllVolumes();
        }

        public void SetSFXVolume(float linear)
        {
            sfxLinear = Mathf.Clamp01(linear);
            ApplyAllVolumes();
        }

        public void SetUIVolume(float linear)
        {
            uiLinear = Mathf.Clamp01(linear);
            ApplyAllVolumes();
        }

        public float GetMasterVolume() => masterLinear;
        public float GetMusicVolume() => musicLinear;
        public float GetSFXVolume() => sfxLinear;
        public float GetUIVolume() => uiLinear;

        public static float LinearToDecibels(float linear)
        {
            if (linear <= 0.0001f) return -80f;
            return 20f * Mathf.Log10(Mathf.Clamp01(linear));
        }

        private void ApplyAllVolumes()
        {
            float effectiveMusicDb = Mathf.Max(-80f, LinearToDecibels(musicLinear) + currentDuckOffsetDb);

            if (audioMixer != null)
            {
                audioMixer.SetFloat("MasterVol", LinearToDecibels(masterLinear));
                audioMixer.SetFloat("MusicVol", effectiveMusicDb);
                audioMixer.SetFloat("SFXVol", LinearToDecibels(sfxLinear));
                audioMixer.SetFloat("UIVol", LinearToDecibels(uiLinear));
            }
            else
            {
                // Respaldo directo si aún no se asigna el AudioMixer en el Inspector
                float duckFactor = Mathf.Pow(10f, currentDuckOffsetDb / 20f);
                if (musicSource != null) musicSource.volume = masterLinear * musicLinear * duckFactor;
                if (sfxSource != null) sfxSource.volume = masterLinear * sfxLinear;
                if (stingerSource != null) stingerSource.volume = masterLinear * sfxLinear;
                if (uiSource != null) uiSource.volume = masterLinear * uiLinear;
            }
        }

        private void TriggerDucking(float holdSeconds)
        {
            if (duckRoutine != null) StopCoroutine(duckRoutine);
            duckRoutine = StartCoroutine(DuckRoutine(holdSeconds));
        }

        private IEnumerator DuckRoutine(float holdSeconds)
        {
            float elapsed = 0f;
            float startDb = currentDuckOffsetDb;

            while (elapsed < duckFadeDuration)
            {
                elapsed += Time.deltaTime;
                currentDuckOffsetDb = Mathf.Lerp(startDb, duckingAmountDb, elapsed / duckFadeDuration);
                ApplyAllVolumes();
                yield return null;
            }

            currentDuckOffsetDb = duckingAmountDb;
            ApplyAllVolumes();

            yield return new WaitForSeconds(holdSeconds);

            elapsed = 0f;
            while (elapsed < duckFadeDuration)
            {
                elapsed += Time.deltaTime;
                currentDuckOffsetDb = Mathf.Lerp(duckingAmountDb, 0f, elapsed / duckFadeDuration);
                ApplyAllVolumes();
                yield return null;
            }

            currentDuckOffsetDb = 0f;
            ApplyAllVolumes();
            duckRoutine = null;
        }

        private static AudioClip CreateToneClip(string clipName, float freq, float duration, float amplitude)
        {
            int sampleRate = 22050;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = 1f - (i / (float)sampleCount);
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateChordClip(string clipName, float[] freqs, float duration, float amplitude)
        {
            int sampleRate = 22050;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float env = 1f - (i / (float)sampleCount);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
                }
                samples[i] = (sum / freqs.Length) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateAmbientLoopClip(string clipName, float duration, float amplitude)
        {
            int sampleRate = 22050;
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            float[] samples = new float[sampleCount];

            // Frecuencias ajustadas a múltiplos exactos de 1/duration (0.25 Hz) para un bucle sin saltos
            float baseFreq = 196f;   // 196 * 4.0 = 784 ciclos exactos
            float fifthFreq = 294f;  // 294 * 4.0 = 1176 ciclos exactos

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float wave = Mathf.Sin(2f * Mathf.PI * baseFreq * t) * 0.6f +
                             Mathf.Sin(2f * Mathf.PI * fifthFreq * t) * 0.4f;
                float pulse = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * (t / duration));
                samples[i] = wave * amplitude * pulse;
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}