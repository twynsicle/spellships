using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// Keeps a tool from ever reaching the Editor's save-confirmation modal, by saving the open
    /// scenes around it (<see cref="Run"/>) or by refusing to start while anything open is dirty
    /// (<see cref="NothingUnsavedIsOpen"/>).
    ///
    /// A modal dialog blocks Unity's main thread, so every command an automation client sends
    /// hangs until a person answers it, on an Editor that is usually minimised. The dialog is
    /// almost always "Scene(s) Have Been Modified", and it can only appear when an open scene is
    /// dirty, so the fix is never to reach it with unsaved changes.
    /// </summary>
    internal static class EditorSceneGuard
    {
        /// <summary>
        /// Runs <paramref name="body"/> with the open scenes saved on both sides of it.
        ///
        /// The entry save clears dirt the command did not make, so a scene switch inside it has
        /// nothing to ask about. The exit save clears dirt the command made itself: a temporary
        /// object created in the active scene leaves the dirty flag set even after
        /// <c>DestroyImmediate</c>. The <c>finally</c> makes the exit save unskippable by an
        /// early return or an exception.
        ///
        /// Saving rather than discarding is the dialog's own default, so a tool run can never
        /// silently throw away scene work. A body that must be all-or-nothing reloads the scene
        /// from disk (<c>EditorSceneManager.OpenScene(path, OpenSceneMode.Single)</c>) before
        /// rethrowing, which leaves the exit save nothing to write.
        /// </summary>
        public static void Run(string caller, Action body)
        {
            SaveDirtyScenes(caller);
            try
            {
                body();
            }
            finally
            {
                SaveDirtyScenes(caller);
            }
        }

        /// <summary>
        /// True when nothing open has unsaved changes, logging what does otherwise. The
        /// pre-flight for a tool whose scene changes end up discarded rather than saved.
        ///
        /// Discarding suits regenerable output, where a save would re-serialise the whole scene
        /// with fresh local fileIDs for an identical object set. But reopening the scene from
        /// disk takes any other unsaved work with it, so such a tool refuses to start instead:
        /// the unsaved work belongs to whoever left it there, and neither discarding it nor
        /// committing it to disk is the tool's decision. A dirty prefab stage counts too, since
        /// it raises its own dialog.
        /// </summary>
        public static bool NothingUnsavedIsOpen(string caller)
        {
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var open = EditorSceneManager.GetSceneAt(i);
                if (open.isLoaded && open.isDirty)
                {
                    Debug.LogError($"[{caller}] '{open.name}' has unsaved changes. Save or discard "
                        + "them first: this run ends with the scene's unsaved state thrown away, "
                        + "and work it did not make itself would go with it.");
                    return false;
                }
            }

            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.scene.isDirty)
            {
                Debug.LogError($"[{caller}] the prefab stage for '{stage.assetPath}' has unsaved "
                    + "changes. Save or close it first: it raises its own modal.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Saves every dirty loaded scene and logs what it saved. An untitled scene cannot be
        /// saved without a path, so that case is reported instead.
        /// </summary>
        public static void SaveDirtyScenes(string caller)
        {
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.isDirty)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(scene.path))
                {
                    Debug.LogWarning($"[{caller}] the open scene '{scene.name}' is unsaved and has "
                        + "no path, so it cannot be saved automatically. Save it under "
                        + "Assets/Scenes first: left dirty, it raises a modal on the next scene "
                        + "switch that blocks every Editor command.");
                    continue;
                }

                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[{caller}] saved dirty scene '{scene.name}', so nothing downstream "
                    + "has to ask about unsaved changes.");
            }
        }
    }
}
