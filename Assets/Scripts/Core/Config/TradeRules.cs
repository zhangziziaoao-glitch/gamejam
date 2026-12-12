namespace GameJam.Core
{
    /// <summary>
    /// 交易用的整数算法：按百分比放大、整批折扣。不用浮点，存档回放结果一致。
    /// 数值本身全部在 <see cref="GameConfig"/>（GDD 9.4），这里不放数。
    /// 〔2026-12-12 DSH 新建〕〔2026-12-12 Claude 改：去掉四档难度表，只留算法；数值是我们自己定的，见 GDD 9.4〕
    /// </summary>
    public static class TradeRules
    {
        /// <summary>按百分比放大，四舍五入（正整数）。</summary>
        public static int ApplyPercent(int value, int percent)
        {
            if (value <= 0)
                return 0;
            long scaled = (long)value * percent;
            return (int)((scaled + 50L) / 100L);
        }

        /// <summary>整批价 = 合计 S − floor(S × d ÷ 100)。</summary>
        public static int ApplyBatch(int sum, int discountPercent)
        {
            if (sum <= 0 || discountPercent <= 0)
                return sum;
            int cut = sum * discountPercent / 100;
            return sum - cut;
        }
    }
}
