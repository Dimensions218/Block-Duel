using UnityEngine;

namespace BlockDuel
{
    // HP + รอยร้าว ใช้ร่วมกันทั้งบล็อกฝ่ายป้องกันและหัวใจ
    public class Damageable : MonoBehaviour
    {
        float maxHp = 1f, hp = 1f, threshold;
        float crackHeight;
        int crackStage;

        // แจ้งตอนมีการชน ใช้เล่นเสียง (ค่าคือแรงกระแทก)
        public static System.Action<float> Impact;

        public bool IsBroken { get { return hp <= 0f; } }

        public void Init(float health, float impactThreshold, float topLocalY)
        {
            maxHp = hp = health;
            threshold = impactThreshold;
            crackHeight = topLocalY;
        }

        void OnCollisionEnter(Collision collision)
        {
            // ไม่คิดความเสียหายจากพื้น
            if (collision.collider.GetComponent<Block>() == null &&
                collision.collider.GetComponent<Damageable>() == null) return;

            // แรงต่ำกว่าเกณฑ์ = ชนเบา ไม่เป็นไร ส่วนที่เกินสะสมไปเรื่อย ๆ ในรอบ
            if (Impact != null) Impact(collision.impulse.magnitude);
            float damage = collision.impulse.magnitude - threshold;
            if (damage <= 0f || IsBroken) return;
            hp -= damage;

            int stage = hp < maxHp * 0.34f ? 2 : hp < maxHp * 0.99f ? 1 : 0;
            while (crackStage < stage) AddCrack(crackStage++);
        }

        void AddCrack(int index)
        {
            Vector3[] path = index == 0
                ? new[] { new Vector3(-0.4f, 0, 0.3f), new Vector3(-0.05f, 0, 0.05f), new Vector3(0, 0, -0.2f), new Vector3(0.2f, 0, -0.4f) }
                : new[] { new Vector3(0.4f, 0, 0.35f), new Vector3(0.1f, 0, 0.15f), new Vector3(-0.1f, 0, -0.1f), new Vector3(-0.4f, 0, -0.25f) };

            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 d = path[i + 1] - path[i];
                GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Collider c = line.GetComponent<Collider>();
                c.enabled = false;
                Destroy(c);
                line.transform.SetParent(transform, false);
                line.transform.localPosition = (path[i] + path[i + 1]) / 2f + Vector3.up * crackHeight;
                line.transform.localRotation = Quaternion.LookRotation(d);
                line.transform.localScale = new Vector3(0.05f, 0.02f, d.magnitude);
                Paint.Apply(line.GetComponent<Renderer>(), new Color(0.06f, 0.04f, 0.04f));
            }
        }
    }
}
