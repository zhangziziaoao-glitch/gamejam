// 〔2026-12-12 Codex 改〕
using System;
using System.Linq;
using UnityEngine;
using GameJam.Core;
using UnityEngine.SceneManagement;

namespace GameJam.Game
{
    [DefaultExecutionOrder(-400)]
    public sealed class WinterUI : MonoBehaviour
    {
        enum Page { Room, Title, Pause, Settings, Bag, Upgrade, Story, End, Confirm }
        Page page, back;
        static bool restart;
        GreyboxController c;
        DayHud hud;
        WindowSill window;
        FireplaceView stove;
        GameSession resume;
        FacilityId facility;
        static WinterUI current;
        public static bool Blocked => current != null && current.page != Page.Room;
        public static bool FullScreen => current != null && (current.page == Page.Title || current.page == Page.End);
        GameState State => c.Session.State;
        float t0, messageUntil;
        string message = "";
        float volume;
        int selected = -1;
        bool discard;
        static float S => Mathf.Min(Screen.width/1280f, Screen.height/720f);
        static float X => (Screen.width-1280*S)/2;
        static float Y => (Screen.height-720*S)/2;
        static Rect R(float x,float y,float w,float h) => new Rect(X+x*S,Y+y*S,w*S,h*S);
        static Rect ScreenRect => new Rect(0,0,Screen.width,Screen.height);
        static readonly Color Gold = new Color(1,.87f,.59f);
        static readonly string[] foods = { "烤果子","烤坚果","烤蘑菇","热茶","烤鱼","烤肉","雪兔糖","狐火蜜","月桂茶","狼莓干","霜花酥" };
        static string Name(int kind) => kind == 0 ? "空格" : kind <= 8 ? GameText.Item((ItemId)(kind-1)) : foods[kind-9];
        static string[] places = {"壁炉","床铺","茶树","窗口"};
        static string[][] benefits = {
            new[]{"烹饪耗火 2 → 1，解锁蘑菇、鱼和肉","解锁煮茶，烹饪少耗 1 点体温"},
            new[]{"夜里少降 2°，醒来多 1 点体温","夜里再少降 2°，醒来再多 1 点体温"},
            new[]{"摇树体温消耗 2 → 1","摇树不再消耗体温"},
            new[]{"每位付费客人多付 1 冰晶","每位付费客人再多付 1 冰晶"}
        };
        Texture2D leather,slot;
        Texture2D title,spring,winter,bed,dark;
        readonly Sprite[] icons=new Sprite[20];
        static Texture2D Art(string key) => Resources.Load<Texture2D>("Winter/"+key);
        public void Init(GreyboxController controller)
        {
            current = this;
            c=controller;
            title=Art("Title"); spring=Art("Spring"); winter=Art("Winter");
            bed=Art("Bed"); dark=Art("Dark"); 
            volume=PlayerPrefs.GetFloat("winter.volume",0.8f);
            AudioListener.volume=volume;
            if (SaveService.HasSave && !SaveService.TryLoad(out resume,out string why))
                Say(why=="save.version" ? "存档版本较新" : "存档异常，请先备份");
            if(restart){restart=false;Go(Page.Room);} else Go(Page.Title);
        }
        void Start()
        {
            hud=GetComponent<DayHud>();
            window=FindFirstObjectByType<WindowSill>(FindObjectsInactive.Include);
            stove=FindFirstObjectByType<FireplaceView>(FindObjectsInactive.Include);
            leather=Art("Leather");
            slot=Art("EmptySlot");
            string[] keys={"Snow",null,null,null,null,"Mushroom","TeaBox",null,null,null,null,"Roast","TeaBox",null,null};
            for(int k=0;k<keys.Length;k++)
            {
                if(keys[k]==null)continue;
                var tex=Art(keys[k]);
                if(tex)icons[k]=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            }
            Extend(GameObject.Find("World/Room/Outside")?.GetComponent<SpriteRenderer>());
            if(window)
            {
                Extend(window.transform.Find("Frame")?.GetComponent<SpriteRenderer>());
                Extend(window.counter);
            }
            if(stove)Extend(stove.image);
        }
        // Mirror the actual painted border in world space, keeping lighting and view transitions.
        static void Extend(SpriteRenderer source)
        {
            if(!source || !source.sprite)return;
            foreach(int side in new[]{-1,1})
            {
                var part=new GameObject("Border").AddComponent<SpriteRenderer>();
                part.transform.SetParent(source.transform,false);
                part.transform.localPosition=Vector3.right*(side*(source.sprite.bounds.size.x-.025f));
                part.sprite=source.sprite;
                part.flipX=true;
                part.sharedMaterial=source.sharedMaterial;
                part.sortingLayerID=source.sortingLayerID;
                part.sortingOrder=source.sortingOrder;
                part.color=source.color;
            }
        }
        void OnDestroy()
        {
            foreach(var icon in bagIcons)if(icon){Destroy(icon.texture);Destroy(icon);}
            foreach(var sp in icons)if(sp)Destroy(sp);
            if(current!=this)return;
            Time.timeScale=1; AudioListener.pause=false; current=null;
        }
        #if UNITY_EDITOR
        void ReviewPage(string name) => Go((Page)Enum.Parse(typeof(Page),name));
        #endif
        void Go(Page p)
        {
            page=p; t0=Time.unscaledTime;
            Time.timeScale=p==Page.Room?1:0;
            AudioListener.pause=p==Page.Pause || p==Page.Settings;
            selected=-1; discard=false;
        }
        void Say(string text) { message=text; messageUntil=Time.unscaledTime+2.4f; }
        static void Label(Rect r,string text,int size,Color color,bool bold=false)
        {
            GUI.Label(r,text,UiKit.Text(Mathf.Max(12,Mathf.RoundToInt(size*S)),color,TextAnchor.MiddleCenter,bold));
        }
        static bool Button(float x,float y,float w,string text,bool enabled=true)
            => UiKit.Button(R(x,y,w,56),text,null,Mathf.RoundToInt(21*S),enabled);
        static void SceneArt(Texture2D tex,float alpha=1,float zoom=1)
        {
            if(!tex)return;
            var old=GUI.color;
            GUI.color=new Color(1,1,1,alpha);
            var r=ScreenRect;
            r.size*=zoom;
            r.center=ScreenRect.center;
            GUI.DrawTexture(r,tex,ScaleMode.ScaleAndCrop);
            GUI.color=old;
        }
        public static void BedScene(float a)
        {
            if(current==null)return;
            float k=Mathf.SmoothStep(0,1,a);
            SceneArt(current.State.Fire>=2?current.bed:current.dark,k,1.06f-.06f*k);
        }
        bool Confirm(PackAction action,int a=0,int b=0)
        {
            var r=c.Run(new PackCommand(action,a,b));
            if(!r.Check.Ok) Say(GameText.Reason(r.Check.ReasonKey));
            return r.Check.Ok;
        }
        void Update()
        {
            if(!c || c.Session==null)return;
            bool esc=Input.GetKeyDown(KeyCode.Escape);
            if(page==Page.Room)
            {
                if(State.Ending!=Ending.None){c.hotspots.ForceClose();UiKit.Modal=false;Go(Page.End);return;}
                if(UiKit.Modal)return;
                if((esc && c.hotspots.Open==RoomHotspot.None) || Input.GetKeyDown(KeyCode.P)){ Go(Page.Pause);return; }
                if(Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.Tab)){ Go(Page.Bag);return; }
                if(c.hotspots.Open==RoomHotspot.None && Input.GetMouseButtonDown(1))
                {
                    var pt=c.cam.ScreenToWorldPoint(Input.mousePosition);
                    foreach(var spot in c.hotspots.spots)
                    {
                        if(!spot.clickArea || !spot.clickArea.OverlapPoint(pt))continue;
                        if(Enum.TryParse(spot.id.ToString(),out facility)) Go(Page.Upgrade);
                        break;
                    }
                }
            }
            else if(page==Page.Bag && (Input.GetKeyDown(KeyCode.B)||Input.GetKeyDown(KeyCode.Tab))) Go(Page.Room);
            else if(esc && page!=Page.End && page!=Page.Title) Go(page==Page.Settings?back:Page.Room);
        }
        public static void Quick(DayHud h)
        {
            if(!current || Blocked)return;
            current.hud=h;
            var bar=R(428,629,424,86);
            UiKit.Board(bar,.5f*S);
            UiKit.Block(bar);
            for(int i=0;i<5;i++) current.Cell(i,R(443+i*79,642,73,62),false);
        }
        public static void DrawCell(int i,Rect rect) { if(current)current.Cell(i,rect,false,false); }
        int Value(int i) => i<0?0:i>=Pack.ChestStart?State.Chest[i-Pack.ChestStart]:State.Cells[i];
        void Cell(int i,Rect rect,bool bag,bool interactive=true)
        {
            int cell=Value(i),kind=cell/100;
            bool hover=rect.Contains(Event.current.mousePosition);
            UiKit.Fill(rect,selected==i ? new Color(.86f,.57f,.25f) : hover?Gold:new Color(.63f,.46f,.28f,.38f));
            var inner=new Rect(rect.x+2*S,rect.y+2*S,rect.width-4*S,rect.height-4*S);
            UiKit.Fill(inner,new Color(.96f,.89f,.74f,.88f));
            if(bag && slot){
                GUI.DrawTexture(inner,slot);
                if(selected==i || hover)UiKit.Fill(inner,new Color(1,.62f,.12f,.25f));
            }
            if(kind>0)
            {
                int index=kind<=8?kind-1:kind-7;
                Sprite sp=null;
                if(index<8 && kind<=8 && hud)sp=hud.itemSprites[index];
                if(kind>8 && kind<15 && stove)sp=stove.cookedSprites[index];
                var pic=new Rect(rect.x+6*S,rect.y+3*S,rect.width-12*S,rect.height-22*S);
                if(bag && (kind==2 || kind==5 || kind==6 || kind==11 || kind==12) && (icons[kind] || sp))UiKit.DrawSprite(pic,BagIcon(kind,icons[kind]?icons[kind]:sp),Color.white);
                else if(icons[kind])UiKit.DrawSprite(pic,icons[kind],Color.white);
                else if(sp)UiKit.DrawSprite(pic,sp,Color.white);
                else Label(pic,kind==2?"◆":kind==6?"叶":kind==12?"茶":"✦",24,UiKit.Ink,true);
                Label(new Rect(rect.x,rect.yMax-22*S,rect.width,21*S),(bag && sp || bag && icons[kind]?"":Name(kind))+" ×"+cell%100,14,UiKit.Ink,true);
            }
            if(!interactive || !hover)return;
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==1 && kind>0 && i<Pack.ChestStart)
            {
                if(Confirm(PackAction.Eat,i)){selected=-1;discard=false;Say("已食用 · "+Name(kind));}
                e.Use();
            }
            else if(e.type==EventType.MouseDown && e.button==0)
            {
                if(!bag){Go(Page.Bag);selected=kind>0?i:-1;}
                else if(selected<0){if(kind>0)selected=i;}
                else {Confirm(PackAction.Swap,selected,i);selected=-1;}
                discard=false;e.Use();
            }
            else if(bag && e.type==EventType.MouseUp && selected>=0 && selected!=i)
            {
                Confirm(PackAction.Swap,selected,i);selected=-1;discard=false;e.Use();
            }
        }
        readonly Sprite[] bagIcons=new Sprite[20];
        Sprite BagIcon(int kind,Sprite original)
        {
            if(!original || bagIcons[kind])return bagIcons[kind];
            // 仅处理背包显示副本，保留原始贴图。
            var rt=RenderTexture.GetTemporary(192,192,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var prev=RenderTexture.active;
            var tex=new Texture2D(192,192,TextureFormat.RGBA32,true);
            try {
                var uv=original.textureRect;
                var src=original.texture;
                Graphics.Blit(src,rt,new Vector2(uv.width/src.width,uv.height/src.height),new Vector2(uv.x/src.width,uv.y/src.height));
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,192,192),0,0,false);
            } finally {RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);}
            var pixels=tex.GetPixels32();
            for(int j=0;j<pixels.Length;j++){
                var p=pixels[j];
                int white=Math.Min(p.r,Math.Min(p.g,p.b));
                if(white>220)pixels[j].a=(byte)(p.a*Mathf.Clamp01((244-white)/24f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return bagIcons[kind]=Sprite.Create(tex,new Rect(0,0,192,192),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }
        void Bag()
        {
            // 〔2026-12-12 Codex 改〕皮具只作外框。格子与文字按屏幕分辨率单独绘制。
            UiKit.Board(R(32,47,403,619),S);
            Label(R(65,96,337,48),"小屋储物箱",28,UiKit.Ink,true);
            for(int j=0;j<State.Chest.Length;j++)
                Cell(Pack.ChestStart+j,R(76+j%4*80,161+j/4*88,78,84),true);

            if(leather)GUI.DrawTexture(R(435,84,448,399),leather);
            UiKit.Fill(R(603,134,111,32),new Color(.94f,.88f,.79f));
            Label(R(603,134,111,32),"背 包",21,UiKit.Ink,true);
            UiKit.Fill(R(543,171,236,287),new Color(.21f,.15f,.13f));
            for(int j=0;j<20;j++){
                var r=R(544+j%4*58,172+j/4*57,58,57);
                if(j+5<State.Cells.Length)Cell(j+5,r,true);
                else {
                    r.width-=S;r.height-=S;
                    UiKit.Fill(r,new Color(.32f,.27f,.26f));
                    Label(r,"·",22,new Color(.6f,.5f,.44f));
                }
            }
            Label(R(475,484,370,36),"背包  "+(State.Cells.Length-5)+" 格    ·    随身栏  5 格",19,Gold,true);
            var bar=R(459,525,400,93);
            UiKit.Bar(bar);
            for(int i=0;i<5;i++)Cell(i,UiKit.SlotRect(bar,i),true);
            Label(R(442,624,432,34),"拖动或点两格交换    /    右键食用",17,Gold);

            UiKit.Board(R(884,47,365,619),S);
            if(icons[0])UiKit.DrawSprite(R(969,100,43,43),icons[0],Color.white);
            Label(R(1014,99,149,45),"冰晶   "+State.Crystals,23,UiKit.Ink,true);
            int value=Value(selected),kind=value/100;
            Label(R(920,168,293,43),kind==0?"选择物品":Name(kind)+"   "+value%100+" / 10",23,UiKit.Ink,true);
            Label(R(915,221,303,40),kind==0?"每格最多存放 10 份":selected>=Pack.ChestStart?"存放在小屋":selected<5?"随身携带":"存放在背包",18,UiKit.Ink);
            if(Button(943,287,248,"食用一份",kind>0 && selected<Pack.ChestStart) && Confirm(PackAction.Eat,selected)){selected=-1;discard=false;}
            if(Button(943,361,248,discard?"确认遗弃整格？":"垃圾桶 · 遗弃",kind>0))
            {
                if(discard){Confirm(PackAction.Discard,selected);selected=-1;}
                discard=!discard;
            }
            if(Button(943,470,248,State.Cells.Length==Pack.Limit?"背包已满级":"扩充 4 格 · 12 冰晶",State.Cells.Length<Pack.Limit))Confirm(PackAction.Expand);
            if(Button(943,548,248,"收起背包   B"))Go(Page.Room);
        }

        void Trade()
        {
            if(!window || !window.FrontGuest.HasValue || !State.WindowOpened)return;
            var id=window.FrontGuest.Value;
            var g=c.Session.Config.Guests.First(x=>x.Id==id);
            int cost=(int)(g.FavoriteItem??ItemId.Fruit)+1, gift=Pack.Gift(id);
            int i=Array.FindIndex(State.Cells,x=>x/100==cost);
            bool done=(State.Exchanged & (1<<(int)id))!=0;
            UiKit.Block(R(15,452,326,60));
            if(Button(15,452,326,done?"今日已换过":"换物  "+Name(cost)+" → "+Name(gift)+(gift<=8?" ×2":""),!done))
            {
                if(i<0)Say("缺少"+Name(cost));
                else if(Confirm(PackAction.Exchange,i,State.TodayVisitors.IndexOf(id))) Say("收到"+Name(gift));
            }
        }
        public static void OpenStory()
        {
            if(current && current.State.StoryDay==current.State.Day)current.Go(Page.Story);
        }
        void Upgrade()
        {
            int level=State.FacilityLevels[facility], price=Pack.Price(facility,level);
            UiKit.Board(R(317,180,646,360),S);
            Label(R(360,232,560,42),places[(int)facility]+"    Lv."+level+"    ·    冰晶 "+State.Crystals,26,UiKit.Ink,true);
            Label(R(350,300,580,55),level>=3?"已达最高等级":benefits[(int)facility][level-1],22,UiKit.Ink);
            if(Button(382,403,250,"升级  ·  "+price+" 冰晶",level<3) && Confirm(PackAction.Upgrade,(int)facility))
            {
                Say("❄  "+places[(int)facility]+"  Lv."+(level+1)+"     −"+price+" 冰晶"); Go(Page.Room);
            }
            if(Button(653,403,233,"返回"))Go(Page.Room);
        }
        void Title()
        {
            SceneArt(title);
            for(int i=0;i<44;i++)
            {
                float a=Time.unscaledTime*(12+i%7*3);
                UiKit.Dot(R((i*329+Mathf.Sin(i+a*.02f)*14)%1280,(i*181+a)%720,3+i%4,3+i%4),new Color(1,1,1,.65f));
            }
            if(GUI.Button(R(495,571,292,126),GUIContent.none,GUIStyle.none)||Input.GetKeyDown(KeyCode.Return))
            {
                if(resume==null || resume.State.Ending==Ending.LongWinter) {c.NewGame();Go(Page.Room);}
                else Go(Page.Confirm);
            }
            if(Button(1080,20,175,"设置")){back=Page.Title;Go(Page.Settings);}
        }
        void Pause()
        {
            UiKit.Board(R(385,82,510,556),S);
            Label(R(421,134,438,53),page==Page.Settings?"声音与设置":"雪屋小记   ·   第 "+State.Day+" 天",28,UiKit.Ink,true);
            if(page==Page.Settings)
            {
                Label(R(423,215,434,40),"总音量    "+Mathf.RoundToInt(volume*100)+"%",22,UiKit.Ink);
                volume=GUI.HorizontalSlider(R(465,283,350,33),volume,0,1);
                AudioListener.volume=volume;
                Label(R(410,334,460,85),"B 背包   ·   P 暂停   ·   右键设施升级\n1 壁炉   ·   2 窗台   ·   Esc 返回",19,UiKit.Ink);
                if(Button(484,482,312,"保存并返回")){PlayerPrefs.SetFloat("winter.volume",volume);PlayerPrefs.Save();Go(back);}
                return;
            }
            Label(R(406,190,468,52),"体温 "+GameText.Body(State.BodyTemperature)+"    室温 "+State.RoomTemperature+"°    冰晶 "+State.Crystals+"    来客 "+State.TodayVisitors.Count,18,UiKit.Ink);
            if(Button(480,255,320,"继续游戏"))Go(Page.Room);
            if(Button(480,319,320,"设置")){back=Page.Pause;Go(Page.Settings);}
            if(Button(480,383,320,"重新开始")){restart=true;Go(Page.Room);SceneManager.LoadScene("Main");}
            if(Button(480,447,320,"返回主菜单")){Go(Page.Room);SceneManager.LoadScene("Main");}
            if(Button(480,511,320,"结束游戏")){
                #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
                #else
                Application.Quit();
                #endif
            }
            Label(R(418,573,444,32),"离开前请在床边存档",16,UiKit.InkRed);
        }
        void EndingArt()
        {
            bool win=State.Ending==Ending.Spring;
            float f=Mathf.SmoothStep(0,1,(Time.unscaledTime-t0)/1.8f);
            UiKit.Fill(ScreenRect,Color.black);
            SceneArt(win?spring:winter,f,1.09f-.09f*f);
            if(!win)
            {
                for(int i=0;i<9;i++)
                {
                    Vector2 pt=new Vector2(i*Screen.width/8f,i%2==0?0:Screen.height);
                    for(int j=0;j<6;j++)
                    {
                        float angle=(i%2==0?90:-90)+Mathf.Sin(i*13+j*4)*46;
                        var old=GUI.matrix;
                        GUIUtility.RotateAroundPivot(angle,pt);
                        float len=S*(21+i%4*9)*f;
                        UiKit.Fill(new Rect(pt.x,pt.y,len,2*S),new Color(.85f,.95f,1,.5f));
                        GUI.matrix=old;
                        pt+=new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad))*len;
                    }
                }
            }
            if(f<1)return;
            if(win && Button(369,618,263,"进入无尽模式") && Confirm(PackAction.Continue)){Go(Page.Room);}
            if(Button(win?652:510,618,263,"返回主菜单")){Go(Page.Room);SceneManager.LoadScene("Main");}
        }
        void OnGUI()
        {
            if(!c || c.Session==null)return;
            GUI.depth=-80;
            if(page==Page.Room && !UiKit.Modal)
            {
                UiKit.Vignette(new Color(.56f,.68f,.81f),.22f);
                if(c.hotspots.Open==RoomHotspot.Window)Trade();
                float left=c.hotspots.Open==RoomHotspot.None?988:806;
                UiKit.Block(R(left,1,284,59));
                if(Button(left,4,130,"背包 B"))Go(Page.Bag);
                if(Button(left+134,4,144,"设置 / 暂停"))Go(Page.Pause);
            }
            else if(Blocked)
            {
                UiKit.Block(ScreenRect);
                UiKit.Fill(ScreenRect,new Color(.045f,.036f,.05f,.65f));
                switch(page)
                {
                    case Page.Bag: Bag();break;
                    case Page.Upgrade: Upgrade();break;
                    case Page.Title: Title();break;
                    case Page.End: EndingArt();break;
                    case Page.Confirm:
                        UiKit.Board(R(332,224,616,272),S);
                        Label(R(362,279,556,58),"第 "+resume.State.Day+" 天    ·    冰晶 "+resume.State.Crystals,26,UiKit.Ink);
                        if(Button(391,367,235,"继续")){c.ReplaceSession(resume);Go(State.Ending==Ending.Spring?Page.End:Page.Room);}
                        if(Button(652,367,235,"新游戏")){c.NewGame();Go(Page.Room);}
                        break;
                    case Page.Story:
                        UiKit.Paper(R(266,401,748,255),S);
                        Label(R(320,446,640,80),"「老板，林子里的雪已经没过了路牌。\n我把来时的脚印留给了后来的人。」",23,UiKit.Ink);
                        if(Button(503,552,274,"请进，先暖暖手"))Go(Page.Room);
                        break;
                    default: Pause(); break;
                }
            }
            if(Time.unscaledTime<messageUntil)
            {
                float y=552-22*(2.4f-messageUntil+Time.unscaledTime);
                UiKit.Board(R(420,y,440,62),.52f*S);
                Label(R(420,y,440,62),message,20,UiKit.Ink,true);
            }
        }
    }
}
