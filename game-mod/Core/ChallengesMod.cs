using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CombustorChallenges.Rules;
using HarmonyLib;
using Il2CppGasSim;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;

namespace CombustorChallenges
{
    public sealed class ChallengesMod : MelonMod
    {
        public static ChallengesMod Instance;
        public static CampaignService Campaign;
        public static EngineSnapshot Snapshot;
        public static EvaluationResult Evaluation;
        public static GasSimulation Sim;
        public static GasSimHud Hud;

        public static string StatusMessage = "";
        public static float StatusUntil;

        private static readonly HarmonyLib.Harmony Hooks = new HarmonyLib.Harmony("combustor.challenges");
        private static float _nextRefreshAt;
        private static float _nextFindAt;
        private static float _nextEvaluateAt;
        private static int _lastToggleFrame = -1;
        private static bool _legacyInputBroken;
        private static bool _patched;
        private static bool _submitting;

        public override void OnInitializeMelon()
        {
            Instance = this;
            ModConfig.Initialize();
            Campaign = new CampaignService();
            GameInfo.WarmUp();
#if CHALLENGE_SELFTEST
            Application.runInBackground = true;
            try
            {
                MethodInfo boot = AccessTools.DeclaredMethod(typeof(SimSteam), "Boot", (Type[])null, (Type[])null);
                if (boot != null)
                {
                    Hooks.Patch(
                        (MethodBase)boot,
                        new HarmonyMethod(typeof(ChallengesMod).GetMethod(
                            nameof(SkipSteamBoot),
                            BindingFlags.Static | BindingFlags.NonPublic)),
                        null);
                    Log.Warn("SELFTEST SimSteam.Boot patched out for the automated run");
                }
            }
            catch (Exception ex)
            {
                Log.Warn("SELFTEST could not skip SimSteam.Boot: " + ex.Message);
            }
#endif

            try
            {
                Patch(typeof(GasSimHud), "OnGUI", null, nameof(HudOnGUI));
                Patch(typeof(GasSimHud), "DrawPauseMenu", null, nameof(PauseMenu));
                Patch(typeof(GasSimHud), "BlocksPointer", null, nameof(BlocksPointerPostfix));
                Patch(typeof(GasSimHud), "OverPanel", null, nameof(OverPanelPostfix));
                Patch(typeof(GasSimInput), "Update", nameof(BeforeInput), null);
                _patched = true;
            }
            catch (Exception ex)
            {
                Hooks.UnpatchSelf();
                Log.Error("could not patch the HUD; the panel will not appear:\n" + ex);
            }

            _nextRefreshAt = 0f;
            _nextFindAt = 0f;
            _nextEvaluateAt = 0f;
            Log.Msg("ready (" + ModConfig.Describe() + ")");
        }

        public override void OnDeinitializeMelon()
        {
            try
            {
                if (_patched)
                {
                    Hooks.UnpatchSelf();
                }
            }
            catch
            {
            }
            Campaign?.ResetSubmitState();
            Log.Msg("stopped");
        }

        public override void OnUpdate()
        {
            try
            {
                float now = Time.realtimeSinceStartup;

                if (now >= _nextFindAt)
                {
                    _nextFindAt = now + 2f;
                    FindGame();
                }

                if (TogglePressed(now))
                {
                    ChallengesUI.Visible = !ChallengesUI.Visible;
                }

                if (Campaign != null && now >= _nextRefreshAt)
                {
                    _nextRefreshAt = now + ModConfig.PollIntervalSeconds;
                    _ = Campaign.RefreshAsync();
                }

                if (Sim != null && now >= _nextEvaluateAt)
                {
                    _nextEvaluateAt = now + 0.5f;
                    try
                    {
                        Snapshot = SnapshotBuilder.Build(Sim);
                        Evaluation = Campaign.Evaluate(Snapshot);
                    }
                    catch (Exception ex)
                    {
                        Log.Verbose("evaluation skipped: " + ex.Message);
                    }
                }

#if CHALLENGE_SELFTEST
                SelfTest.Tick();
#endif
            }
            catch (Exception ex)
            {
                Log.Exception("update", ex);
            }
        }

        public static void RefreshNow()
        {
            if (Campaign == null)
            {
                return;
            }
            _nextRefreshAt = Time.realtimeSinceStartup + ModConfig.PollIntervalSeconds;
            _ = Campaign.RefreshAsync();
        }

        public static void UploadCatalog()
        {
            if (Campaign == null)
            {
                return;
            }
            _ = Campaign.UploadCatalogAsync();
        }

        public static void SetStatus(string message, float seconds = 6f)
        {
            StatusMessage = message ?? "";
            StatusUntil = Time.realtimeSinceStartup + seconds;
        }

        public static void BeginSubmit()
        {
            if (_submitting || Campaign == null || Sim == null)
            {
                SetStatus("Nothing to submit yet.");
                return;
            }
            if (!Campaign.HasChallenge)
            {
                SetStatus("There is no active challenge.");
                return;
            }
            if (Campaign.RemainingSeconds <= 0)
            {
                SetStatus("This challenge has ended.");
                return;
            }
            if (Campaign.Participation == "approved")
            {
                SetStatus("Your submission for this challenge was already approved.");
                return;
            }
            if (Campaign.SubmitStatus == SubmitState.Uploading)
            {
                return;
            }

            try
            {
                EngineSnapshot snapshot = SnapshotBuilder.Build(Sim);
                EvaluationResult evaluation = Campaign.Evaluate(snapshot);
                _submitting = true;
                ChallengesUI.HideForCapture = true;
                MelonCoroutines.Start(CaptureAndSubmit(snapshot, evaluation));
            }
            catch (Exception ex)
            {
                ChallengesUI.HideForCapture = false;
                _submitting = false;
                SetStatus("Could not prepare the submission: " + ex.Message);
            }
        }

        private static IEnumerator CaptureAndSubmit(EngineSnapshot snapshot, EvaluationResult evaluation)
        {
            byte[] png = null;
            string error = "";
            yield return Screenshot.Capture(
                bytes => png = bytes,
                message => error = message);

            ChallengesUI.HideForCapture = false;
            _submitting = false;

            if (png == null || png.Length == 0)
            {
                SetStatus("Screenshot failed: " + error);
                yield break;
            }
            Log.Msg("screenshot captured (" + (png.Length / 1024) + " KiB)");

            if (Campaign != null)
            {
                _ = Campaign.SubmitAsync(snapshot, evaluation, png);
            }
        }

        private static bool TogglePressed(float now)
        {
            try
            {
                if (Time.frameCount != _lastToggleFrame && SimInputAdapter.KeyPressed(ModConfig.Toggle))
                {
                    _lastToggleFrame = Time.frameCount;
                    return true;
                }
            }
            catch
            {
            }
            if (_legacyInputBroken)
            {
                return false;
            }
            try
            {
                if (Input.GetKeyDown(ModConfig.Toggle))
                {
                    return true;
                }
            }
            catch
            {
                _legacyInputBroken = true;
            }
            return false;
        }

        private static void FindGame()
        {
            try
            {
                if (Sim == null)
                {
                    Sim = FindOne<GasSimulation>();
                }
                if (Hud == null)
                {
                    Hud = FindOne<GasSimHud>();
                }
                if (Hud != null && Hud._sim != null)
                {
                    Sim = Hud._sim;
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("find: " + ex.Message);
            }
        }

        private static T FindOne<T>() where T : UnityEngine.Object
        {
            try
            {
                var objects = UnityEngine.Object.FindObjectsByType(
                    Il2CppType.Of<T>(),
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

        private static void Patch(Type type, string target, string prefix, string postfix)
        {
            MethodInfo method = AccessTools.DeclaredMethod(type, target, (Type[])null, (Type[])null)
                ?? throw new MissingMethodException(type.FullName, target);
            Hooks.Patch(
                (MethodBase)method,
                Hook(prefix),
                Hook(postfix),
                (HarmonyMethod)null,
                (HarmonyMethod)null,
                (HarmonyMethod)null);

            static HarmonyMethod Hook(string name)
            {
                if (name == null)
                {
                    return null;
                }
                MethodInfo hook = typeof(ChallengesMod).GetMethod(
                    name,
                    BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (hook == null)
                {
                    throw new MissingMethodException(typeof(ChallengesMod).FullName, name);
                }
                return new HarmonyMethod(hook);
            }
        }

        private static void HudOnGUI(GasSimHud __instance)
        {
            ChallengesUI.Draw(__instance);
        }

        private static void PauseMenu(GasSimHud __instance)
        {
            ChallengesUI.DrawPauseButton(__instance);
        }

        private static void BlocksPointerPostfix(Vector2 screenPosition, ref bool __result)
        {
            if (__result)
            {
                return;
            }
            if (ChallengesUI.CoversPoint(screenPosition, true))
            {
                __result = true;
            }
        }

        private static void OverPanelPostfix(Vector2 gui, ref bool __result)
        {
            if (__result)
            {
                return;
            }
            if (ChallengesUI.CoversPoint(gui, false))
            {
                __result = true;
            }
        }

        private static bool BeforeInput()
        {
            return !ChallengesUI.PointerOver;
        }

#if CHALLENGE_SELFTEST
        private static bool SkipSteamBoot()
        {
            Log.Warn("SELFTEST skipped SimSteam.Boot");
            return false;
        }
#endif
    }
}
