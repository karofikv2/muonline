using System;
using System.IO;

namespace Client.Main.Graphics
{
    /// <summary>
    /// Lets phones use the shine of upgraded items without the risk of a game that freezes on every start: some
    /// phone drivers hang while they compile a shader. The first use is marked in a file; when the game does not
    /// survive it, the next start finds the mark and leaves the shine off until it is switched on in the settings.
    /// </summary>
    public static class ItemShaderGuard
    {
        private const string FileName = "item-shine.txt";
        private const string Trying = "trying";
        private const string Works = "works";
        private const string Off = "off";
        private const long TrialMs = 4000;
        private const int TrialFrames = 60;

        private static string s_state;
        private static bool s_onTrial;
        private static long s_trialStarted;
        private static int s_trialFrames;

        /// <summary>Whether the shine may be drawn on this device.</summary>
        public static bool Allowed
        {
            get
            {
                if (!GraphicsQualityManager.IsPhone)
                    return true;

                if (s_state == null)
                {
                    s_state = Read();
                    if (s_state == Trying)
                        Write(Off);
                }

                return s_state != Off;
            }
        }

        /// <summary>The player's choice in the settings; switching it on tries the shader once more.</summary>
        public static void SetEnabled(bool enabled)
        {
            Constants.ENABLE_ITEM_MATERIAL_SHADER = enabled;
            if (GraphicsQualityManager.IsPhone)
                Write(enabled ? string.Empty : Off);
        }

        /// <summary>Call right before the shader is used.</summary>
        public static void BeforeUse()
        {
            if (s_onTrial || s_state is null or Works or Off)
                return;

            s_onTrial = true;
            s_trialStarted = Environment.TickCount64;
            s_trialFrames = 0;
            Write(Trying);
        }

        /// <summary>Call after every completed frame.</summary>
        public static void FrameDone()
        {
            if (!s_onTrial || ++s_trialFrames < TrialFrames || Environment.TickCount64 - s_trialStarted < TrialMs)
                return;

            s_onTrial = false;
            Write(Works);
        }

        private static string FilePath => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Constants.SETTINGS_PATH)) ?? string.Empty, FileName);

        private static string Read()
        {
            try
            {
                return File.Exists(FilePath) ? File.ReadAllText(FilePath).Trim() : string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static void Write(string state)
        {
            s_state = state;
            try
            {
                File.WriteAllText(FilePath, state);
            }
            catch (Exception)
            {
                // Without the file the shine still works, only the protection of the next start is missing.
            }
        }
    }
}
