using UnityEngine;

namespace BlockDuel
{
    public enum Side { Attacker = 0, Defender = 1 }

    // ค่าสมมติสำหรับทดสอบ ปรับจูนได้
    public sealed class BlockType
    {
        public readonly string Name;
        public readonly float Mass;
        public readonly float Health;   // ใช้ตอนเป็นฝ่ายป้องกัน
        public readonly int StartCount;
        readonly Color attackColor, defendColor;

        BlockType(string name, float mass, float health, int startCount, Color attack, Color defend)
        {
            Name = name;
            Mass = mass;
            Health = health;
            StartCount = startCount;
            attackColor = attack;
            defendColor = defend;
        }

        // โจมตีโทนส้ม ป้องกันโทนฟ้า ยิ่งหนักยิ่งเข้ม
        public Color ColorFor(Side side) { return side == Side.Attacker ? attackColor : defendColor; }

        public static readonly BlockType[] All =
        {
            new BlockType("Light",  1f, 15f, 10, new Color(1f, 0.80f, 0.45f),    new Color(0.65f, 0.90f, 1f)),
            new BlockType("Medium", 3f, 35f, 6,  new Color(1f, 0.55f, 0.10f),    new Color(0.25f, 0.62f, 1f)),
            new BlockType("Heavy",  8f, 90f, 3,  new Color(0.70f, 0.32f, 0.02f), new Color(0.08f, 0.28f, 0.75f)),
        };
    }
}
