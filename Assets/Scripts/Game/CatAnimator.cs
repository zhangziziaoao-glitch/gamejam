using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 〔2026-12-12 Claude 新建〕房间里的猫换成 T15 第二阶段的正式精灵（Assets/Art/Characters/player_cat_*，47 帧，侧面帧朝右）。
    /// 每帧最后（LateUpdate）按猫在干什么选一张图：
    ///   - 走路：按走的方向用 上 / 下 / 侧面 的 6 帧，帧率跟走速；
    ///   - 站着：同一方向的 4 帧待机；
    ///   - 摇树：摇树 4 帧（上 / 侧面）；走到窗口、壁炉跟前：伸爪 3 帧，接着镜头推进第一视角；
    ///   - 睡觉：跳上床、蜷成一团（睡觉 3 帧），第二天早上反过来起身、跳下床。
    /// 左右朝向还是 GreyboxController 设 flipX。没有这些帧时搭场景脚本不加这个组件，房间里仍是占位猫。
    /// </summary>
    public sealed class CatAnimator : MonoBehaviour
    {
        public enum Face { Down, Side, Up }
        public enum Act { None, Shake, Reach }

        public GreyboxController controller;
        public SpriteRenderer target;

        [Header("帧（搭场景脚本按文件名填）")]
        public Sprite[] downIdle;
        public Sprite[] downWalk;
        public Sprite[] sideIdle;
        public Sprite[] sideWalk;
        public Sprite[] sideReach;
        public Sprite[] sideShake;
        public Sprite[] sideSleep;
        public Sprite[] upIdle;
        public Sprite[] upWalk;
        public Sprite[] upReach;
        public Sprite[] upShake;

        [Header("节奏")]
        [Tooltip("走路帧率；搭场景脚本按走速重算：一个循环（6 帧）走 2 个猫身高")]
        public float walkFps = 12f;
        public float idleFps = 4f;
        [Tooltip("睡在床上的位置：床那块点击区外接框里的比例（0,0 = 左下，1,1 = 右上）。默认在被子中间、头靠枕头")]
        public Vector2 bedSpot = new Vector2(0.62f, 0.5f);

        [Header("影子（UI #24）")]
        [Tooltip("脚下那块影子的贴图：Assets/Art/Views/view_shadow.png（窗台货物底下那张）。没挂就不画影子")]
        public Sprite shadowSprite;
        [Tooltip("影子宽 = 猫身宽 × 这个数；高 = 猫身高 × 另一个数〔2026-12-13 沃克巴蒂 新建〕")]
        public float shadowWidthOfCat = 0.8f;
        public float shadowHeightOfCat = 0.25f;
        [Tooltip("影子颜色：贴图 view_shadow.png 本身已经是深棕 + 羽化的半透明椭圆，这里只用白色乘它的透明度（和窗台货物脚下的影子一样）。再压一层深棕会暗到落在木地板上看不出来")]
        [System.NonSerialized] // 不读场景里存的值：之前存的是压暗的深棕 (0.12,0.08,0.05,0.35)，乘上贴图后落在木地板上完全看不见
        public Color shadowColor = new Color(1f, 1f, 1f, 0.9f);
        [Tooltip("睡觉 / 蜷成一团时影子缩小到这个比例；跳起来时再按高度变小变淡")]
        public float shadowSleepScale = 0.7f;

        public Face Facing { get; private set; }

        /// <summary>正在跳上床 / 起身跳下床：这时候不处理房间里的点击。</summary>
        public bool Busy
        {
            get { return _mode == Mode.LieDown || _mode == Mode.GetUp; }
        }

        /// <summary>在床上（正在躺下或已经睡着）。</summary>
        public bool InBed
        {
            get { return _mode == Mode.LieDown || _mode == Mode.Lying; }
        }

        private enum Mode { Normal, LieDown, Lying, GetUp }

        private const float HopSeconds = 0.32f;
        private const float CurlFrameSeconds = 0.22f;
        private const float UncurlFrameSeconds = 0.16f;

        private Mode _mode;
        private float _modeT;
        private Vector2 _from;
        private Vector2 _to;
        private Vector3 _expect;
        private int _baseOrder;
        private Act _act;
        private float _actT;
        private float _actSeconds;
        private float _walkT;
        private float _idleT;
        private Vector2 _lastPos;
        private Vector2 _vel;

        private Transform Player
        {
            get { return controller != null ? controller.player : transform; }
        }

        // 〔2026-12-13 沃克巴蒂 新建〕UI #24：脚下的影子。跟着猫走，排序在猫下面、地板上面。
        private SpriteRenderer _shadow;
        private float _shadowBaseW;
        private float _shadowBaseH;
        private Vector3 _shadowRest; // 猫站在地上时影子所在的位置（猫的脚下）

        private void Awake()
        {
            if (target != null)
                _baseOrder = target.sortingOrder;
            _lastPos = Player.position;
            BuildShadow();
        }

        /// <summary>〔2026-12-13 沃克巴蒂 新建〕UI #24：在猫脚下建一个子物体画椭圆影子。没挂贴图就什么都不做。</summary>
        private void BuildShadow()
        {
            if (shadowSprite == null || target == null)
                return;
            GameObject go = new GameObject("CatShadow");
            go.transform.SetParent(Player, false);
            _shadow = go.AddComponent<SpriteRenderer>();
            _shadow.sprite = shadowSprite;
            _shadow.color = shadowColor;
            // 猫按脚底线排序，影子排在猫的紧下面一层：地板上面、猫下面
            _shadow.sortingLayerID = target.sortingLayerID;
            _shadow.sortingOrder = target.sortingOrder - 1;
            // 影子大小：宽 = 猫身宽 × 0.8，高 = 猫身高 × 0.25（都用世界单位，再换成本地缩放）
            Bounds b = target.bounds;
            _shadowBaseW = b.size.x * shadowWidthOfCat;
            _shadowBaseH = b.size.y * shadowHeightOfCat;
            Vector2 unit = shadowSprite.bounds.size;
            Vector3 parentScale = Player.lossyScale;
            go.transform.localScale = new Vector3(
                _shadowBaseW / (unit.x * Mathf.Max(0.0001f, parentScale.x)),
                _shadowBaseH / (unit.y * Mathf.Max(0.0001f, parentScale.y)), 1f);
            // 贴在脚底：猫的精灵原点在脚底附近，影子中心放在脚底线上
            _shadowRest = go.transform.localPosition;
        }

        /// <summary>〔2026-12-13 沃克巴蒂 新建〕UI #24：每帧把影子摆到猫脚下；睡觉缩小、跳起来变小变淡。</summary>
        private void UpdateShadow()
        {
            if (_shadow == null || target == null)
                return;
            float scale = 1f;
            float alpha = shadowColor.a;
            if (_mode == Mode.Lying || _mode == Mode.LieDown || _mode == Mode.GetUp)
            {
                // 躺着 / 蜷成一团：影子小一点；跳起来那一下再按离地高度变小变淡
                scale = shadowSleepScale;
                float lift = Mathf.Max(0f, Player.position.y - _to.y);
                float k = Mathf.Clamp01(lift / Mathf.Max(0.0001f, target.bounds.size.y * 0.22f));
                scale *= Mathf.Lerp(1f, 0.55f, k);
                alpha *= Mathf.Lerp(1f, 0.45f, k);
            }
            Vector3 parentScale = Player.lossyScale;
            Vector2 unit = shadowSprite.bounds.size;
            _shadow.transform.localScale = new Vector3(
                _shadowBaseW * scale / (unit.x * Mathf.Max(0.0001f, parentScale.x)),
                _shadowBaseH * scale / (unit.y * Mathf.Max(0.0001f, parentScale.y)), 1f);
            Color c = shadowColor;
            c.a = alpha;
            _shadow.color = c;
            _shadow.sortingOrder = target.sortingOrder - 1;
            // 影子的位置：猫跳起来时留在地上（跟着 _to 那一层），不跟着猫一起抬高
            if (_mode == Mode.LieDown || _mode == Mode.GetUp)
            {
                Vector3 ground = Player.position;
                ground.y = Mathf.Min(Player.position.y, _to.y);
                _shadow.transform.position = new Vector3(ground.x, ground.y, Player.position.z);
            }
        }

        /// <summary>转向某一点（站到交互点跟前时面朝物件）：上下差得多就朝上 / 朝下，否则侧面。</summary>
        public void FacePoint(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            if (Mathf.Abs(d.y) > Mathf.Abs(d.x))
                Facing = d.y > 0f ? Face.Up : Face.Down;
            else if (Mathf.Abs(d.x) > 0.0001f)
                Facing = Face.Side;
        }

        /// <summary>做一个动作（摇树、伸爪），seconds 秒后回到站立。</summary>
        public void Play(Act act, float seconds)
        {
            if (_mode != Mode.Normal)
                return;
            _act = act;
            _actT = 0f;
            _actSeconds = Mathf.Max(0.1f, seconds);
        }

        /// <summary>床上睡觉的那一点（世界坐标）：床点击区外接框里按 bedSpot 取。没有点击区就用站位。</summary>
        public Vector2 BedPoint(RoomHotspotDef bed)
        {
            if (bed == null)
                return Player.position;
            if (bed.clickArea == null)
                return bed.standPoint;
            Bounds b = bed.clickArea.bounds;
            return new Vector2(b.min.x + b.size.x * bedSpot.x, b.min.y + b.size.y * bedSpot.y);
        }

        /// <summary>跳上床、蜷起来睡（夜里日记淡出时放）。</summary>
        public void LieDown(Vector2 bedPoint)
        {
            CancelAct();
            if (controller != null)
                controller.CancelMove();
            _mode = Mode.LieDown;
            _modeT = 0f;
            _from = Player.position;
            _to = bedPoint;
            _expect = Player.position;
            if (target != null)
                target.sortingOrder = _baseOrder + 1; // 躺在床上要画在床的前面（床按脚底线排序会盖住猫）
        }

        /// <summary>早上起身、跳下床，落在 standPoint，面朝下。不在床上时直接站过去。</summary>
        public void GetUp(Vector2 standPoint)
        {
            if (!InBed)
            {
                if (controller != null)
                    controller.Teleport(standPoint);
                Facing = Face.Down;
                return;
            }
            _mode = Mode.GetUp;
            _modeT = 0f;
            _from = _to; // 床上那一点
            _to = standPoint;
        }

        /// <summary>别处把猫挪走了（按 1 / 2 直接站到壁炉、窗口前）：不再躺着。</summary>
        public void Cancel()
        {
            if (_mode == Mode.Normal)
                return;
            _mode = Mode.Normal;
            if (target != null)
                target.sortingOrder = _baseOrder;
        }

        private void CancelAct()
        {
            _act = Act.None;
            _actT = 0f;
        }

        private void LateUpdate()
        {
            if (target == null)
                return;
            float dt = Time.deltaTime;
            Transform p = Player;

            // 躺着时有人把猫挪走了（按 1 / 2 跳到交互点）：恢复正常
            if (_mode != Mode.Normal && (p.position - _expect).sqrMagnitude > 1e-6f)
                Cancel();

            if (_mode != Mode.Normal)
            {
                StepBed(dt, p);
                UpdateShadow(); // 〔2026-12-13 沃克巴蒂 新建〕UI #24
                return;
            }

            bool moving = controller != null && controller.IsMoving;
            Vector2 pos = p.position;
            if (moving && dt > 0f)
            {
                _vel = Vector2.Lerp(_vel, (pos - _lastPos) / dt, Mathf.Clamp01(dt * 12f));
                float r = Mathf.Abs(_vel.y) / (Mathf.Abs(_vel.x) + 0.0001f);
                // 上下 / 侧面之间留一段不切换的区间，免得斜着走时来回闪
                if (Facing == Face.Side ? r > 1.05f : r < 0.7f)
                    Facing = r > 1.05f ? (_vel.y > 0f ? Face.Up : Face.Down) : Face.Side;
                else if (Facing != Face.Side)
                    Facing = _vel.y > 0f ? Face.Up : Face.Down;
                CancelAct();
            }
            _lastPos = pos;

            if (_act != Act.None)
            {
                _actT += dt;
                if (_actT >= _actSeconds)
                    CancelAct();
            }

            Sprite s;
            if (_act == Act.Shake)
            {
                Sprite[] f = Facing == Face.Up ? upShake : sideShake;
                s = Pick(f, Mathf.FloorToInt(_actT / _actSeconds * 8f)); // 晃两个来回
            }
            else if (_act == Act.Reach)
            {
                Sprite[] f = Facing == Face.Up ? upReach : sideReach;
                int n = f != null ? f.Length : 1;
                s = Pick(f, Mathf.Min(n - 1, Mathf.FloorToInt(_actT / (_actSeconds * 0.6f) * n))); // 伸到头停住
            }
            else if (moving)
            {
                _walkT += dt * walkFps;
                s = Pick(Facing == Face.Up ? upWalk : Facing == Face.Down ? downWalk : sideWalk, Mathf.FloorToInt(_walkT));
            }
            else
            {
                _walkT = 0f;
                _idleT += dt * idleFps;
                s = Pick(Facing == Face.Up ? upIdle : Facing == Face.Down ? downIdle : sideIdle, Mathf.FloorToInt(_idleT));
            }
            if (s != null)
                target.sprite = s;
            UpdateShadow(); // 〔2026-12-13 沃克巴蒂 新建〕UI #24
        }

        private void StepBed(float dt, Transform p)
        {
            _modeT += dt;
            Sprite s = null;
            if (_mode == Mode.LieDown)
            {
                if (_modeT < HopSeconds)
                {
                    Hop(p, _modeT / HopSeconds);
                    s = Pick(sideWalk, 2); // 补帧后下标 2 才是原来的走帧 1
                }
                else
                {
                    Place(p, _to);
                    int i = Mathf.FloorToInt((_modeT - HopSeconds) / CurlFrameSeconds);
                    s = Pick(sideSleep, Mathf.Min(i, Count(sideSleep) - 1));
                    if (i >= Count(sideSleep))
                        _mode = Mode.Lying;
                }
            }
            else if (_mode == Mode.Lying)
            {
                Place(p, _to);
                s = Pick(sideSleep, Count(sideSleep) - 1);
            }
            else if (_mode == Mode.GetUp)
            {
                int n = Count(sideSleep);
                float uncurl = n * UncurlFrameSeconds;
                if (_modeT < uncurl)
                {
                    Place(p, _from);
                    s = Pick(sideSleep, n - 1 - Mathf.FloorToInt(_modeT / UncurlFrameSeconds));
                }
                else if (_modeT < uncurl + HopSeconds)
                {
                    Hop(p, (_modeT - uncurl) / HopSeconds);
                    s = Pick(sideWalk, 2); // 补帧后下标 2 才是原来的走帧 1
                }
                else
                {
                    Place(p, _to);
                    Facing = Face.Down;
                    Cancel();
                    s = Pick(downIdle, 0);
                }
            }
            if (s != null)
                target.sprite = s;
            UpdateShadow(); // 〔2026-12-13 沃克巴蒂 新建〕UI #24
        }

        /// <summary>从 _from 跳到 _to：中间抬高一点，面朝要去的那边。</summary>
        private void Hop(Transform p, float k)
        {
            k = Mathf.Clamp01(k);
            float e = k * k * (3f - 2f * k);
            float arc = Mathf.Sin(k * Mathf.PI) * (target != null ? target.bounds.size.y * 0.22f : 0.3f);
            Vector2 at = Vector2.Lerp(_from, _to, e) + Vector2.up * arc;
            if (controller != null && Mathf.Abs(_to.x - _from.x) > 0.01f)
                controller.FaceTowards(_to.x);
            Place(p, at);
        }

        private void Place(Transform p, Vector2 at)
        {
            p.position = new Vector3(at.x, at.y, p.position.z);
            _expect = p.position;
            _lastPos = at;
        }

        private static int Count(Sprite[] f)
        {
            return f != null ? f.Length : 0;
        }

        private static Sprite Pick(Sprite[] f, int i)
        {
            if (f == null || f.Length == 0)
                return null;
            i %= f.Length;
            if (i < 0)
                i += f.Length;
            return f[i];
        }
    }
}
