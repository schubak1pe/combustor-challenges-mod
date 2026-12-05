#if CHALLENGE_SELFTEST
using System;
using System.Reflection;
using CombustorChallenges.Rules;
using HarmonyLib;
using Il2CppGasSim;
using UnityEngine;

namespace CombustorChallenges
{
    /// <summary>
    /// Automated in-game verification. Only compiled with
    /// -p:ChallengeSelfTest=true; never shipped in the normal DLL.
    ///
    /// It starts the sandbox, builds the rocket demo, opens the challenge panel
    /// (so an external screenshot can prove it renders), then runs the real
    /// FINISH pipeline: screenshot -> payload -> HTTPS upload.
    /// </summary>
    internal static class SelfTest
    {
        private static int _phase;
        private static float _at;
        private static bool _submitted;
        private static float _startedAt;
        private static bool _announced;

        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (!_announced)
            {
                _announced = true;
                Log.Msg("SELFTEST tick first frame=" + Time.frameCount + " t=" + now.ToString("0.0"));
            }
            if (_startedAt <= 0f)
            {
                _startedAt = now;
                Log.Msg("SELFTEST armed");
            }

            switch (_phase)
            {
                case 0:
                    if (now < _startedAt + 2f)
                    {
                        return;
                    }
                    _phase = 1;
                    _at = now + 1f;
                    MainMenu menu = FindOne<MainMenu>();
                    if (menu != null)
                    {
                        try
                        {
                            MethodInfo start = AccessTools.Method(typeof(MainMenu), "StartSandbox");
                            start.Invoke(menu, null);
                            Log.Msg("SELFTEST StartSandbox invoked");
                        }
                        catch (Exception ex)
                        {
                            Log.Error("SELFTEST StartSandbox failed: " + ex);
                        }
                    }
                    else if (FindOne<GasSimulation>() == null)
                    {
                        Log.Msg("SELFTEST waiting for main menu");
                        _phase = 0;
                        _at = now + 1f;
                        return;
                    }
                    else
                    {
                        Log.Msg("SELFTEST already in a simulation");
                    }
                    return;

                case 1:
                    if (now < _at)
                    {
                        return;
                    }
                    GasSimulation sim = FindOne<GasSimulation>();
                    if (sim == null || sim.Grid == null)
                    {
                        _at = now + 2f;
                        Log.Msg("SELFTEST waiting for simulation");
                        return;
                    }
                    Log.Msg("SELFTEST grid " + sim.Grid.Width + "x" + sim.Grid.Height
                        + " species=" + sim.Grid.SpeciesCount);
                    try
                    {
                        sim.BuildRocketDemo();
                        Log.Msg("SELFTEST BuildRocketDemo invoked");
                    }
                    catch (Exception ex)
                    {
                        Log.Error("SELFTEST BuildRocketDemo failed: " + ex);
                    }
                    _phase = 2;
                    _at = now + 8f;
                    return;

                case 2:
                    if (now < _at)
                    {
                        return;
                    }
                    ChallengesUI.Visible = true;
                    Log.Msg("SELFTEST PANEL OPEN");
                    Log.Msg("SELFTEST campaign=" + (ChallengesMod.Campaign?.Active?.Title ?? "<none>")
                        + " error=" + (ChallengesMod.Campaign?.Error ?? "")
                        + " participation=" + (ChallengesMod.Campaign?.Participation ?? "?"));
                    _phase = 3;
                    _at = now + 10f;
                    return;

                case 3:
                    if (now < _at)
                    {
                        return;
                    }
                    Log.Msg("SELFTEST snapshot components="
                        + (ChallengesMod.Snapshot?.Components.Count ?? -1)
                        + " warnings=" + (ChallengesMod.Evaluation?.WarningCount ?? -1)
                        + " thrust=" + Metric("Thrust"));
                    if (ChallengesMod.Campaign != null
                        && ChallengesMod.Campaign.HasChallenge
                        && ChallengesMod.Campaign.RemainingSeconds > 0)
                    {
                        Log.Msg("SELFTEST FINISH");
                        _submitted = true;
                        ChallengesMod.BeginSubmit();
                    }
                    else
                    {
                        Log.Error("SELFTEST no active challenge to submit");
                    }
                    _phase = 4;
                    _at = now + 6f;
                    return;

                case 4:
                    if (now < _at)
                    {
                        return;
                    }
                    Log.Msg("SELFTEST submit state=" + (ChallengesMod.Campaign?.SubmitStatus.ToString() ?? "?")
                        + " message=" + (ChallengesMod.Campaign?.SubmitMessage ?? ""));
                    if (_submitted)
                    {
                        Log.Msg("SELFTEST DONE");
                    }
                    _phase = 5;
                    _at = now + 3f;
                    return;

                case 5:
                    if (now >= _at)
                    {
                        Log.Msg("SELFTEST quitting");
                        Application.Quit();
                    }
                    return;
            }
        }

        private static string Metric(string name)
        {
            EngineSnapshot snapshot = ChallengesMod.Snapshot;
            if (snapshot == null)
            {
                return "?";
            }
            double value = snapshot.Metric(name);
            return double.IsNaN(value) ? "?" : value.ToString("0.###");
        }

        private static T FindOne<T>() where T : UnityEngine.Object
        {
            try
            {
                var objects = UnityEngine.Object.FindObjectsByType(
                    Il2CppInterop.Runtime.Il2CppType.Of<T>(),
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
                if (objects != null && objects.Length > 0)
                {
                    return objects[0].Cast<T>();
                }
            }
            catch
            {
            }
            try
            {
                return UnityEngine.Object.FindObjectOfType<T>();
            }
            catch
            {
                return null;
            }
        }
    }
}
#endif
