using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 最简单的逐帧动画：按固定帧率轮换 SpriteRenderer 上的精灵。
    /// 白盒阶段用它驱动走路循环，不依赖 Animator 资源。
    /// </summary>
    public sealed class SpriteAnimator : MonoBehaviour
    {
        public SpriteRenderer target;
        public Sprite[] frames;
        public float fps = 10f;
        public bool playing;

        private float _time;
        private int _index = -1;

        public void Play()
        {
            playing = true;
        }

        public void Stop()
        {
            playing = false;
            Show(0);
        }

        private void Show(int i)
        {
            if (target == null || frames == null || frames.Length == 0)
                return;

            i = Mathf.Clamp(i, 0, frames.Length - 1);
            if (i == _index)
                return;

            _index = i;
            target.sprite = frames[i];
        }

        private void Update()
        {
            if (!playing || frames == null || frames.Length == 0)
                return;

            _time += Time.deltaTime * fps;
            Show(Mathf.FloorToInt(_time) % frames.Length);
        }
    }
}
