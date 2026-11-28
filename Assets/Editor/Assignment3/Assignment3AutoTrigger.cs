#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Wildlock.Editor
{
    /// <summary>
    /// Watches for Temp/RunA3Upgrade.flag inside an already-open Unity Editor session,
    /// refreshes newly extracted assets, rebuilds all Assignment 3 scenes/prefabs/animators,
    /// validates the campaign graph, and records completion in Temp/RunA3Upgrade.done.
    /// </summary>
    [InitializeOnLoad]
    public static class Assignment3AutoTrigger
    {
        private const string FlagPath = "Temp/RunA3Upgrade.flag";
        private const string DonePath = "Temp/RunA3Upgrade.done";
        private static double _nextPollTime;

        static Assignment3AutoTrigger()
        {
            EditorApplication.delayCall += CheckFlagAndRun;
            EditorApplication.update += PollFlag;
        }

        private static void PollFlag()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextPollTime) return;
            _nextPollTime = now + 1.0;
            if (!EditorApplication.isCompiling && File.Exists(FlagPath))
            {
                CheckFlagAndRun();
            }
        }

        private static void CheckFlagAndRun()
        {
            if (!File.Exists(FlagPath)) return;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += CheckFlagAndRun;
                return;
            }

            string result = "FAIL";
            try
            {
                File.Delete(FlagPath);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                bool buildOk = Assignment3Builder.RunBuildForAutomation();
                bool valOk = buildOk && Assignment3Validator.RunValidation(false);
                result = (buildOk && valOk) ? "PASS" : $"FAIL buildOk={buildOk} valOk={valOk}";
            }
            catch (Exception ex)
            {
                result = "EXCEPTION: " + ex;
                Debug.LogError("[Assignment3AutoTrigger] " + ex);
            }
            finally
            {
                File.WriteAllText(DonePath, result);
            }
        }
    }
}
#endif
