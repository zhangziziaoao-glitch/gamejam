using GameJam.Core;

namespace GameJam.Game
{
    /// <summary>
    /// 〔2026-12-12 Claude 新建〕界面上要说给玩家听的话：物品名、客人短名、Core 原因键的中文。
    /// 房间、壁炉、床、日记共用一份（窗台交易的话术还在 WindowSill 里，那边的语气是对客人说的）。
    /// </summary>
    public static class GameText
    {
        public static readonly string[] ItemNames = { "木头", "木炭", "水果", "坚果", "蘑菇", "茶叶", "鱼肉", "肉类" };

        public static string Item(ItemId id)
        {
            int i = (int)id;
            return i >= 0 && i < ItemNames.Length ? ItemNames[i] : id.ToString();
        }

        /// <summary>「猫头鹰·咕咕」→「猫头鹰」。</summary>
        public static string Short(GuestDef def)
        {
            if (def == null)
                return string.Empty;
            int dot = def.Name.IndexOf('·');
            return dot > 0 ? def.Name.Substring(0, dot) : def.Name;
        }

        public static bool IsFuel(ItemId id)
        {
            return id == ItemId.Wood || id == ItemId.Charcoal;
        }

        /// <summary>体温在 Core 里 ×10 存（550 = 55.0°）。</summary>
        public static string Body(int tenths)
        {
            return (tenths / 10f).ToString("0.0");
        }

        public static string Signed(int v)
        {
            return v > 0 ? "+" + v : v.ToString();
        }

        public static string SignedBody(int tenths)
        {
            return (tenths > 0 ? "+" : tenths < 0 ? "−" : "±") + (System.Math.Abs(tenths) / 10f).ToString("0.0");
        }

        /// <summary>白天行动、开窗、睡觉不行时的原因（Core 的 ReasonKey）。</summary>
        public static string Reason(string key)
        {
            switch (key)
            {
                // 〔2026-12-12 Codex 改〕
                case "pack.full": return "背包满了，先整理一下";
                case "pack.cost": return "冰晶不足";
                case "pack.favorite": return "客人想换别的东西";
                case "pack.once": return "今天已交换过";
                case "upgrade.max": return "已达最高等级";
                case "day.finished": return "今天的火柴用完了，去床上睡吧";
                case "fire.full": return "炉火已经满了";
                case "fuel.invalid": return "这个不能烧";
                case "inventory.missing": return "没有了";
                case "fire.out": return "火灭了，先添柴才能烤";
                case "recipe.invalid": return "这个不能烤";
                case "fireplace.level": return "壁炉还要升级才能做这个";
                case "food.invalid": return "这个不能直接吃";
                case "body.tooCold": return "身子太冷了，做不动了，先吃点东西";
                case "game.finished": return "冬天已经过去了";
                case "sapling.missing": return "还没有小树苗";
                case "sapling.exhausted": return "小树苗今天摇过了";
                case "window.open": return "窗已经开着";
                case "window.tutorial": return "先把屋子烧暖，客人才肯来";
                default: return key;
            }
        }
    }
}
