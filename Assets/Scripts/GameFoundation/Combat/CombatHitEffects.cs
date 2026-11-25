namespace GameFoundation.Combat
{
    /// <summary>On-hit behavior only. Every attack uses the same armor calculation.</summary>
    public static class CombatHitEffects
    {
        public static float StunChance => GameFoundation.Base.EntityBalance.HitEffects?.stunChance ?? .1f;
        public static float StunSeconds => GameFoundation.Base.EntityBalance.HitEffects?.stunSeconds ?? .45f;
        public static float StunRecoverySeconds => GameFoundation.Base.EntityBalance.HitEffects?.stunRecoverySeconds ?? 1f;
        public static float IgniteChance => GameFoundation.Base.EntityBalance.HitEffects?.igniteChance ?? .2f;
        public static float BurnSeconds => GameFoundation.Base.EntityBalance.HitEffects?.burnSeconds ?? 3f;
        public static float BurnTickSeconds => UnityEngine.Mathf.Max(.01f, GameFoundation.Base.EntityBalance.HitEffects?.burnTickSeconds ?? 1f);
        public static float BurnDamageFraction => GameFoundation.Base.EntityBalance.HitEffects?.burnDamageFraction ?? .35f;
        public static float EchoChance => GameFoundation.Base.EntityBalance.HitEffects?.echoChance ?? .15f;
        public static float EchoDelaySeconds => GameFoundation.Base.EntityBalance.HitEffects?.echoDelaySeconds ?? .4f;
        public static float EchoDamageFraction => GameFoundation.Base.EntityBalance.HitEffects?.echoDamageFraction ?? .5f;
        public static float LightningJumpChance => GameFoundation.Base.EntityBalance.HitEffects?.lightningJumpChance ?? .15f;
        public static int MaximumLightningJumps => GameFoundation.Base.EntityBalance.HitEffects?.maximumLightningJumps ?? 3;
        public static float LightningDamageFraction => GameFoundation.Base.EntityBalance.HitEffects?.lightningDamageFraction ?? .5f;
        public static float NextLightningDamage(float damage, float retention = -1) => damage * (retention < 0 ? LightningDamageFraction : retention);
        public static float ChillSeconds => GameFoundation.Base.EntityBalance.HitEffects?.chillSeconds ?? 1.5f;
        public static float ChillFraction => GameFoundation.Base.EntityBalance.HitEffects?.chillFraction ?? .35f;
        public static bool Procs(float roll, float chance) => roll >= 0 && roll < chance;
    }
}
