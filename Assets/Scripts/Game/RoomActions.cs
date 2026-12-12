using System.Collections.Generic;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 〔2026-12-12 Claude 新建〕屋里不切画面的两样东西（docs/design/PLAY_FEEL.md 第 3 节）：
    ///   - 小茶树：走过去点它（或站在跟前按 E）→ 树以盆底为轴晃一晃，晃到一半东西掉下来，头顶冒「+1 木头」；空了就是「什么也没掉下来」。
    ///     摇树花 1 根火柴、花一点体力，这些由 DayHud 的火柴和飘字表示。
    ///   - 床：弹一张「睡下吗」的小卡片：照 Core 的夜里预览写清楚睡前多少度、夜里冷多少、明早多少、体温怎么变、今晚收多少取暖费；
    ///     还有火柴没用完、没开窗、屋里不够暖时用红字提醒。「睡下」→ SleepCommand，夜里日记由 DayHud 接着放。
    /// 交互点本身（点一下亮、再点走过去）还是 RoomHotspots 管，这里只订阅它的 Interact。
    /// </summary>
    public sealed class RoomActions : MonoBehaviour
    {
        public GreyboxController controller;
        public RoomHotspots hotspots;
        public Camera cam;
        [Tooltip("小茶树那张立着的图（StandingObjects/TeaTree）。轴心在盆底那条线上，摇的时候绕它晃")]
        public Transform tree;
        [Tooltip("摇一次晃多久（秒）")]
        public float shakeSeconds = 0.6f;
        [Tooltip("晃的最大角度（度）。原图里还有一棵不动的树，角度大了会看到重影")]
        public float shakeDegrees = 2.4f;

        private float _shakeT = -1f;
        private bool _shakeDone;
        private Quaternion _treeRot = Quaternion.identity;
        private bool _card;
        private float _cardT;
        // 〔2026-12-12 Codex 改〕仅开局允许继续，游戏中不能回滚。
        private GameSession _resume;
        private void Start()
        {
            if (!SaveService.HasSave) return;
            if (!SaveService.TryLoad(out _resume, out string reason))
            {
                Debug.LogWarning(reason);
                return;
            }
            if (_resume.State.Ending == Ending.None) UiKit.Modal = true;
            else _resume = null;
        }

        private GameSession Session
        {
            get { return controller != null ? controller.Session : null; }
        }

        private void OnEnable()
        {
            if (tree != null)
                _treeRot = tree.localRotation;
            if (hotspots != null)
                hotspots.Interact += OnInteract;
        }

        private void OnDisable()
        {
            if (hotspots != null)
                hotspots.Interact -= OnInteract;
            if (_card)
                CloseCard();
        }

        private void OnInteract(RoomHotspot id)
        {
            if (Session == null || UiKit.Modal)
                return;
            if (id == RoomHotspot.Tree)
                StartShake();
            else if (id == RoomHotspot.Bed)
                OpenCard();
        }

        // ---------- 摇树 ----------

        private void StartShake()
        {
            if (_shakeT >= 0f)
                return;
            CheckResult c = Session.Check(new DayCommand(DayAction.Shake));
            if (!c.Ok)
            {
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
                UiKit.Float(GameText.Reason(c.ReasonKey), TreeTop(), new Color(1f, 0.66f, 0.56f), 24f);
                return;
            }
            _shakeT = 0f;
            _shakeDone = false;
            UiKit.Play(UiKit.Sound.Select, 0.7f, 0.75f); // 树枝沙沙一下
        }

        private void Update()
        {
            if (_shakeT >= 0f)
            {
                _shakeT += Time.deltaTime;
                float k = Mathf.Clamp01(_shakeT / Mathf.Max(0.05f, shakeSeconds));
                // 先猛后缓：晃 3 个来回，幅度越来越小
                float angle = Mathf.Sin(k * Mathf.PI * 6f) * shakeDegrees * (1f - k) * (1f - k);
                if (tree != null)
                    tree.localRotation = _treeRot * Quaternion.Euler(0f, 0f, angle);
                if (!_shakeDone && k >= 0.3f)
                {
                    _shakeDone = true;
                    DoShake();
                }
                if (k >= 1f)
                {
                    _shakeT = -1f;
                    if (tree != null)
                        tree.localRotation = _treeRot;
                }
            }

            if (_card)
            {
                _cardT += Time.deltaTime;
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
                    CloseCard();
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    Sleep();
            }
        }

        private void DoShake()
        {
            GameSession s = Session;
            int[] before = Counts(s.State);
            ExecResult r = controller.Run(new DayCommand(DayAction.Shake));
            if (!r.Check.Ok)
            {
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
                UiKit.Float(GameText.Reason(r.Check.ReasonKey), TreeTop(), new Color(1f, 0.66f, 0.56f), 24f);
                return;
            }
            int[] after = Counts(s.State);
            bool any = false;
            for (int i = 0; i < after.Length; i++)
            {
                int d = after[i] - before[i];
                if (d <= 0)
                    continue;
                any = true;
                UiKit.Float("+" + d + " " + GameText.Item((ItemId)i), TreeTop(), UiKit.Warm, 30f);
            }
            if (any)
                UiKit.Play(UiKit.Sound.Drop, 0.9f, 1.1f);
            else
            {
                UiKit.Float("什么也没掉下来", TreeTop(), new Color(0.86f, 0.90f, 0.96f), 24f);
                UiKit.Play(UiKit.Sound.Refuse, 0.5f, 1.2f);
            }
        }

        private static int[] Counts(GameState st)
        {
            int[] c = new int[GameText.ItemNames.Length];
            for (int i = 0; i < c.Length; i++)
                c[i] = st.Inventory[(ItemId)i];
            return c;
        }

        /// <summary>树冠顶上（GUI 坐标）：飘字从这里冒。</summary>
        private Vector2 TreeTop()
        {
            if (cam == null)
                return new Vector2(Screen.width * 0.5f, Screen.height * 0.4f);
            Vector3 world;
            SpriteRenderer sr = tree != null ? tree.GetComponent<SpriteRenderer>() : null;
            if (sr != null)
                world = new Vector3(sr.bounds.center.x, sr.bounds.max.y, 0f);
            else
            {
                RoomHotspotDef def = hotspots != null ? hotspots.Def(RoomHotspot.Tree) : null;
                world = def != null ? (Vector3)def.promptPoint : Vector3.zero;
            }
            Vector3 sp = cam.WorldToScreenPoint(world);
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        // ---------- 床：睡前卡片 ----------

        private void OpenCard()
        {
            _card = true;
            _cardT = 0f;
            UiKit.Modal = true;
            UiKit.Play(UiKit.Sound.Select, 0.6f, 0.85f);
        }

        private void CloseCard()
        {
            _card = false;
            UiKit.Modal = false;
        }

        private void Sleep()
        {
            CheckResult c = Session.Check(new SleepCommand());
            if (!c.Ok)
            {
                UiKit.Play(UiKit.Sound.Refuse, 0.9f);
                return;
            }
            CloseCard();
            UiKit.Play(UiKit.Sound.Whoosh, 0.6f, 0.6f); // 吹灭灯
            controller.Run(new SleepCommand());
        }

        private void OnGUI()
        {
            if (_resume != null)
            {
                GUI.depth = -25;
                var resumeScreen = new Rect(0, 0, Screen.width, Screen.height);
                UiKit.Block(resumeScreen);
                UiKit.Fill(resumeScreen, new Color(0.04f, 0.03f, 0.05f, 0.55f));
                float k = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                var b = UiKit.Board(new Rect(resumeScreen.center.x - 300*k, resumeScreen.center.y - 120*k, 600*k, 240*k), k);
                GUI.Label(new Rect(b.x, b.y, b.width, b.height*0.5f),
                    "第 " + _resume.State.Day + " 天   ·   还剩 " + _resume.State.ActionsRemaining + " 根火柴",
                    UiKit.Text(Mathf.RoundToInt(26*k), UiKit.Ink, TextAnchor.MiddleCenter));
                int font = Mathf.RoundToInt(22*k);
                bool resume = UiKit.Button(new Rect(b.center.x-205*k, b.center.y, 195*k, 60*k), "继续", "", font);
                if (resume || UiKit.Button(new Rect(b.center.x+10*k, b.center.y, 195*k, 60*k), "重新开始", "", font))
                {
                    if (resume) controller.ReplaceSession(_resume);
                    _resume = null;
                    UiKit.Modal = false;
                }
                return;
            }
            if (!_card || Session == null)
                return;
            GUI.depth = -15; // 盖住房间和第一视角的按钮；DayHud（-20）的夜里日记再盖住它
            float s = UiKit.Scale;
            GameSession game = Session;
            GameState st = game.State;
            GameConfig cfg = game.Config;
            CheckResult c = game.Check(new SleepCommand());
            NightPreview n = c.Preview != null ? c.Preview.Night : null;

            float a = Mathf.Clamp01(_cardT / 0.18f);
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            UiKit.Block(screen);
            UiKit.Fill(screen, new Color(0.04f, 0.03f, 0.05f, 0.55f * a));

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            float w = 660f * s, h = 470f * s;
            Rect box = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + (1f - a) * 20f * s, w, h);
            Rect paper = UiKit.Board(box, 0.7f * s);
            float x = paper.x + 18f * s, y = paper.y + 6f * s, lw = paper.width - 36f * s;

            GUI.Label(new Rect(x, y, lw, 46f * s), "睡下吗？", UiKit.Text(Mathf.RoundToInt(34f * s), UiKit.Ink, TextAnchor.MiddleLeft, true));
            y += 54f * s;

            List<KeyValuePair<string, Color>> lines = new List<KeyValuePair<string, Color>>();
            bool burning = st.Fire >= cfg.MinimumBurningFire;
            lines.Add(Line("睡前屋里 " + st.RoomTemperature + "°，" + (burning ? "炉火还烧着" : "炉火已经灭了"), UiKit.Ink));
            if (n != null)
            {
                lines.Add(Line("夜里会冷 " + n.Loss + "°，明早屋里 " + n.MorningRoomTemperature + "°", UiKit.Ink));
                string feel = n.BodyChange > 0 ? "，睡得暖和" : n.BodyChange < 0 ? "，会冷得睡不好" : string.Empty;
                lines.Add(Line("体温 " + GameText.Body(st.BodyTemperature) + " → " + GameText.Body(n.MorningBodyTemperature) + feel,
                    n.BodyChange < 0 ? UiKit.InkRed : UiKit.Ink));
                if (st.WindowOpened && st.TodayVisitors.Count > 0)
                    lines.Add(Line("今晚 " + st.TodayVisitors.Count + " 位客人留下取暖费：" + c.Preview.CrystalChange + " 颗冰晶", UiKit.Ink));
                if (n.Ending == Ending.Spring)
                    lines.Add(Line("这是最后一夜了，醒来就是春天。", UiKit.Ink));
                else if (n.Ending == Ending.LongWinter)
                    lines.Add(Line("这样睡下去，就熬不过这个冬天了……", UiKit.InkRed));
            }
            else if (!c.Ok)
                lines.Add(Line(GameText.Reason(c.ReasonKey), UiKit.InkRed));

            // 提醒（红字）：火柴没用完、没开窗、屋里不够暖
            if (st.ActionsRemaining > 0)
                lines.Add(Line("还剩 " + st.ActionsRemaining + " 根火柴没用，睡下就浪费了", UiKit.InkRed));
            if (!st.WindowOpened)
                lines.Add(Line("今天还没开窗，客人不会来", UiKit.InkRed));
            int want = SuggestedSleep(cfg, st.Day);
            if (st.RoomTemperature < want)
                lines.Add(Line("外婆说：睡前屋里最好有 " + want + "°", UiKit.InkRed));

            GUIStyle body = UiKit.Text(Mathf.RoundToInt(22f * s), UiKit.Ink, TextAnchor.MiddleLeft);
            for (int i = 0; i < lines.Count; i++)
            {
                body.normal.textColor = lines[i].Value;
                GUI.Label(new Rect(x, y, lw, 32f * s), lines[i].Key, body);
                y += 33f * s;
            }

            float bw = (paper.width - 32f * s) / 3f, bh = 62f * s;
            Rect yes = new Rect(paper.x + 8f*s, paper.yMax - bh - 4f * s, bw, bh);
            Rect no = new Rect(paper.xMax - bw - 8f*s, yes.y, bw, bh);
            if (UiKit.Button(new Rect(paper.center.x - bw/2, yes.y, bw, bh), "只存档", "", Mathf.RoundToInt(22f*s)))
            {
                CloseCard();
                controller.SaveProgress();
            }
            if (UiKit.Button(yes, "睡下", "Enter", Mathf.RoundToInt(24f * s), c.Ok))
                Sleep();
            if (UiKit.Button(no, "再坐一会儿", "Esc", Mathf.RoundToInt(22f * s)))
                CloseCard();
            GUI.color = prev;
        }

        private static KeyValuePair<string, Color> Line(string text, Color color)
        {
            return new KeyValuePair<string, Color>(text, color);
        }

        /// <summary>外婆建议的睡前室温（GDD 13.5 十天曲线）：第 n 天取第 n 个，超出范围取最后一个。</summary>
        public static int SuggestedSleep(GameConfig cfg, int day)
        {
            int[] t = cfg.SuggestedSleepTemperatures;
            if (t == null || t.Length == 0)
                return 40;
            return t[Mathf.Clamp(day - 1, 0, t.Length - 1)];
        }
    }
}
