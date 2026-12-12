using System;
using GameJam.Core;
using UnityEngine;

namespace GameJam.Game
{
    /// <summary>
    /// 猫走到某个物件旁边时，界面该打开哪个面板。〔2026-12-12 沃克巴蒂 新建〕
    /// </summary>
    public enum Hotspot
    {
        Window,
        Fireplace,
        Bed,
        Tree
    }

    /// <summary>
    /// T05 界面和 Core 之间的唯一入口：持有 GameSession，所有按钮都经它 Check / Execute。
    /// 规则全在 Core 里，这里不自己算任何数（docs/design/UI_CORE.md）。
    /// 〔2026-12-12 沃克巴蒂 新建〕
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        [Tooltip("开局种子。同一个种子 + 同样的操作顺序 = 同样的客人（Core 保证）。")]
        public uint seed = 4u;

        public GameSession Session { get; private set; }

        /// <summary>Core 每次真正改了状态就发一次，界面订阅它刷新。</summary>
        public event Action<GameState> StateChanged;

        /// <summary>T05a 让猫走到物件旁边时调用，界面订阅它打开对应面板。</summary>
        public event Action<Hotspot> InteractRequested;

        private void Awake()
        {
            Session = GameSession.NewGame(seed);
            Session.StateChanged += OnSessionStateChanged;
        }

        private void OnDestroy()
        {
            if (Session != null)
                Session.StateChanged -= OnSessionStateChanged;
        }

        /// <summary>只算不改：按钮能不能点、点了会怎样、多少钱。悬停时随便调。</summary>
        public CheckResult Check(IGameCommand command)
        {
            return Session.Check(command);
        }

        /// <summary>真正执行。返回里的 Check 和事先 Check 的结果一致。</summary>
        public ExecResult Execute(IGameCommand command)
        {
            return Session.Execute(command);
        }

        public void Interact(Hotspot hotspot)
        {
            Action<Hotspot> handler = InteractRequested;
            if (handler != null)
                handler(hotspot);
        }

        private void OnSessionStateChanged(GameState state)
        {
            Action<GameState> handler = StateChanged;
            if (handler != null)
                handler(state);
        }
    }
}
