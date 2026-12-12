using GameJam.Game;
using UnityEngine;

namespace GameJam.UI
{
    /// <summary>
    /// 可点击的场景物件：点一下在图层上高亮，再点同一个物件打开对应面板。
    /// 用户要求（2026-12-12）：不要底部按钮栏，改成点场景里的东西。
    /// 〔2026-12-12 DSH 新建〕
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class HotspotObject : MonoBehaviour
    {
        [Tooltip("这个物件对应哪个交互面板")]
        public Hotspot hotspot;

        private SpriteRenderer _renderer;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        /// <summary>高亮表现：先做颜色提亮占位，等正式美术到位换成描边 / 发光。</summary>
        public void SetHighlighted(bool value)
        {
            if (_renderer != null)
            {
                _renderer.color = value
                    ? new Color(1f, 0.92f, 0.6f, 1f)
                    : Color.white;
            }
        }
    }
}
