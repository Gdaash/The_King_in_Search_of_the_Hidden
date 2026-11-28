using UnityEngine;

namespace GameFoundation.Base
{
    public static class PortalResourceAbundance
    {
        public static (string key, string text) ForPercentage(float percent)
        {
            if (percent >= 18f) return ("base.portal.abundance.very_many", "Очень много");
            if (percent >= 14f) return ("base.portal.abundance.many", "Много");
            if (percent >= 9f) return ("base.portal.abundance.frequent", "Часто");
            if (percent >= 6f) return ("base.portal.abundance.average", "Средне");
            if (percent >= 4f) return ("base.portal.abundance.few", "Мало");
            if (percent >= 1.5f) return ("base.portal.abundance.rare", "Редко");
            if (percent > 0f) return ("base.portal.abundance.extremely_rare", "Крайне редко");
            return ("base.portal.abundance.absent", "Нет");
        }

        public static float Rank(string key) => key switch
        {
            "base.portal.abundance.absent" => 0f,
            "base.portal.abundance.extremely_rare" => .1f,
            "base.portal.abundance.rare" => .2f,
            "base.portal.abundance.few" => .4f,
            "base.portal.abundance.sometimes" => .5f,
            "base.portal.abundance.average" => .7f,
            "base.portal.abundance.frequent" => .8f,
            "base.portal.abundance.many" => .94f,
            "base.portal.abundance.very_many" => 1f,
            _ => -1f
        };

        public static Color ColorFor(string key)
        {
            float amount = Rank(key);
            if (amount < 0f) return new Color(.94f, .90f, .79f);
            var low = new Color(1f, .36f, .38f);
            var middle = new Color(1f, .80f, .36f);
            var high = new Color(.43f, .86f, .46f);
            return amount <= .5f ? Color.Lerp(low, middle, amount * 2f) :
                Color.Lerp(middle, high, (amount - .5f) * 2f);
        }
    }
}
