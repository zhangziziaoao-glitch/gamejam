using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 房间里能交互的地方。〔2026-12-12 Claude 新建〕
    /// 名字和 T05 的 Hotspot 分开，免得两边合并时撞名；T05 合并后在 Interact 事件里转给 GameController.Interact(Hotspot)。
    /// </summary>
    public enum RoomHotspot
    {
        None,
        Window,
        Fireplace
    }

    /// <summary>一个交互点的数据，由搭场景菜单按 room_main.json 的 hotspots 填。〔2026-12-12 Claude 新建〕</summary>
    [Serializable]
    public sealed class RoomHotspotDef
    {
        public RoomHotspot id;
        [Tooltip("提示框上的名字，如「窗口」")]
        public string label;
        [Tooltip("猫站在这里交互（脚底，世界坐标）；点它、按 1/2 时猫走到 / 瞬移到这里")]
        public Vector2 standPoint;
        [Tooltip("「E 窗口」提示框画在这里（物件上方，世界坐标）")]
        public Vector2 promptPoint;
        [Tooltip("第一视角里屋里那层按这一点的屋里光 + 炉火光染色")]
        public Vector2 lightPoint;
        [Tooltip("猫脚底离 standPoint 多近算「走近了」（世界单位）")]
        public float reach = 1.6f;
        [Tooltip("在房间里点这块就走过去交互")]
        public Collider2D clickArea;
        [Tooltip("第一视角画面的根节点；空 = 不切画面，只发 Interact 事件（以后的树、床）")]
        public GameObject view;
        [Tooltip("第一视角里窗外那层：跟屋外光（时间）变色")]
        public SpriteRenderer outsideLayer;
        [Tooltip("第一视角里屋里那层：跟屋里光和炉火变色")]
        public SpriteRenderer insideLayer;
        [Tooltip("点一下时盖在物件上的提亮图（hl_*.png，吃灯光），一呼一吸。〔2026-12-12 Claude 新建〕")]
        public SpriteRenderer highlight;
        [Tooltip("点一下时物件外面一整圈描边（hlo_*.png，不吃灯光）。〔2026-12-12 Claude 新建：用户要「完全描边」〕")]
        public SpriteRenderer outline;
    }

    /// <summary>
    /// 走近窗口 / 壁炉按 E 切第一视角，Esc / 右键 / 「回到屋里」退回（GDD 2.3、2.4、3.1–3.3）。〔2026-12-12 Claude 新建〕
    /// 鼠标：点一下物件先高亮，再点一下同一个才进去（远就先走过去）——用户 2026-12-12 对界面提的要求，房间里照做。〔2026-12-12 Claude 改〕
    /// 切换 0.4 秒：先 0.2 秒朝物件推近、变暗，换画面，再 0.2 秒亮起来；退回时反过来，猫还站在物件前。
    /// 第一视角里的面板（交易、添柴、烹饪）归 T05：订阅 ViewOpened / ViewClosed 显示、收起。
    /// 这里画的按钮和「添木头」是临时的，T05 面板来了就删。
    /// </summary>
    public sealed class RoomHotspots : MonoBehaviour
    {
        public GreyboxController controller;
        public Camera cam;
        public List<RoomHotspotDef> spots = new List<RoomHotspotDef>();
        [Tooltip("切换的一半（暗下去或亮起来）用几秒；合起来 0.4 秒（GDD 3.3）")]
        public float halfFade = 0.2f;
        [Tooltip("切换时镜头推近多少（0.08 = 画面放大 8%）")]
        public float pushIn = 0.08f;

        /// <summary>玩家用了一个交互点（按 E、点它、按 1/2）。T05 合并后接到 GameController.Interact。</summary>
        public event Action<RoomHotspot> Interact;
        /// <summary>第一视角画面换上了（还在亮起来）。T05 在这里打开对应面板。</summary>
        public event Action<RoomHotspot> ViewOpened;
        /// <summary>第一视角画面收起了（屏幕全暗的那一刻）。</summary>
        public event Action<RoomHotspot> ViewClosed;

        public RoomHotspot Open { get; private set; }
        public RoomHotspot Near { get; private set; }
        /// <summary>点了一下、正在高亮的物件。〔2026-12-12 Claude 新建〕</summary>
        public RoomHotspot Selected { get; private set; }

        /// <summary>没在切换（第一视角里的东西这时才接受鼠标）。〔2026-12-12 Claude 新建〕</summary>
        public bool Settled
        {
            get { return _phase == Phase.Idle; }
        }

        /// <summary>在第一视角里或正在切换：房间里的点击、走路都不处理。</summary>
        public bool Busy
        {
            get { return Open != RoomHotspot.None || _phase != Phase.Idle; }
        }

        private enum Phase
        {
            Idle,
            Out,
            In
        }

        private Phase _phase;
        private float _t;
        private RoomHotspot _from;
        private RoomHotspot _next;
        private RoomHotspot _pending;
        private Vector3 _camPos;
        private float _camSize;
        private bool _camSaved;
        private float _fade;

        private Font _font;
        private Texture2D _boxTex;
        private Texture2D _keyTex;

        private void Start()
        {
            if (cam != null)
            {
                _camPos = cam.transform.position;
                _camSize = cam.orthographicSize;
                _camSaved = true;
            }

            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i] != null && spots[i].view != null)
                    spots[i].view.SetActive(false);
                if (spots[i] != null && spots[i].highlight != null)
                    spots[i].highlight.enabled = false;
                if (spots[i] != null && spots[i].outline != null)
                    spots[i].outline.enabled = false;
            }

            _font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC" }, 22);
            _boxTex = SolidTexture(new Color(0.11f, 0.08f, 0.07f, 0.78f));
            _keyTex = SolidTexture(new Color(0.96f, 0.90f, 0.78f, 1f));
        }

        private void Update()
        {
            if (controller == null || controller.player == null)
                return;

            StepHighlight();

            if (_phase != Phase.Idle)
            {
                StepTransition(Time.deltaTime);
                return;
            }

            if (Open != RoomHotspot.None)
            {
                ApplyTint(Find(Open));
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.E))
                    Go(RoomHotspot.None);
                else if (Input.GetKeyDown(KeyCode.Alpha1) && Open != RoomHotspot.Fireplace)
                    Jump(RoomHotspot.Fireplace);
                else if (Input.GetKeyDown(KeyCode.Alpha2) && Open != RoomHotspot.Window)
                    Jump(RoomHotspot.Window);
                return;
            }

            Near = FindNear();

            // 点了远处的窗口 / 壁炉：走到了就自动打开；走不过去（被挡住停下）就算了
            if (_pending != RoomHotspot.None && !controller.IsMoving)
            {
                RoomHotspotDef p = Find(_pending);
                _pending = RoomHotspot.None;
                if (p != null && InReach(p))
                    Use(p);
            }

            if (Input.GetKeyDown(KeyCode.E) && Near != RoomHotspot.None)
                Use(Find(Near));
            else if (Input.GetKeyDown(KeyCode.Alpha1))
                Jump(RoomHotspot.Fireplace);
            else if (Input.GetKeyDown(KeyCode.Alpha2))
                Jump(RoomHotspot.Window);
        }

        /// <summary>
        /// 房间里点了一下：点中窗口 / 壁炉就处理并返回 true；否则取消高亮、返回 false，由控制器当成点地板。
        /// 第一下只高亮；高亮着再点同一个才进去（近就打开，远就先走过去，到了自动打开）。〔2026-12-12 Claude 改：用户要「点一下高亮、再点一下进去」〕
        /// 任何一次点击都会取消之前「走过去再打开」的打算（GDD 3.2：中途点地板可取消）。
        /// </summary>
        public bool TryClick(Vector2 worldPoint)
        {
            _pending = RoomHotspot.None;
            if (Busy)
                return true;

            for (int i = 0; i < spots.Count; i++)
            {
                RoomHotspotDef def = spots[i];
                if (def == null || def.clickArea == null || !def.clickArea.OverlapPoint(worldPoint))
                    continue;

                if (Selected != def.id)
                {
                    Selected = def.id;
                    return true;
                }

                if (InReach(def))
                {
                    Use(def);
                }
                else
                {
                    controller.SetTarget(def.standPoint);
                    _pending = def.id;
                }
                return true;
            }
            Selected = RoomHotspot.None;
            return false;
        }

        /// <summary>直接打开某个第一视角（快捷键 1/2）：猫瞬移到物件前再切（GDD 3.1）。</summary>
        public void Jump(RoomHotspot id)
        {
            RoomHotspotDef def = Find(id);
            if (def == null || _phase != Phase.Idle)
                return;
            controller.Teleport(def.standPoint);
            Use(def);
        }

        /// <summary>从第一视角回到屋里。</summary>
        public void Close()
        {
            if (Open != RoomHotspot.None && _phase == Phase.Idle)
                Go(RoomHotspot.None);
        }

        private void Use(RoomHotspotDef def)
        {
            if (def == null)
                return;
            _pending = RoomHotspot.None;
            Selected = RoomHotspot.None;
            controller.CancelMove();
            controller.FaceTowards(def.promptPoint.x);

            if (Interact != null)
                Interact(def.id);
            if (def.view != null)
                Go(def.id);
        }

        private void Go(RoomHotspot target)
        {
            if (target == Open || _phase != Phase.Idle)
                return;
            _from = Open;
            _next = target;
            _phase = Phase.Out;
            _t = 0f;
        }

        private void StepTransition(float dt)
        {
            _t += dt;
            float k = halfFade > 0.0001f ? Mathf.Clamp01(_t / halfFade) : 1f;
            float ease = k * k * (3f - 2f * k);

            if (_phase == Phase.Out)
            {
                _fade = k;
                if (_from == RoomHotspot.None)
                    PushCamera(Find(_next), ease);   // 从房间朝物件推近
                else
                    ScaleView(Find(_from), 1f + pushIn * 0.5f * ease); // 从一个第一视角切走：画面再推近一点

                if (k >= 1f)
                    Swap();
            }
            else
            {
                _fade = 1f - k;
                if (Open != RoomHotspot.None)
                    ScaleView(Find(Open), 1f + pushIn * 0.5f * (1f - ease)); // 新画面从略大收回原大
                else
                    PushCamera(Find(_from), 1f - ease); // 回到房间：从物件前拉远

                if (k >= 1f)
                {
                    _phase = Phase.Idle;
                    _fade = 0f;
                    RestoreCamera();
                    if (Open != RoomHotspot.None)
                        ScaleView(Find(Open), 1f);
                }
            }
        }

        /// <summary>全暗的那一刻换画面。</summary>
        private void Swap()
        {
            RoomHotspotDef from = Find(_from);
            if (from != null && from.view != null)
            {
                ScaleView(from, 1f);
                from.view.SetActive(false);
            }
            if (_from != RoomHotspot.None && ViewClosed != null)
                ViewClosed(_from);

            RestoreCamera();
            Open = _next;

            RoomHotspotDef to = Find(Open);
            if (to != null && to.view != null)
            {
                to.view.SetActive(true);
                ScaleView(to, 1f + pushIn * 0.5f);
                ApplyTint(to);
            }
            else if (Open == RoomHotspot.None && from != null)
            {
                PushCamera(from, 1f); // 从推近的位置开始拉远
            }

            if (Open != RoomHotspot.None && ViewOpened != null)
                ViewOpened(Open);

            _phase = Phase.In;
            _t = 0f;
        }

        /// <summary>镜头朝物件推近：画面放大 pushIn，中心往物件挪，但不露出房间图外面。</summary>
        private void PushCamera(RoomHotspotDef def, float amount)
        {
            if (cam == null || !_camSaved || def == null)
                return;
            float zoom = pushIn * amount;
            cam.orthographicSize = _camSize * (1f - zoom);
            float maxX = _camSize * cam.aspect * zoom;
            float maxY = _camSize * zoom;
            Vector2 off = def.promptPoint - (Vector2)_camPos;
            off.x = Mathf.Clamp(off.x, -maxX, maxX);
            off.y = Mathf.Clamp(off.y, -maxY, maxY);
            cam.transform.position = new Vector3(_camPos.x + off.x, _camPos.y + off.y, _camPos.z);
        }

        private void RestoreCamera()
        {
            if (cam == null || !_camSaved)
                return;
            cam.orthographicSize = _camSize;
            cam.transform.position = _camPos;
        }

        /// <summary>
        /// 高亮的那个：一整圈描边常亮（透明度 0.85–1 轻轻呼吸），物件本身提亮一呼一吸（0.35–0.75，约 1.5 秒一次）；
        /// 其他的关掉。在第一视角里不显示。
        /// </summary>
        private void StepHighlight()
        {
            float wave = Mathf.Sin(Time.time * 4.2f);
            for (int i = 0; i < spots.Count; i++)
            {
                RoomHotspotDef def = spots[i];
                if (def == null)
                    continue;
                bool on = def.id == Selected && Open == RoomHotspot.None;
                if (def.highlight != null)
                {
                    def.highlight.enabled = on;
                    if (on)
                        def.highlight.color = new Color(1f, 1f, 1f, 0.55f + 0.2f * wave);
                }
                if (def.outline != null)
                {
                    def.outline.enabled = on;
                    if (on)
                        def.outline.color = new Color(1f, 1f, 1f, 0.925f + 0.075f * wave);
                }
            }
        }

        private static void ScaleView(RoomHotspotDef def, float s)
        {
            if (def != null && def.view != null)
                def.view.transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>第一视角的图不吃 2D 灯光，按房间当前的光手动染色：窗外跟时间，屋里跟屋里光和炉火。</summary>
        private void ApplyTint(RoomHotspotDef def)
        {
            if (def == null)
                return;
            if (def.outsideLayer != null)
                def.outsideLayer.color = controller.OutdoorTint;
            if (def.insideLayer != null)
                def.insideLayer.color = controller.LightAt(def.lightPoint);
        }

        private RoomHotspotDef Find(RoomHotspot id)
        {
            if (id == RoomHotspot.None)
                return null;
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i] != null && spots[i].id == id)
                    return spots[i];
            }
            return null;
        }

        private bool InReach(RoomHotspotDef def)
        {
            return Vector2.Distance(controller.player.position, def.standPoint) <= def.reach;
        }

        private RoomHotspot FindNear()
        {
            RoomHotspot best = RoomHotspot.None;
            float bestD = float.MaxValue;
            for (int i = 0; i < spots.Count; i++)
            {
                RoomHotspotDef def = spots[i];
                if (def == null)
                    continue;
                float d = Vector2.Distance(controller.player.position, def.standPoint);
                if (d <= def.reach && d < bestD)
                {
                    bestD = d;
                    best = def.id;
                }
            }
            return best;
        }

        private void OnGUI()
        {
            GUI.depth = -10; // 画在调试面板、纸纹、冰花上面
            if (controller == null)
                return;

            float s = Screen.height / 1080f;

            if (_phase == Phase.Idle && Open == RoomHotspot.None && Near != RoomHotspot.None)
                DrawPrompt(Find(Near), s);

            if (_phase == Phase.Idle && Open != RoomHotspot.None)
                DrawViewButtons(s);

            if (_fade > 0.001f)
            {
                Color prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, _fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }
        }

        /// <summary>物件上方的「E 窗口」提示（GDD 3.2、15.2），轻轻上下浮动。</summary>
        private void DrawPrompt(RoomHotspotDef def, float s)
        {
            if (def == null || cam == null)
                return;

            Vector3 sp = cam.WorldToScreenPoint(def.promptPoint);
            float bob = Mathf.Sin(Time.time * 3f) * 3f * s;

            GUIStyle text = NewStyle(Mathf.RoundToInt(22f * s), new Color(0.98f, 0.94f, 0.86f, 1f));
            GUIStyle key = NewStyle(Mathf.RoundToInt(20f * s), new Color(0.15f, 0.10f, 0.08f, 1f));
            key.fontStyle = FontStyle.Bold;

            string label = string.IsNullOrEmpty(def.label) ? def.id.ToString() : def.label;
            Vector2 size = text.CalcSize(new GUIContent(label));
            float keyW = 30f * s;
            float pad = 8f * s;
            float h = Mathf.Max(size.y, keyW) + pad * 2f;
            float w = pad + keyW + pad + size.x + pad * 1.5f;

            Rect box = new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h * 0.5f + bob, w, h);
            GUI.DrawTexture(box, _boxTex);
            Rect keyRect = new Rect(box.x + pad, box.y + (h - keyW) * 0.5f, keyW, keyW);
            GUI.DrawTexture(keyRect, _keyTex);
            GUI.Label(keyRect, "E", key);
            GUI.Label(new Rect(keyRect.xMax + pad, box.y, size.x + pad, h), label, text);
        }

        /// <summary>第一视角右上角：回到屋里、去另一个第一视角（GDD 3.3）；壁炉里临时的「添木头」。T05 面板来了就删。</summary>
        private void DrawViewButtons(float s)
        {
            GUIStyle button = new GUIStyle(GUI.skin.button);
            button.fontSize = Mathf.RoundToInt(20f * s);
            if (_font != null)
                button.font = _font;

            float bw = 200f * s;
            float bh = 44f * s;
            float m = 16f * s;
            Rect back = new Rect(Screen.width - bw - m, m, bw, bh);
            if (GUI.Button(back, "回到屋里  Esc", button))
                Close();

            Rect other = new Rect(back.x, back.yMax + 8f * s, bw, bh);
            if (Open == RoomHotspot.Window && Find(RoomHotspot.Fireplace) != null)
            {
                if (GUI.Button(other, "去壁炉  1", button))
                    Jump(RoomHotspot.Fireplace);
            }
            else if (Open == RoomHotspot.Fireplace && Find(RoomHotspot.Window) != null)
            {
                if (GUI.Button(other, "去窗口  2", button))
                    Jump(RoomHotspot.Window);
            }

            if (Open == RoomHotspot.Fireplace)
            {
                Rect wood = new Rect((Screen.width - bw * 1.3f) * 0.5f, Screen.height - bh - 40f * s, bw * 1.3f, bh);
                if (GUI.Button(wood, "添木头（临时）  火 " + controller.Fire + "/" + controller.maxFire, button))
                    controller.AddWood();
            }
        }

        private GUIStyle NewStyle(int size, Color color)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = size;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = color;
            if (_font != null)
                style.font = _font;
            return style;
        }

        private static Texture2D SolidTexture(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }
    }
}
