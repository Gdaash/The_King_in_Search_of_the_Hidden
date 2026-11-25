using GameFoundation.Base;

namespace GameFoundation.MetaProgression
{
    /// <summary>Shared destination policy. All current locations permit crystals, tower weapons and troops.</summary>
    public static class ExpeditionLocationRules
    {
        public static bool NoCrystals(string id) => false;
        public static bool NoTroops(string id) => false;
        public static bool CrystalsAllowed => true;
        public static bool TroopsAllowed => true;
        public static string BlockedLabel => PortalPopupView.Tr("expedition.rule.blocked", "Заблокировано на данной локации");
        public static string Description(string id) => null;
        public static bool NeedsIntroduction(string id) => false;
        public static bool TryIntroduce(string id, System.Action continuation) => false;
    }
}
