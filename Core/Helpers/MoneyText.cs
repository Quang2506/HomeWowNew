using System;
using System.Globalization;
using System.Threading;
using Core.Resources;

namespace Core.Helpers
{
    public static class MoneyText
    {
        /// <summary>
        /// Giá dạng ngắn theo ngôn ngữ.
        /// VI: 6,12 K | 6 tr | 6 tỷ
        /// ZH: 1万 | 100万 | 1亿
        /// Rent thì thêm suffix: /tháng | /month | /月
        /// </summary>
        public static string ToPriceShort(decimal amount, string listingType)
        {
            var baseText = ToVndShort(amount);

            if (!string.IsNullOrWhiteSpace(listingType) &&
                listingType.Equals("rent", StringComparison.OrdinalIgnoreCase))
            {
                return baseText + MoneyTexts.Suffix_PerMonth;
            }

            return baseText;
        }

        /// <summary>
        /// Format tiền ngắn gọn theo culture hiện tại.
        /// </summary>
        public static string ToVndShort(decimal amount)
        {
            var numberCulture = Thread.CurrentThread.CurrentCulture ?? CultureInfo.GetCultureInfo("vi-VN");
            var uiCulture = Thread.CurrentThread.CurrentUICulture ?? CultureInfo.GetCultureInfo("vi-VN");

            bool isZh = uiCulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            bool isEn = uiCulture.Name.StartsWith("en", StringComparison.OrdinalIgnoreCase);

            // tiếng Trung thường không có khoảng trắng giữa số và đơn vị
            string sep = isZh ? "" : " ";

            // số âm
            if (amount < 0)
                return "-" + ToVndShort(Math.Abs(amount));

            // ===== LOGIC RIÊNG CHO TIẾNG TRUNG =====
            // 10.000 = 1万
            // 100.000.000 = 1亿
            if (isZh)
            {
                if (amount < 10_000m)
                    return amount.ToString("N0", numberCulture);

                if (amount < 100_000_000m)
                    return FormatCompact(amount / 10_000m, "万", sep, numberCulture);

                return FormatCompact(amount / 100_000_000m, "亿", sep, numberCulture);
            }

            // ===== LOGIC CHO VI / EN / KHÁC =====
            // < 1.000 => giữ nguyên
            if (amount < 1_000m)
                return amount.ToString("N0", numberCulture);

            // >= 1.000 và < 1.000.000 => K
            if (amount < 1_000_000m)
                return FormatCompact(amount / 1_000m, "K", sep, numberCulture);

            // >= 1.000.000 và < 1.000.000.000 => triệu / M
            if (amount < 1_000_000_000m)
                return FormatCompact(amount / 1_000_000m, GetMillionUnit(isEn), sep, numberCulture);

            // >= 1.000.000.000 => tỷ / B
            return FormatCompact(amount / 1_000_000_000m, GetBillionUnit(isEn), sep, numberCulture);
        }

        private static string FormatCompact(decimal value, string unit, string sep, CultureInfo culture)
        {
            // làm tròn tối đa 3 số lẻ
            value = Math.Round(value, 1, MidpointRounding.AwayFromZero);

            // chỉ hiện phần thập phân nếu khác 0
            string text = value.ToString("0.###", culture);

            return text + sep + unit;
        }

        private static string GetMillionUnit(bool isEn)
        {
            return isEn ? "M" : "tr";
        }

        private static string GetBillionUnit(bool isEn)
        {
            return isEn ? "B" : "tỷ";
        }
    }
}