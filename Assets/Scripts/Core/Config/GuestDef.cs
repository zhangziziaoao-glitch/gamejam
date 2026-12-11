using System;
using System.Collections.Generic;

namespace GameJam.Core
{
    public sealed class GuestDef
    {
        internal GuestDef(GuestId id, string name, int requiredTemperature, bool isSpecial,
            ItemId? favoriteItem, int favoriteCrystals, TradePrice[] sells, TradePrice[] buys)
        {
            Id = id;
            Name = name;
            RequiredTemperature = requiredTemperature;
            IsSpecial = isSpecial;
            FavoriteItem = favoriteItem;
            FavoriteCrystals = favoriteCrystals;
            Sells = Array.AsReadOnly(sells);
            Buys = Array.AsReadOnly(buys);
        }

        public GuestId Id { get; }
        public string Name { get; }
        public int RequiredTemperature { get; }
        public bool IsSpecial { get; }
        public ItemId? FavoriteItem { get; }
        public int FavoriteCrystals { get; }
        public IReadOnlyList<TradePrice> Sells { get; }
        public IReadOnlyList<TradePrice> Buys { get; }
    }

    public struct TradePrice
    {
        public TradePrice(ItemId item, int crystals)
        {
            Item = item;
            Crystals = crystals;
        }

        public ItemId Item { get; }
        public int Crystals { get; }
    }
}
