using System.Collections.Generic;
using UnityEngine;

namespace BlockDuel
{
    // ระบายสีโดยคัดลอกจาก Material จริงใน Assets/Resources
    // Unity จึงใส่ shader ลงในตัว build ด้วย (แก้ปัญหาสีชมพูหลัง build)
    public static class Paint
    {
        const string BaseName = "BlockMat";

        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
        static Material baseMaterial;

        public static void Apply(Renderer renderer, Color color)
        {
            Material material;
            if (!cache.TryGetValue(color, out material) || material == null)
            {
                if (baseMaterial == null) baseMaterial = Resources.Load<Material>(BaseName);
                if (baseMaterial == null)
                {
                    Debug.LogError("ไม่พบ Material: Assets/Resources/" + BaseName + ".mat");
                    return;
                }
                material = new Material(baseMaterial);
                material.color = color;
                cache[color] = material;
            }
            renderer.sharedMaterial = material;
        }
    }
}
