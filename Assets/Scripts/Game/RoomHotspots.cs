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
        Fireplace,
        Tree, // 〔2026-12-12 Claude 新建〕小茶树：屋里直接摇，不切画面（RoomActions）
        Bed   // 〔2026-12-12 Claude 新建〕床：弹「睡下吗」小卡片（RoomActions）
    }

    /// <summary>一个交互点的数据，由搭场景菜单按 room_main.json 的 hotspots 填。〔2026-12-12 Claude 新建〕</summary>
    [Serializable]
    public sealed class RoomHotspotDef
    {
        public RoomHotspot id;
        [Tooltip("名字，如「窗口」（壁炉里的提示用）")]
        public string label;
        [Tooltip("猫站在这里交互（脚底，世界坐标）；点它、按 1/2 时猫走到 / 瞬移到这里")]
        public Vector2 standPoint;
        [Tooltip("物件中心偏上（世界坐标）：切换时镜头朝这里推近，猫朝这边转身")]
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
        [Tooltip("盖在物件上的提亮图（hl_*.png，吃灯光）。〔2026-12-12 Claude 新建〕")]
        public SpriteRenderer highlight;
        [Tooltip("物件外面一圈暖红的光（hlo_*.png，不吃灯光）。〔2026-12-12 Claude 新建：用户要「完全描边」；同日改成亮红光〕")]
        public SpriteRenderer outline;
    }

    /// <summary>
    /// 走近窗口 / 壁炉按 E 切第一视角，Esc / 右键 / 「回到屋里」退回（GDD 2.3、2.4、3.1–3.3）。〔2026-12-12 Claude 新建〕
    /// 鼠标：点一下物件先高亮，再点一下同一个才进去（远就先走过去）——用户 2026-12-12 对界面提的要求，房间里照做。〔2026-12-12 Claude 改〕
    /// 〔2026-12-12 Claude 改：用户「要那些亮红光，而不是一个小框」〕不再画「E 窗口」小框。能交互的东西自己会亮：
    /// 鼠标移上去、或猫走到跟前 → 外面一圈暖红光淡淡亮起；点一下 → 光一闪变满、一呼一吸，「叮」一声；再点一下 → 进去。
    /// 切换 0.4 秒：先 0.2 秒朝物件推近、变暗，换画面，再 0.2 秒亮起来；退回时反过来，猫还站在物件前。
    /// 第一视角里的东西：窗口是 WindowSill（交易），壁炉是 FireplaceView（拖柴、烤东西），都挂在各自的画面上，画面关着就停着。
    /// 茶树、床没有第一视角（view 为空）：用了只发 Interact，由 RoomActions 在屋里处理（摇树、睡前卡片）。〔2026-12-12 Claude 改：临时「添木头」按钮删了〕
    /// 按钮、提示用 UiKit（ui_kit 画风）画〔2026-12-12 Claude 改〕。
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
        /// <summary>鼠标正停在上面的物件。〔2026-12-12 Claude 新建〕</summary>
        public RoomHotspot Hovered { get; private set; }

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
        private float[] _glow = new float[0];
        private float _flash;
        private RoomHotspot _flashOn;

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
        }

        private void Update()
        {
            if (WinterUI.Blocked) return; // 〔2026-12-12 Codex 改〕
            if (controller == null || controller.player == null)
                return;

            Hovered = _phase == Phase.Idle && Open == RoomHotspot.None ? HoverSpot() : RoomHotspot.None;
            StepHighlight(Time.deltaTime);

            if (_phase != Phase.Idle)
            {
                StepTransition(Time.deltaTime);
                return;
            }

            if (UiKit.Modal)
                return; // 〔2026-12-12 Claude 新建〕睡前卡片、夜里日记盖着：E、1、2、Esc 都不处理

            if (Open != RoomHotspot.None)
            {
                ApplyTint(Find(Open));
                // 〔2026-12-12 Claude 改〕右键点在物品栏上是「生吃」，不算退回屋里
                bool rightBack = Input.GetMouseButtonDown(1) && !UiKit.OverUiScreen(Input.mousePosition);
                if (Input.GetKeyDown(KeyCode.Escape) || rightBack || Input.GetKeyDown(KeyCode.E))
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
                    _flash = 1f;
                    _flashOn = def.id;
                    UiKit.Play(UiKit.Sound.Select, 0.8f);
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

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕不放切换动画、马上回到屋里（夜里日记的黑屏盖着时用：第二天在屋里醒来）。
        /// </summary>
        public void ForceClose()
        {
            RoomHotspot was = Open;
            RoomHotspotDef def = Find(was);
            if (def != null && def.view != null)
            {
                ScaleView(def, 1f);
                def.view.SetActive(false);
            }
            Open = RoomHotspot.None;
            _phase = Phase.Idle;
            _fade = 0f;
            _pending = RoomHotspot.None;
            Selected = RoomHotspot.None;
            RestoreCamera();
            if (was != RoomHotspot.None && ViewClosed != null)
                ViewClosed(was);
        }

        /// <summary>〔2026-12-12 Claude 新建〕某个交互点的数据（RoomActions 要床前站的位置、茶树头顶在哪）。</summary>
        public RoomHotspotDef Def(RoomHotspot id)
        {
            return Find(id);
        }

        private void Use(RoomHotspotDef def)
        {
            if (def == null)
                return;
            _pending = RoomHotspot.None;
            Selected = RoomHotspot.None;
            controller.CancelMove();
            controller.FacePoint(def.promptPoint); // 〔2026-12-12 Claude 改〕茶树、窗口、壁炉在猫上方时转成背影
            if (def.view != null && controller.cat != null)
                controller.cat.Play(CatAnimator.Act.Reach, 0.35f); // 〔2026-12-12 Claude 新建〕伸爪够一下，镜头接着推进

            if (Interact != null)
                Interact(def.id);
            if (def.view != null)
                Go(def.id);
        }

        private void Go(RoomHotspot target)
        {
            if (target == Open || _phase != Phase.Idle)
                return;
            UiKit.Play(UiKit.Sound.Whoosh, 0.55f, target == RoomHotspot.None ? 0.9f : 1f);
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
        /// 亮光〔2026-12-12 Claude 改：用户要「亮红光」〕：鼠标停在上面或猫走到跟前 → 外面一圈暖红光淡淡亮起（0.45）；
        /// 点了一下（Selected）→ 满亮、一呼一吸，点下去那一瞬再闪一下。亮暗 0.1 秒左右跟上，不是一下跳变。在第一视角里不显示。
        /// </summary>
        private void StepHighlight(float dt)
        {
            if (_glow.Length != spots.Count)
                _glow = new float[spots.Count];
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.35f);
            float wave = Mathf.Sin(Time.time * 4.2f);
            for (int i = 0; i < spots.Count; i++)
            {
                RoomHotspotDef def = spots[i];
                if (def == null)
                    continue;
                bool room = Open == RoomHotspot.None;
                float target = !room ? 0f : def.id == Selected ? 1f : (def.id == Hovered || def.id == Near) ? 0.45f : 0f;
                _glow[i] = Mathf.MoveTowards(_glow[i], target, dt / 0.12f);
                float g = _glow[i];
                float pulse = def.id == Selected ? 0.12f * wave : 0f;
                float flash = def.id == _flashOn ? _flash * _flash : 0f;
                bool on = g > 0.001f;
                if (def.highlight != null)
                {
                    def.highlight.enabled = on;
                    if (on)
                        def.highlight.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g * 0.55f + pulse + flash * 0.35f));
                }
                if (def.outline != null)
                {
                    def.outline.enabled = on;
                    if (on)
                        def.outline.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g * 0.9f + pulse * 0.6f + flash * 0.3f));
                }
            }
        }

        /// <summary>鼠标下面是哪个物件（鼠标在界面上时不算）。〔2026-12-12 Claude 新建〕</summary>
        private RoomHotspot HoverSpot()
        {
            if (cam == null || controller.PointerOverUi(Input.mousePosition))
                return RoomHotspot.None;
            Vector2 p = cam.ScreenToWorldPoint(Input.mousePosition);
            for (int i = 0; i < spots.Count; i++)
            {
                RoomHotspotDef def = spots[i];
                if (def != null && def.clickArea != null && def.clickArea.OverlapPoint(p))
                    return def.id;
            }
            return RoomHotspot.None;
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
            {
                Color c = controller.LightAt(def.lightPoint);
                // 〔2026-12-12 Claude 改：用户要「第一人称锅炉清晰一点」——壁炉这张图本来就是炉火照亮的画，整张再乘一遍屋里光会发闷发糊。
                //   只染三成；火小时炉膛变暗由 FireplaceView 单独压〕
                if (def.id == RoomHotspot.Fireplace)
                    c = Color.Lerp(Color.white, c, 0.3f);
                def.insideLayer.color = c;
            }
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
            if (WinterUI.Blocked) return;
            GUI.depth = -10; // 画在调试面板、纸纹、冰花上面
            if (controller == null)
                return;

            float s = Screen.height / 1080f;

            // 〔2026-12-12 Claude 改：用户不要「小框」，走近 / 鼠标停上去由物件自己亮红光表示，见 StepHighlight〕
            if (_phase == Phase.Idle && Open != RoomHotspot.None && !UiKit.Modal)
                DrawViewButtons(s);

            if (_fade > 0.001f)
            {
                Color prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, _fade);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = prev;
            }
        }

        /// <summary>
        /// 第一视角右上角：回到屋里、去另一个第一视角（GDD 3.3）。〔2026-12-12 Claude 改：壁炉里临时的「添木头」删了，换成 FireplaceView 拖柴〕
        /// 〔2026-12-12 Claude 改：用户说按钮「太简单了」「风格接近那个 UI」，换成 ui_kit 的木框按钮，按键写在左边圆角标里〕
        /// </summary>
        private void DrawViewButtons(float s)
        {
            int font = Mathf.RoundToInt(20f * s);
            float bw = 230f * s;
            float bh = 64f * s;
            float m = 18f * s;
            Rect back = new Rect(Screen.width - bw - m, m, bw, bh);
            if (UiKit.Button(back, "回到屋里", "Esc", font))
                Close();

            Rect other = new Rect(back.x, back.yMax + 6f * s, bw, bh);
            if (Open == RoomHotspot.Window && Find(RoomHotspot.Fireplace) != null)
            {
                if (UiKit.Button(other, "去壁炉", "1", font))
                    Jump(RoomHotspot.Fireplace);
            }
            else if (Open == RoomHotspot.Fireplace && Find(RoomHotspot.Window) != null)
            {
                if (UiKit.Button(other, "去窗口", "2", font))
                    Jump(RoomHotspot.Window);
            }
        }

    }
}
