using System.Collections.Generic;
using GameJam.Core;

namespace GameJam.UI
{
    /// <summary>
    /// 界面上的文字。数值、能不能点、价格都问 Core，这里只有「原因键 → 给人看的话」和物品名字。
    /// 〔2026-12-12 沃克巴蒂 新建；文案按 docs/design/UI_CORE.md 第 4 节〕
    /// </summary>
    public static class UiText
    {
        private static readonly Dictionary<string, string> Reasons = new Dictionary<string, string>
        {
            { "body.tooCold", "太冷了，先吃点东西或去睡吧" },
            { "fire.out", "火灭了，先添柴" },
            { "fire.full", "火已经满了" },
            { "inventory.missing", "没有这样东西了" },
            { "fireplace.level", "壁炉还要升级才能做" },
            { "window.tutorial", "外婆的便签：先把屋子烧暖，客人才肯来" },
            { "window.open", "今天已经开过窗了" },
            { "trade.absent", "这位客人不在" },
            { "trade.limit", "这次来访这样东西已经买了 2 份" },
            { "trade.cap", "客人一次最多出手 2 份" },
            { "trade.sellLimit", "客人一样东西最多收 5 份" },
            { "trade.budget", "客人的冰晶不够了，换点别的卖给他" },
            { "trade.funds", "冰晶不够" },
            { "trade.unavailable", "这位客人不卖 / 不收这个" },
            { "sapling.missing", "还没有第二棵树" },
            { "sapling.exhausted", "今天摇过 3 次了" },
            { "day.finished", "今天的行动用完了" },
            { "game.finished", "这一局结束了" }
        };

        /// <summary>
        /// 按钮不能点时显示的话。表里没写的（food.invalid / fuel.invalid / recipe.invalid /
        /// command.unsupported）不该出现，出现了就是界面自己的 bug，照实显示出来。
        /// </summary>
        public static string Reason(string reasonKey)
        {
            if (string.IsNullOrEmpty(reasonKey))
                return string.Empty;

            string text;
            if (Reasons.TryGetValue(reasonKey, out text))
                return text;

            return "界面 bug：" + reasonKey;
        }

        public static string Item(ItemId item)
        {
            switch (item)
            {
                case ItemId.Wood: return "木头";
                case ItemId.Charcoal: return "木炭";
                case ItemId.Fruit: return "果子";
                case ItemId.Nut: return "坚果";
                case ItemId.Mushroom: return "蘑菇";
                case ItemId.Tea: return "茶";
                case ItemId.Fish: return "鱼";
                case ItemId.Meat: return "肉";
                // 〔2026-12-13 Claude 新建〕UI #28 熟食
                case ItemId.CookedFruit: return "烤果子";
                case ItemId.CookedNut: return "烤坚果";
                case ItemId.CookedMushroom: return "烤蘑菇";
                case ItemId.CookedFish: return "烤鱼";
                case ItemId.CookedMeat: return "烤肉";
                case ItemId.CookedTea: return "热茶";
                case ItemId.HandWarmer: return "暖手炉"; // 〔2026-12-13 Claude 新建〕
                case ItemId.LampOil: return "夜灯油";
                case ItemId.WindChime: return "风铃";
                case ItemId.Shutter: return "护窗板";
                case ItemId.PremiumTea: return "高级茶";
                default: return item.ToString();
            }
        }

        public static string EndingName(Ending ending)
        {
            switch (ending)
            {
                case Ending.Spring: return "春归";
                case Ending.LongWinter: return "长冬";
                default: return string.Empty;
            }
        }

        /// <summary>好感 0–1 点 0 心，2–3 一心，4–5 两心，6 三心。</summary>
        public static string Hearts(int affinity)
        {
            if (affinity >= 6) return "♥♥♥";
            if (affinity >= 4) return "♥♥";
            if (affinity >= 2) return "♥";
            return "♡";
        }

        /// <summary>体温在 Core 里存的是十分之一度。</summary>
        public static string Body(int tenths)
        {
            return (tenths / 10f).ToString("0.0") + "°";
        }
    }
}
