using UnityEngine;

namespace BlockDuel
{
    // ค่าตั้งค่าของผู้เล่น เก็บไว้ในเครื่อง (PlayerPrefs)
    public static class GameSettings
    {
        public static bool Vibration = true;
        public static bool Sound = true;
        public static bool Hints = true;
        public static float CameraSpeed = 1f; // ความไวการหมุนกล้อง 0.5-2
        public static int ClashSpeed;         // ดัชนีความเร็วช่วงปะทะ (1x/2x/4x)

        public static void Load()
        {
            Vibration = PlayerPrefs.GetInt("bd_vib", 1) == 1;
            Sound = PlayerPrefs.GetInt("bd_snd", 1) == 1;
            Hints = PlayerPrefs.GetInt("bd_hint", 1) == 1;
            CameraSpeed = Mathf.Clamp(PlayerPrefs.GetFloat("bd_cam", 1f), 0.5f, 2f);
            ClashSpeed = Mathf.Clamp(PlayerPrefs.GetInt("bd_speed", 0), 0, 2);
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("bd_vib", Vibration ? 1 : 0);
            PlayerPrefs.SetInt("bd_snd", Sound ? 1 : 0);
            PlayerPrefs.SetInt("bd_hint", Hints ? 1 : 0);
            PlayerPrefs.SetFloat("bd_cam", CameraSpeed);
            PlayerPrefs.SetInt("bd_speed", ClashSpeed);
            PlayerPrefs.Save();
        }
    }
}
