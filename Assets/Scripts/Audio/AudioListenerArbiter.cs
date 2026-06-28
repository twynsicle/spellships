using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spellships.Audio
{
    /// <summary>
    /// Keeps exactly one <see cref="AudioListener"/> enabled — the one in the active scene — so the
    /// brief window where NGO has loaded the next content scene additively but not yet unloaded the
    /// previous one (see <c>SessionManager</c>) doesn't trip Unity's "2 audio listeners in the scene"
    /// warning. Each content scene (Lobby/Game/Results) carries its own camera + listener; this just
    /// arbitrates which is live. Lives on the persistent Bootstrap scene so it spans every transition.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class AudioListenerArbiter : MonoBehaviour
    {
        // Self-bootstrap a single persistent instance, so the fix needs no wiring in any scene and
        // spans the whole session (Bootstrap is never unloaded, but neither is this).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject(nameof(AudioListenerArbiter));
            go.AddComponent<AudioListenerArbiter>();
            DontDestroyOnLoad(go);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            Reconcile();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Reconcile();
        private void OnSceneUnloaded(Scene scene) => Reconcile();
        private void OnActiveSceneChanged(Scene from, Scene to) => Reconcile();

        // Enable the listener belonging to the active scene (so spatial audio is heard from the live
        // gameplay camera) and disable every other; fall back to the first found if none is in the
        // active scene yet. Uses enabled, not the GameObject, so the owning camera keeps rendering.
        private void Reconcile()
        {
            AudioListener[] listeners = FindObjectsByType<AudioListener>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (listeners.Length <= 1)
            {
                if (listeners.Length == 1)
                {
                    listeners[0].enabled = true;
                }

                return;
            }

            Scene active = SceneManager.GetActiveScene();
            AudioListener chosen = null;
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i].gameObject.scene == active)
                {
                    chosen = listeners[i];
                    break;
                }
            }

            if (chosen == null)
            {
                chosen = listeners[0];
            }

            for (int i = 0; i < listeners.Length; i++)
            {
                listeners[i].enabled = listeners[i] == chosen;
            }
        }
    }
}
