using System;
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
        [Tooltip("演示走路的三个点（世界坐标），搭场景时按房间图填。〔2026-12-12 Claude 改〕")]
        public Vector2[] demoPoints = new Vector2[0];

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

        // 〔2026-12-12 Claude 新建：一键截 4 张对照图（ART_BIBLE 9.1 验收），菜单 GameJam/T05a 截 4 张对照图 会自动调用；
        //   在 Play 里按 F12 也行。截图前藏掉调试面板，每张先把灯光跳到目标值。〕
        public static readonly string[] ComparisonShots = { "day_fire0", "day_fire6", "night_fire0", "night_fire12" };
        private Coroutine _comparison;

        public bool CapturingComparison { get { return _comparison != null; } }

        public void CaptureComparison(Action onDone)
        {
            if (_comparison == null && controller != null)
                _comparison = StartCoroutine(Comparison(onDone));
        }

        private IEnumerator Comparison(Action onDone)
        {
            bool hud = controller.showHud;
            controller.showHud = false;
            // 等落雪粒子铺满画面
            yield return new WaitForSecondsRealtime(2.5f);

            TimeOfDay[] times = { TimeOfDay.Day, TimeOfDay.Day, TimeOfDay.Night, TimeOfDay.Night };
            int[] fires = { 0, 6, 0, 12 };
            for (int i = 0; i < ComparisonShots.Length; i++)
            {
                controller.SetTime(times[i]);
                controller.SetFire(fires[i]);
                controller.SnapToTarget();
                yield return null;
                yield return new WaitForEndOfFrame();
                CaptureStill(ComparisonShots[i] + ".png");
                // 截图在帧末才写盘，多等两帧再切下一个状态
                yield return null;
                yield return null;
            }

            controller.showHud = hud;
            _comparison = null;
            Debug.Log("T05a: 4 张对照图已存到 " + FullDir);
            if (onDone != null)
                onDone();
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
            if (Input.GetKeyDown(KeyCode.F12))
                CaptureComparison(null); // 〔2026-12-12 Claude 改〕

            if (!_capturing || Time.time < _nextTime)
                return;

            _nextTime = Time.time + frameInterval;
            ScreenCapture.CaptureScreenshot(Path.Combine(FullDir, string.Format("frame_{0:D4}.png", _frame)));
            _frame++;
        }

        private Vector2 Spot(int index, Vector2 fallback)
        {
            return demoPoints != null && index < demoPoints.Length ? demoPoints[index] : fallback;
        }

        private IEnumerator Demo()
        {
            controller.SetTime(TimeOfDay.Day);
            controller.SetFire(0);
            yield return new WaitForSeconds(0.6f);

            // 走路的点按房间图填（门边、床前、桌子后面）
            controller.SetTarget(Spot(0, new Vector2(-4f, -1f)));
            yield return new WaitForSeconds(1.6f);

            controller.SetTarget(Spot(1, new Vector2(4f, -3f)));
            yield return new WaitForSeconds(1.8f);

            // 桌子后面：桌子会挡住猫
            controller.SetTarget(Spot(2, new Vector2(-3.5f, -1.5f)));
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
