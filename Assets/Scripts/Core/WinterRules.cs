// 〔2026-12-12 Codex 改〕
using System;
using System.Linq;

namespace GameJam.Core
{
    public enum PackAction { Swap, Discard, Eat, Upgrade, Expand, Exchange, Continue }
    public sealed class PackCommand : IGameCommand
    {
        public readonly PackAction Action;
        public readonly int A, B;
        public PackCommand(PackAction action, int a = 0, int b = 0) { Action = action; A = a; B = b; }
    }

    // Each nonempty cell encodes (kind * 100 + count). Kinds 1..8 raw, 9..14 prepared, 15..19 keepsakes.
    public static class Pack
    {
        public const int Quick = 5, Initial = 13, Limit = 25, ChestStart = 25;
        public static int Cooked(ItemId id) => (int)id + 7;
        public static ItemId Ingredient(int kind) => (ItemId)(kind - 7);
        public static int Gift(GuestId guest) => guest switch {
            GuestId.Rabbit => 15, GuestId.RedFox => 16, GuestId.Owl => 17,
            GuestId.Wolf => 18, GuestId.WhiteFox => 19, GuestId.Crow => 2,
            GuestId.Squirrel => 4, GuestId.Bear => 8, _ => 5
        };

        public static int Price(FacilityId f, int level) => 4 + (int)f + level * 4;
        public static bool Add(int[] cells, int kind, int amount, bool bagFirst = true)
        {
            for (int pass = 0; pass < 2 && amount > 0; pass++)
            for (int j = 0; j < cells.Length && amount > 0; j++)
            {
                int i = (j + (bagFirst ? Quick : 0)) % cells.Length;
                if (pass == 0 ? cells[i]/100 != kind : cells[i] != 0) continue;
                int n = cells[i]%100, put = Math.Min(10 - n, amount);
                cells[i] = kind * 100 + n + put;
                amount -= put;
            }
            return amount == 0;
        }

        public static bool Sync(GameState s)
        {
            var cells = s.Cells;
            for (int k = 1; k <= 8; k++)
            {
                int keep = s.Inventory.Counts[k-1];
                for (int j = 0; j < cells.Length; j++)
                {
                    if (cells[j]/100 != k) continue;
                    int n = Math.Min(keep, cells[j]%100);
                    cells[j] = n == 0 ? 0 : k*100+n;
                    keep -= n;
                }
            }
            for (int k = 1; k <= 8; k++)
            {
                int missing = s.Inventory.Counts[k-1] - cells.Where(x => x/100 == k).Sum(x => x%100);
                if (!Add(cells,k,missing,false)) return false;
            }
            return true;
        }

        public static bool Valid(GameState s)
        {
            if (s.Cells.Length < Initial || s.Cells.Length > Limit || (s.Cells.Length-Initial)%4 != 0 ||
                s.Chest.Length != 20 || s.Cells.Concat(s.Chest).Any(x => x != 0 && (x/100 < 1 || x/100 > 19 || x%100 < 1 || x%100 > 10))) return false;
            for (int i=1;i<=8;i++)
                if (s.Cells.Where(x => x/100 == i).Sum(x=>x%100) != s.Inventory.Counts[i-1]) return false;
            return true;
        }
    }

    public sealed partial class GameSession
    {
        private string Manage(GameState s, PackCommand cmd)
        {
            int a = cmd.A, b = cmd.B;
            var cells = s.Cells;
            if (cmd.Action == PackAction.Continue)
            {
                if (s.Ending != Ending.Spring) return "game.finished";
                s.Ending = Ending.None;
                s.Endless = true;
                s.Day++;
                s.ActionsRemaining = Config.ActionsPerDay;
                s.MealsCookedToday = 0;
                DrawOrdinaryGuests(s);
                return null;
            }
            if (cmd.Action == PackAction.Upgrade)
            {
                if (!Enum.IsDefined(typeof(FacilityId), a)) return "upgrade.invalid";
                var f = (FacilityId)a;
                int level = s.FacilityLevels[f], price = Pack.Price(f, level);
                if (level >= 3) return "upgrade.max";
                if (s.Crystals < price) return "pack.cost";
                s.Crystals -= price;
                s.FacilityLevels[f]++;
                return null;
            }
            if (cmd.Action == PackAction.Expand)
            {
                if (cells.Length >= Pack.Limit) return "upgrade.max";
                if (s.Crystals < 12) return "pack.cost";
                s.Crystals -= 12;
                Array.Resize(ref cells, cells.Length + 4);
                s.Cells = cells;
                return null;
            }
            // 〔2026-12-12 Codex 改〕用固定编号避免扩容引起储物箱下标改变。
            if (cmd.Action == PackAction.Swap && (a>=Pack.ChestStart || b>=Pack.ChestStart))
            {
                var from=a>=Pack.ChestStart?s.Chest:cells;
                var to=b>=Pack.ChestStart?s.Chest:cells;
                if(a>=Pack.ChestStart)a-=Pack.ChestStart;
                if(b>=Pack.ChestStart)b-=Pack.ChestStart;
                if(a<0 || b<0 || a>=from.Length || b>=to.Length || from[a]==0)return "inventory.missing";
                (from[a],to[b])=(to[b],from[a]);
                Array.Clear(s.Inventory.Counts,0,s.Inventory.Counts.Length);
                foreach(int value in cells)
                    if(value/100 is >=1 and <=8)s.Inventory.Add((ItemId)(value/100-1),value%100);
                return null;
            }
            if (cmd.Action == PackAction.Discard && a>=Pack.ChestStart && a<Pack.ChestStart+s.Chest.Length)
            {
                s.Chest[a-Pack.ChestStart]=0;
                return null;
            }
            if (a < 0 || a >= cells.Length || cells[a] == 0) return "inventory.missing";
            int kind = cells[a]/100, count = cells[a]%100;
            if (cmd.Action == PackAction.Swap)
            {
                if (b < 0 || b >= cells.Length) return "inventory.missing";
                (cells[a],cells[b]) = (cells[b],cells[a]);
                return null;
            }
            if (cmd.Action == PackAction.Exchange)
            {
                if (!s.WindowOpened || b < 0 || b >= s.TodayVisitors.Count) return "trade.absent";
                var id = s.TodayVisitors[b];
                var guest = Config.Guests.First(x => x.Id == id);
                if ((guest.FavoriteItem ?? ItemId.Fruit) != (ItemId)(kind-1)) return "pack.favorite";
                int flag = 1 << (int)id;
                if ((s.Exchanged & flag) != 0) return "pack.once";
                s.Exchanged |= flag;
                int gift = Pack.Gift(id);
                if (gift <= 8) s.Inventory.Add((ItemId)(gift-1),2);
                else
                {
                    s.Inventory.TryRemove((ItemId)(kind-1),1);
                    cells[a] = count == 1 ? 0 : cells[a]-1;
                    return Pack.Add(cells,gift,1) ? null : "pack.full";
                }
            }
            else if (cmd.Action == PackAction.Eat)
            {
                int gain;
                if (kind >= 15) gain = 60 + 10*(kind-15);
                else if (kind > 8)
                {
                    ItemId food = Pack.Ingredient(kind);
                    gain = food == ItemId.Tea ? Config.TeaBodyGain : Config.CookedBodyGains[food];
                }
                else if (!Config.RawBodyGains.TryGetValue((ItemId)(kind-1),out gain)) return "food.invalid";
                s.BodyTemperature = Math.Min(Config.MaxBodyTemperature,s.BodyTemperature+gain);
            }
            else if (cmd.Action != PackAction.Discard) return UnsupportedCommand;
            int removed = cmd.Action == PackAction.Discard ? count : 1;
            if (kind <= 8 && !s.Inventory.TryRemove((ItemId)(kind-1),removed)) return "inventory.missing";
            cells[a] = removed == count ? 0 : cells[a]-removed;
            return null;
        }
    }
}
