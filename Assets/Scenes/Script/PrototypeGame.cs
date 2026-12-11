using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BlockDuel
{
    // ใส่คอมโพเนนต์นี้ใน GameObject เปล่าตัวเดียว แล้วกด Play
    public class PrototypeGame : MonoBehaviour
    {
        enum Phase { Handover, Prep, Action, GameOver }
        enum Gesture { None, Pending, Rotate, Ghost, DragBlock, Consumed }
        enum Armed { None, Clear, Done, Restart }

        const int MaxHearts = 3;
        const int HeartExcludedFrontRows = 3; // 3 แถวติดเส้นแบ่งเขต
        static readonly float[] Speeds = { 1f, 2f, 4f };

        [Header("Controls")]
        [SerializeField] float ghostHoldTime = 0.15f;
        [SerializeField] float blockHoldTime = 0.3f;
        [SerializeField] float dragThresholdInch = 0.08f;

        [Header("Action Phase")]
        [SerializeField] float launchSpeed = 18f;
        [SerializeField] float stillSpeed = 0.05f;
        [SerializeField] float stillAngularSpeed = 0.1f;
        [SerializeField] float stillDuration = 3f;
        [SerializeField] float maxActionTime = 10f;

        readonly Arena arena = new Arena();
        readonly List<Block> blocks = new List<Block>();
        readonly List<Block> undoStack = new List<Block>();
        readonly int[][] bag = { new int[3], new int[3] }; // ต่อผู้เล่น
        readonly int[] hearts = new int[2];                // ต่อผู้เล่น

        IsoCamera iso;
        GameObject ghost;
        Renderer ghostRenderer;

        Damageable heart;
        Vector2Int heartCell;

        Phase phase;
        Side editSide;
        int round;
        int winner;
        int selected;
        string summary = "";
        bool heartBrokeThisRound;

        Gesture gesture = Gesture.None;
        bool wasPressed;
        bool pinching;
        float pinchDistance;
        Vector2 pressPos, lastPos;
        float pressTime;
        Block pressedBlock;
        Vector2Int ghostCell;
        bool ghostValid;
        string ghostReason;

        float actionTime, stillTime;
        float lastImpactSound;

        // ป้ายแจ้งเตือน / ยืนยันการกดซ้ำ / หน้าตั้งค่า
        string toast = "";
        float toastUntil;
        Armed armed = Armed.None;
        float armedUntil;
        bool settingsOpen;

        // UI (พิกัดแบบ GUI: จุด 0,0 อยู่มุมซ้ายบน)
        Rect infoRect, doneButton, gearButton, heartBar, statusRect, bagBar, toolRow,
             undoButton, clearButton, dropZone, centerText, centerButton, toastRect, settingsPanel;
        readonly Rect[] slots = new Rect[3];
        float unit, rowH;
        Rect flashRect;
        float flashTime = -10f;

        GUIStyle labelStyle;
        int smallSize;
        Texture2D heartIcon, brokenIcon;

        static readonly Color PanelBg = new Color(0.05f, 0.06f, 0.09f, 0.92f);
        static readonly Color ButtonBg = new Color(0.14f, 0.17f, 0.26f, 0.95f);
        static readonly Color SelectedBg = new Color(0.2f, 0.32f, 0.55f, 0.95f);
        static readonly Color GoodBg = new Color(0.15f, 0.45f, 0.28f, 0.95f);
        static readonly Color DangerBg = new Color(0.6f, 0.2f, 0.18f, 0.95f);
        static readonly Color WarnBg = new Color(0.65f, 0.48f, 0.1f, 0.95f);

        // สลับบทบาททุกรอบ: รอบคี่ P1 โจมตี รอบคู่ P2 โจมตี
        int PlayerFor(Side side)
        {
            int attacker = (round - 1) % 2;
            return side == Side.Attacker ? attacker : 1 - attacker;
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            GameSettings.Load();
            Sfx.Init(gameObject);
            Sfx.Enabled = GameSettings.Sound;

            iso = new IsoCamera();
            iso.Sensitivity = GameSettings.CameraSpeed;
            arena.Build();
            heartIcon = Heart.Icon(false);
            brokenIcon = Heart.Icon(true);
            Damageable.Impact += OnImpact;

            if (FindAnyLight() == null)
            {
                Light light = new GameObject("Sun").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(50, -30, 0);
            }

            ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ghost.name = "Ghost Block";
            ghost.transform.localScale = Vector3.one * Block.Size * 0.8f;
            Collider c = ghost.GetComponent<Collider>();
            c.enabled = false;
            Destroy(c);
            ghostRenderer = ghost.GetComponent<Renderer>();
            ghost.SetActive(false);

            NewGame();
        }

        void OnDestroy()
        {
            Damageable.Impact -= OnImpact;
            Time.timeScale = 1f;
        }

        static Light FindAnyLight()
        {
#if UNITY_2023_1_OR_NEWER
            return FindFirstObjectByType<Light>();
#else
            return FindObjectOfType<Light>();
#endif
        }

        void OnImpact(float impulse)
        {
            if (impulse < 3f || Time.unscaledTime - lastImpactSound < 0.06f) return;
            lastImpactSound = Time.unscaledTime;
            Sfx.Play(Sfx.Impact, Mathf.Clamp(impulse / 30f, 0.2f, 1f));
        }

        // ---------- Round flow ----------

        void NewGame()
        {
            ClearField();
            round = 0;
            summary = "";
            Time.timeScale = 1f;
            for (int p = 0; p < 2; p++)
            {
                hearts[p] = MaxHearts;
                System.Array.Clear(bag[p], 0, bag[p].Length);
            }
            NextRound();
        }

        void NextRound()
        {
            ClearField();
            Time.timeScale = 1f;
            round++;

            // ใช้แทนระบบเศรษฐกิจชั่วคราว: เติมกระเป๋าให้ถึงจำนวนตั้งต้นทุกรอบ
            for (int p = 0; p < 2; p++)
                for (int i = 0; i < BlockType.All.Length; i++)
                    bag[p][i] = Mathf.Max(bag[p][i], BlockType.All[i].StartCount);

            // เปลี่ยนเฟสก่อนสร้างหัวใจ: ถ้าสร้างพลาด เกมจะไม่วนจบรอบซ้ำทุกเฟรม
            ShowHandover(Side.Attacker);

            heartCell = new Vector2Int(
                Random.Range(0, Arena.GridSize),
                Random.Range(HeartExcludedFrontRows, Arena.GridSize));
            try
            {
                heart = Heart.Create(arena.CellCenter(Side.Defender, heartCell));
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }

        void ClearField()
        {
            CancelGesture();
            foreach (Block b in blocks) if (b != null) Remove(b.gameObject);
            blocks.Clear();
            undoStack.Clear();
            arena.Clear();
            if (heart != null) Remove(heart.gameObject);
            heart = null;
        }

        static void Remove(GameObject go)
        {
            go.SetActive(false);
            Destroy(go);
        }

        // หน้าจอคั่นก่อนส่งเครื่อง ซ่อนบล็อกทั้งหมด
        void ShowHandover(Side side)
        {
            CancelGesture();
            editSide = side;
            phase = Phase.Handover;
            armed = Armed.None;
            undoStack.Clear();
            arena.Highlight(-1);
            foreach (Block b in blocks) b.gameObject.SetActive(false);
        }

        // เห็นเฉพาะบล็อกฝั่งตัวเอง ส่วนหัวใจเห็นทั้งคู่
        void BeginPrep()
        {
            phase = Phase.Prep;
            armed = Armed.None;
            undoStack.Clear();
            arena.Highlight((int)editSide);
            foreach (Block b in blocks) b.gameObject.SetActive(b.Side == editSide);
            AutoSelect();
        }

        void FinishPrep()
        {
            undoStack.Clear();
            if (editSide == Side.Attacker) ShowHandover(Side.Defender);
            else StartAction();
        }

        void StartAction()
        {
            CancelGesture();
            phase = Phase.Action;
            actionTime = stillTime = 0f;
            summary = "";
            heartBrokeThisRound = false;
            arena.Highlight(-1);
            Time.timeScale = Speeds[GameSettings.ClashSpeed];

            foreach (Block b in blocks) b.gameObject.SetActive(true);
            foreach (Block b in blocks)
                b.Release(b.Side == Side.Attacker ? Vector3.forward * launchSpeed : Vector3.zero);
        }

        void FixedUpdate()
        {
            if (phase != Phase.Action) return;

            if (heart != null && heart.IsBroken)
            {
                int loser = PlayerFor(Side.Defender);
                hearts[loser]--;
                heartBrokeThisRound = true;
                summary = "P" + (loser + 1) + "'s heart broke!  (" + hearts[loser] + "/" + MaxHearts + " left)";
                Remove(heart.gameObject); // TODO: เอฟเฟกต์หัวใจแตก
                heart = null;
                Sfx.Play(Sfx.HeartBreak);
                Vibrate();
                if (hearts[loser] <= 0)
                {
                    winner = 1 - loser;
                    ClearField();
                    Time.timeScale = 1f;
                    arena.Highlight(-1);
                    phase = Phase.GameOver;
                    return;
                }
            }

            bool allStill = true;
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                Block b = blocks[i];
                bool broken = b.Health != null && b.Health.IsBroken;
                if (broken || arena.IsOutOfBounds(b.Body.position))
                {
                    blocks.RemoveAt(i);
                    Remove(b.gameObject); // TODO: เอฟเฟกต์พัง/หลุดขอบ
                    Sfx.Play(Sfx.Break, 0.7f);
                    continue;
                }
                if (!b.IsStill(stillSpeed, stillAngularSpeed)) allStill = false;
            }

            actionTime += Time.fixedDeltaTime;
            stillTime = allStill ? stillTime + Time.fixedDeltaTime : 0f;

            if (stillTime >= stillDuration || actionTime >= maxActionTime)
            {
                if (!heartBrokeThisRound) summary = "The heart survived - no heart lost";
                NextRound();
            }
        }

        // ---------- Input ----------

        static bool ReadPointer(out Vector2 position)
        {
#if ENABLE_INPUT_SYSTEM
            Pointer p = Pointer.current;
            position = p != null ? p.position.ReadValue() : Vector2.zero;
            return p != null && p.press.isPressed;
#else
            position = Input.mousePosition;
            return Input.GetMouseButton(0);
#endif
        }

        // คืนจำนวนนิ้วที่แตะจออยู่ และตำแหน่งสองนิ้วแรก
        static int ReadTouches(out Vector2 a, out Vector2 b)
        {
            a = b = Vector2.zero;
            int count = 0;
#if ENABLE_INPUT_SYSTEM
            if (Touchscreen.current == null) return 0;
            foreach (var touch in Touchscreen.current.touches)
            {
                if (!touch.press.isPressed) continue;
                if (count == 0) a = touch.position.ReadValue();
                else if (count == 1) b = touch.position.ReadValue();
                count++;
            }
#else
            count = Input.touchCount;
            if (count > 0) a = Input.GetTouch(0).position;
            if (count > 1) b = Input.GetTouch(1).position;
#endif
            return count;
        }

        static float ReadScroll()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
            return Input.mouseScrollDelta.y;
#endif
        }

        // ปุ่ม Esc (บน Android คือปุ่ม Back)
        static bool ReadBack()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        void Update()
        {
            LayoutUI();
            if (ReadBack() && settingsOpen) settingsOpen = false;
            if (armed != Armed.None && Time.unscaledTime > armedUntil) armed = Armed.None;

            Vector2 pos, first, second;
            bool pressed = ReadPointer(out pos);

            // หน้าตั้งค่าเปิดอยู่: รับเฉพาะการแตะปุ่ม
            if (settingsOpen)
            {
                if (pressed && !wasPressed) HandleSettingsPress(ToGui(pos));
                wasPressed = pressed;
                return;
            }

            float sideZ = (Arena.Gap + Arena.GridSize) / 2f;
            if (editSide == Side.Attacker) sideZ = -sideZ;
            iso.SetFocus(phase == Phase.Prep ? new Vector3(0, 0, sideZ) : Vector3.zero);

            float scroll = ReadScroll();
            if (scroll != 0f) iso.ZoomBy(scroll > 0f ? 1.1f : 1f / 1.1f);

            int fingers = ReadTouches(out first, out second);

            if (fingers >= 2)
            {
                float distance = Vector2.Distance(first, second);
                if (!pinching)
                {
                    pinching = true;
                    CancelGesture(); // นิ้วที่สองลง = ยกเลิกการวาง/ลาก
                }
                else if (pinchDistance > 1f && distance > 1f)
                    iso.ZoomBy(distance / pinchDistance);
                pinchDistance = distance;
                wasPressed = false;
                return;
            }
            if (pinching)
            {
                // รอยกนิ้วครบก่อน กันนิ้วที่เหลือไปหมุนกล้องหรือวางบล็อก
                pinchDistance = 0f;
                if (fingers == 0 && !pressed) pinching = false;
                return;
            }

            if (pressed && !wasPressed) OnDown(pos);
            else if (pressed) OnHold(pos);
            else if (wasPressed) OnUp(pos);
            wasPressed = pressed;
        }

        static Vector2 ToGui(Vector2 p) { return new Vector2(p.x, Screen.height - p.y); }

        void OnDown(Vector2 pos)
        {
            pressPos = lastPos = pos;
            pressTime = Time.unscaledTime;
            pressedBlock = null;

            if (HandleUIPress(ToGui(pos)))
            {
                gesture = Gesture.Consumed;
                return;
            }

            gesture = Gesture.Pending;
            if (phase != Phase.Prep) return;

            RaycastHit hit;
            if (Physics.Raycast(iso.Camera.ScreenPointToRay(pos), out hit, 200f))
            {
                Block b = hit.collider.GetComponent<Block>();
                if (b != null && b.Side == editSide) pressedBlock = b;
            }
        }

        void OnHold(Vector2 pos)
        {
            if (gesture == Gesture.Pending)
            {
                float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
                float held = Time.unscaledTime - pressTime;
                Vector2Int cell;

                // ขยับก่อนครบเวลากดค้าง = หมุนกล้อง
                if (Vector2.Distance(pos, pressPos) > dragThresholdInch * dpi)
                    gesture = Gesture.Rotate;
                else if (phase == Phase.Prep && pressedBlock != null)
                {
                    if (held >= blockHoldTime)
                    {
                        gesture = Gesture.DragBlock;
                        pressedBlock.transform.localScale = Vector3.one * Block.Size * 1.15f;
                        Vibrate();
                    }
                }
                else if (phase == Phase.Prep && held >= ghostHoldTime && TryPointerCell(pos, out cell))
                    gesture = Gesture.Ghost;
            }

            if (gesture == Gesture.Rotate) iso.Rotate(pos.x - lastPos.x);
            if (gesture == Gesture.Ghost) UpdateGhost(pos);
            lastPos = pos;
        }

        void OnUp(Vector2 pos)
        {
            // แตะสั้นโดยไม่ขยับ (ยังเป็น Pending) ก็วางได้
            bool tap = gesture == Gesture.Pending && phase == Phase.Prep && pressedBlock == null;
            if (gesture == Gesture.Ghost || tap)
            {
                UpdateGhost(pos);
                if (ghostValid) Place(ghostCell);
                else if (ghostReason != null) Toast(ghostReason);
                else if (tap && !dropZone.Contains(ToGui(pos))) Toast("Tap inside the highlighted grid");
            }
            else if (gesture == Gesture.DragBlock && pressedBlock != null)
            {
                if (dropZone.Contains(ToGui(pos))) ReturnToBag(pressedBlock);
            }
            CancelGesture();
        }

        void CancelGesture()
        {
            if (pressedBlock != null) pressedBlock.transform.localScale = Vector3.one * Block.Size;
            pressedBlock = null;
            if (ghost != null) ghost.SetActive(false);
            ghostValid = false;
            ghostReason = null;
            gesture = Gesture.None;
        }

        // สลับแอปหรือมีสายเข้า: ยกเลิก ไม่ให้วางบล็อกเอง
        void OnApplicationFocus(bool focus)
        {
            if (!focus && ghost != null)
            {
                CancelGesture();
                gesture = Gesture.Consumed;
            }
        }

        bool TryPointerCell(Vector2 pos, out Vector2Int cell)
        {
            cell = default(Vector2Int);
            Ray ray = iso.Camera.ScreenPointToRay(pos);
            float distance;
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out distance)) return false;
            return arena.TryGetCell(editSide, ray.GetPoint(distance), out cell);
        }

        void UpdateGhost(Vector2 pos)
        {
            Vector2Int cell;
            ghostReason = null;
            if (dropZone.Contains(ToGui(pos)) || !TryPointerCell(pos, out cell))
            {
                ghost.SetActive(false);
                ghostValid = false;
                return;
            }

            ghostCell = cell;
            if (editSide == Side.Defender && cell == heartCell) ghostReason = "The heart is here";
            else if (arena.Get(editSide, cell) != null) ghostReason = "That cell is already taken";
            else if (bag[PlayerFor(editSide)][selected] <= 0)
                ghostReason = BlockType.All[selected].Name + " blocks are used up";
            ghostValid = ghostReason == null;

            ghost.SetActive(true);
            // ยกขึ้นเหนือบล็อกจริง เพื่อให้เห็นสีแดงเมื่อช่องไม่ว่าง
            ghost.transform.position = arena.CellCenter(editSide, cell) + Vector3.up * 0.5f;
            Paint.Apply(ghostRenderer, ghostValid
                ? new Color(0.4f, 1f, 0.5f)
                : new Color(1f, 0.25f, 0.25f));
        }

        // ---------- Placement ----------

        void Place(Vector2Int cell)
        {
            Block b = Block.Create(selected, editSide, cell, arena.CellCenter(editSide, cell));
            arena.Set(editSide, cell, b);
            blocks.Add(b);
            undoStack.Add(b);
            bag[PlayerFor(editSide)][selected]--;
            Sfx.Play(Sfx.Place);
            AutoSelect();
        }

        void ReturnToBag(Block b)
        {
            arena.Set(b.Side, b.Cell, null);
            blocks.Remove(b);
            bag[PlayerFor(b.Side)][b.TypeIndex]++;
            pressedBlock = null;
            Sfx.Play(Sfx.Remove);
            Remove(b.gameObject);
        }

        // ถ้าชนิดที่เลือกหมด ให้เลื่อนไปชนิดถัดไปที่ยังเหลือ
        void AutoSelect()
        {
            int player = PlayerFor(editSide);
            if (bag[player][selected] > 0) return;
            for (int i = 0; i < slots.Length; i++)
                if (bag[player][i] > 0) { selected = i; return; }
        }

        int CountBlocks(Side side)
        {
            int n = 0;
            foreach (Block b in blocks) if (b.Side == side) n++;
            return n;
        }

        void Undo()
        {
            while (undoStack.Count > 0)
            {
                Block b = undoStack[undoStack.Count - 1];
                undoStack.RemoveAt(undoStack.Count - 1);
                if (b != null && blocks.Contains(b))
                {
                    ReturnToBag(b);
                    return;
                }
            }
            Toast("Nothing to undo");
        }

        void OnClearPressed()
        {
            if (CountBlocks(editSide) == 0) { Toast("Nothing to clear"); return; }
            if (armed != Armed.Clear)
            {
                Arm(Armed.Clear);
                Toast("Tap CLEAR again to return all blocks");
                return;
            }
            armed = Armed.None;
            for (int i = blocks.Count - 1; i >= 0; i--)
                if (blocks[i].Side == editSide) ReturnToBag(blocks[i]);
            undoStack.Clear();
        }

        void OnDonePressed()
        {
            if (CountBlocks(editSide) == 0 && armed != Armed.Done)
            {
                Arm(Armed.Done);
                Toast("No blocks placed! Tap again to continue");
                return;
            }
            armed = Armed.None;
            Sfx.Play(Sfx.Click);
            FinishPrep();
        }

        void Arm(Armed what)
        {
            armed = what;
            armedUntil = Time.unscaledTime + 2.5f;
        }

        void CycleSpeed()
        {
            GameSettings.ClashSpeed = (GameSettings.ClashSpeed + 1) % Speeds.Length;
            GameSettings.Save();
            if (phase == Phase.Action) Time.timeScale = Speeds[GameSettings.ClashSpeed];
            Sfx.Play(Sfx.Click);
        }

        void Toast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + 2f;
        }

        static void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (GameSettings.Vibration) Handheld.Vibrate();
#endif
        }

        // ---------- UI layout & input ----------

        void LayoutUI()
        {
            Rect safe = Screen.safeArea;
            float top = Screen.height - safe.yMax;
            float bottom = Screen.height - safe.yMin;
            float cy = Screen.height - safe.center.y; // กึ่งกลางจอ (พิกัด GUI)
            unit = Mathf.Min(Screen.width, Screen.height);
            float h = unit * 0.11f;
            float half = safe.width / 2f;
            float third = safe.width / 3f;

            infoRect = new Rect(safe.x, top, safe.width * 0.35f, h);
            doneButton = new Rect(safe.x + safe.width * 0.35f, top, safe.width * 0.5f, h);
            gearButton = new Rect(safe.x + safe.width * 0.85f, top, safe.width * 0.15f, h);
            heartBar = new Rect(safe.x, top + h, safe.width, h * 0.7f);
            statusRect = new Rect(safe.x, top + h * 1.7f, safe.width, h * 0.6f);

            bagBar = new Rect(safe.x, bottom - h * 1.3f, safe.width, h * 1.3f);
            float toolH = h * 0.8f;
            toolRow = new Rect(safe.x, bagBar.y - toolH, safe.width, toolH);
            undoButton = new Rect(safe.x, toolRow.y, half, toolH);
            clearButton = new Rect(safe.x + half, toolRow.y, half, toolH);
            dropZone = new Rect(safe.x, toolRow.y, safe.width, toolH + bagBar.height);
            for (int i = 0; i < slots.Length; i++)
                slots[i] = new Rect(safe.x + third * i, bagBar.y, third, bagBar.height);

            centerText = new Rect(safe.x, cy - h * 2.6f, safe.width, h * 2.2f);
            centerButton = new Rect(safe.x + safe.width * 0.2f, cy + h * 0.3f, safe.width * 0.6f, h * 1.3f);
            toastRect = new Rect(safe.x + safe.width * 0.1f,
                (phase == Phase.Prep ? toolRow.y : bagBar.y) - h * 0.85f, safe.width * 0.8f, h * 0.7f);

            float panelW = Mathf.Min(safe.width * 0.92f, unit * 1.1f);
            rowH = Mathf.Min(unit * 0.1f, safe.height * 0.88f / 8.5f);
            float panelH = rowH * 8.5f;
            settingsPanel = new Rect(safe.center.x - panelW / 2f, cy - panelH / 2f, panelW, panelH);
        }

        Rect SettingsRow(int i)
        {
            return new Rect(settingsPanel.x + rowH * 0.25f, settingsPanel.y + rowH * 0.25f + i * rowH,
                settingsPanel.width - rowH * 0.5f, rowH);
        }

        // เช็กว่าแตะโดนปุ่มไหม และจดไว้เพื่อให้ปุ่มกะพริบสั้น ๆ
        bool Hit(Rect r, Vector2 p)
        {
            if (!r.Contains(p)) return false;
            flashRect = r;
            flashTime = Time.unscaledTime;
            return true;
        }

        // คืน true ถ้าการแตะนี้เป็นของ UI
        bool HandleUIPress(Vector2 p)
        {
            if (phase == Phase.Handover)
            {
                if (Hit(gearButton, p)) settingsOpen = true;
                else if (Hit(centerButton, p)) { Sfx.Play(Sfx.Click); BeginPrep(); }
                return true;
            }
            if (phase == Phase.GameOver)
            {
                if (Hit(centerButton, p)) NewGame();
                return true;
            }
            if (Hit(gearButton, p))
            {
                if (phase == Phase.Prep) settingsOpen = true;
                return true;
            }
            if (Hit(doneButton, p))
            {
                if (phase == Phase.Prep) OnDonePressed();
                else if (phase == Phase.Action) CycleSpeed();
                return true;
            }
            if (phase == Phase.Prep)
            {
                if (Hit(undoButton, p)) { Undo(); return true; }
                if (Hit(clearButton, p)) { OnClearPressed(); return true; }
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!Hit(slots[i], p)) continue;
                    selected = i;
                    Sfx.Play(Sfx.Click);
                    return true;
                }
            }
            return infoRect.Contains(p) || heartBar.Contains(p) || statusRect.Contains(p);
        }

        void HandleSettingsPress(Vector2 p)
        {
            if (!settingsPanel.Contains(p)) { settingsOpen = false; return; }

            if (Hit(SettingsRow(1), p))
            {
                GameSettings.Vibration = !GameSettings.Vibration;
                GameSettings.Save();
                if (GameSettings.Vibration) Vibrate();
            }
            else if (Hit(SettingsRow(2), p))
            {
                GameSettings.Sound = !GameSettings.Sound;
                Sfx.Enabled = GameSettings.Sound;
                GameSettings.Save();
                Sfx.Play(Sfx.Click);
            }
            else if (Hit(SettingsRow(3), p))
            {
                Rect r = SettingsRow(3);
                float step = 0f;
                if (p.x < r.x + r.width / 3f) step = -0.25f;
                else if (p.x > r.xMax - r.width / 3f) step = 0.25f;
                GameSettings.CameraSpeed = Mathf.Clamp(GameSettings.CameraSpeed + step, 0.5f, 2f);
                iso.Sensitivity = GameSettings.CameraSpeed;
                GameSettings.Save();
            }
            else if (Hit(SettingsRow(4), p))
            {
                GameSettings.Hints = !GameSettings.Hints;
                GameSettings.Save();
            }
            else if (Hit(SettingsRow(5), p))
            {
                iso.ResetView();
            }
            else if (Hit(SettingsRow(6), p))
            {
                if (armed != Armed.Restart) Arm(Armed.Restart);
                else
                {
                    armed = Armed.None;
                    settingsOpen = false;
                    NewGame();
                }
            }
            else if (Hit(SettingsRow(7), p))
            {
                settingsOpen = false;
            }
        }

        // ---------- UI drawing ----------

        void EnsureStyles()
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    wordWrap = true,
                };
                labelStyle.normal.textColor = Color.white;
            }
            labelStyle.fontSize = Mathf.RoundToInt(Mathf.Max(unit, 100f) * 0.032f);
            smallSize = Mathf.RoundToInt(labelStyle.fontSize * 0.7f);
        }

        static Rect Inset(Rect r, float amount)
        {
            return new Rect(r.x + amount, r.y + amount, r.width - amount * 2f, r.height - amount * 2f);
        }

        void Panel(Rect r, string text, Color bg)
        {
            Color shown = bg;
            if (r == flashRect && Time.unscaledTime - flashTime < 0.12f)
                shown = Color.Lerp(bg, Color.white, 0.35f);
            GUI.color = shown;
            GUI.DrawTexture(Inset(r, 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (!string.IsNullOrEmpty(text)) GUI.Label(r, text, labelStyle);
        }

        string Small(string text) { return "<size=" + smallSize + ">" + text + "</size>"; }
        static string OnOff(bool on) { return on ? "ON" : "OFF"; }

        void OnGUI()
        {
            EnsureStyles();
            if (phase == Phase.Handover || phase == Phase.GameOver) DrawFullScreenMessage();
            else DrawPlayScreen();
            if (settingsOpen) DrawSettings();
        }

        void DrawFullScreenMessage()
        {
            bool handover = phase == Phase.Handover;
            GUI.color = new Color(0.05f, 0.05f, 0.08f, handover ? 1f : 0.88f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            DrawHearts();

            if (handover)
            {
                string who = "P" + (PlayerFor(editSide) + 1) + " " + editSide.ToString().ToUpper();
                string text = "ROUND " + round + "\n";
                if (editSide == Side.Attacker && summary.Length > 0) text += Small(summary) + "\n";
                text += "Pass the device to " + who;
                if (GameSettings.Hints) text += "\n" + Small("The other player should look away");
                GUI.Label(centerText, text, labelStyle);
                Panel(centerButton, "I AM P" + (PlayerFor(editSide) + 1), GoodBg);
                DrawGear();
            }
            else
            {
                GUI.Label(centerText, "GAME OVER\nP" + (winner + 1) + " WINS\n" + Small("after " + round + " rounds"), labelStyle);
                Panel(centerButton, "PLAY AGAIN", GoodBg);
            }
        }

        void DrawPlayScreen()
        {
            bool prep = phase == Phase.Prep;
            string who = "P" + (PlayerFor(editSide) + 1) + " " + editSide.ToString().ToUpper();

            Panel(infoRect, "ROUND " + round + (prep ? "\n" + who : ""), PanelBg);

            string doneText;
            Color doneColor;
            if (prep)
            {
                bool warn = armed == Armed.Done;
                doneText = warn ? "NO BLOCKS!\nTAP AGAIN" : (editSide == Side.Attacker ? "DONE" : "START CLASH");
                doneColor = warn ? WarnBg : (editSide == Side.Attacker ? GoodBg : DangerBg);
            }
            else
            {
                doneText = "CLASHING " + actionTime.ToString("0.0") + "s\n" +
                    Small("speed x" + Speeds[GameSettings.ClashSpeed].ToString("0") + "  (tap to change)");
                doneColor = PanelBg;
            }
            Panel(doneButton, doneText, doneColor);
            if (prep) DrawGear();
            DrawHearts();

            string status = "";
            if (gesture == Gesture.DragBlock) status = "Drop it on the bag bar to take it back";
            else if (prep)
            {
                status = "Placed " + CountBlocks(editSide);
                if (GameSettings.Hints) status += "   |   Tap: place   Hold block: drag to bag   Drag: rotate   Pinch: zoom";
            }
            else if (GameSettings.Hints) status = "Drag: rotate   Pinch: zoom";
            Panel(statusRect, status, PanelBg);

            if (prep)
            {
                if (gesture == Gesture.DragBlock)
                {
                    bool over = dropZone.Contains(ToGui(lastPos));
                    Panel(toolRow, "DROP HERE TO RETURN TO BAG", over ? new Color(0.2f, 0.65f, 0.35f, 1f) : GoodBg);
                }
                else
                {
                    Panel(undoButton, "UNDO", ButtonBg);
                    Panel(clearButton, armed == Armed.Clear ? "TAP AGAIN" : "CLEAR ALL", armed == Armed.Clear ? WarnBg : ButtonBg);
                }
                DrawSlots();
            }

            if (Time.unscaledTime < toastUntil) Panel(toastRect, toast, new Color(0.1f, 0.1f, 0.14f, 0.96f));
        }

        void DrawGear()
        {
            Panel(gearButton, "", ButtonBg);
            float w = gearButton.height * 0.4f;
            float bar = gearButton.height * 0.07f;
            float x = gearButton.center.x - w / 2f;
            GUI.color = Color.white;
            for (int i = -1; i <= 1; i++)
                GUI.DrawTexture(new Rect(x, gearButton.center.y + i * bar * 2.4f - bar / 2f, w, bar), Texture2D.whiteTexture);
        }

        void DrawSlots()
        {
            int player = PlayerFor(editSide);
            for (int i = 0; i < slots.Length; i++)
            {
                BlockType type = BlockType.All[i];
                int count = bag[player][i];
                Rect r = slots[i];
                Panel(r, "", i == selected ? SelectedBg : ButtonBg);

                float sq = r.height * 0.4f;
                Rect swatch = new Rect(r.x + r.height * 0.15f, r.y + (r.height - sq) / 2f, sq, sq);
                GUI.color = count > 0 ? type.ColorFor(editSide) : new Color(0.3f, 0.3f, 0.3f);
                GUI.DrawTexture(swatch, Texture2D.whiteTexture);
                GUI.color = Color.white;

                Rect text = new Rect(swatch.xMax, r.y, r.xMax - swatch.xMax - r.height * 0.05f, r.height);
                string line = type.Name + "  x" + count + "\n" + Small("mass " + type.Mass.ToString("0") + "  hp " + type.Health.ToString("0"));
                if (count <= 0) line = "<color=#777777>" + line + "</color>";
                GUI.Label(text, line, labelStyle);

                if (i == selected)
                {
                    float t = 3f;
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, t), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.x + 2f, r.yMax - 2f - t, r.width - 4f, t), Texture2D.whiteTexture);
                }
            }
        }

        void DrawHearts()
        {
            float half = heartBar.width / 2f;
            float icon = Mathf.Min(heartBar.height * 0.9f, half / 6f);
            int active = phase == Phase.Prep ? PlayerFor(editSide) : -1;
            for (int p = 0; p < 2; p++)
            {
                float x = heartBar.x + half * p;
                Panel(new Rect(x, heartBar.y, half, heartBar.height), "",
                    p == active ? new Color(0.18f, 0.24f, 0.38f, 0.95f) : PanelBg);

                string role = PlayerFor(Side.Attacker) == p ? "ATK" : "DEF";
                GUI.Label(new Rect(x + icon * 0.1f, heartBar.y, icon * 2.6f, heartBar.height),
                    "P" + (p + 1) + " " + hearts[p] + "/" + MaxHearts + "\n" + Small(role), labelStyle);

                for (int i = 0; i < MaxHearts; i++)
                {
                    Rect r = new Rect(x + icon * (2.8f + i * 1.05f), heartBar.y + (heartBar.height - icon) / 2f, icon, icon);
                    GUI.DrawTexture(r, i < hearts[p] ? heartIcon : brokenIcon);
                }
            }
        }

        void DrawSettings()
        {
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Panel(settingsPanel, "", PanelBg);

            GUI.Label(SettingsRow(0), "<b>SETTINGS</b>", labelStyle);
            Panel(SettingsRow(1), "Vibration:  " + OnOff(GameSettings.Vibration), ButtonBg);
            Panel(SettingsRow(2), "Sound:  " + OnOff(GameSettings.Sound), ButtonBg);

            Rect cam = SettingsRow(3);
            float t = cam.width / 3f;
            Panel(new Rect(cam.x, cam.y, t, cam.height), "<", ButtonBg);
            Panel(new Rect(cam.x + t, cam.y, t, cam.height), "Camera speed  " + GameSettings.CameraSpeed.ToString("0.00") + "x", PanelBg);
            Panel(new Rect(cam.x + t * 2f, cam.y, t, cam.height), ">", ButtonBg);

            Panel(SettingsRow(4), "Hints:  " + OnOff(GameSettings.Hints), ButtonBg);
            Panel(SettingsRow(5), "Reset camera view", ButtonBg);
            Panel(SettingsRow(6), armed == Armed.Restart ? "TAP AGAIN TO RESTART" : "Restart game",
                armed == Armed.Restart ? WarnBg : DangerBg);
            Panel(SettingsRow(7), "CLOSE", GoodBg);
        }
    }
}
