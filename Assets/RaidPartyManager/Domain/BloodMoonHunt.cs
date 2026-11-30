namespace RaidPartyManager.Domain
{
    public static class BloodMoonHunt
    {
        public const string Wolf = "EnemyRedEyeWolf", Bear = "EnemyThornBear", Spider = "EnemySilkMother",
            Bat = "EnemyMoonBat", Knight = "EnemyHeadlessRider", Twins = "EnemyTwinHunter",
            Prophet = "EnemyBloodProphet", King = "EnemyRedMoonKing";
        public const string Envoy = "EnemyBloodMoonEnvoy", SilkGuard = "EnemyBloodSilkGuard";
        public const string Hatch = "血丝孵化";

        private static readonly string[] Trail = { Wolf, Bear, Spider, Bat, null, Knight, Twins, Prophet, null, King };
        public static string BossAt(int stage) => Trail[stage - 1];
        public static bool IsBoss(string id) => id != null && System.Array.IndexOf(Trail, id) >= 0;
    }
}
