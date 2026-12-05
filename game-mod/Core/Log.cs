using System;
using MelonLoader;

namespace CombustorChallenges
{
    public static class Log
    {
        public static void Msg(string message)
        {
            MelonLogger.Msg("[Challenges] " + message);
        }

        public static void Warn(string message)
        {
            MelonLogger.Warning("[Challenges] " + message);
        }

        public static void Error(string message)
        {
            MelonLogger.Error("[Challenges] " + message);
        }

        public static void Verbose(string message)
        {
            if (ModConfig.Verbose != null && ModConfig.Verbose.Value)
            {
                MelonLogger.Msg("[Challenges] " + message);
            }
        }

        public static void Exception(string where, Exception ex)
        {
            MelonLogger.Error("[Challenges] " + where + ": " + ex);
        }
    }
}
