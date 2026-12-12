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
        enum Page { Room, Title, Pause, Settings, Bag, Upgrade, End, Confirm }
        Page page, back;
        static bool restart;
        GreyboxController c;
        DayHud hud;
        RoomActions room;
        public static bool AtBed => current && current.room && current.room.BedOpen;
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
        bool discard,dragging;
        static float S => Mathf.Min(Screen.width/1280f, Screen.height/720f);
        static float X => (Screen.width-1280*S)/2;
        static float Y => (Screen.height-720*S)/2;
        static Rect R(float x,float y,float w,float h) => new Rect(X+x*S,Y+y*S,w*S,h*S);
        static Rect ScreenRect => new Rect(0,0,Screen.width,Screen.height);
        static readonly Color Gold = new Color(1,.87f,.59f);
        static readonly string[] foods = { "烤果子","烤坚果","烤蘑菇","热茶","烤鱼","烤肉" };
        static string Name(int kind) => kind == 0 ? "空格" : kind <= 8 ? GameText.Item((ItemId)(kind-1)) : foods[kind-9];
        static string[] places = {"壁炉","床铺","茶树","窗口"};
        static string[][] benefits = {
            new[]{"烹饪耗火 2 → 1，解锁蘑菇、鱼和肉","解锁煮茶，烹饪少耗 1 点体温"},
            new[]{"夜里少降 2°，醒来多 1 点体温","夜里再少降 2°，醒来再多 1 点体温"},
            new[]{"摇树体温消耗 2 → 1","摇树不再消耗体温"},
            new[]{"每位付费客人多付 1 冰晶","每位付费客人再多付 1 冰晶"}
        };
        Texture2D leather,slot,gear,bagButton,crystal;
        Collider2D upgradeTarget;
        public static Texture2D Crystal => current ? current.crystal : null;
        float spin;
        // 只从边缘向内去除纸白，保留雪花内部高光。
        static Texture2D ClearPaper(Texture2D original,bool pack=false)
        {
            if(!original)return null;
            int w=original.width,h=original.height;
            var tmp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var prev=RenderTexture.active;
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,true);
            try{
                Graphics.Blit(original,tmp);RenderTexture.active=tmp;
                tex.ReadPixels(new Rect(0,0,w,h),0,0,false);
            }finally{RenderTexture.active=prev;RenderTexture.ReleaseTemporary(tmp);}
            var pixels=tex.GetPixels32();
            // 〔2026-12-12 Codex 改〕纸边有一根细墨线，先按邻域区分皮革和纸张，再回填轮廓。
            var outside=new bool[pixels.Length];
            var queue=new System.Collections.Generic.Queue<int>();
            bool Paper(int i){
                var c=pixels[i];
                return c.a<32 || (c.r>143 && c.g>119 && c.b>86 && c.g*100>c.r*74);
            }
            bool Border(int i){
                if(Paper(i))return true;
                int x=i%w,y=i/w;
                if(y<h*.021f)return true;
                if(x<5||x>=w-5||y<5||y>=h-5)return false;
                return (Paper(i-4)&&Paper(i+4)) || (Paper(i-4*w)&&Paper(i+4*w));
            }
            void Push(int i){
                var p=pixels[i];
                if(outside[i])return;
                if(pack?!Border(i):p.a>0 && Math.Min(p.r,Math.Min(p.g,p.b))<228)return;
                outside[i]=true;queue.Enqueue(i);
            }
            for(int i=0;i<w;i++){Push(i);Push(i+w*(h-1));}
            for(int i=0;i<h;i++){Push(i*w);Push(i*w+w-1);}
            while(queue.Count>0){
                int i=queue.Dequeue();
                if(i%w>0)Push(i-1);
                if(i%w<w-1)Push(i+1);
                if(i>=w)Push(i-w);
                if(i+w<pixels.Length)Push(i+w);
            }
            for(int i=0;i<pixels.Length;i++){
                if(!outside[i])continue;
                pixels[i]=new Color32(52,31,22,0);
            }
            if(pack){
                for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++){
                    int i=y*w+x;
                    if(!outside[i] && (outside[i-1]||outside[i+1]||outside[i-w]||outside[i+w]))
                        pixels[i]=new Color32(47,26,20,200);
                }
            }
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }
        bool ArtButton(Rect r,Texture2D tex,string hint,bool turn=false)
        {
            UiKit.Block(r);
            bool hover=r.Contains(Event.current.mousePosition);
            var m=GUI.matrix;
            if(turn){
                if(Event.current.type==EventType.Repaint)spin=Mathf.MoveTowards(spin,hover?180:0,Time.unscaledDeltaTime*680);
                GUIUtility.RotateAroundPivot(spin,r.center);
            }
            var color=GUI.color;
            GUI.color=hover?Color.white:new Color(.88f,.88f,.88f);
            if(tex)GUI.DrawTexture(r,tex,ScaleMode.ScaleToFit);
            else Label(r,hint,16,Gold);
            GUI.color=color;GUI.matrix=m;
            return GUI.Button(r,new GUIContent("",hint),GUIStyle.none);
        }
        Texture2D title,titleLogo,titlePlay,spring,winter,bed,dark;
        readonly Sprite[] icons=new Sprite[15];
        readonly Sprite[] moving=new Sprite[15];
        public static Sprite DragIcon(int kind,Sprite fallback) =>
            current && kind>0 && kind<15 && current.moving[kind] ? current.moving[kind] : fallback;
        static Texture2D Art(string key) => Resources.Load<Texture2D>("Winter/"+key);
        public void Init(GreyboxController controller)
        {
            current = this;
            c=controller;
            title=Art("title_bg");titleLogo=Art("title_logo");titlePlay=Art("title_play"); spring=Art("screen_end_good")??Art("Spring"); winter=Art("screen_end_bad")??Art("Winter");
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
            room=FindFirstObjectByType<RoomActions>(FindObjectsInactive.Include);
            window=FindFirstObjectByType<WindowSill>(FindObjectsInactive.Include);
            stove=FindFirstObjectByType<FireplaceView>(FindObjectsInactive.Include);
            leather=ClearPaper(Art("ui_bag_grid"),true); gear=Art("ui_gear");bagButton=Art("ui_bag");crystal=ClearPaper(Art("Crystal"));
            slot=Art("EmptySlot");
            string[] keys={"Crystal","item_wood","item_charcoal","item_fruit","item_nut","item_mushroom","item_tea","item_fish","item_meat","cooked_fruit","cooked_nut","cooked_mushroom","cooked_tea","cooked_fish","cooked_meat"};
            for(int k=0;k<keys.Length;k++)
            {
                if(keys[k]==null)continue;
                var tex=k==0?crystal:Art(keys[k]);
                if(tex)icons[k]=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                if(k==0 || !icons[k])continue;
                var drag=Art(keys[k]+"_drag");
                if(drag)moving[k]=Sprite.Create(drag,new Rect(0,0,drag.width,drag.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                if(k<=8){
                    if(hud)hud.itemSprites[k-1]=icons[k];
                    if(stove)stove.itemSprites[k-1]=icons[k];
                    if(window)window.itemSprites[k-1]=icons[k];
                }else if(stove)stove.cookedSprites[k-7]=icons[k];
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
                // 〔2026-12-12 Codex 改〕宽屏只延展雪地边缘，避免左右出现第二栋小屋。
                float stretch=source.name=="Outside"?5f:2f;
                part.transform.localScale=new Vector3(stretch,1,1);
                part.transform.localPosition=Vector3.right*(side*(source.sprite.bounds.size.x*(1+stretch)*.5f-.012f));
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
            foreach(var sp in moving)if(sp)Destroy(sp);
            foreach(var sp in icons)if(sp)Destroy(sp);
            if(leather)Destroy(leather);if(crystal)Destroy(crystal);
            if(current!=this)return;
            Time.timeScale=1; AudioListener.pause=false; current=null;
        }
        #if UNITY_EDITOR
        void ReviewPage(string name) => Go((Page)Enum.Parse(typeof(Page),name));
        #endif
        void Go(Page p)
        {
            dragging=false;page=p; t0=Time.unscaledTime;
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
            if(action==PackAction.Upgrade && upgradeTarget){
                var pt=c.cam.WorldToScreenPoint(upgradeTarget.bounds.center);
                UiKit.MarkAction(new Vector2(pt.x,Screen.height-pt.y));
            }
            if(action==PackAction.Expand)UiKit.MarkAction(R(213,25,435,524).center);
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
                if(UiKit.Modal || AtBed)return;
                if((esc && c.hotspots.Open==RoomHotspot.None) || Input.GetKeyDown(KeyCode.P)){ Go(Page.Pause);return; }
                if((c.hotspots.Open!=RoomHotspot.None && Input.GetKeyDown(KeyCode.B)) || Input.GetKeyDown(KeyCode.Tab)){ Go(Page.Bag);return; }
                if(c.hotspots.Open==RoomHotspot.None && Input.GetMouseButtonDown(1))
                {
                    var pt=c.cam.ScreenToWorldPoint(Input.mousePosition);
                    foreach(var spot in c.hotspots.spots)
                    {
                        if(!spot.clickArea || !spot.clickArea.OverlapPoint(pt))continue;
                        if(Enum.TryParse(spot.id.ToString(),out facility)) {upgradeTarget=spot.clickArea;Go(Page.Upgrade);}
                        break;
                    }
                }
            }
            else if(page==Page.Bag && (Input.GetKeyDown(KeyCode.B)||Input.GetKeyDown(KeyCode.Tab))) Go(Page.Room);
            else if(esc && page!=Page.End && page!=Page.Title) Go(page==Page.Settings?back:Page.Room);
        }
        public static void QuickCell(int i,Rect r){if(current && !Blocked)current.Cell(i,r,false);}
        public static void ShowInventory(){if(current && !Blocked)current.Go(Page.Bag);}
        public static void DrawCell(int i,Rect rect) { if(current)current.Cell(i,rect,false,false); }
        int Value(int i) => i<0?0:State.Cells[i];
        void Cell(int i,Rect rect,bool bag,bool interactive=true)
        {
            int cell=Value(i),kind=cell/100;
            bool hover=rect.Contains(Event.current.mousePosition);
            if(bag)UiKit.Fill(rect,selected==i ? new Color(.86f,.57f,.25f) : hover?Gold:new Color(.63f,.46f,.28f,.38f));
            var inner=new Rect(rect.x+2*S,rect.y+2*S,rect.width-4*S,rect.height-4*S);
            if(!bag && hover)UiKit.Fill(inner,new Color(1,.67f,.18f,.3f));
            if(bag)UiKit.Fill(inner,i>=5?new Color(.99f,.92f,.90f,.91f):new Color(.96f,.89f,.74f,.88f));
            if(bag && i<5 && slot){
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
                if(icons[kind])UiKit.DrawSprite(pic,icons[kind],Color.white);
                else if(sp)UiKit.DrawSprite(pic,sp,Color.white);
                else Label(pic,kind==2?"◆":kind==6?"叶":kind==12?"茶":"✦",24,UiKit.Ink,true);
                Label(new Rect(rect.x,rect.yMax-22*S,rect.width,21*S),(sp || icons[kind]?"":Name(kind))+" ×"+cell%100,14,UiKit.Ink,true);
            }
            if(!interactive || !hover)return;
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==1 && kind>0)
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
        void Bag()
        {
            // 〔2026-12-12 Codex 改〕皮具只作外框。格子与文字按屏幕分辨率单独绘制。
            if(leather)GUI.DrawTexture(R(213,25,435.5f,524.5f),leather);
            Label(R(365,74,137,44),"背 包",27,Gold,true);
            for(int j=0;j<9;j++){
                var r=R(298+j%3*94,159+j/3*119, j%3==0?73:81,100);
                if(j+5<State.Cells.Length)Cell(j+5,r,true);
                else {
                    UiKit.Fill(r,new Color(.18f,.12f,.14f,.78f));
                    Label(r,"+",22,Gold);
                }
            }
            UiKit.Board(R(683,61,381,570),S);
            if(icons[0])UiKit.DrawSprite(R(780,108,53,53),icons[0],Color.white);
            Label(R(839,110,129,45),"冰晶   "+State.Crystals,23,UiKit.Ink,true);
            int value=Value(selected),kind=value/100;
            Label(R(724,181,299,43),kind==0?"背包   "+(State.Cells.Length-5)+" / 9":Name(kind)+"   "+value%100+" / 10",23,UiKit.Ink,true);
            Label(R(722,231,303,40),kind==0?"每格最多存放 10 份":selected<5?"随身携带":"存放在背包",18,UiKit.Ink);
            if(Button(749,292,248,"食用一份",kind>0) && Confirm(PackAction.Eat,selected)){selected=-1;discard=false;}
            Rect bin=R(749,359,248,56);
            var e=Event.current;
            if(e.type==EventType.MouseUp && e.button==0 && dragging && selected>=0 && bin.Contains(e.mousePosition)){
                if(Confirm(PackAction.Discard,selected))selected=-1;
                discard=false;e.Use();
            }
            if(Button(749,359,248,discard?"确认遗弃整格？":"垃圾桶 · 拖入丢弃",kind>0)){
                if(discard){Confirm(PackAction.Discard,selected);selected=-1;}
                discard=!discard;
            }
            if(Button(749,439,248,State.Cells.Length==Pack.Limit?"背包已满级":"扩充 3 格 · 12 冰晶",State.Cells.Length<Pack.Limit))Confirm(PackAction.Expand);
            if(Button(749,507,248,"收起背包   Tab"))Go(Page.Room);
            var bar=R(232,553,400,93);
            UiKit.Bar(bar);
            for(int i=0;i<5;i++)Cell(i,UiKit.SlotRect(bar,i),true);
            Label(R(212,654,432,34),"拖动或点两格交换    /    右键食用",17,Gold);
            if(e.rawType==EventType.MouseDrag && selected>=0 && e.button==0)dragging=true;
            if(e.rawType==EventType.MouseUp)dragging=false;
            if(dragging && selected>=0){
                var p=e.mousePosition;
                int k=Value(selected)/100;
                UiKit.DrawSprite(new Rect(p.x-32*S,p.y-32*S,64*S,64*S),DragIcon(k,icons[k]),Color.white);
            }
        }

        void Trade()
        {
            if(!window || !window.FrontGuest.HasValue || !State.WindowOpened)return;
            var id=window.FrontGuest.Value;
            var g=c.Session.Config.Guests.First(x=>x.Id==id);
            int cost=(int)(g.FavoriteItem??ItemId.Fruit)+1, gift=Pack.Gift(cost);
            int i=Array.FindIndex(State.Cells,x=>x/100==cost);
            int y=385;
            for(int k=9;k<=14;k++){
                int saleSlot=Array.FindIndex(State.Cells,x=>x/100==k);
                if(saleSlot<0)continue;
                int raw=c.Session.UnitCrystals(id,Pack.Ingredient(k),false);
                if(raw<0)continue;
                UiKit.Block(R(15,y,326,56));
                if(Button(15,y,326,"卖 "+Name(k)+"  +"+GameSession.CookedPrice(raw)+" 冰晶")){
                    Confirm(PackAction.SellCooked,saleSlot,State.TodayVisitors.IndexOf(id));
                    return;
                }
                y-=58;
            }
            if(window.CanCallNext){
                UiKit.Block(R(15,515,326,56));
                if(Button(15,515,326,"请下一位客人")){window.CallNext();return;}
            }
            bool done=(State.Exchanged & (1<<(int)id))!=0;
            UiKit.Block(R(15,452,326,60));
            if(Button(15,452,326,done?"今日已换过":"换物  "+Name(cost)+" → "+Name(gift)+" ×1",!done))
            {
                if(i<0)Say("缺少"+Name(cost));
                else if(Confirm(PackAction.Exchange,i,State.TodayVisitors.IndexOf(id))) Say("收到"+Name(gift));
            }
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
            if(titleLogo)GUI.DrawTexture(R(883/1.5f,64/1.5f+5*Mathf.Sin(Time.unscaledTime*1.6f),811/1.5f,758/1.5f),titleLogo,ScaleMode.ScaleToFit);
            Rect play=R(836/1.5f,883/1.5f,302/1.5f,161/1.5f);
            bool over=play.Contains(Event.current.mousePosition);
            var old=GUI.color;
            GUI.color=over?Color.white:new Color(.84f,.84f,.84f);
            if(titlePlay)GUI.DrawTexture(play,titlePlay,ScaleMode.ScaleToFit);
            GUI.color=old;
            for(int i=0;i<44;i++)
            {
                float a=Time.unscaledTime*(12+i%7*3);
                UiKit.Dot(R((i*329+Mathf.Sin(i+a*.02f)*14)%1280,(i*181+a)%720,3+i%4,3+i%4),new Color(1,1,1,.65f));
            }
            if(GUI.Button(play,GUIContent.none,GUIStyle.none)||Input.GetKeyDown(KeyCode.Return))
            {
                if(resume==null || resume.State.Ending==Ending.LongWinter) {c.NewGame();Go(Page.Room);}
                else Go(Page.Confirm);
            }
            if(ArtButton(new Rect(Screen.width-100*S/1.5f,28*S/1.5f,48*S,48*S),gear,"设置",true)){back=Page.Title;Go(Page.Settings);}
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
                Label(R(410,334,460,85),"Tab 背包  ·  B 随身栏  ·  P 暂停   ·   右键设施升级\n1 壁炉   ·   2 窗台   ·   Esc 返回",19,UiKit.Ink);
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
            if(page==Page.Room && AtBed)return;
            if(page==Page.Room && !UiKit.Modal)
            {
                UiKit.Vignette(new Color(.56f,.68f,.81f),.22f);
                if(c.hotspots.Open==RoomHotspot.Window)Trade();
                float left=c.hotspots.Open==RoomHotspot.None?988:806;
                UiKit.Block(R(left,1,284,59));
                if(c.hotspots.Open!=RoomHotspot.None && ArtButton(R(left+144,4,60,54),bagButton,"背包 B"))Go(Page.Bag);
                if(ArtButton(c.hotspots.Open==RoomHotspot.None?new Rect(Screen.width-78*S,5*S,54*S,54*S):R(left+216,4,54,54),gear,"暂停 P",true))Go(Page.Pause);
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
