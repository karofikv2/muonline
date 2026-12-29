namespace Client.Main.Core.Utilities
{
    /// <summary>
    /// Level 4 wings of the own server. The models and names come with the client data (group 12, 414-420); the server
    /// adds them as stronger copies of the third wings with the same options, wearable from level 400.
    /// </summary>
    public static class Level4Wings
    {
        public const byte Group = 12;
        public const short First = 414, Last = 420;
        public const int DamagePercent = 55, AbsorbPercent = 45, EmperorAbsorbPercent = 30;
        public const int RequiredLevel = 400;
        public const int ThirdClass = 3;

        // Angel, Devil, Genius, Destruction, Control, Eternal, Judgment
        private static readonly short[] ThirdWings = { 37, 36, 38, 39, 40, 43, 50 };

        public static bool Contains(int group, int number) => group == Group && number is >= First and <= Last;

        public static bool IsThirdWing(int group, int number) => group == Group && System.Array.IndexOf(ThirdWings, (short)number) >= 0;

        public static bool TryGetThirdWing(int group, int number, out short thirdWing)
        {
            thirdWing = Contains(group, number) ? ThirdWings[number - First] : (short)0;
            return thirdWing != 0;
        }
    }
}
