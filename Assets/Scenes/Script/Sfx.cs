using UnityEngine;

namespace BlockDuel
{
    // เสียงชั่วคราวที่สร้างจากโค้ด ไม่ต้องมีไฟล์เสียง
    public static class Sfx
    {
        public static AudioClip Click, Place, Remove, Impact, Break, HeartBreak;
        public static bool Enabled = true;
        static AudioSource source;

        public static void Init(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;

            Click = Tone(0.04f, 900f, 900f, 0.4f, false);
            Place = Tone(0.07f, 520f, 780f, 0.55f, false);
            Remove = Tone(0.08f, 700f, 380f, 0.5f, false);
            Impact = Tone(0.10f, 160f, 70f, 0.9f, true);
            Break = Tone(0.18f, 300f, 90f, 0.9f, true);
            HeartBreak = Tone(0.45f, 520f, 90f, 0.9f, true);
        }

        static AudioClip Tone(float seconds, float startHz, float endHz, float volume, bool noisy)
        {
            const int rate = 44100;
            int count = (int)(rate * seconds);
            float[] data = new float[count];
            System.Random rng = new System.Random(7);
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                phase += 2f * Mathf.PI * Mathf.Lerp(startHz, endHz, t) / rate;
                float envelope = (1f - t) * (1f - t);
                float wave = Mathf.Sin(phase);
                if (noisy) wave = wave * 0.4f + ((float)rng.NextDouble() * 2f - 1f) * 0.6f;
                data[i] = wave * envelope * volume;
            }
            AudioClip clip = AudioClip.Create("sfx", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Play(AudioClip clip, float volume = 1f)
        {
            if (Enabled && source != null && clip != null) source.PlayOneShot(clip, volume);
        }
    }
}
