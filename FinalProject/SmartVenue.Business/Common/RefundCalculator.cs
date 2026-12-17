using SmartVenue.Business.Enums;

namespace SmartVenue.Business.Common
{
    public static class RefundCalculator
    {
        public static decimal Percent(
            RefundPolicyType type, int? fullRefundCutoffMinutes, decimal? partialPercent,
            DateTime sessionStartLocal, DateTime nowLocal)
        {
            if (type == RefundPolicyType.None) return 0m;

            var beforeCutoff = nowLocal <= sessionStartLocal.AddMinutes(-(fullRefundCutoffMinutes ?? 0));
            if (beforeCutoff) return 100m;

            return type == RefundPolicyType.Tiered
                ? Math.Clamp(partialPercent ?? 0m, 0m, 100m)
                : 0m;
        }
    }
}
