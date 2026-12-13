using System.Collections.Generic;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 〔2026-12-12 Claude 新建〕壁炉第一视角（docs/design/PLAY_FEEL.md 第 3 节「动作有手感」）：替掉原来那个临时的「添木头」按钮。
    ///   - 底部 8 格物品栏。把木头、木炭拖进炉膛 → 添柴；把果子、坚果……拖进炉膛 → 烤；茶叶拖进炉膛或壁炉台上的水壶 → 煮茶。
    ///     不想拖就点一下那一格，效果一样。右键 = 生吃（不花火柴）。
    ///   - 拖着东西经过炉膛：炉膛口亮一圈，旁边一张小卡片照 Core 的预览写「火 4 → 8、室温 40° → 43°、体温……、用 1 根火柴」；
    ///     做不了就写红字原因（火满了、火灭了不能烤、壁炉还要升级……）。最后一根火柴会提醒「做完就天黑」。
    ///   - 添进去：「咚」一声，炉口一团火光、火星往上飞，冒「+4 火」；烤好：冒一缕热气。室温、体温的变化由 DayHud 在温度计和体温牌上冒。
    ///   - 火小炉膛就暗（这张图画的是旺火，火灭了还亮着会骗人），火旺时炉口一闪一闪。顶上一块小木牌写「炉火 8/12 · 室温会慢慢升到 65°」。
    /// 挂在 FireplaceView 画面上，画面关着时这个组件也停着。规则全在 Core，行动走 GreyboxController.Run。
    /// </summary>
    public sealed class FireplaceView : MonoBehaviour
    {
        public GreyboxController controller;
        public RoomHotspots hotspots;
        public Camera cam;
        [Tooltip("壁炉那张图（用它在屏幕上的位置换算炉膛、水壶在哪）")]
        public SpriteRenderer image;
        [Tooltip("物品图标，按 ItemId 的顺序")]
        public Sprite[] itemSprites = new Sprite[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕8 → 14（后 6 张熟食）
        [Tooltip("〔2026-12-12 Claude 新建〕拖着走时用的物品图（*_drag.png，不带影子），按 ItemId 的顺序；没有就用上面带影子的")]
        public Sprite[] dragSprites = new Sprite[UiKit.BagSlots]; // 〔2026-12-13 Claude 改〕
        [Tooltip("〔2026-12-12 Claude 新建〕烤好的样子（cooked_*.png），按 ItemId 的顺序；没有的格子用生的图染暖一点")]
        public Sprite[] cookedSprites = new Sprite[8];
        [Tooltip("炉膛口在图上的位置（0–1，原点左上）。量的是 view_fireplace_mid.png")]
        public Rect firebox = new Rect(0.365f, 0.525f, 0.225f, 0.245f);
        [Tooltip("壁炉台上的水壶（茶叶拖到这里也算煮茶）")]
        public Rect kettle = new Rect(0.405f, 0.175f, 0.14f, 0.22f);

        private struct Spark
        {
            public Vector2 pos, vel;
            public float age, life, size;
            public Color color;
        }

        private readonly List<Spark> _sparks = new List<Spark>();
        private float _flare;
        private float _steam;
        private Vector2 _steamAt;
        private ItemId _cooked;          // 〔2026-12-12 Claude 新建〕刚烤好的那样东西，从炉口冒出来
        private float _cookedT = -1f;

        private bool _pressed;
        private bool _dragging;
        private int _slot = -1;
        private Vector2 _pressPos;
        private int _refuseSlot = -1;   // 〔2026-12-12 Claude 新建〕刚被拒绝的那一格摇头
        private float _refuseAt = -10f;

        private GameSession Session
        {
            get { return controller != null ? controller.Session : null; }
        }

        private bool CanTouch
        {
            get { return (hotspots == null || (hotspots.Open == RoomHotspot.Fireplace && hotspots.Settled)) && !UiKit.Modal; }
        }

        private void OnDisable()
        {
            _pressed = false;
            _dragging = false;
            _slot = -1;
            _sparks.Clear();
        }

        private static Vector2 Mouse()
        {
            return new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        }

        private void Update()
        {
            GameSession s = Session;
            float dt = Time.deltaTime;
            StepEffects(dt);
            if (s == null)
                return;
            if (!CanTouch)
            {
                _pressed = _dragging = false;
                _slot = -1;
                return;
            }

            Vector2 m = Mouse();
            Rect bar = UiKit.Bar8Rect();
            if (Input.GetMouseButtonDown(0))
            {
                int i = SlotAt(bar, m);
                if (i >= 0 && ItemKinds.IsCooked((ItemId)i)) // 〔2026-12-13 Claude 新建〕UI #28：上排熟食点一下就吃，不能再进炉子
                {
                    if (!DayHud.Eat(controller, (ItemId)i, m))
                        Refuse(i);
                }
                else if (i >= 0 && s.State.Inventory[(ItemId)i] > 0)
                {
                    _pressed = true;
                    _dragging = false;
                    _slot = i;
                    _pressPos = m;
                    UiKit.Play(UiKit.Sound.Pick, 0.8f);
                }
                else if (i >= 0)
                {
                    Refuse(i);
                    UiKit.Play(UiKit.Sound.Refuse, 0.7f);
                    UiKit.Float(GameText.Item((ItemId)i) + "没有了", m + new Vector2(0f, -50f * UiKit.Scale), new Color(1f, 0.66f, 0.56f), 22f);
                }
            }
            if (_pressed && !_dragging && Vector2.Distance(m, _pressPos) > 10f * UiKit.Scale)
                _dragging = true;
            if (_pressed && Input.GetMouseButtonUp(0))
            {
                ItemId item = (ItemId)_slot;
                if (!_dragging)
                {
                    if (!Do(s, item, ZoneCenter(item))) // 点一下 = 直接放进去
                        Refuse(_slot);
                }
                else if (OverTarget(item, m))
                {
                    if (!Do(s, item, m))
                        Refuse(_slot);
                }
                else
                    UiKit.Play(UiKit.Sound.Drop, 0.7f); // 放回物品栏
                _pressed = _dragging = false;
                _slot = -1;
            }
            if (Input.GetMouseButtonDown(1))
            {
                int i = SlotAt(bar, m);
                if (i >= 0 && !DayHud.Eat(controller, (ItemId)i, m)) // 〔2026-12-13 Claude 改〕熟的也能右键吃
                    Refuse(i);
            }
        }

        private void Refuse(int slot)
        {
            _refuseSlot = slot;
            _refuseAt = Time.time;
        }

        private static int SlotAt(Rect bar, Vector2 m)
        {
            return UiKit.BagSlotAt(bar, m); // 〔2026-12-13 Claude 改〕UI #60 两排
        }

        private static DayCommand Command(ItemId item)
        {
            return GameText.IsFuel(item) ? new DayCommand(DayAction.Fuel, item) : new DayCommand(DayAction.Cook, item);
        }

        private bool OverTarget(ItemId item, Vector2 m)
        {
            if (ImgRect(firebox).Contains(m))
                return true;
            return item == ItemId.Tea && ImgRect(kettle).Contains(m);
        }

        private Vector2 ZoneCenter(ItemId item)
        {
            return item == ItemId.Tea ? ImgRect(kettle).center : ImgRect(firebox).center;
        }

        private bool Do(GameSession s, ItemId item, Vector2 at)
        {
            int fire0 = s.State.Fire;
            ExecResult r = controller.Run(Command(item));
            if (!r.Check.Ok)
            {
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
                UiKit.Float(GameText.Reason(r.Check.ReasonKey), at + new Vector2(0f, -40f * UiKit.Scale), new Color(1f, 0.66f, 0.56f), 24f);
                return false;
            }
            Rect fb = ImgRect(firebox);
            if (GameText.IsFuel(item))
            {
                UiKit.Play(UiKit.Sound.Wood, 1f, item == ItemId.Charcoal ? 0.85f : 1f);
                _flare = 1f;
                Burst(new Vector2(fb.center.x, fb.y + fb.height * 0.65f), item == ItemId.Charcoal ? 34 : 22);
                int d = s.State.Fire - fire0;
                UiKit.Float((d >= 0 ? "+" : "") + d + " 火", new Vector2(fb.center.x, fb.y - 10f * UiKit.Scale), UiKit.FireOrange, 32f);
            }
            else
            {
                // 〔2026-12-12 Codex 改〕只替换煮茶成功的声音。
                if (item == ItemId.Tea)
                    UiKit.Play(UiKit.Sound.TeaBoil, 0.55f);
                else
                {
                    UiKit.Play(UiKit.Sound.Wood, 0.6f, 1.4f);
                    UiKit.Play(UiKit.Sound.Coin, 0.35f, 0.7f);
                }
                _steam = 1f;
                _steamAt = item == ItemId.Tea ? new Vector2(ImgRect(kettle).center.x, ImgRect(kettle).y) : new Vector2(fb.center.x, fb.y);
                // 〔2026-12-13 Claude 改〕UI #28：烤好的进背包上排；第一天第一次烤完提示怎么吃
                UiKit.Float(GameText.Item(item) + (item == ItemId.Tea ? "煮好了，放进包里" : "烤好了，放进包里"), _steamAt + new Vector2(0f, -20f * UiKit.Scale), UiKit.Warm, 28f);
                if (s.State.Day == 1 && s.State.MealsCookedToday == 1)
                    UiKit.Float("烤好的在包里上面一排，点一下就吃", new Vector2(Screen.width * 0.5f, UiKit.CookedRowRect(UiKit.Bar8Rect()).y - 30f * UiKit.Scale), UiKit.Warm, 26f);
                _cooked = item;
                _cookedT = 0f;
            }
            return true;
        }

        // ---------- 火星、火光、热气 ----------

        private void Burst(Vector2 at, int n)
        {
            float s = UiKit.Scale;
            for (int i = 0; i < n; i++)
            {
                Spark p = new Spark();
                p.pos = at + new Vector2(Random.Range(-60f, 60f) * s, Random.Range(-10f, 10f) * s);
                p.vel = new Vector2(Random.Range(-90f, 90f), Random.Range(-420f, -160f)) * s;
                p.life = Random.Range(0.5f, 1.1f);
                p.size = Random.Range(4f, 9f) * s;
                p.color = Color.Lerp(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.45f, 0.18f), Random.value);
                _sparks.Add(p);
            }
        }

        private void StepEffects(float dt)
        {
            _flare = Mathf.MoveTowards(_flare, 0f, dt / 0.7f);
            _steam = Mathf.MoveTowards(_steam, 0f, dt / 1.4f);
            if (_cookedT >= 0f)
            {
                _cookedT += dt;
                if (_cookedT > CookedSeconds)
                    _cookedT = -1f;
            }
            float s = UiKit.Scale;
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                Spark p = _sparks[i];
                p.age += dt;
                if (p.age >= p.life)
                {
                    _sparks.RemoveAt(i);
                    continue;
                }
                p.vel += new Vector2(Mathf.Sin((p.age + i) * 9f) * 160f * s, 120f * s) * dt; // 往上飘、慢下来、左右晃
                p.pos += p.vel * dt;
                _sparks[i] = p;
            }
        }

        private const float CookedSeconds = 1.2f;

        /// <summary>
        /// 〔2026-12-12 Claude 新建〕烤好的东西从炉口（茶是水壶口）弹出来：先放大一下，往上飘、慢慢淡掉。
        /// 有 cooked_*.png 就用它（烤鱼、烤果、烤肉），没有就用生的图染暖一点。
        /// </summary>
        private void DrawCooked(float s)
        {
            if (_cookedT < 0f)
                return;
            int i = (int)_cooked;
            Sprite sp = cookedSprites != null && i < cookedSprites.Length ? cookedSprites[i] : null;
            Color tint = Color.white;
            if (sp == null)
            {
                sp = itemSprites != null && i < itemSprites.Length ? itemSprites[i] : null;
                tint = new Color(1f, 0.86f, 0.70f);
            }
            if (sp == null)
                return;
            float k = Mathf.Clamp01(_cookedT / CookedSeconds);
            float pop = k < 0.18f ? Mathf.Lerp(0.5f, 1.15f, k / 0.18f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.18f) / 0.15f));
            float size = 120f * s * pop;
            float rise = (1f - (1f - k) * (1f - k)) * 130f * s;
            float a = 1f - Mathf.Clamp01((k - 0.65f) / 0.35f);
            Vector2 c = _steamAt + new Vector2(0f, 30f * s - rise);
            // 〔2026-12-13 Claude 改〕用户：「烤好浮起来那个还是黄色方框，要按它自己的形状描边」
            UiKit.OutlineSprite(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), sp, UiKit.Warm, 0.9f * a, 5f * s);
            UiKit.DrawSprite(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), sp, new Color(tint.r, tint.g, tint.b, a));
        }

        /// <summary>图上的 0–1 位置（原点左上）换成屏幕 GUI 坐标。没挂图就按整个屏幕算。</summary>
        private Rect ImgRect(Rect uv)
        {
            Rect img = new Rect(0f, 0f, Screen.width, Screen.height);
            if (image != null && cam != null)
            {
                Bounds b = image.bounds;
                Vector3 lo = cam.WorldToScreenPoint(b.min);
                Vector3 hi = cam.WorldToScreenPoint(b.max);
                img = new Rect(lo.x, Screen.height - hi.y, hi.x - lo.x, hi.y - lo.y);
            }
            return new Rect(img.x + uv.x * img.width, img.y + uv.y * img.height, uv.width * img.width, uv.height * img.height);
        }

        private void OnGUI()
        {
            GameSession game = Session;
            if (game == null)
                return;
            float s = UiKit.Scale;
            GameState st = game.State;
            GameConfig cfg = game.Config;
            Rect fb = ImgRect(firebox);
            float t = cfg.MaxFire > 0 ? (float)st.Fire / cfg.MaxFire : 0f;

            // 火小炉膛就暗；火旺炉口一闪一闪
            float dark = Mathf.Pow(1f - t, 1.3f) * 0.82f;
            if (dark > 0.01f)
                UiKit.ArchGlow(new Rect(fb.x - fb.width * 0.05f, fb.y, fb.width * 1.1f, fb.height * 1.05f), new Color(0.05f, 0.03f, 0.03f), dark);   // 〔2026-12-13 Claude 改〕拱形，贴炉膛口
            if (st.Fire > 0)
            {
                float flick = 0.10f + 0.07f * Mathf.Sin(Time.time * 7.3f) + 0.04f * Mathf.Sin(Time.time * 17.1f);
                UiKit.Glow(new Rect(fb.x - fb.width * 0.25f, fb.y - fb.height * 0.3f, fb.width * 1.5f, fb.height * 1.5f), UiKit.FireOrange, flick * t);
            }
            else
            {
                // 火灭了：只剩几粒暗红的炭
                for (int i = 0; i < 5; i++)
                {
                    float ex = fb.x + fb.width * (0.25f + 0.12f * i);
                    float ey = fb.y + fb.height * 0.82f;
                    float a = 0.25f + 0.2f * Mathf.Sin(Time.time * (1.3f + i * 0.4f) + i);
                    UiKit.Dot(new Rect(ex - 5f * s, ey - 4f * s, 10f * s, 8f * s), new Color(0.75f, 0.22f, 0.10f, a));
                }
            }
            if (_flare > 0.001f)
                UiKit.Glow(new Rect(fb.x - fb.width * 0.6f, fb.y - fb.height * 0.8f, fb.width * 2.2f, fb.height * 2.1f), new Color(1f, 0.58f, 0.25f), 0.5f * _flare);
            for (int i = 0; i < _sparks.Count; i++)
            {
                Spark p = _sparks[i];
                float a = 1f - p.age / p.life;
                UiKit.Dot(new Rect(p.pos.x - p.size * 0.5f, p.pos.y - p.size * 0.5f, p.size, p.size), new Color(p.color.r, p.color.g, p.color.b, a));
            }
            if (_steam > 0.001f)
            {
                for (int k = 0; k < 6; k++)
                {
                    float tt = (1f - _steam) + k * 0.08f;
                    float py = _steamAt.y - tt * 160f * s;
                    float px = _steamAt.x + Mathf.Sin(tt * 6f + k) * 18f * s;
                    float r = (16f + tt * 30f) * s;
                    UiKit.Dot(new Rect(px - r * 0.5f, py - r * 0.5f, r, r), new Color(0.95f, 0.93f, 0.90f, 0.28f * _steam));
                }
            }
            if (UiKit.Modal) return; // 〔2026-12-12 Codex 改〕#54 保留炉火，隐藏操作栏
            DrawCooked(s); // 〔2026-12-12 Claude 新建〕

            DrawFireBadge(game, st, cfg, s);

            // 物品栏 + 拖着的东西
            Rect bar = UiKit.Bar8Rect();
            UiKit.Bag(bar); // 〔2026-12-13 Claude 改〕UI #60：上排熟食 + 下排生的
            DayHud.DrawItems(bar, st, itemSprites, _dragging ? _slot : -1, null, _refuseSlot, UiKit.Shake(_refuseAt) * s);
            Vector2 m = Event.current.mousePosition;
            if (_dragging && _slot >= 0)
            {
                ItemId item = (ItemId)_slot;
                bool over = OverTarget(item, m);
                // 能放的地方亮一圈
                float pulse = 0.35f + 0.2f * Mathf.Sin(Time.time * 6f);
                // 〔2026-12-13 Claude 改〕用户：「锅炉的光要和锅炉中间的那个半圆形缝合一致」→ 拱形光贴炉膛口；水壶用椭圆柔光
                UiKit.ArchGlow(fb, UiKit.Warm, over && !(item == ItemId.Tea && ImgRect(kettle).Contains(m)) ? 0.75f : pulse);
                if (item == ItemId.Tea)
                    UiKit.Dot(ImgRect(kettle), new Color(UiKit.Warm.r, UiKit.Warm.g, UiKit.Warm.b, (ImgRect(kettle).Contains(m) ? 0.75f : pulse) * 0.7f));
                if (over)
                    DrawPreview(game, st, item, fb, s);
                float sz = 86f * s;
                Rect r = new Rect(m.x - sz * 0.5f, m.y - sz * 0.5f, sz, sz);
                Sprite sp = _slot < itemSprites.Length ? itemSprites[_slot] : null;
                if (dragSprites != null && _slot < dragSprites.Length && dragSprites[_slot] != null)
                    sp = dragSprites[_slot]; // 〔2026-12-12 Claude 改〕拖着走不带影子（用户）
                if (sp != null)
                    UiKit.DrawSprite(r, sp, Color.white);
                else
                {
                    Rect p = UiKit.Board(new Rect(r.x, r.center.y - sz * 0.3f, sz, sz * 0.6f), 0.3f * s);
                    GUI.Label(p, GameText.Item(item), UiKit.Text(Mathf.RoundToInt(17f * s), UiKit.Ink, TextAnchor.MiddleCenter, true));
                }
            }
            else if (CanTouch)
            {
                int hover = SlotAt(bar, m);
                if (hover >= 0 && !ItemKinds.IsCooked((ItemId)hover) && st.Inventory[(ItemId)hover] > 0 && Event.current.type == EventType.Repaint)
                    UiKit.ArchGlow(ImgRect(firebox), UiKit.Warm, 0.18f); // 提示：往这里放〔2026-12-13 Claude 改〕拱形
                DayHud.DrawBarTipFor(game, bar, itemSprites, true, s);
            }
        }

        /// <summary>顶上一块小木牌：火几格、火会把屋子往多少度烧。</summary>
        private void DrawFireBadge(GameSession game, GameState st, GameConfig cfg, float s)
        {
            int target = 0;
            foreach (var band in cfg.FireTargets)
            {
                if (st.Fire >= band.Minimum)
                {
                    target = band.Target;
                    break;
                }
            }
            string text;
            Color color = UiKit.Ink;
            if (st.Fire <= 0)
            {
                text = "炉火灭了 · 屋里会越来越冷，添柴吧";
                color = UiKit.InkRed;
            }
            else if (st.Fire < cfg.MinimumBurningFire)
            {
                text = "炉火 " + st.Fire + "/" + cfg.MaxFire + " · 快灭了，烤不了东西";
                color = UiKit.InkRed;
            }
            else
                text = "炉火 " + st.Fire + "/" + cfg.MaxFire + " · 屋里会慢慢暖到 " + target + "°";
            float w = 560f * s, h = 74f * s;
            Rect box = new Rect((Screen.width - w) * 0.5f, 12f * s, w, h);
            Rect paper = UiKit.Board(box, 0.42f * s);
            GUI.Label(paper, text, UiKit.Text(Mathf.RoundToInt(22f * s), color, TextAnchor.MiddleCenter, true));
        }

        /// <summary>拖着东西停在炉膛上：照 Core 的预览写会怎样。</summary>
        private void DrawPreview(GameSession game, GameState st, ItemId item, Rect fb, float s)
        {
            CheckResult c = game.Check(Command(item));
            List<KeyValuePair<string, Color>> lines = new List<KeyValuePair<string, Color>>();
            string verb = GameText.IsFuel(item) ? "添" + GameText.Item(item) : item == ItemId.Tea ? "煮茶" : "烤" + GameText.Item(item);
            if (c.Ok)
            {
                Preview p = c.Preview;
                lines.Add(Kv(verb, UiKit.Ink));
                lines.Add(Kv("火  " + st.Fire + " → " + p.Fire, p.Fire >= st.Fire ? UiKit.Ink : UiKit.InkSoft));
                lines.Add(Kv("室温  " + st.RoomTemperature + "° → " + p.RoomTemperature + "°", p.RoomTemperature >= st.RoomTemperature ? UiKit.Ink : new Color(0.25f, 0.42f, 0.66f)));
                lines.Add(Kv("体温  " + GameText.Body(st.BodyTemperature) + " → " + GameText.Body(p.BodyTemperature), p.BodyTemperature >= st.BodyTemperature ? UiKit.Ink : new Color(0.25f, 0.42f, 0.66f)));
                lines.Add(Kv("用 1 根火柴（还剩 " + Mathf.Max(0, st.ActionsRemaining - 1) + "）", UiKit.InkSoft));
                if (p.Night != null)
                    lines.Add(Kv("这是最后一根：做完就天黑了", UiKit.InkRed));
            }
            else
            {
                lines.Add(Kv(verb, UiKit.Ink));
                lines.Add(Kv(GameText.Reason(c.ReasonKey), UiKit.InkRed));
            }
            float lh = 30f * s;
            float w = 330f * s, h = 66f * s + lh * lines.Count;
            float x = fb.xMax + 24f * s;
            if (x + w > Screen.width - 10f * s)
                x = fb.x - w - 24f * s;
            Rect box = new Rect(x, fb.center.y - h * 0.5f, w, h);
            Rect paper = UiKit.Board(box, 0.4f * s);
            float y = paper.y;
            for (int i = 0; i < lines.Count; i++)
            {
                GUI.Label(new Rect(paper.x + 6f * s, y, paper.width - 12f * s, lh), lines[i].Key,
                    UiKit.Text(Mathf.RoundToInt((i == 0 ? 22f : 19f) * s), lines[i].Value, TextAnchor.MiddleLeft, i == 0));
                y += lh;
            }
        }

        private static KeyValuePair<string, Color> Kv(string text, Color color)
        {
            return new KeyValuePair<string, Color>(text, color);
        }
    }
}
