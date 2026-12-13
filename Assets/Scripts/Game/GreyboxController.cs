using System.Collections.Generic;
using GameJam.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameJam.Game
{
    public enum TimeOfDay
    {
        Day,
        Dusk,
        Night
    }

    /// <summary>
    /// T05a 白盒控制器：点地板走路（挡住时自动绕路）、灯光随时间和火势变化、角落调试面板。
    /// 走近窗口 / 壁炉按 E 进第一视角在 RoomHotspots。〔2026-12-12 Claude 改〕
    /// 灯光参数按 ART_BIBLE 9.1（参考视频拆解）来；火 12 的亮度上限按审查第 3 条压到 0.7。
    /// 灯光由白盒自己的火势驱动（Core 的状态属性是 internal set，白盒改不了）。
    /// </summary>
    public sealed class GreyboxController : MonoBehaviour
    {
        [Header("场景")]
        public Camera cam;
        public Transform player;
        public BoxCollider2D playerCollider;
        [Tooltip("可走的地板范围（多边形）。〔2026-12-12 Claude 改：房间换成整张图后地板是斜的四边形〕")]
        public Collider2D floor;
        public Collider2D fireplace;
        public List<Collider2D> blockers = new List<Collider2D>();
        public SpriteAnimator animator;
        public SpriteRenderer playerRenderer;
        [Tooltip("〔2026-12-12 Claude 新建〕正式猫精灵（四向走 / 站 / 摇树 / 伸爪 / 睡觉）。有它时 animator 为空")]
        public CatAnimator cat;
        public Vector3 playerBaseScale = Vector3.one;
        [Tooltip("窗口、壁炉交互点和第一视角切换。〔2026-12-12 Claude 新建〕空 = 老办法：点壁炉直接添柴")]
        public RoomHotspots hotspots;

        [Header("灯光与火")]
        public Light2D outdoorLight;
        public Light2D indoorLight;
        public Light2D wallLight;
        public Light2D fireLight;
        public Light2D lanternLight;
        public SpriteRenderer glowSprite;
        public Material glowMaterial;
        public Material hatchMaterial;
        public Vector3 glowBaseScale = new Vector3(1f, 1f, 1f);
        public Vector2 firePosition = new Vector2(3f, 2f);

        [Header("声音")]
        public AudioSource fireSource;
        public AudioSource windSource;
        public AudioSource bgmSource;

        [Header("数值")]
        public float moveSpeed = 9.65f; // 〔2026-12-12 Claude 改：搭场景时按「横穿地板 1.6 秒」重算，这里只是默认值〕
        public int maxFire = 12;
        [Range(0f, 1.5f)] public float fireIntensityMax = 0.7f; // 〔2026-12-12 Claude 改：对着参考视频调光，见 ART_BIBLE 9.1〕
        [Range(0f, 12f)] public float fireRadiusMax = 9.6f;
        public TimeOfDay time = TimeOfDay.Day;
        [Range(0, 50)] public int roomTemperature = 40;
        public bool paperOverlay = true;
        [Range(0f, 0.05f)] public float paperAlpha = 0.04f;
        [Tooltip("调试面板（滑块、F1–F4 说明）。〔2026-12-12 Claude 改：一天的循环进了 Main，正式界面是 DayHud，调试面板默认藏起来，H 打开〕")]
        public bool showHud = false;

        private GameSession _session;
        /// <summary>
        /// 〔2026-12-12 新号改〕读的时候顺手自愈：丢了就重新开一局（见 EnsureSession），外面谁拿都不会拿到 null。
        /// </summary>
        public GameSession Session
        {
            get { return EnsureSession(); }
            private set { _session = value; }
        }
        /// <summary>
        /// 〔2026-12-12 Claude 新建〕界面通过 Run 做的每一条命令做完后发一次（带日志和预览）：DayHud 用它写夜里日记、冒飘字。
        /// 交易还是 WindowSill 自己 Execute（不花行动、不会天黑），不走这里。
        /// </summary>
        public event System.Action<ExecResult> Executed;
        /// <summary>〔2026-12-12 Claude 新建〕「再来一次」换了一局新的 Session。</summary>
        public event System.Action SessionReplaced;
        public int Fire { get; private set; }
        public string CoreMessage { get; private set; } = string.Empty;
        public Preview LastPreview { get; private set; }
        public bool IsMoving { get; private set; }

        private Vector2 _target;
        private bool _hasTarget;
        // 寻路：地板切成小格，记下每格猫能不能站；点远处时沿格子绕开家具走〔2026-12-12 Claude 新建〕
        private readonly List<Vector2> _path = new List<Vector2>();
        private bool[] _walk;
        private int _gw;
        private int _gh;
        private Vector2 _g0;
        private float _cell;
        private Texture2D _paper;
        private Texture2D _frost;
        private float _frostReach = -1f;
        private float _frostAmount;
        private Font _font;
        private bool _cjk;
        private float _breathTime;
        private Vector2 _clickRing;
        private float _clickRingTime = -10f;
        private float _shakeNoAt = -10f; // 〔2026-12-12 Claude 新建〕「不行」时猫摇头的起始时间

        /// <summary>点地板后的那一圈光：0.45 秒里从大收小、变淡。〔2026-12-12 Claude 新建〕</summary>
        private void DrawClickRing()
        {
            float t = (Time.time - _clickRingTime) / 0.45f;
            if (t < 0f || t > 1f || cam == null || (hotspots != null && hotspots.Busy))
                return;
            Vector3 sp = cam.WorldToScreenPoint(_clickRing);
            float s = Screen.height / 1080f;
            float w = Mathf.Lerp(90f, 46f, t) * s;
            float h = w * 0.42f; // 贴在地上，压扁一点
            UiKit.Ring(new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h * 0.5f, w, h), new Color(1f, 0.85f, 0.6f), 0.8f * (1f - t));
        }

        private readonly Rect _hudRect = new Rect(180f, 214f, 470f, 238f); // 〔2026-12-12 Claude 改：操作说明多两行；同日挪到温度计右边，左上角让给 DayHud 的木牌〕

        // 全局光当前值（用于 1.5 秒渐变）
        private Color _globalColor;
        private float _globalIntensity;
        private float _flickerTime;
        // 屋里环境光当前值，第一视角染色用〔2026-12-12 Claude 新建〕
        private Color _indoorColor = Color.white;
        private float _indoorIntensity = 1f;

        // 〔2026-12-12 Claude 改：对着参考视频调光，见 ART_BIBLE 9.1〕
        //   后期修好后暗角和对比度生效，原来的数整体偏暗（白天地板亮度 0.16，参考 0.57）；夜色原来蓝得太纯，改成偏紫、饱和度低一点。
        private static readonly Color DayColor = new Color(0.880f, 0.950f, 1.000f, 1f);      // #E0F2FF
        private static readonly Color DuskColor = new Color(0.780f, 0.639f, 0.706f, 1f);     // #C7A3B4
        private static readonly Color NightColor = new Color(0.760f, 0.640f, 1.000f, 1f);    // #C2A3FF
        private static readonly Color IndoorWarm = new Color(0.890f, 0.745f, 0.561f, 1f);    // #E3BE8F
        private static readonly Color FireColor = new Color(1f, 0.690f, 0.400f, 1f);         // #FFB066
        private const float WallLightScale = 0.6f;
        private const float IndoorColdScale = 0.8f;
        private const float IndoorWarmIntensity = 1.0f;
        // 白天屋里本来就亮：火旺时的暖光至少是冷光的 1.15 倍，不然生火反而变暗
        private const float WarmOverCold = 1.15f;
        private const float FireFalloff = 0.4f; // 衰减更缓：整片地板都暖，炉边最亮

        private void Awake()
        {
            Session = GameSession.NewGame(4u);
            Session.StateChanged += OnCoreState; // 〔2026-12-12 Claude 新建〕
            UiKit.Refused += OnRefused;          // 〔2026-12-12 Claude 新建〕
            _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);
            _cjk = _font != null;
            _paper = BuildPaperTexture();

            GetTimeLight(time, out _globalColor, out _globalIntensity);
            ApplyGlobalImmediate();
            SetFire(0);

            if (fireSource != null && fireSource.clip != null)
                fireSource.Play();
            if (windSource != null && windSource.clip != null)
                windSource.Play();
            // 〔2026-12-12 Codex 改〕全程复用场景音乐轨，切换视角不重播。
            if (bgmSource != null)
            {
                var music = Resources.Load<AudioClip>("Winter/winter_music");
                if (music) bgmSource.clip = music;
                bgmSource.loop = true;
                bgmSource.ignoreListenerPause = true;
                if (bgmSource.clip && !bgmSource.isPlaying) bgmSource.Play();
            }
        }

        private void OnDestroy()
        {
            UiKit.Refused -= OnRefused; // 〔2026-12-12 Claude 新建〕静态事件，场景卸载时要退订
        }

        /// <summary>〔2026-12-12 Claude 新建〕「不行」：猫左右摇摇头（PLAY_FEEL 3）。</summary>
        private void OnRefused()
        {
            _shakeNoAt = Time.time;
        }

        private void Start()
        {
            BuildWalkGrid(); // 〔2026-12-12 Claude 新建〕碰撞体在 Start 时已就绪
        }

        private void Update()
        {
            if (cam == null)
                return;

            // 〔2026-12-12 Claude 改：先问交互点（点窗口 / 壁炉 = 走过去切第一视角）；第一视角里和切换中不处理房间里的点击〕
            // 〔2026-12-12 Claude 改〕睡前卡片、夜里日记盖着的时候也不处理（UiKit.Modal）
            bool busy = (hotspots != null && hotspots.Busy) || UiKit.Modal || (cat != null && cat.Busy); // 〔2026-12-12 Claude 改〕猫跳上 / 跳下床时也不处理
            // 〔2026-12-12 Claude 改〕鼠标在任何界面（调试面板、按钮、告示板、物品栏）上都不算点房间，免得点按钮时猫也跑过去
            if (Input.GetMouseButtonDown(0) && !busy && !PointerOverUi(Input.mousePosition))
            {
                Vector2 p = cam.ScreenToWorldPoint(Input.mousePosition);
                if (hotspots != null && hotspots.TryClick(p))
                {
                }
                else if (hotspots == null && fireplace != null && fireplace.OverlapPoint(p))
                    AddWood();
                else if (floor != null && floor.OverlapPoint(p))
                {
                    SetTarget(p);
                    // 〔2026-12-12 Claude 新建〕点地板：脚下要去的地方一圈光，收一下就散（点到了有反馈）
                    _clickRing = _hasTarget ? _target : p;
                    _clickRingTime = Time.time;
                }
            }

            if (Input.GetKeyDown(KeyCode.P))
                paperOverlay = !paperOverlay;
            if (Input.GetKeyDown(KeyCode.H))
                showHud = !showHud;
            // 〔2026-12-12 Claude 改：数字键 1/2 按 GDD 3.1 留给「去壁炉 / 去窗口」，调试切时间改成 F1/F2/F3〕
            if (Input.GetKeyDown(KeyCode.F1))
                SetTime(TimeOfDay.Day);
            if (Input.GetKeyDown(KeyCode.F2))
                SetTime(TimeOfDay.Dusk);
            if (Input.GetKeyDown(KeyCode.F3))
                SetTime(TimeOfDay.Night);
            if (Input.GetKeyDown(KeyCode.F4))
                RunTutorial();

            StepMove(Time.deltaTime);
            StepLights(Time.deltaTime);
            StepBreath(Time.deltaTime);
        }

        public void SetTime(TimeOfDay value)
        {
            time = value;
        }

        public void SetTarget(Vector2 worldPoint)
        {
            if (floor == null)
                return;

            Bounds f = floor.bounds;
            Vector2 half = playerCollider != null ? (Vector2)playerCollider.bounds.size * 0.5f : Vector2.zero;
            Vector2 off = PlayerColliderOffset();

            float minX = f.min.x + half.x - off.x;
            float maxX = f.max.x - half.x - off.x;
            float minY = f.min.y - off.y + half.y;
            float maxY = f.max.y - off.y - half.y;

            _target = new Vector2(Mathf.Clamp(worldPoint.x, minX, maxX), Mathf.Clamp(worldPoint.y, minY, maxY));
            _hasTarget = true;
            // 〔2026-12-12 Claude 改：直线走会卡在家具上（离线模拟随便点地板，四分之一走不到），挡住时按格子绕路〕
            PlanPath(player != null ? (Vector2)player.position : _target, _target);
        }

        /// <summary>房子重摆后把走路目标清掉，免得猫朝旧位置走。</summary>
        public void CancelMove()
        {
            _hasTarget = false;
            _path.Clear();
            IsMoving = false;
            if (animator != null)
                animator.Stop();
        }

        /// <summary>猫直接站到某处（快捷键 1/2 去壁炉 / 窗口，GDD 3.1）。〔2026-12-12 Claude 新建〕</summary>
        public void Teleport(Vector2 worldPoint)
        {
            CancelMove();
            if (cat != null)
                cat.Cancel(); // 〔2026-12-12 Claude 改〕躺在床上时被挪走就不再躺着
            if (player != null)
                player.position = new Vector3(worldPoint.x, worldPoint.y, player.position.z);
        }

        /// <summary>猫转向某个 x（站到窗前、炉前时面朝物件）。〔2026-12-12 Claude 新建〕</summary>
        public void FaceTowards(float worldX)
        {
            if (player == null || playerRenderer == null)
                return;
            float dx = worldX - player.position.x;
            if (Mathf.Abs(dx) > 0.01f)
                playerRenderer.flipX = dx < 0f;
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕猫转向某一点：左右朝向同 FaceTowards；有正式猫精灵时，上下差得多就换成背影 / 正面。
        /// </summary>
        public void FacePoint(Vector2 worldPoint)
        {
            FaceTowards(worldPoint.x);
            if (cat != null && player != null)
                cat.FacePoint(player.position, worldPoint);
        }

        /// <summary>屋外光现在的颜色 × 强度（夹到 0–1）。第一视角里窗外那层用它染色。〔2026-12-12 Claude 新建〕</summary>
        public Color OutdoorTint
        {
            get { return Clamp01(_globalColor * _globalIntensity); }
        }

        /// <summary>
        /// 屋里某一点现在受到的光：屋里环境光 + 炉火点光（衰减按 URP 2D 点光的算法），夹到 0–1。
        /// 第一视角的图不吃 2D 灯光，用它手动染色，和房间里看到的明暗一致。〔2026-12-12 Claude 新建〕
        /// </summary>
        public Color LightAt(Vector2 worldPoint)
        {
            Color c = _indoorColor * _indoorIntensity;
            if (fireLight != null && fireLight.enabled && fireLight.intensity > 0f && fireLight.pointLightOuterRadius > 0.0001f)
            {
                float outer = fireLight.pointLightOuterRadius;
                float inner = Mathf.Min(fireLight.pointLightInnerRadius, outer * 0.999f);
                float d = Vector2.Distance(worldPoint, fireLight.transform.position);
                float a = Mathf.Clamp01((1f - d / outer) / (1f - inner / outer));
                float b = 0.25f + 0.5f * fireLight.falloffIntensity;
                a = Mathf.Pow(a, Mathf.Log(1f - b) / Mathf.Log(b));
                c += fireLight.color * (fireLight.intensity * a);
            }
            return Clamp01(c);
        }

        private static Color Clamp01(Color c)
        {
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕界面做白天行动、睡觉都走这里：做完发 Executed。不行就不执行，原样返回检查结果（ReasonKey 拿去说给玩家听）。
        /// </summary>
        public ExecResult Run(IGameCommand command)
        {
            // 〔2026-12-12 Codex 改〕手动睡下与最后一根火柴共用结算出口。
            GameSession game = EnsureSession(); // 〔2026-12-12 新号修〕
            int day = game.State.Day;
            ExecResult r = game.Execute(command);
            if (r.Check.Ok && (game.State.Day != day || game.State.Ending != Ending.None))
                SaveProgress();
            LastPreview = r.Check.Preview;
            CoreMessage = r.Check.Ok ? "ok" : r.Check.ReasonKey;
            if (r.Check.Ok && Executed != null)
                Executed(r);
            return r;
        }

        /// <summary>〔2026-12-12 Claude 新建〕结局后「再来一次」：新开一局（随机种子），灯光、冰花跟着回到开局。</summary>
        public void NewGame()
        {
            ReplaceSession(GameSession.NewGame((uint)System.Environment.TickCount));
        }

        public void SaveProgress()
        {
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.3f);
            try
            {
                SaveService.Save(EnsureSession()); // 〔2026-12-12 新号修〕
                UiKit.Float("已存档", center, UiKit.Warm);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
                UiKit.Float("存档失败，请检查磁盘空间和权限", center, Color.red);
            }
        }

        public void ReplaceSession(GameSession next)
        {
            // 〔2026-12-12 新号改〕里面一律用 _session，不走 Session 属性：属性会触发自愈，自愈又调这里，会无限递归。
            if (next == null)
                next = GameSession.NewGame(4u);
            if (_session != null)
                _session.StateChanged -= OnCoreState;
            _session = next;
            _session.StateChanged += OnCoreState;
            OnCoreState(_session.State);
            if (SessionReplaced != null)
                SessionReplaced();
        }

        /// <summary>
        /// 〔2026-12-12 新号修〕Session 丢了就重新开一局，别让界面一直崩。
        /// Session 原来是自动属性，Unity 不序列化它；Play 中途域重载（脚本重编译、AssetDatabase.Refresh）之后它会变 null，
        /// 而 Awake 不会再跑一次 —— 原来每帧 OnGUI 在 `Session.State` 上抛 NullReferenceException，HUD 整个消失、控制台刷屏。
        /// GameSession 带事件又没标 [Serializable]，没法靠序列化恢复，所以这里自愈并打一条警告方便定位。
        /// </summary>
        private GameSession EnsureSession()
        {
            if (_session == null)
            {
                Debug.LogWarning("[GreyboxController] Session 为 null（多半是 Play 中途域重载），已重新开一局。");
                ReplaceSession(GameSession.NewGame(4u));
            }
            return _session;
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕Core 的状态一变，房间跟着变：炉火灯光跟火走，冰花跟室温走（低于 40° 开始结霜），
        /// 天色跟剩下的火柴走（还有 4 根以上白天，2–3 根傍晚，最后 1 根和用完是夜里）。调试滑块、F1–F3 还能临时改，下一次状态变化时回到 Core 的值。
        /// </summary>
        private void OnCoreState(GameState state)
        {
            SetFire(state.Fire);
            SetRoomTemperature(state.RoomTemperature);
            SetTime(state.ActionsRemaining >= 4 ? TimeOfDay.Day : state.ActionsRemaining >= 2 ? TimeOfDay.Dusk : TimeOfDay.Night);
        }

        // 〔2026-12-12 Claude 改：T02 合并了，换成 Core 正式的添柴命令；灯光跟着 Core 的火走（woodFireGain 已删，火由 Core 算），调试滑块仍可单独拖〕
        /// <summary>添一根木头（Core 的正式命令）。成功返回 null，不行返回原因键（界面拿去说给玩家听）。〔2026-12-12 Claude 改：原来不返回，壁炉按钮不行时没反应〕</summary>
        public string AddWood()
        {
            ExecResult r = Run(new DayCommand(DayAction.Fuel, ItemId.Wood)); // 〔2026-12-12 Claude 改〕走 Run，天黑时日记照样出来
            return r.Check.Ok ? null : r.Check.ReasonKey;
        }

        /// <summary>
        /// 调试：用 Core 的正式命令把第一天教程走一遍（添木、添炭、摇、摇、烤、烤，GDD 4.4），窗口就解锁了，好测窗台交易。
        /// 哪一步不行就停在那一步，原因写在面板「Core」那一行。T05 的壁炉面板来了就删。〔2026-12-12 Claude 新建〕
        /// </summary>
        public void RunTutorial()
        {
            DayCommand[] steps =
            {
                new DayCommand(DayAction.Fuel, ItemId.Wood),
                new DayCommand(DayAction.Fuel, ItemId.Charcoal),
                new DayCommand(DayAction.Shake),
                new DayCommand(DayAction.Shake),
                new DayCommand(DayAction.Cook, ItemId.Fruit),
                new DayCommand(DayAction.Cook, ItemId.Fruit),
            };
            int done = 0;
            GameSession game = EnsureSession(); // 〔2026-12-12 新号修〕
            foreach (DayCommand command in steps)
            {
                if (game.Check(new OpenWindowCommand()).Ok)
                    break;
                CheckResult check = game.Check(command);
                if (!check.Ok)
                {
                    CoreMessage = "F4 第 " + (done + 1) + " 步：" + check.ReasonKey;
                    SetFire(game.State.Fire);
                    return;
                }
                Run(command); // 〔2026-12-12 Claude 改〕
                done++;
            }
            CoreMessage = "F4 教程走完（" + done + " 步），可以开窗";
            SetFire(game.State.Fire);
        }

        public void SetFire(int value)
        {
            Fire = Mathf.Clamp(value, 0, maxFire);
            ApplyAllLights(0f);
        }

        public void SetRoomTemperature(int value)
        {
            roomTemperature = Mathf.Clamp(value, 0, 50);
        }

        /// <summary>
        /// 截图用：灯光直接跳到目标值，不等 1.5 秒渐变。
        /// </summary>
        public void SnapToTarget()
        {
            Color outdoorColor;
            float outdoorIntensity;
            GetTimeLight(time, out outdoorColor, out outdoorIntensity);

            _globalColor = outdoorColor;
            _globalIntensity = outdoorIntensity;

            ApplyAllLights(0f);
            ApplyAudio();
            _frostAmount = Mathf.Clamp((40f - roomTemperature) / 10f, 0f, 1f);
        }

        private static void GetTimeLight(TimeOfDay t, out Color color, out float intensity)
        {
            if (t == TimeOfDay.Day)
            {
                color = DayColor;
                intensity = 1.4f;
            }
            else if (t == TimeOfDay.Dusk)
            {
                color = DuskColor;
                intensity = 1.12f;
            }
            else
            {
                color = NightColor;
                intensity = 0.5f; // 参考视频屋外有深色石头和树，我们满屏是雪，只对亮雪会显得太亮、冷暖对比变弱，压暗一档〔2026-12-12 Claude 改〕
            }
        }

        private void ApplyGlobalImmediate()
        {
            ApplyAllLights(0f);
        }

        /// <summary>
        /// 三套光一起算（ART_BIBLE 9.1）：
        /// 屋外光只跟时间；屋里环境光按火势在「屋外光 × 0.8」和「暖金 #E3BE8F，强度 max(1.0, 冷光 × 1.15)」之间插值；
        /// 墙只接收屋里环境光 × 0.6；炉火点光在暖金环境光上再亮一块，强度上限 0.7。〔2026-12-12 Claude 改：对着参考视频调光，见 ART_BIBLE 9.1〕
        /// </summary>
        private void ApplyAllLights(float flicker)
        {
            float t = maxFire > 0 ? (float)Fire / maxFire : 0f;

            if (outdoorLight != null)
            {
                outdoorLight.color = _globalColor;
                outdoorLight.intensity = _globalIntensity;
            }

            Color indoorColor = Color.Lerp(_globalColor, IndoorWarm, t);
            // 〔2026-12-12 Claude 新建〕整间屋子的颜色跟着室温再暖一点（PLAY_FEEL 3「添柴」）：室温 30° 以下不加，65° 加满
            float warmRoom = Session != null ? Mathf.InverseLerp(30f, 65f, Session.State.RoomTemperature) : 0f;
            indoorColor = Color.Lerp(indoorColor, IndoorWarm, warmRoom * 0.25f);
            float coldIntensity = _globalIntensity * IndoorColdScale;
            float indoorIntensity = Mathf.Lerp(coldIntensity, Mathf.Max(IndoorWarmIntensity, coldIntensity * WarmOverCold), t);
            _indoorColor = indoorColor;
            _indoorIntensity = indoorIntensity;

            if (indoorLight != null)
            {
                indoorLight.color = indoorColor;
                indoorLight.intensity = indoorIntensity;
            }

            if (wallLight != null)
            {
                wallLight.color = indoorColor;
                wallLight.intensity = indoorIntensity * WallLightScale;
            }

            ApplyFireLight(flicker, t);

            if (hatchMaterial != null)
            {
                // 排线暗度：夜里、火小的时候更暗
                float nightFactor = time == TimeOfDay.Night ? 1f : (time == TimeOfDay.Dusk ? 0.7f : 0.45f);
                hatchMaterial.SetFloat("_Darkness", Mathf.Lerp(0.85f, 0.35f, t) * nightFactor);
                hatchMaterial.SetFloat("_FireRadius", fireRadiusMax);
                hatchMaterial.SetVector("_FirePos", new Vector4(firePosition.x, firePosition.y, 0f, 0f));
            }
        }

        /// <summary>
        /// 炉火光按 9.1：外半径约画面宽 1/2（火 12 时）、随火势线性缩小，内半径 = 外半径 × 0.2，
        /// 强度 0 → 0.4，火 0 时关掉。flicker 是 ±5% 强度、±3% 半径的平滑起伏。
        /// </summary>
        private void ApplyFireLight(float flicker, float t)
        {
            if (fireLight != null)
            {
                fireLight.color = FireColor;
                fireLight.falloffIntensity = FireFalloff;

                if (Fire <= 0)
                {
                    fireLight.intensity = 0f;
                    fireLight.enabled = false;
                }
                else
                {
                    fireLight.enabled = true;
                    float outer = fireRadiusMax * t;
                    outer *= 1f + 0.03f * flicker;
                    fireLight.pointLightOuterRadius = outer;
                    fireLight.pointLightInnerRadius = outer * 0.2f;
                    fireLight.intensity = Mathf.Lerp(0f, fireIntensityMax, t) * (1f + 0.05f * flicker);
                }
            }

            if (lanternLight != null)
            {
                lanternLight.color = FireColor;
                lanternLight.pointLightOuterRadius = 1.2f;
                lanternLight.pointLightInnerRadius = 0.36f;
                lanternLight.falloffIntensity = 0.7f;
                lanternLight.intensity = 0.25f;
            }

            if (glowSprite != null)
            {
                float s = Mathf.Lerp(0.5f, 1.2f, t) * (1f + 0.04f * flicker);
                glowSprite.transform.localScale = new Vector3(glowBaseScale.x * s, glowBaseScale.y * s, 1f);
                glowSprite.enabled = Fire > 0;
            }

            if (glowMaterial != null)
                glowMaterial.SetFloat("_Intensity", Fire > 0 ? Mathf.Lerp(0.35f, 0.95f, t) * (1f + 0.05f * flicker) : 0f);
        }

        private void ApplyAudio()
        {
            float t = maxFire > 0 ? (float)Fire / maxFire : 0f;

            // 第一视角里换声音重点（GDD 2.3、2.4）：窗口风声大、火声远；壁炉火声近、风声小〔2026-12-12 Claude 改〕
            RoomHotspot view = hotspots != null ? hotspots.Open : RoomHotspot.None;
            float fireMul = view == RoomHotspot.Window ? 0.5f : (view == RoomHotspot.Fireplace ? 1.25f : 1f);
            float windMul = view == RoomHotspot.Window ? 1.4f : (view == RoomHotspot.Fireplace ? 0.6f : 1f);

            if (fireSource != null)
                fireSource.volume = Mathf.Clamp01(Mathf.Lerp(0f, 0.9f, t) * fireMul);

            // 火越小，屋外的风声越明显
            if (windSource != null)
                windSource.volume = Mathf.Clamp01(Mathf.Lerp(0.7f, 0.25f, t) * windMul);

            if (bgmSource != null)
                bgmSource.volume = 0.35f;
        }

        private void StepLights(float dt)
        {
            // 屋外光：按时间取目标色，1.5 秒渐变；不受火影响
            Color targetColor;
            float targetIntensity;
            GetTimeLight(time, out targetColor, out targetIntensity);

            float k = dt / 1.5f;
            _globalColor = Color.Lerp(_globalColor, targetColor, k);
            _globalIntensity = Mathf.Lerp(_globalIntensity, targetIntensity, k);

            // 火光闪烁：每秒 6–8 次的平滑起伏，不随机跳
            _flickerTime += dt;
            float flicker = Mathf.Sin(_flickerTime * 6.5f) * 0.6f + Mathf.Sin(_flickerTime * 10.3f + 1.3f) * 0.4f;
            ApplyAllLights(flicker);
            ApplyAudio();

            // 冰花：室温 < 30 出现，越低越往里长；≥ 40 消失
            float want = Mathf.Clamp((40f - roomTemperature) / 10f, 0f, 1f);
            _frostAmount = Mathf.Lerp(_frostAmount, want, dt * 2f);
        }

        /// <summary>
        /// 猫站着的时候轻微呼吸起伏：缩放 ±2%，约 2 秒一次（审查第 8 条）。
        /// </summary>
        private void StepBreath(float dt)
        {
            if (player == null)
                return;
            StepCatFeel();
            if (IsMoving)
                return;

            _breathTime += dt;
            float s = 1f + 0.02f * Mathf.Sin(_breathTime * Mathf.PI);
            player.localScale = new Vector3(playerBaseScale.x, playerBaseScale.y * s, playerBaseScale.z);
        }

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕体温看猫（PLAY_FEEL 2）：体温低于 30° 猫开始发冷——颜色发青、身子打哆嗦，越冷越明显；
        /// 「不行」时猫摇摇头（绕脚底左右转两下）。
        /// </summary>
        private void StepCatFeel()
        {
            int body = Session != null ? Session.State.BodyTemperature : 550;
            float cold = Mathf.Clamp01((300f - body) / 250f);
            float angle = UiKit.Shake(_shakeNoAt) * 0.8f; // 设计像素 → 度数，最大约 7°
            if (cold > 0f && !IsMoving)
                angle += Mathf.Sin(Time.time * 55f) * 1.6f * cold;
            player.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (playerRenderer != null)
                playerRenderer.color = Color.Lerp(Color.white, new Color(0.78f, 0.86f, 1f), cold * 0.8f);
        }

        private void StepMove(float dt)
        {
            bool wasMoving = IsMoving;
            IsMoving = false;
            if (!_hasTarget || player == null)
            {
                if (wasMoving && animator != null)
                    animator.Stop();
                return;
            }

            // 〔2026-12-12 Claude 改：实机里猫滑进床的碰撞区后哪儿都走不了。
            //   ①一帧拆成几小步，每步不超过脚下框高度的一半，不会一步跨进家具；
            //   ②已经陷进去时，只要下一步不更深就放行，能自己走出来；③家具多边形的尖角戳进脚下框也算碰到。〕
            Vector2 pos = player.position;
            float total = moveSpeed * dt;
            float stepLen = Mathf.Max(0.01f, FeetHalfSize().y);
            int steps = Mathf.Max(1, Mathf.CeilToInt(total / stepLen));
            bool movedAny = false;
            Vector2 goal = CurrentGoal(); // 〔2026-12-12 Claude 改：朝路上的下一个拐点走，不再直奔终点〕
            for (int k = 0; k < steps; k++)
            {
                Vector2 next = Vector2.MoveTowards(pos, goal, total / steps);
                int here = Penetration(pos);
                Vector2 chosen = pos;
                bool ok = false;
                Vector2[] tries = { next, new Vector2(next.x, pos.y), new Vector2(pos.x, next.y) };
                for (int t = 0; t < tries.Length && !ok; t++)
                {
                    if ((tries[t] - pos).sqrMagnitude < 1e-8f)
                        continue;
                    int there = Penetration(tries[t]);
                    if (there == 0 || (here > 0 && there <= here))
                    {
                        chosen = tries[t];
                        ok = true;
                    }
                }
                if (!ok && here > 0)
                {
                    // 陷在家具里、朝目标怎么走都更深：先往八个方向里陷得最浅的那边挪一步，把自己推出来
                    int best = here;
                    for (int a = 0; a < 8; a++)
                    {
                        float ang = a * Mathf.PI * 0.25f;
                        Vector2 tryPos = pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * stepLen;
                        int there = Penetration(tryPos);
                        if (there < best)
                        {
                            best = there;
                            chosen = tryPos;
                            ok = true;
                        }
                    }
                }
                if (!ok)
                    break;
                pos = chosen;
                movedAny = true;
                if ((pos - goal).sqrMagnitude < 1e-6f && _path.Count > 1)
                {
                    _path.RemoveAt(0);
                    goal = CurrentGoal();
                }
            }

            if (!movedAny)
            {
                _hasTarget = false;
                _path.Clear();
                if (animator != null)
                    animator.Stop();
                return;
            }
            player.position = pos;

            IsMoving = true;
            player.localScale = playerBaseScale;

            if (playerRenderer != null)
            {
                float dx = goal.x - player.position.x;
                if (Mathf.Abs(dx) > 0.01f)
                    playerRenderer.flipX = dx < 0f;
            }

            if (animator != null)
                animator.Play();

            if (Vector2.Distance(player.position, goal) < 0.02f)
            {
                if (_path.Count > 1)
                {
                    _path.RemoveAt(0);
                }
                else
                {
                    _hasTarget = false;
                    _path.Clear();
                    if (animator != null)
                        animator.Stop();
                }
            }
        }

        private Vector2 CurrentGoal()
        {
            return _path.Count > 0 ? _path[0] : _target;
        }

        // ---------- 寻路〔2026-12-12 Claude 新建〕----------
        // 地板外接矩形切成边长 = 脚下框半高的小格，每格中心用 Penetration 判断猫能不能站（开局算一次）。
        // 点了地方：直线走得通就直线走；走不通用 A* 在格子上找路，再把能直线连上的拐点合并掉，猫只在必要处拐弯。
        // 离线模拟（房间图的多边形、同样的走路代码）：随便点 150 次，直线走 38 次走不到，寻路后 0 次。

        private void BuildWalkGrid()
        {
            _walk = null;
            if (floor == null || playerCollider == null)
                return;

            _cell = Mathf.Max(0.05f, FeetHalfSize().y);
            Bounds f = floor.bounds;
            _g0 = f.min;
            _gw = Mathf.CeilToInt(f.size.x / _cell) + 1;
            _gh = Mathf.CeilToInt(f.size.y / _cell) + 1;
            if (_gw * _gh > 40000)
                return; // 格子太多就不寻路，退回直线走

            _walk = new bool[_gw * _gh];
            for (int j = 0; j < _gh; j++)
            {
                for (int i = 0; i < _gw; i++)
                    _walk[j * _gw + i] = Penetration(CellPos(i, j), true) == 0;
            }
        }

        private Vector2 CellPos(int i, int j)
        {
            return new Vector2(_g0.x + i * _cell, _g0.y + j * _cell);
        }

        private bool Walkable(int i, int j)
        {
            return i >= 0 && j >= 0 && i < _gw && j < _gh && _walk[j * _gw + i];
        }

        /// <summary>a 到 b 直线走得通吗：沿线每半格取一点，格子标着不能站时再精确算一次（贴着家具边的点不误判）。</summary>
        private bool ClearLine(Vector2 a, Vector2 b)
        {
            float d = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.CeilToInt(d / (_cell * 0.5f)));
            for (int k = 1; k <= n; k++)
            {
                Vector2 p = Vector2.Lerp(a, b, (float)k / n);
                int i = Mathf.RoundToInt((p.x - _g0.x) / _cell);
                int j = Mathf.RoundToInt((p.y - _g0.y) / _cell);
                if (!Walkable(i, j) && Penetration(p, true) > 0)
                    return false;
            }
            return true;
        }

        /// <summary>离 p 最近的能站的格子；一个都没有返回 -1。</summary>
        private int NearestCell(Vector2 p)
        {
            int ci = Mathf.RoundToInt((p.x - _g0.x) / _cell);
            int cj = Mathf.RoundToInt((p.y - _g0.y) / _cell);
            int maxR = Mathf.Max(_gw, _gh);
            for (int r = 0; r < maxR; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int j = cj - r; j <= cj + r; j++)
                {
                    for (int i = ci - r; i <= ci + r; i++)
                    {
                        if (Mathf.Max(Mathf.Abs(i - ci), Mathf.Abs(j - cj)) != r || !Walkable(i, j))
                            continue;
                        float dd = (CellPos(i, j) - p).sqrMagnitude;
                        if (dd < bestD)
                        {
                            bestD = dd;
                            best = j * _gw + i;
                        }
                    }
                }
                if (best >= 0)
                    return best;
            }
            return -1;
        }

        private void PlanPath(Vector2 start, Vector2 target)
        {
            _path.Clear();
            if (_walk == null || ClearLine(start, target))
            {
                _path.Add(target);
                return;
            }

            int s = NearestCell(start);
            int g = NearestCell(target);
            if (s < 0 || g < 0)
            {
                _path.Add(target);
                return;
            }

            int n = _gw * _gh;
            float[] cost = new float[n];
            float[] score = new float[n];
            int[] came = new int[n];
            bool[] closed = new bool[n];
            bool[] inOpen = new bool[n];
            for (int k = 0; k < n; k++)
            {
                cost[k] = float.MaxValue;
                came[k] = -1;
            }
            List<int> open = new List<int>();
            cost[s] = 0f;
            score[s] = Heuristic(s, g);
            open.Add(s);
            inOpen[s] = true;
            int bestNode = s;
            float bestH = float.MaxValue;

            while (open.Count > 0)
            {
                int oi = 0;
                for (int k = 1; k < open.Count; k++)
                {
                    if (score[open[k]] < score[open[oi]])
                        oi = k;
                }
                int cur = open[oi];
                open[oi] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                inOpen[cur] = false;
                closed[cur] = true;

                float h = Heuristic(cur, g);
                if (h < bestH)
                {
                    bestH = h;
                    bestNode = cur;
                }
                if (cur == g)
                    break;

                int cx = cur % _gw;
                int cy = cur / _gw;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                            continue;
                        int nx = cx + dx;
                        int ny = cy + dy;
                        if (!Walkable(nx, ny))
                            continue;
                        // 斜着走不许切家具的角
                        if (dx != 0 && dy != 0 && !(Walkable(cx + dx, cy) && Walkable(cx, cy + dy)))
                            continue;
                        int nb = ny * _gw + nx;
                        if (closed[nb])
                            continue;
                        float c = cost[cur] + (dx != 0 && dy != 0 ? 1.4142f : 1f);
                        if (c < cost[nb])
                        {
                            cost[nb] = c;
                            came[nb] = cur;
                            score[nb] = c + Heuristic(nb, g);
                            if (!inOpen[nb])
                            {
                                open.Add(nb);
                                inOpen[nb] = true;
                            }
                        }
                    }
                }
            }

            // 走不到终点就走到离终点最近的那格
            int end = closed[g] ? g : bestNode;
            List<Vector2> cells = new List<Vector2>();
            for (int c = end; c >= 0; c = came[c])
            {
                cells.Add(CellPos(c % _gw, c / _gw));
                if (c == s)
                    break;
            }
            cells.Reverse();
            if (end == g && Penetration(target, true) == 0)
                cells.Add(target);

            // 能直线连上的拐点合并掉
            Vector2 from = start;
            int idx = 0;
            while (idx < cells.Count)
            {
                int far = cells.Count - 1;
                while (far > idx && !ClearLine(from, cells[far]))
                    far--;
                _path.Add(cells[far]);
                from = cells[far];
                idx = far + 1;
            }
            if (_path.Count == 0)
                _path.Add(target);
        }

        private float Heuristic(int a, int b)
        {
            int dx = Mathf.Abs(a % _gw - b % _gw);
            int dy = Mathf.Abs(a / _gw - b / _gw);
            return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
        }

        /// <summary>
        /// 脚下那块框陷进去多少：框上 5×3 个采样点里，出了地板或落在家具里的个数，
        /// 再加上戳进框里的家具多边形顶点个数。0 = 能站。
        /// 〔2026-12-12 Claude 改：原来只看 9 个点、只回答能不能站，家具尖角会从点之间戳进来，陷进去后就出不来〕
        /// </summary>
        private int Penetration(Vector2 candidate, bool stopAtFirst = false) // 〔2026-12-12 Claude 改：寻路只问能不能站，碰到第一处就停，开局建格子快很多〕
        {
            if (playerCollider == null)
                return 0;

            Vector2 center = candidate + PlayerColliderOffset();
            Vector2 half = FeetHalfSize();
            int count = 0;

            for (int ix = -2; ix <= 2; ix++)
            {
                for (int iy = -1; iy <= 1; iy++)
                {
                    Vector2 p = center + new Vector2(ix * half.x * 0.5f, iy * half.y);
                    if (floor != null && !floor.OverlapPoint(p))
                        count++;

                    for (int i = 0; i < blockers.Count; i++)
                    {
                        Collider2D c = blockers[i];
                        if (c != null && c.OverlapPoint(p))
                            count++;
                    }
                    if (stopAtFirst && count > 0)
                        return count;
                }
            }

            for (int i = 0; i < blockers.Count; i++)
            {
                PolygonCollider2D poly = blockers[i] as PolygonCollider2D;
                if (poly == null)
                    continue;
                Vector2[] pts = poly.points;
                for (int j = 0; j < pts.Length; j++)
                {
                    Vector2 v = poly.transform.TransformPoint(pts[j] + poly.offset);
                    if (Mathf.Abs(v.x - center.x) < half.x && Mathf.Abs(v.y - center.y) < half.y)
                        count++;
                }
            }

            return count;
        }

        private Vector2 FeetHalfSize()
        {
            return playerCollider != null ? (Vector2)playerCollider.bounds.extents : Vector2.zero;
        }

        /// <summary>碰撞框相对脚底的偏移（世界单位）。offset 是本地坐标，猫的精灵是缩放过的，要乘上缩放。</summary>
        private Vector2 PlayerColliderOffset()
        {
            if (playerCollider == null)
                return Vector2.zero;
            Vector3 s = playerCollider.transform.lossyScale;
            return new Vector2(playerCollider.offset.x * s.x, playerCollider.offset.y * s.y);
        }

        private bool OverHud(Vector3 mouse)
        {
            Vector2 gui = new Vector2(mouse.x, Screen.height - mouse.y);
            return _hudRect.Contains(gui);
        }

        /// <summary>鼠标（Input.mousePosition）在调试面板或任何 UiKit 画的界面上。〔2026-12-12 Claude 新建〕</summary>
        public bool PointerOverUi(Vector3 mouse)
        {
            return (showHud && OverHud(mouse)) || UiKit.OverUiScreen(mouse);
        }

        private void OnGUI()
        {
            DrawClickRing();
            if (paperOverlay && _paper != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _paper,
                    ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, paperAlpha), 0f, 0f);
            }

            if (_frostAmount > 0.01f)
            {
                float reach = Mathf.Lerp(0.16f, 0.5f, Mathf.Clamp((30f - roomTemperature) / 30f, 0f, 1f));
                if (_frost == null || Mathf.Abs(reach - _frostReach) > 0.02f)
                {
                    _frostReach = reach;
                    _frost = BuildFrostTexture(reach);
                }

                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _frost,
                    ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, _frostAmount * 0.9f), 0f, 0f);
            }

            if (!showHud)
                return;

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 15;
            if (_font != null)
                style.font = _font;

            GUI.Box(_hudRect, GUIContent.none);

            float x = _hudRect.x + 12f;
            float y = _hudRect.y + 10f;
            float w = _hudRect.width - 24f;

            GameState s = EnsureSession().State; // 〔2026-12-12 新号修：原来这里 Session 为 null 就整屏崩〕
            string line1 = _cjk
                ? string.Format("火 {0}   室温 {1}   体温 {2}   行动 {3}   第 {4} 天",
                    s.Fire, s.RoomTemperature, s.BodyTemperature, s.ActionsRemaining, s.Day)
                : string.Format("FIRE {0}  ROOM {1}  BODY {2}  ACT {3}  DAY {4}",
                    s.Fire, s.RoomTemperature, s.BodyTemperature, s.ActionsRemaining, s.Day);
            GUI.Label(new Rect(x, y, w, 24f), line1, style);
            y += 26f;

            GUI.Label(new Rect(x, y, 120f, 24f), _cjk ? "火势（驱动灯光）" : "Fire (lights)", style);
            float slider = GUI.HorizontalSlider(new Rect(x + 125f, y + 6f, w - 190f, 18f), Fire, 0f, maxFire);
            GUI.Label(new Rect(x + w - 58f, y, 58f, 24f), Fire + " / " + maxFire, style);
            if (Mathf.RoundToInt(slider) != Fire)
                SetFire(Mathf.RoundToInt(slider));
            y += 28f;

            GUI.Label(new Rect(x, y, 120f, 24f), _cjk ? "室温（驱动冰花）" : "Room temp (frost)", style);
            float tempSlider = GUI.HorizontalSlider(new Rect(x + 125f, y + 6f, w - 190f, 18f), roomTemperature, 0f, 50f);
            GUI.Label(new Rect(x + w - 58f, y, 58f, 24f), roomTemperature + "°", style);
            if (Mathf.RoundToInt(tempSlider) != roomTemperature)
                SetRoomTemperature(Mathf.RoundToInt(tempSlider));
            y += 28f;

            GUI.Label(new Rect(x, y, 60f, 24f), _cjk ? "时间" : "Time", style);
            DrawTimeButton(new Rect(x + 60f, y, 90f, 24f), TimeOfDay.Day, _cjk ? "白天" : "Day", style);
            DrawTimeButton(new Rect(x + 156f, y, 90f, 24f), TimeOfDay.Dusk, _cjk ? "傍晚" : "Dusk", style);
            DrawTimeButton(new Rect(x + 252f, y, 90f, 24f), TimeOfDay.Night, _cjk ? "夜里" : "Night", style);
            y += 28f;

            string core = _cjk
                ? "Core 添柴：" + CoreMessage // 〔2026-12-12 Claude 改〕
                : "Core add-wood: " + CoreMessage;
            GUI.Label(new Rect(x, y, w, 24f), core, style);
            y += 24f;

            // 〔2026-12-12 Claude 改：加走近按 E 进第一视角的说明，切时间改 F1/F2/F3〕
            string help = _cjk
                ? "点地板走路 · 走近窗口 / 壁炉按 E 或点它进去，Esc 回屋"
                : "Click floor / walk to window or fireplace, E to look, Esc back";
            GUI.Label(new Rect(x, y, w, 24f), help, style);
            y += 24f;
            string help2 = _cjk
                ? "1 去壁炉 · 2 去窗口 · F1/F2/F3 切时间 · H 隐藏面板"
                : "1 fireplace / 2 window / F1-F3 time / H hide panel";
            GUI.Label(new Rect(x, y, w, 24f), help2, style);
            y += 24f;
            // 〔2026-12-12 Claude 新建：F4 调试〕
            string help3 = _cjk
                ? "F4 跑完第一天教程（解锁开窗，测窗台交易）"
                : "F4 run day-1 tutorial (unlocks the window)";
            GUI.Label(new Rect(x, y, w, 24f), help3, style);
        }

        private void DrawTimeButton(Rect rect, TimeOfDay value, string label, GUIStyle style)
        {
            bool on = time == value;
            Color prev = GUI.color;
            GUI.color = on ? new Color(1f, 0.85f, 0.5f, 1f) : Color.white;
            if (GUI.Button(rect, label))
                SetTime(value);
            GUI.color = prev;
        }

        private static Texture2D BuildPaperTexture()
        {
            Texture2D tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[256 * 256];
            Random.InitState(20261211);
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)Random.Range(150, 255);
                pixels[i] = new Color32(v, v, v, 255);
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        /// <summary>
        /// 冰花暗角：四周一圈半透明冷白，越往画面中心越淡；reach 越大往里长得越多。
        /// </summary>
        private static Texture2D BuildFrostTexture(float reach)
        {
            int w = 320;
            int h = 180;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[w * h];
            Random.InitState(20261212);

            float[,] noise = new float[w, h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    noise[x, y] = Random.value;
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w - 0.5f;
                    float ny = (y + 0.5f) / h - 0.5f;
                    float d = Mathf.Max(Mathf.Abs(nx) * 2f, Mathf.Abs(ny) * 2f);

                    float edge = Mathf.InverseLerp(1f - reach, 1f, d);
                    float n = noise[x, y] * 0.6f + noise[(x / 3) % w, (y / 3) % h] * 0.4f;
                    float a = Mathf.Clamp01(edge * (0.55f + 0.75f * n));

                    pixels[y * w + x] = new Color32(222, 232, 245, (byte)(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }
    }
}
