using GameJam.Core;

namespace GameJam.Game
{
    /// <summary>
    /// 〔2026-12-12 Claude 新建〕界面上要说给玩家听的话：物品名、客人短名、Core 原因键的中文。
    /// 房间、壁炉、床、日记共用一份（窗台交易的话术还在 WindowSill 里，那边的语气是对客人说的）。
    /// </summary>
    public static class GameText
    {
        // 〔2026-12-13 Claude 改〕UI #28：加 6 样烤好的（ItemId 8~13）
        public static readonly string[] ItemNames = { "木头", "木炭", "水果", "坚果", "蘑菇", "茶叶", "鱼肉", "肉类",
            "烤果子", "烤坚果", "烤蘑菇", "烤鱼", "烤肉", "热茶",
            "暖手炉", "夜灯油", "风铃", "护窗板", "高级茶" }; // 〔2026-12-13 Claude 改〕第 10 条五件特殊道具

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

        /// <summary>〔2026-12-13 Claude 新建〕GDD 数值总表第 9 条：特殊动物第一次来说的话（Core 日志 story.first.&lt;客人&gt;）。
        /// 正式对话框（ui_dialog.png）由 WinterUI 做；main 先在窗台上飘这一句。</summary>
        public static string FirstStory(GuestId id)
        {
            switch (id)
            {
                case GuestId.Rabbit: return "兔子怯生生站在窗外：「我听见你在里面烧火……我可以待一会儿吗？」";
                case GuestId.RedFox: return "红狐摘下帽子行了个礼：「老主顾了，往后还请多照应。」";
                case GuestId.Owl: return "猫头鹰落在窗台上：「这间屋子以前也是教室，我在这儿听过你念书。」";
                case GuestId.Wolf: return "灰狼停在门口：「我闻到你炉火的味道了，很暖。」";
                case GuestId.WhiteFox: return "白狐等到屋里够暖才肯留下：「远远的就闻到茶香了。」";
                default: return null;
            }
        }

        /// <summary>〔2026-12-13 Claude 新建〕GDD 数值总表第 3 条：交易随机剧情（Core 日志 story.trade.&lt;客人&gt;.&lt;talk|gift|hint&gt;.&lt;第几句&gt;）。
        /// 第 0 句先用用户给的例句，没有的客人用通用的几句。next = 下一位可能来的特殊客人（hint 用）。</summary>
        public static string TradeStory(GuestDef guest, string kind, int line, GuestDef next)
        {
            string who = Short(guest);
            if (kind == "gift")
                return who + "多塞给你一颗冰晶：「拿着，天冷。」";
            if (kind == "hint")
                return next != null
                    ? who + "压低声音：「听说" + Short(next) + "在附近转悠，屋里到 " + next.RequiredTemperature + "° 它也许会来。」"
                    : who + "说：「这几天林子里热闹，客人不会少。」";
            if (line == 0)
            {
                switch (guest.Id)
                {
                    case GuestId.Rabbit: return who + "：「我存一点给阿妈。」";
                    case GuestId.Hedgehog: return who + "：「这炭不是我偷的。」";
                    case GuestId.WhiteFox: return who + "：「温度刚好。」";
                    case GuestId.RedFox: return who + "：「这单我不赚你。」";
                }
            }
            switch (line % 3)
            {
                case 0: return who + "搓了搓爪子：「外头的雪又厚了。」";
                case 1: return who + "往屋里望了一眼：「你这儿真暖和。」";
                default: return who + "小声说：「下回还来找你。」";
            }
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
                case "day.finished": return "今天的火柴用完了，去床上睡吧";
                case "fire.full": return "炉火已经满了";
                case "fuel.invalid": return "这个不能烧";
                case "inventory.missing": return "没有了";
                case "fire.out": return "火灭了，先添柴才能烤";
                case "recipe.invalid": return "这个不能烤";
                case "fireplace.level": return "壁炉还要升级才能做这个";
                case "upgrade.max": return "已经升到最高级了"; // 〔2026-12-13 Claude 新建〕
                case "special.tonight": return "今晚已经用上了";
                case "special.today": return "今天已经点过灯了";
                case "special.passive": return "这个不用点，带在身上就有用";
                case "special.invalid": return "这个不是道具";
                case "upgrade.funds": return "冰晶不够升级";
                case "upgrade.invalid": return "这个不能升级";
                case "food.invalid": return "这个不能直接吃";
                case "body.tooCold": return "身子太冷了，做不动了，先吃点东西";
                case "game.finished": return "冬天已经过去了";
                case "endless.invalid": return "春天来了才能接着挑战"; // 〔2026-12-13 Claude 新建〕
                case "exchange.same": return "同一样东西不用换"; // 〔2026-12-13 Claude 新建〕以物易物
                case "exchange.unavailable": return "这位客人不换这个";
                case "exchange.value": return "这样换对方吃亏，客人摇了摇头";
                case "exchange.once": return "这位客人今天已经换过了";
                case "sapling.missing": return "还没有小树苗";
                case "sapling.exhausted": return "小树苗今天摇过了";
                case "window.open": return "窗已经开着";
                case "window.tutorial": return "先把屋子烧暖，客人才肯来";
                default: return key;
            }
        }
    }
}
