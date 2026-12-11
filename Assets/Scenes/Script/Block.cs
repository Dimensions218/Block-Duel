using UnityEngine;

namespace BlockDuel
{
    public class Block : MonoBehaviour
    {
        public const float Size = 0.9f;

        public int TypeIndex { get; private set; }
        public Side Side { get; private set; }
        public Vector2Int Cell { get; private set; }
        public Rigidbody Body { get; private set; }
        public Damageable Health { get; private set; } // null สำหรับฝ่ายโจมตี

        public static Block Create(int typeIndex, Side side, Vector2Int cell, Vector3 position)
        {
            BlockType type = BlockType.All[typeIndex];
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = side + " " + type.Name;
            go.transform.position = position;
            go.transform.localScale = Vector3.one * Size;
            go.GetComponent<Renderer>().material.color = type.ColorFor(side);

            Block block = go.AddComponent<Block>();
            block.TypeIndex = typeIndex;
            block.Side = side;
            block.Cell = cell;
            block.Body = go.AddComponent<Rigidbody>();
            block.Body.mass = type.Mass;
            block.Body.isKinematic = true; // นิ่งสนิทตลอดช่วงเตรียมพร้อม
            if (side == Side.Defender)
            {
                block.Health = go.AddComponent<Damageable>();
                block.Health.Init(type.Health, 4f, 0.505f);
            }
            return block;
        }

        public void Release(Vector3 initialVelocity)
        {
            Body.isKinematic = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
#if UNITY_6000_0_OR_NEWER
            Body.linearVelocity = initialVelocity;
#else
            Body.velocity = initialVelocity;
#endif
        }

        public bool IsStill(float linearLimit, float angularLimit)
        {
#if UNITY_6000_0_OR_NEWER
            Vector3 v = Body.linearVelocity;
#else
            Vector3 v = Body.velocity;
#endif
            return v.magnitude < linearLimit && Body.angularVelocity.magnitude < angularLimit;
        }
    }
}
