using System;

namespace GameJam.Core
{
    /// <summary>
    /// 难度四档，对应深空当铺反编译里 <c>DifficultyRules</c> 的四列（cozy / normal / hard / challenge）。
    /// 〔2026-12-12 DSH 新建〕
    /// </summary>
    public enum GameDifficulty
    {
        Cozy = 0,
        Normal = 1,
        Hard = 2,
        Challenge = 3
    }

    /// <summary>
    /// 交易价格表：售价侧毛利、进价侧加价与折扣、整批折扣、黄牛逐日涨价。
    /// 数值全部来自深空当铺反编译（<c>PriceHelper.cs</c>、<c>DifficultyRules.cs</c>）；
    /// 「单纯交易」只保留买、卖、预算、整批四件事，不含砍价和派系声望。
    /// 〔2026-12-12 DSH 新建〕
    /// </summary>
    public sealed class TradeRules
    {
        private const int Columns = 4;

        // 列顺序：cozy / normal / hard / challenge，和 GameDifficulty 的取值一一对应。
        private static readonly int[] RetailMarkups = { 20, 15, 0, 0 };
        private static readonly int[] SupplierMultipliers = { 1, 1, 2, 3 };
        private static readonly int[] MerchantDiscounts = { 10, 15, 20, 25 };
        private static readonly int[] InventorMarkups = { 0, 15, 50, 100 };
        private static readonly int[] RetiredSupplierMarkups = { 0, 15, 30, 45 };
        private static readonly int[] ScalperBaseMarkups = { 0, 15, 25, 25 };
        private static readonly int[] ScalperTenthSteps = { 5, 10, 20, 30 };

        private static readonly TradeRules[] Instances =
        {
            new TradeRules(0), new TradeRules(1), new TradeRules(2), new TradeRules(3)
        };

        private TradeRules(int column)
        {
            Column = column;
            RetailMarkup = RetailMarkups[column];
            SupplierMultiplier = SupplierMultipliers[column];
            MerchantDiscount = MerchantDiscounts[column];
            InventorMarkup = InventorMarkups[column];
            RetiredSupplierMarkup = RetiredSupplierMarkups[column];
            ScalperBaseMarkup = ScalperBaseMarkups[column];
            ScalperTenthsPerDay = ScalperTenthSteps[column];
        }

        public int Column { get; }

        /// <summary>售价侧加价（%）：玩家卖东西给客人时加多少。</summary>
        public int RetailMarkup { get; }

        /// <summary>供应商整体加价倍率（%）：1 / 1 / 2 / 3 表示 ×1、×1、×2、×3。</summary>
        public int SupplierMultiplier { get; }

        /// <summary>商人折扣（%），从进价里扣。</summary>
        public int MerchantDiscount { get; }

        /// <summary>发明家加价（%）。</summary>
        public int InventorMarkup { get; }

        /// <summary>退休供应商加价（%）。</summary>
        public int RetiredSupplierMarkup { get; }

        /// <summary>黄牛基础加价（%）。</summary>
        public int ScalperBaseMarkup { get; }

        /// <summary>黄牛每天再加的千分点（5 = 每天 +0.5%），只有「随天数涨」的那批货用。</summary>
        public int ScalperTenthsPerDay { get; }

        /// <summary>售价百分比 = 100 + 毛利。</summary>
        public int SalePercent
        {
            get { return 100 + RetailMarkup; }
        }

        /// <summary>
        /// 进价百分比：发明家、退休供应商两个加价叠在商人折扣上面。
        /// normal 档算完正好是 100（= 基础价），所以标准难度下进价和改动前一致。
        /// </summary>
        public int PurchasePercent
        {
            get { return 100 + InventorMarkup + RetiredSupplierMarkup - MerchantDiscount; }
        }

        public static TradeRules For(GameDifficulty difficulty)
        {
            int column = (int)difficulty;
            if (column < 0 || column >= Columns)
                column = (int)GameDifficulty.Normal;
            return Instances[column];
        }

        /// <summary>按百分比放大，四舍五入（正整数，不依赖浮点，联机和存档回放结果一致）。</summary>
        public static int ApplyPercent(int value, int percent)
        {
            if (value <= 0)
                return 0;
            long scaled = (long)value * percent;
            return (int)((scaled + 50L) / 100L);
        }

        /// <summary>整批价 = 报价合计 S − floor(S × d ÷ 100)，和深空的整数写法一致。</summary>
        public static int ApplyBatch(int sum, int discountPercent)
        {
            if (sum <= 0 || discountPercent <= 0)
                return sum;
            int cut = sum * discountPercent / 100;
            return sum - cut;
        }
    }
}
