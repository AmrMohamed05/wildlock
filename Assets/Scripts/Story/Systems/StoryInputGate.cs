using System.Collections.Generic;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Ref-counted global blocker that suspends gameplay movement, combat, and camera look
    /// whenever a story UI overlay (dialogue, cutscene, inventory, journal, document, or pause) is open.
    /// Also coordinates mouse cursor lock state cleanly.
    /// </summary>
    public static class StoryInputGate
    {
        private static readonly HashSet<object> Blockers = new HashSet<object>();

        /// <summary>
        /// True when any modal UI or narrative sequence is holding gameplay input.
        /// </summary>
        public static bool IsBlocked => Blockers.Count > 0;

        /// <summary>
        /// Registers an active UI/cutscene owner and unlocks the mouse cursor for UI interaction.
        /// </summary>
        public static void Push(object owner)
        {
            if (owner == null) return;
            Blockers.Add(owner);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>
        /// Unregisters an owner. When no blockers remain inside a gameplay level, re-locks the cursor.
        /// </summary>
        public static void Pop(object owner)
        {
            if (owner == null) return;
            Blockers.Remove(owner);
            if (Blockers.Count == 0)
            {
                bool inGameplay = WildlockPlayerController.Instance != null;
                Cursor.lockState = inGameplay ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !inGameplay;
            }
        }

        /// <summary>
        /// Clears all blockers cleanly when returning to Main Menu or resetting scenes.
        /// </summary>
        public static void ClearAll()
        {
            Blockers.Clear();
            Time.timeScale = 1f;
            if (WildlockPlayerController.Instance == null)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
