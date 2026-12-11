using UnityEngine;

namespace BlockDuel
{
    public static class Heart
    {
        // ค่าสมมติสำหรับทดสอบ
        const float Health = 30f;
        const float ImpactThreshold = 6f;

        static readonly Color Red = new Color(1f, 0.08f, 0.15f);
        static readonly Color Maroon = new Color(0.45f, 0.04f, 0.1f);

        // หัวใจไม่มี Rigidbody จึงอยู่กับที่ รับความเสียหายอย่างเดียว
        // สร้างจากลูกบาศก์ล้วน (ไม่ใช้ Cylinder) เพราะบน WebGL ตัว Collider ของ Cylinder
        // ถูกตัดทิ้งตอน build ทำให้เกิด error
        public static Damageable Create(Vector3 cellCenter)
        {
            GameObject root = new GameObject("Heart");
            root.transform.position = new Vector3(cellCenter.x, 0.25f, cellCenter.z);
            root.AddComponent<BoxCollider>().size = new Vector3(0.85f, 0.5f, 0.85f);

            Part(root.transform, new Vector3(0f, 0f, -0.08f), new Vector3(0.5f, 0.5f, 0.5f));
            Part(root.transform, new Vector3(-0.2f, 0f, 0.12f), new Vector3(0.34f, 0.5f, 0.34f));
            Part(root.transform, new Vector3(0.2f, 0f, 0.12f), new Vector3(0.34f, 0.5f, 0.34f));

            Damageable health = root.AddComponent<Damageable>();
            health.Init(Health, ImpactThreshold, 0.26f);
            return health;
        }

        static void Part(Transform parent, Vector3 position, Vector3 scale)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                c.enabled = false;
                Object.Destroy(c);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0, 45f, 0);
            go.transform.localScale = scale;
            Paint.Apply(go.GetComponent<Renderer>(), Red);
        }

        // ไอคอนบน UI: สีแดงสด หรือสีเลือดหมูมีรอยร้าวกลางดวง
        public static Texture2D Icon(bool broken)
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float x = (px / (size - 1f)) * 2.6f - 1.3f;
                    float y = (py / (size - 1f)) * 2.6f - 1.2f;
                    float a = x * x + y * y - 1f;
                    Color color = Color.clear;
                    if (a * a * a - x * x * y * y * y <= 0f)
                    {
                        color = broken ? Maroon : Red;
                        float zigzag = Mathf.PingPong((y + 2f) * 1.6f, 0.5f) - 0.25f;
                        if (broken && Mathf.Abs(x - zigzag) < 0.09f) color = Color.black;
                    }
                    texture.SetPixel(px, py, color);
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
