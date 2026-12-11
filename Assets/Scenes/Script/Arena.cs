using UnityEngine;

namespace BlockDuel
{
    // กริด 10x10 สองฝั่ง แกนสนามคือแกน Z (โจมตีอยู่ -Z, ป้องกันอยู่ +Z)
    public sealed class Arena
    {
        public const int GridSize = 10;
        public const float Gap = 2f;
        public const float HalfWidth = GridSize / 2f;
        public const float HalfLength = Gap / 2f + GridSize;

        readonly Renderer[] zones = new Renderer[2];
        readonly Color[] zoneColors = new Color[2];

        readonly Block[][,] cells =
        {
            new Block[GridSize, GridSize],
            new Block[GridSize, GridSize],
        };

        static float StartZ(Side side)
        {
            return side == Side.Attacker ? -HalfLength : Gap / 2f;
        }

        public Vector3 CellCenter(Side side, Vector2Int c)
        {
            return new Vector3(-HalfWidth + c.x + 0.5f, Block.Size / 2f, StartZ(side) + c.y + 0.5f);
        }

        public bool TryGetCell(Side side, Vector3 world, out Vector2Int cell)
        {
            cell = new Vector2Int(
                Mathf.FloorToInt(world.x + HalfWidth),
                Mathf.FloorToInt(world.z - StartZ(side)));
            return cell.x >= 0 && cell.x < GridSize && cell.y >= 0 && cell.y < GridSize;
        }

        public Block Get(Side side, Vector2Int c) { return cells[(int)side][c.x, c.y]; }
        public void Set(Side side, Vector2Int c, Block b) { cells[(int)side][c.x, c.y] = b; }

        public void Clear()
        {
            System.Array.Clear(cells[0], 0, cells[0].Length);
            System.Array.Clear(cells[1], 0, cells[1].Length);
        }

        // เช็กเฉพาะขอบข้างและขอบหลัง การข้ามเส้นแบ่งเขตไม่ทำลายบล็อก
        public bool IsOutOfBounds(Vector3 p)
        {
            return Mathf.Abs(p.x) > HalfWidth || Mathf.Abs(p.z) > HalfLength || p.y < -2f;
        }

        public void Build()
        {
            Transform root = new GameObject("Arena").transform;

            // พื้นยื่นเกินขอบเล็กน้อย บล็อกจะถูกลบก่อนตกจากพื้น
            Box(root, "Floor", new Vector3(0, -0.5f, 0),
                new Vector3(HalfWidth * 2 + 2, 1, HalfLength * 2 + 2),
                new Color(0.18f, 0.18f, 0.2f), true);

            BuildSide(root, Side.Attacker, new Color(0.36f, 0.25f, 0.18f));
            BuildSide(root, Side.Defender, new Color(0.17f, 0.23f, 0.34f));
        }

        void BuildSide(Transform root, Side side, Color color)
        {
            float z0 = StartZ(side);
            float zMid = z0 + GridSize / 2f;
            zones[(int)side] = Box(root, side + " Zone", new Vector3(0, 0.02f, zMid),
                new Vector3(GridSize, 0.02f, GridSize), color, false).GetComponent<Renderer>();
            zoneColors[(int)side] = color;

            Color line = new Color(0.85f, 0.85f, 0.85f);
            for (int i = 0; i <= GridSize; i++)
            {
                Box(root, "Line", new Vector3(-HalfWidth + i, 0.04f, zMid),
                    new Vector3(0.04f, 0.01f, GridSize), line, false);
                Box(root, "Line", new Vector3(0, 0.04f, z0 + i),
                    new Vector3(GridSize, 0.01f, 0.04f), line, false);
            }
        }

        // ทำให้ฝั่งที่กำลังจัดบล็อกสว่างกว่า (-1 = ปกติทั้งคู่)
        public void Highlight(int activeSide)
        {
            for (int i = 0; i < 2; i++)
            {
                if (zones[i] == null) continue;
                float f = activeSide < 0 ? 1f : (i == activeSide ? 1.4f : 0.7f);
                Color c = zoneColors[i];
                Paint.Apply(zones[i], new Color(c.r * f, c.g * f, c.b * f, 1f));
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Color color, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            Paint.Apply(go.GetComponent<Renderer>(), color);
            if (!solid)
            {
                Collider c = go.GetComponent<Collider>();
                c.enabled = false;
                Object.Destroy(c);
            }
            return go;
        }
    }
}
