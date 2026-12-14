using System.Collections.Generic;
using UnityEngine;

namespace KerbaLink
{
    public static class SoundHelper
    {
        private static AudioSource _source;
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        private static void EnsureSource()
        {
            if (_source != null) return;
            GameObject go = new GameObject("KerbaLinkAudio");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.spatialBlend = 0f;
            _source.volume = 0.35f;
        }

        public static void PlayClick()
        {
            PlayTone("click", 950f, 700f, 0.045f, false);
        }

        public static void PlayNotify()
        {
            PlayTone("notify", 780f, 1180f, 0.16f, false);
        }

        public static void PlayShutter()
        {
            PlayTone("shutter", 400f, 150f, 0.11f, true);
        }

        private static void PlayTone(string name, float startFreq, float endFreq, float duration, bool noise)
        {
            EnsureSource();
            if (!Clips.TryGetValue(name, out AudioClip clip) || clip == null)
            {
                int sampleRate = 44100;
                int samples = Mathf.CeilToInt(sampleRate * duration);
                float[] data = new float[samples];
                System.Random rng = new System.Random(42);

                for (int i = 0; i < samples; i++)
                {
                    float t = (float)i / samples;
                    float env = Mathf.Sin(t * Mathf.PI);
                    if (noise)
                    {
                        data[i] = ((float)rng.NextDouble() * 2f - 1f) * env * 0.6f;
                    }
                    else
                    {
                        float freq = Mathf.Lerp(startFreq, endFreq, t);
                        float phase = 2f * Mathf.PI * freq * ((float)i / sampleRate);
                        data[i] = Mathf.Sin(phase) * env * 0.5f;
                    }
                }

                clip = AudioClip.Create(name, samples, 1, sampleRate, false);
                clip.SetData(data, 0);
                Clips[name] = clip;
            }

            _source.PlayOneShot(clip);
        }
    }
}
