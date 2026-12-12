using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// T05a 第 0 条：房子按猫的身材摆（用户：“房子不能大，比例失衡了”）。
    /// 地板的宽和深以“猫身高”为单位；镜头远近 = 房子外沿占画面宽多少。
    /// 拖右上角面板的滑块会实时重摆：地板、墙、家具位置、碰撞、火光位置、落雪和镜头。
    /// 家具和猫的大小不跟着房子变（它们按猫的身材定），变的只是房子和镜头。
    /// 布局坐标沿用 ART_BIBLE 5.1 的布局表：占房间宽 / 高的百分比，原点左上，标的是物件底部中心。
    /// 拖好的数存在 PlayerPrefs 里，下次进 Play 和重新搭场景都沿用。
    /// </summary>
    public sealed class RoomLayout : MonoBehaviour
    {
        // 房间外沿里各部分的位置（占房间宽 / 高，ART_BIBLE 5.1）
        private const float SideWall = 0.06f;      // 左右墙带各占房间宽的比例
        private const float WallTop = 0.05f;       // 后墙顶（上面露出屋外）
        private const float FloorTop = 0.30f;      // 地板从这里开始（后墙底）
        private const float FloorBottom = 0.92f;   // 地板到这里结束，下面是前矮墙
        private const float Aspect = 16f / 9f;

        public const float DefaultFloorWidthCats = 7.5f;
        public const float DefaultFloorDepthCats = 3f;
        public const float DefaultRoomFill = 0.80f;   // 地板 7.5 猫时，猫约占画面高 17%

        private const string KeyWidth = "T05a.Room.FloorWidthCats";
        private const string KeyDepth = "T05a.Room.FloorDepthCats";
        private const string KeyFill = "T05a.Room.RoomFill";

        [Serializable]
        public sealed class Item
        {
            [Tooltip("非空时，面板打开的时候在物件上标出名字")]
            public string label;
            public Transform target;
            [Tooltip("布局表坐标：占房间宽 / 高的百分比（ART_BIBLE 5.1），原点左上")]
            public Vector2 layout;
            [Tooltip("在布局点上再偏移多少（猫身高为单位）")]
            public Vector2 offsetCats;
            [Tooltip("> 0 时，布局点左右夹在地板范围内，家具不会穿进墙里。同一件家具的图、碰撞、灯要填同一个数")]
            public float halfWidthCats;
        }

        [Header("比例")]
        [Range(5f, 12f)] public float floorWidthCats = DefaultFloorWidthCats;
        [Range(2f, 5f)] public float floorDepthCats = DefaultFloorDepthCats;
        [Range(0.5f, 0.95f)] public float roomFill = DefaultRoomFill;

        [Header("场景引用（搭建器填好）")]
        [Tooltip("猫身高，世界单位")]
        public float catHeight = 1.296f;
        public Camera cam;
        public GreyboxController controller;
        public SpriteRenderer snowGround;
        public SpriteRenderer floorBlock;
        public SpriteRenderer backWall;
        public SpriteRenderer leftWall;
        public SpriteRenderer rightWall;
        public SpriteRenderer frontWall;
        public BoxCollider2D floorCollider;
        public SpriteRenderer hatchOverlay;
        public Material hatchMaterial;
        [Tooltip("炉口：火光和排线的中心跟它走")]
        public Transform fireMouth;
        public Transform player;
        public Vector2 playerStartLayout = new Vector2(56f, 52f);
        [Tooltip("从地板一头走到另一头用几秒（GDD：不超过 0.8 秒）。房子变宽，猫走得更快")]
        [Range(0.3f, 0.8f)] public float crossSeconds = 0.6f;
        public List<ParticleSystem> snow = new List<ParticleSystem>();
        public List<Item> items = new List<Item>();

        [Header("面板")]
        public bool showPanel = true;

        private Vector2 _houseSize;
        private Vector2 _viewSize;
        private bool _heightLimited;
        private Font _font;
        private bool _cjk;
        private GUIStyle _style;
        private GUIStyle _tagStyle;
        private GUIStyle _buttonStyle;

        public float CatScreenPercent
        {
            get { return _viewSize.y > 0.0001f ? catHeight / _viewSize.y * 100f : 0f; }
        }

        private void Awake()
        {
            LoadSaved();
            Apply();
        }

        /// <summary>读上次拖好的数；没有就用默认值。</summary>
        public void LoadSaved()
        {
            floorWidthCats = PlayerPrefs.GetFloat(KeyWidth, floorWidthCats);
            floorDepthCats = PlayerPrefs.GetFloat(KeyDepth, floorDepthCats);
            roomFill = PlayerPrefs.GetFloat(KeyFill, roomFill);
        }

        public void Save()
        {
            PlayerPrefs.SetFloat(KeyWidth, floorWidthCats);
            PlayerPrefs.SetFloat(KeyDepth, floorDepthCats);
            PlayerPrefs.SetFloat(KeyFill, roomFill);
            PlayerPrefs.Save();
        }

        public void ResetToDefault()
        {
            floorWidthCats = DefaultFloorWidthCats;
            floorDepthCats = DefaultFloorDepthCats;
            roomFill = DefaultRoomFill;
            PlayerPrefs.DeleteKey(KeyWidth);
            PlayerPrefs.DeleteKey(KeyDepth);
            PlayerPrefs.DeleteKey(KeyFill);
            Apply();
        }

        /// <summary>按当前三个数重摆整间屋。编辑器里搭场景时也调用。</summary>
        public void Apply()
        {
            float c = Mathf.Max(0.01f, catHeight);
            floorWidthCats = Mathf.Clamp(floorWidthCats, 5f, 12f);
            floorDepthCats = Mathf.Clamp(floorDepthCats, 2f, 5f);
            roomFill = Mathf.Clamp(roomFill, 0.5f, 0.95f);

            float floorW = floorWidthCats * c;
            float floorD = floorDepthCats * c;
            float w = floorW / (1f - 2f * SideWall);
            float h = floorD / (FloorBottom - FloorTop);
            _houseSize = new Vector2(w, h);

            // 镜头：房子外沿占画面宽 roomFill；太高放不下时按高度让开
            float viewW = w / roomFill;
            float viewH = viewW / Aspect;
            _heightLimited = viewH < h * 1.08f;
            if (_heightLimited)
            {
                viewH = h * 1.08f;
                viewW = viewH * Aspect;
            }
            _viewSize = new Vector2(viewW, viewH);

            Vector3 origin = transform.position;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = viewH * 0.5f;
                cam.transform.position = new Vector3(origin.x, origin.y, cam.transform.position.z);
            }

            // 房子外壳
            PlaceRect(snowGround, origin, new Vector2(viewW * 1.3f, viewH * 1.3f));
            PlaceRect(floorBlock, L(50f, (FloorTop + FloorBottom) * 50f), new Vector2(floorW, floorD));
            PlaceRect(backWall, L(50f, (WallTop + FloorTop) * 50f), new Vector2(floorW, (FloorTop - WallTop) * h));
            PlaceRect(leftWall, L(SideWall * 50f, (WallTop + 1f) * 50f), new Vector2(SideWall * w, (1f - WallTop) * h));
            PlaceRect(rightWall, L(100f - SideWall * 50f, (WallTop + 1f) * 50f), new Vector2(SideWall * w, (1f - WallTop) * h));
            PlaceRect(frontWall, L(50f, (FloorBottom + 1f) * 50f), new Vector2(w, (1f - FloorBottom) * h));

            Vector2 floorCenter = L(50f, (FloorTop + FloorBottom) * 50f);
            if (floorCollider != null)
            {
                floorCollider.transform.position = new Vector3(floorCenter.x, floorCenter.y, floorCollider.transform.position.z);
                floorCollider.offset = Vector2.zero;
                floorCollider.size = new Vector2(floorW, floorD);
            }

            // 家具、碰撞、灯、粒子：位置跟着房子走，大小不变
            float minX = L(SideWall * 100f, 0f).x;
            float maxX = L(100f - SideWall * 100f, 0f).x;
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item == null || item.target == null)
                    continue;

                Vector2 p = L(item.layout.x, item.layout.y);
                if (item.halfWidthCats > 0f)
                {
                    float half = item.halfWidthCats * c;
                    p.x = minX + half <= maxX - half ? Mathf.Clamp(p.x, minX + half, maxX - half) : floorCenter.x;
                }
                p += item.offsetCats * c;
                item.target.position = new Vector3(p.x, p.y, item.target.position.z);
            }

            // 暗处排线：盖住整间屋，地板中间留干净
            PlaceRect(hatchOverlay, L(50f, (WallTop + 1f) * 50f), new Vector2(w, (1f - WallTop) * h));
            if (hatchMaterial != null)
            {
                Vector2 clean = L(50f, 62f);
                hatchMaterial.SetVector("_CleanRect", new Vector4(clean.x, clean.y, floorW * 0.32f, floorD * 0.36f));
            }

            // 火光：外半径上限 = 画面宽的一半（ART_BIBLE 9.1）
            if (controller != null)
            {
                controller.moveSpeed = floorW / Mathf.Max(0.1f, crossSeconds);
                controller.fireRadiusMax = viewW * 0.5f;
                if (fireMouth != null)
                    controller.firePosition = fireMouth.position;
            }

            // 落雪：从画面顶上落，宽度盖住整个画面
            for (int i = 0; i < snow.Count; i++)
            {
                ParticleSystem ps = snow[i];
                if (ps == null)
                    continue;
                ps.transform.position = new Vector3(origin.x, origin.y + viewH * 0.5f + 0.3f, ps.transform.position.z);
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.scale = new Vector3(viewW * 1.1f, 0.4f, 1f);
            }

            // 猫：搭场景时放到炉前；玩的时候只有被房子“挤”到外面才放回去
            if (player != null)
            {
                Rect floorRect = new Rect(floorCenter.x - floorW * 0.5f, floorCenter.y - floorD * 0.5f, floorW, floorD);
                if (!Application.isPlaying || !floorRect.Contains((Vector2)player.position))
                {
                    Vector2 start = L(playerStartLayout.x, playerStartLayout.y);
                    player.position = new Vector3(start.x, start.y, player.position.z);
                    if (controller != null)
                        controller.CancelMove();
                }
            }

            // 碰撞体挪过位置，马上同步给物理，点击和挡路判断用的是新位置
            Physics2D.SyncTransforms();
        }

        /// <summary>布局表坐标（%）换成世界坐标。</summary>
        public Vector2 L(float px, float py)
        {
            Vector3 o = transform.position;
            return new Vector2(o.x + (px / 100f - 0.5f) * _houseSize.x, o.y + (0.5f - py / 100f) * _houseSize.y);
        }

        /// <summary>把一个精灵摆成给定中心和大小的矩形（不管它的轴心在哪）。</summary>
        private static void PlaceRect(SpriteRenderer sr, Vector2 center, Vector2 size)
        {
            if (sr == null || sr.sprite == null)
                return;

            Bounds b = sr.sprite.bounds;
            float sx = b.size.x > 0.0001f ? size.x / b.size.x : 1f;
            float sy = b.size.y > 0.0001f ? size.y / b.size.y : 1f;
            Transform t = sr.transform;
            t.localScale = new Vector3(sx, sy, 1f);
            Vector2 pivotOffset = new Vector2(b.center.x * sx, b.center.y * sy);
            t.position = new Vector3(center.x - pivotOffset.x, center.y - pivotOffset.y, t.position.z);
        }

        // ---------- 调试面板 ----------

        private Rect PanelRect()
        {
            float width = 380f;
            return new Rect(Screen.width - width - 16f, 16f, width, 236f);
        }

        private bool PanelVisible()
        {
            return showPanel && (controller == null || controller.showHud);
        }

        /// <summary>给控制器用：鼠标在面板上时，点击不让猫走。传入的是 GUI 坐标（左上为原点）。</summary>
        public bool PanelContains(Vector2 guiPoint)
        {
            return PanelVisible() && PanelRect().Contains(guiPoint);
        }

        private void EnsureStyles()
        {
            if (_style != null)
                return;

            _font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 18);
            _cjk = _font != null;

            _style = new GUIStyle(GUI.skin.label);
            _style.fontSize = 15;
            if (_font != null)
                _style.font = _font;

            _buttonStyle = new GUIStyle(GUI.skin.button);
            _buttonStyle.fontSize = 15;
            if (_font != null)
                _buttonStyle.font = _font;

            _tagStyle = new GUIStyle(_style);
            _tagStyle.fontSize = 16;
            _tagStyle.alignment = TextAnchor.MiddleCenter;
            _tagStyle.normal.textColor = Color.white;
        }

        private void OnGUI()
        {
            if (!PanelVisible())
                return;

            EnsureStyles();
            DrawTags();

            Rect r = PanelRect();
            GUI.Box(r, GUIContent.none);
            float x = r.x + 12f;
            float y = r.y + 10f;
            float w = r.width - 24f;

            GUI.Label(new Rect(x, y, w, 24f), _cjk ? "房子比例（拖到顺眼为止）" : "House proportion", _style);
            y += 28f;

            float newWidth = Slider(ref y, x, w, _cjk ? "地板宽（猫身高）" : "Floor width (cats)", floorWidthCats, 5f, 12f, 0.5f, "0.0");
            float newDepth = Slider(ref y, x, w, _cjk ? "地板深（猫身高）" : "Floor depth (cats)", floorDepthCats, 2f, 5f, 0.25f, "0.00");
            float newFill = Slider(ref y, x, w, _cjk ? "房子占画面宽" : "House / screen width", roomFill, 0.5f, 0.95f, 0.01f, "0%");

            string summary = _cjk
                ? string.Format("猫约占画面高 {0:0}%   地板 {1:0.0} × {2:0.00} 猫", CatScreenPercent, floorWidthCats, floorDepthCats)
                : string.Format("Cat ≈ {0:0}% of screen height   floor {1:0.0} × {2:0.00} cats", CatScreenPercent, floorWidthCats, floorDepthCats);
            GUI.Label(new Rect(x, y, w, 24f), summary, _style);
            y += 24f;
            if (_heightLimited)
                GUI.Label(new Rect(x, y, w, 24f), _cjk ? "房子太深：镜头按高度放，第三个滑块暂时不起作用" : "Too deep: camera fits height, fill slider has no effect", _style);
            y += 28f;

            if (GUI.Button(new Rect(x, y, 120f, 26f), _cjk ? "恢复默认" : "Reset", _buttonStyle))
            {
                ResetToDefault();
                return;
            }
            GUI.Label(new Rect(x + 130f, y + 2f, w - 130f, 24f), _cjk ? "拖好后截图发给主审" : "Screenshot this when done", _style);

            if (!Mathf.Approximately(newWidth, floorWidthCats) || !Mathf.Approximately(newDepth, floorDepthCats) || !Mathf.Approximately(newFill, roomFill))
            {
                floorWidthCats = newWidth;
                floorDepthCats = newDepth;
                roomFill = newFill;
                Apply();
                Save();
            }
        }

        private float Slider(ref float y, float x, float w, string label, float value, float min, float max, float step, string format)
        {
            string shown = format == "0%" ? (value * 100f).ToString("0") + "%" : value.ToString(format);
            GUI.Label(new Rect(x, y, 170f, 24f), label, _style);
            float v = GUI.HorizontalSlider(new Rect(x + 172f, y + 7f, w - 240f, 18f), value, min, max);
            GUI.Label(new Rect(x + w - 60f, y, 60f, 24f), shown, _style);
            y += 30f;
            return Mathf.Round(v / step) * step;
        }

        /// <summary>方块（门、窗、壁炉）上标出名字，面板隐藏时一起隐藏，不进截图。</summary>
        private void DrawTags()
        {
            if (cam == null)
                return;

            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                if (item == null || item.target == null || string.IsNullOrEmpty(item.label))
                    continue;

                // 有图的标在图中间，否则标在布局点上方一点
                SpriteRenderer sr = item.target.GetComponent<SpriteRenderer>();
                Vector3 at = sr != null ? sr.bounds.center : item.target.position + new Vector3(0f, catHeight * 0.4f, 0f);
                Vector3 screen = cam.WorldToScreenPoint(at);
                if (screen.z < 0f)
                    continue;
                Rect rect = new Rect(screen.x - 60f, Screen.height - screen.y - 12f, 120f, 24f);
                Color prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), item.label, _tagStyle);
                GUI.color = prev;
                GUI.Label(rect, item.label, _tagStyle);
            }
        }
    }
}
