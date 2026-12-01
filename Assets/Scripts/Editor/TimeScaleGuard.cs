using UnityEditor;
using UnityEngine;

namespace Spellships.Editor
{
    // The Editor keeps Time.timeScale after Play ends, so a tool or test that fast-forwards,
    // slows or pauses the clock and stops early (a failure, a timeout) would leave every later
    // Play running at its speed. On the return to Edit mode the clock goes back to normal, with
    // a warning naming what was left behind so the tool that leaked it can be found.
    [InitializeOnLoad]
    internal static class TimeScaleGuard
    {
        static TimeScaleGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode || Mathf.Approximately(Time.timeScale, 1f))
            {
                return;
            }

            Debug.LogWarning($"Time scale was left at {Time.timeScale:0.##} after Play; reset to 1.");
            Time.timeScale = 1f;
        }
    }
}
