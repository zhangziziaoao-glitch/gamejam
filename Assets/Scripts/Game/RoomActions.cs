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
        // 〔2026-12-12 Codex 改〕T06b 与 #64 共用仓库的分层画面。
        [System.Serializable] class Bounds2 { public float x,y,w,h; }
        [System.Serializable] class EndLayout { public Bounds2 title,sub; }
        [System.Serializable] class Layout { public Bounds2 logo,play; public EndLayout good,bad; }
        static readonly Dictionary<string,Texture2D> Art = new Dictionary<string,Texture2D>();
        static Texture2D Image(string name)
        {
            if (!Art.TryGetValue(name,out var t) || !t) Art[name]=t=Resources.Load<Texture2D>("Winter/"+name);
            return t;
        }
        static Layout titleLayout, endLayout;
        static Layout ReadLayout(string name) =>
            JsonUtility.FromJson<Layout>(Resources.Load<TextAsset>("Winter/screen_"+name+"_layout").text);

        internal static bool PaintScreen(string kind,float time)
        {
            bool title=kind=="title";
            float s=Mathf.Min(Screen.width/1920f,Screen.height/1080f);
            float cover=Mathf.Max(Screen.width/1920f,Screen.height/1080f);
            string prefix="screen_"+kind+"_";
            Rect full=new Rect(0,0,Screen.width,Screen.height);
            UiKit.Block(full);
            UiKit.Fill(full,Color.black);
            Color old=GUI.color;
            GUI.color=new Color(1,1,1,Mathf.Clamp01(time/(title?.45f:1.2f)));
            GUI.DrawTexture(new Rect(full.center.x-960*cover,full.center.y-540*cover,1920*cover,1080*cover),Image(prefix+"bg"));
            bool Layer(Bounds2 b,string name,bool second)
            {
                float elapsed=time-(title?0:1.2f)-(second?.5f:0);
                float fade=1-Mathf.Pow(1-Mathf.Clamp01(elapsed/.8f),3);
                float wave=Mathf.Sin((time-(second?.8f:0))*Mathf.PI*.5f);
                Rect r=new Rect(full.center.x+(b.x-960)*s,full.center.y+(b.y-540)*s,b.w*s,b.h*s);
                Rect shadow=r;
                shadow.center+=new Vector2(second?6:10,second?10:16)*s;
                shadow=Zoom(shadow,.985f+.015f*wave);
                GUI.color=new Color(1,1,1,fade*(.875f+.125f*wave));
                GUI.DrawTexture(shadow,Image(prefix+name+"_shadow"));
                r.y+=s*((second?4:6)*wave+20*(1-fade));
                bool hover=name=="play" && r.Contains(Event.current.mousePosition);
                if(hover)r=Zoom(r,1.04f);
                GUI.color=new Color(1,1,1,fade);
                GUI.DrawTexture(r,Image(prefix+name));
                return hover && elapsed>.2f;
            }
            bool hit=false;
            if(title)
            {
                titleLayout ??= ReadLayout("title");
                Layer(titleLayout.logo,"logo",false);
                hit=Layer(titleLayout.play,"play",true);
            }
            else
            {
                endLayout ??= ReadLayout("end");
                var layout=kind=="end_good"?endLayout.good:endLayout.bad;
                Layer(layout.title,"title",false);
                Layer(layout.sub,"sub",true);
            }
            GUI.color=old;
            return hit;
        }
        static Rect Zoom(Rect r,float factor)
        {
            Vector2 c=r.center;
            r.size*=factor;
            r.center=c;
            return r;
        }

        bool titlePage, paused;
        float titleAt, priorTime;
        bool priorAudio;
        public void ShowTitle()
        {
            titlePage=true;
            titleAt=Time.unscaledTime;
            UiKit.Modal=true;
            _resume=null;
            if(SaveService.HasSave && SaveService.TryLoad(out var saved,out _) && saved.State.Ending==Ending.None)
                _resume=saved;
        }
        void PauseGame(bool on)
        {
            if(paused==on)return;
            if(on){ priorTime=Time.timeScale; priorAudio=AudioListener.pause; }
            paused=on;
            Time.timeScale=on?0:priorTime;
            AudioListener.pause=on||priorAudio;
            UiKit.Modal=on||titlePage||_resume!=null;
        }
        bool Menu()
        {
            if(!titlePage && !paused && (UiKit.Modal || _resume!=null || Session==null || hotspots.Open!=RoomHotspot.None))return false;
            GUI.depth=-65;
            float s=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            var full=new Rect(0,0,Screen.width,Screen.height);
            Rect R(float x,float y,float w,float h)=>new Rect(full.center.x+x*s,full.center.y+y*s,w*s,h*s);
            int font=Mathf.RoundToInt(21*s);
            if(titlePage && PaintScreen("title",Time.unscaledTime-titleAt) && !paused && Event.current.type==EventType.MouseUp && Event.current.button==0)
            {
                Event.current.Use();
                titlePage=false;
                if(_resume==null){controller.NewGame();UiKit.Modal=false;}
                return true;
            }
            if(!paused)
            {
                var gear=new Rect(Screen.width-68*s,18*s,48*s,48*s);
                UiKit.Block(gear);
                if(UiKit.Current && UiKit.Current.gear)GUI.DrawTexture(gear,UiKit.Current.gear);
                else GUI.Label(gear,"设置",UiKit.Text(font,Color.white,TextAnchor.MiddleCenter));
                if(GUI.Button(gear,GUIContent.none,GUIStyle.none))PauseGame(true);
                return titlePage||paused;
            }
            UiKit.Block(full);
            UiKit.Fill(full,new Color(.04f,.03f,.06f,.68f));
            UiKit.Board(R(-310,-260,620,520),s);
            void Label(float y,string msg)=>GUI.Label(R(-250,y,500,49),msg,UiKit.Text(font,UiKit.Ink,TextAnchor.MiddleCenter,true));
            var st=Session.State;
            Label(-193,titlePage?"声音设置":$"第 {st.Day} 天   ·   认识 {st.MetGuests.Count} 位客人   ·   冰晶 {st.Crystals}");
            Label(-135,"音量   "+Mathf.RoundToInt(AudioListener.volume*100)+"%");
            float vol=GUI.HorizontalSlider(R(-185,-78,370,32),AudioListener.volume,0,1);
            if(!Mathf.Approximately(vol,AudioListener.volume)){AudioListener.volume=vol;PlayerPrefs.SetFloat("Winter.Volume",vol);}
            if(UiKit.Button(R(-177,-23,354,60),titlePage?"返回":"继续游戏","",font))PauseGame(false);
            else if(!titlePage && UiKit.Button(R(-216,50,207,60),"重新开始","",font)){PauseGame(false);controller.NewGame();}
            else if(!titlePage && UiKit.Button(R(9,50,207,60),"回主菜单","",font)){PauseGame(false);ShowTitle();}
            else if(UiKit.Button(R(-115,125,230,60),"结束游戏","",font))
            {
                PauseGame(false);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            }
            return true;
        }
        private void Start()
        {
            AudioListener.volume=PlayerPrefs.GetFloat("Winter.Volume",1);
            ShowTitle();
        }
        // 〔2026-12-12 Claude 新建〕摇树时从枝头抖下来的雪（GUI 坐标，设计像素/秒）
        private struct Flake
        {
            public Vector2 pos;
            public Vector2 vel;
            public float age;
            public float life;
            public float size;
        }
        private readonly List<Flake> _snow = new List<Flake>();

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
            if(paused)PauseGame(false);
            if(titlePage)UiKit.Modal=false;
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
            UiKit.Play(UiKit.Sound.TreeShake, 0.7f); // 〔2026-12-12 Codex 改〕摇树
            if (controller.cat != null)
                controller.cat.Play(CatAnimator.Act.Shake, shakeSeconds); // 〔2026-12-12 Claude 新建〕猫抱住树摇
            SpawnSnow(); // 〔2026-12-12 Claude 新建〕枝头的雪抖下来
        }

        private void Update()
        {
            if (paused || titlePage)
            {
                if(Input.GetKeyDown(KeyCode.Escape))PauseGame(!paused);
                return;
            }
            if (!UiKit.Modal && hotspots.Open==RoomHotspot.None && Input.GetKeyDown(KeyCode.Escape)){PauseGame(true);return;}
            StepSnow(Time.deltaTime);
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

        /// <summary>〔2026-12-12 Claude 新建〕树冠里撒一把雪：先被抖得往两边一跳，再慢慢飘落、变淡。</summary>
        private void SpawnSnow()
        {
            Rect crown = TreeCrown();
            if (crown.width <= 0f)
                return;
            float s = UiKit.Scale;
            for (int i = 0; i < 18; i++)
            {
                Flake f;
                f.pos = new Vector2(Random.Range(crown.xMin, crown.xMax), Random.Range(crown.yMin, crown.yMin + crown.height * 0.65f));
                f.vel = new Vector2(Random.Range(-90f, 90f), Random.Range(-60f, 20f)) * s;
                f.age = -Random.Range(0f, 0.25f); // 不是一下全掉，前后错开一点
                f.life = Random.Range(0.8f, 1.3f);
                f.size = Random.Range(5f, 10f) * s;
                _snow.Add(f);
            }
        }

        private void StepSnow(float dt)
        {
            float s = UiKit.Scale;
            for (int i = _snow.Count - 1; i >= 0; i--)
            {
                Flake f = _snow[i];
                f.age += dt;
                if (f.age > f.life)
                {
                    _snow.RemoveAt(i);
                    continue;
                }
                if (f.age > 0f)
                {
                    f.vel.y += 260f * s * dt;                 // 往下掉
                    f.vel.x *= 1f - Mathf.Clamp01(dt * 2.5f); // 横向很快被空气拖住
                    f.vel.y = Mathf.Min(f.vel.y, 140f * s);   // 雪粒轻，落得慢
                    f.pos += f.vel * dt;
                    f.pos.x += Mathf.Sin((f.age + i) * 5f) * 12f * s * dt; // 晃晃悠悠
                }
                _snow[i] = f;
            }
        }

        private void DrawSnow()
        {
            if (_snow.Count == 0 || (hotspots != null && hotspots.Open != RoomHotspot.None))
                return;
            for (int i = 0; i < _snow.Count; i++)
            {
                Flake f = _snow[i];
                if (f.age < 0f)
                    continue;
                float a = 1f - Mathf.Clamp01((f.age - f.life * 0.6f) / (f.life * 0.4f));
                UiKit.Dot(new Rect(f.pos.x - f.size * 0.5f, f.pos.y - f.size * 0.5f, f.size, f.size), new Color(0.95f, 0.97f, 1f, 0.9f * a));
            }
        }

        /// <summary>树冠的范围（GUI 坐标）：茶树那张图的外接框上半截。</summary>
        private Rect TreeCrown()
        {
            SpriteRenderer sr = tree != null ? tree.GetComponent<SpriteRenderer>() : null;
            if (cam == null || sr == null)
                return new Rect(0f, 0f, 0f, 0f);
            Bounds b = sr.bounds;
            Vector3 lo = cam.WorldToScreenPoint(new Vector3(b.min.x, b.center.y, 0f));
            Vector3 hi = cam.WorldToScreenPoint(new Vector3(b.max.x, b.max.y, 0f));
            return Rect.MinMaxRect(lo.x, Screen.height - hi.y, hi.x, Screen.height - lo.y);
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
            if(Menu())return;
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
                    if (resume) controller.ReplaceSession(_resume); else controller.NewGame();
                    _resume = null;
                    UiKit.Modal = false;
                }
                return;
            }
            GUI.depth = -15; // 盖住房间和第一视角的按钮；DayHud（-20）的夜里日记再盖住它
            DrawSnow(); // 〔2026-12-12 Claude 改〕摇树抖下来的雪
            if (!_card || Session == null)
                return;
            float s = UiKit.Scale;
            GameSession game = Session;
            GameState st = game.State;
            GameConfig cfg = game.Config;
            CheckResult c = game.Check(new SleepCommand());
            NightPreview n = c.Preview != null ? c.Preview.Night : null;

            float a = Mathf.Clamp01(_cardT / 0.18f);
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            UiKit.Block(screen);
            GUI.color=new Color(1,1,1,a);
            GUI.DrawTexture(Zoom(screen,1+.07f*(1-a)),Image("Bed"),ScaleMode.ScaleAndCrop);
            GUI.color=Color.white;
            UiKit.Fill(screen, new Color(0.04f, 0.03f, 0.05f, 0.24f * a));

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            bool nightItems = st.Inventory[ItemId.HandWarmer] > 0 || st.Inventory[ItemId.Shutter] > 0 || st.HandWarmerTonight || st.ShutterTonight;
            float w = 660f * s, h = (nightItems ? 540f : 470f) * s; // 〔2026-12-13 Claude 改〕有暖手炉 / 护窗板时高一点，放那排按钮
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

            // 〔2026-12-13 Claude 新建〕GDD 数值总表第 10 条：暖手炉（当晚体温 +2）、护窗板（当晚夜损 −4）睡前在床边用
            DrawNightItems(game, st, paper, s);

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

        /// <summary>〔2026-12-13 Claude 新建〕床边一排小按钮：包里有暖手炉 / 护窗板才出现；用了写「已放好」。上面的「明早体温、夜里冷几度」跟着变。</summary>
        private void DrawNightItems(GameSession game, GameState st, Rect paper, float s)
        {
            ItemId[] items = { ItemId.HandWarmer, ItemId.Shutter };
            float bw = 250f * s, bh = 48f * s;
            float x = paper.x + 18f * s;
            float y = paper.yMax - 62f * s - 4f * s - bh - 10f * s;
            foreach (ItemId item in items)
            {
                bool on = item == ItemId.HandWarmer ? st.HandWarmerTonight : st.ShutterTonight;
                int n = st.Inventory[item];
                if (!on && n <= 0)
                    continue;
                Rect r = new Rect(x, y, bw, bh);
                string label = on ? GameText.Item(item) + (item == ItemId.HandWarmer ? "已放进被窝" : "已装好")
                    : (item == ItemId.HandWarmer ? "放暖手炉（体温 +2）×" : "装护窗板（少冷 4°）×") + n;
                if (UiKit.Button(r, label, "", Mathf.RoundToInt(18f * s), !on) && !on)
                {
                    ExecResult res = controller.Run(new UseItemCommand(item));
                    UiKit.Play(res.Check.Ok ? UiKit.Sound.Pick : UiKit.Sound.Refuse, 0.8f);
                    if (!res.Check.Ok)
                        UiKit.Float(GameText.Reason(res.Check.ReasonKey), r.center, new Color(1f, 0.66f, 0.56f), 22f);
                }
                x += bw + 12f * s;
            }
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
