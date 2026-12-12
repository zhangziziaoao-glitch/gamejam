using System.Collections;
using System.IO;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// T05a 交付用的截图和录屏。
    /// 截图 4 张：白天火 0、白天火 6、夜里火 0、夜里火 12。
    /// 录屏是按固定间隔抓帧，之后用 ffmpeg 合成 mp4。
    /// </summary>
    public sealed class GreyboxCapture : MonoBehaviour
    {
        public GreyboxController controller;
        public string outputDir = "Art_Source/T05a/captures";
        public float frameInterval = 0.1f;

        private bool _capturing;
        private int _frame;
        private float _nextTime;
        private Coroutine _demo;

        public bool Capturing { get { return _capturing; } }
        public int Frames { get { return _frame; } }

        public string FullDir { get { return Path.GetFullPath(outputDir); } }

        public void CaptureStill(string fileName)
        {
            Directory.CreateDirectory(FullDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(FullDir, fileName));
        }

        /// <summary>
        /// 把灯光直接跳到目标值（不等 1.5 秒渐变）再截图。
        /// </summary>
        public void CaptureState(string fileName)
        {
            if (controller != null)
                controller.SnapToTarget();
            CaptureStill(fileName);
        }

        public void StartCapture()
        {
            Directory.CreateDirectory(FullDir);
            _frame = 0;
            _nextTime = Time.time;
            _capturing = true;
        }

        public void StopCapture()
        {
            _capturing = false;
        }

        public void StartDemo()
        {
            if (_demo == null)
                _demo = StartCoroutine(Demo());
        }

        public void StopDemo()
        {
            if (_demo != null)
            {
                StopCoroutine(_demo);
                _demo = null;
            }
        }

        private void Update()
        {
            if (!_capturing || Time.time < _nextTime)
                return;

            _nextTime = Time.time + frameInterval;
            ScreenCapture.CaptureScreenshot(Path.Combine(FullDir, string.Format("frame_{0:D4}.png", _frame)));
            _frame++;
        }

        private Vector2 Spot(float px, float py)
        {
            if (controller.layout != null)
                return controller.layout.L(px, py);
            return new Vector2((px / 100f - 0.5f) * 16f, (0.5f - py / 100f) * 9f);
        }

        private IEnumerator Demo()
        {
            controller.SetTime(TimeOfDay.Day);
            controller.SetFire(0);
            yield return new WaitForSeconds(0.6f);

            // 位置按房子布局表取（占房间宽 / 高的 %），房子大小变了也走得对
            controller.SetTarget(Spot(10f, 55f));
            yield return new WaitForSeconds(1.6f);

            controller.SetTarget(Spot(90f, 55f));
            yield return new WaitForSeconds(1.8f);

            // 桌子后面：桌子会挡住猫
            controller.SetTarget(Spot(38f, 64f));
            yield return new WaitForSeconds(1.4f);

            controller.AddWood();
            yield return new WaitForSeconds(1.4f);

            controller.SetTime(TimeOfDay.Dusk);
            yield return new WaitForSeconds(1.4f);

            controller.AddWood();
            yield return new WaitForSeconds(1.4f);

            controller.SetTime(TimeOfDay.Night);
            controller.AddWood();
            yield return new WaitForSeconds(2.4f);

            _demo = null;
        }
    }
}
