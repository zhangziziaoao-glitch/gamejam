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
    /// T05a 白盒控制器：点地板走路、点壁炉添柴、灯光随时间和火势变化、角落调试面板。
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
        public Vector3 playerBaseScale = Vector3.one;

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
        public bool showHud = true;

        public GameSession Session { get; private set; }
        public int Fire { get; private set; }
        public string CoreMessage { get; private set; } = string.Empty;
        public Preview LastPreview { get; private set; }
        public bool IsMoving { get; private set; }

        private Vector2 _target;
        private bool _hasTarget;
        private Texture2D _paper;
        private Texture2D _frost;
        private float _frostReach = -1f;
        private float _frostAmount;
        private Font _font;
        private bool _cjk;
        private float _breathTime;
        private readonly Rect _hudRect = new Rect(16f, 16f, 470f, 190f);

        // 全局光当前值（用于 1.5 秒渐变）
        private Color _globalColor;
        private float _globalIntensity;
        private float _flickerTime;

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
            if (bgmSource != null && bgmSource.clip != null)
                bgmSource.Play();
        }

        private void Update()
        {
            if (cam == null)
                return;

            if (Input.GetMouseButtonDown(0) && !(showHud && OverHud(Input.mousePosition)))
            {
                Vector2 p = cam.ScreenToWorldPoint(Input.mousePosition);
                if (fireplace != null && fireplace.OverlapPoint(p))
                    AddWood();
                else if (floor != null && floor.OverlapPoint(p))
                    SetTarget(p);
            }

            if (Input.GetKeyDown(KeyCode.P))
                paperOverlay = !paperOverlay;
            if (Input.GetKeyDown(KeyCode.H))
                showHud = !showHud;
            if (Input.GetKeyDown(KeyCode.Alpha1))
                SetTime(TimeOfDay.Day);
            if (Input.GetKeyDown(KeyCode.Alpha2))
                SetTime(TimeOfDay.Dusk);
            if (Input.GetKeyDown(KeyCode.Alpha3))
                SetTime(TimeOfDay.Night);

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
        }

        /// <summary>房子重摆后把走路目标清掉，免得猫朝旧位置走。</summary>
        public void CancelMove()
        {
            _hasTarget = false;
            IsMoving = false;
            if (animator != null)
                animator.Stop();
        }

        // 〔2026-12-12 Claude 改：T02 合并了，换成 Core 正式的添柴命令；灯光跟着 Core 的火走（woodFireGain 已删，火由 Core 算），调试滑块仍可单独拖〕
        public void AddWood()
        {
            DayCommand command = new DayCommand(DayAction.Fuel, ItemId.Wood);
            CheckResult check = Session.Check(command);
            LastPreview = check.Preview;
            if (!check.Ok)
            {
                CoreMessage = check.ReasonKey;
                return;
            }

            Session.Execute(command);
            CoreMessage = "ok";
            SetFire(Session.State.Fire);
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
            float coldIntensity = _globalIntensity * IndoorColdScale;
            float indoorIntensity = Mathf.Lerp(coldIntensity, Mathf.Max(IndoorWarmIntensity, coldIntensity * WarmOverCold), t);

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

            if (fireSource != null)
                fireSource.volume = Mathf.Lerp(0f, 0.9f, t);

            // 火越小，屋外的风声越明显
            if (windSource != null)
                windSource.volume = Mathf.Lerp(0.7f, 0.25f, t);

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
            if (player == null || IsMoving)
                return;

            _breathTime += dt;
            float s = 1f + 0.02f * Mathf.Sin(_breathTime * Mathf.PI);
            player.localScale = new Vector3(playerBaseScale.x, playerBaseScale.y * s, playerBaseScale.z);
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
            for (int k = 0; k < steps; k++)
            {
                Vector2 next = Vector2.MoveTowards(pos, _target, total / steps);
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
            }

            if (!movedAny)
            {
                _hasTarget = false;
                if (animator != null)
                    animator.Stop();
                return;
            }
            player.position = pos;

            IsMoving = true;
            player.localScale = playerBaseScale;

            if (playerRenderer != null)
            {
                float dx = _target.x - player.position.x;
                if (Mathf.Abs(dx) > 0.01f)
                    playerRenderer.flipX = dx < 0f;
            }

            if (animator != null)
                animator.Play();

            if (Vector2.Distance(player.position, _target) < 0.02f)
            {
                _hasTarget = false;
                if (animator != null)
                    animator.Stop();
            }
        }

        /// <summary>
        /// 脚下那块框陷进去多少：框上 5×3 个采样点里，出了地板或落在家具里的个数，
        /// 再加上戳进框里的家具多边形顶点个数。0 = 能站。
        /// 〔2026-12-12 Claude 改：原来只看 9 个点、只回答能不能站，家具尖角会从点之间戳进来，陷进去后就出不来〕
        /// </summary>
        private int Penetration(Vector2 candidate)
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

        private void OnGUI()
        {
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

            GameState s = Session.State;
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

            string help = _cjk
                ? "点地板走路 · 点壁炉添柴 · 1/2/3 切时间 · H 隐藏面板"
                : "Click floor / fireplace / 1-2-3 time / H hide panel";
            GUI.Label(new Rect(x, y, w, 24f), help, style);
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
