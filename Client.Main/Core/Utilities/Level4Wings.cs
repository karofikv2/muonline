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

        /// <summary>Looks for the level 4 wings, all from the client data. A null file means the wing of the class.</summary>
        private static readonly (string Label, string File)[] Looks =
        {
            ("Theo class", null),
            ("Punishment (đỏ pha lê)", "Wing504.bmd"),
            ("Annihilation (hồng, MG)", "Wing404.bmd"),
            ("Destruction (đỏ)", "Wing502.bmd"),
            ("Virtue (vàng)", "Wing501.bmd"),
            ("Fantasy (tím hồng)", "Wing503.bmd"),
            ("Barrier (tím)", "Wing506.bmd"),
            ("Condemnation (lửa cam)", "Wing55.bmd"),
            ("Fate (bướm xanh)", "Wing53.bmd"),
            ("Genius (bướm tím)", "Wing403.bmd"),
            ("Eternal (lông tím)", "Wing406.bmd"),
            ("Blood (đỏ nâu)", "guncrasherwing4th.bmd"),
            ("Storm (trắng xanh)", "ManaBurstWing.bmd"),
            ("Angel", "Wing401.bmd"),
            ("Devil", "Wing402.bmd"),
            ("Angel and Devil", "angel_devil_wing.bmd"),
            ("Conqueror", "ConquerorWing.bmd"),
            ("Chaos", "chaoswing.bmd"),
            ("Magic", "magic_wing.bmd"),
            ("Life", "flamewing.bmd"),
            ("Power", "WingsOfPower.bmd"),
            ("Crimson", "Wing511.bmd"),
            ("Inevitability", "Wing509.bmd"),
            ("Jaan", "Wing510.bmd"),
            ("Eternity", "Wing513.bmd"),
        };

        public static System.Collections.Generic.IReadOnlyList<string> LookNames { get; } = System.Array.ConvertAll(Looks, l => l.Label);

        public static int Look { get; private set; }

        /// <summary>Model of the wing with the chosen look; <paramref name="own"/> is the model of the item table.</summary>
        public static string GetModelPath(int number, string own)
        {
            string file = Looks[Look].File;
            return file == null ? own : "Item/" + file;
        }

        /// <summary>Whether a model file is one of the wings of later seasons (own looks of the classes included).</summary>
        public static bool IsNewWingModel(string path)
        {
            string file = System.IO.Path.GetFileName(path.Replace('\\', '/'));
            if (System.Text.RegularExpressions.Regex.IsMatch(file, @"^wing40\d\.bmd$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return true;
            return System.Array.Exists(Looks, l => string.Equals(l.File, file, System.StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Models which belong on the neck bone instead of the wing bone: the capes of level 4 (Wing405, Wing407) and
        /// every wing of level 5 (Wing501 and higher). Their origin lies between the shoulders and their back is -Y.
        /// </summary>
        public static bool HangsFromNeck(string path) =>
            path != null && System.Text.RegularExpressions.Regex.IsMatch(
                System.IO.Path.GetFileName(path.Replace('\\', '/')), @"^wing(405|407|5\d\d)\.bmd$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static void SetLook(int index)
        {
            Look = System.Math.Clamp(index, 0, Looks.Length - 1);
            ItemDatabase.RefreshLevel4WingModels();
        }

        public static bool Contains(int group, int number) => group == Group && number is >= First and <= Last;

        public static bool IsThirdWing(int group, int number) => group == Group && System.Array.IndexOf(ThirdWings, (short)number) >= 0;

        public static bool TryGetThirdWing(int group, int number, out short thirdWing)
        {
            thirdWing = Contains(group, number) ? ThirdWings[number - First] : (short)0;
            return thirdWing != 0;
        }
    }
}
