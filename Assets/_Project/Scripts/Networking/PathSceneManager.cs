#if FUSION_WEAVER
using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BetterTogether.Networking
{
    /// <summary>
    /// Identifies networked scenes by asset path instead of Build Profile index.
    /// <para>
    /// Do not replace this with <see cref="NetworkSceneManagerDefault"/> + <c>SceneRef.FromIndex</c>: in Shared mode the
    /// player who creates the session decides the scene, and an index means "the Nth scene in MY list". If anyone's
    /// list differs (a local scene added, an old pull, a removed entry) everyone else loads the wrong scene or fails
    /// with "Scene not found: N" and the match never starts. A path means the same scene on every machine.
    /// Scenes still have to be enabled in the Build Profile list.
    /// </para>
    /// </summary>
    public class PathSceneManager : NetworkSceneManagerDefault
    {
        private static int _backgroundLoads;
        private static ThreadPriority _previousPriority;
        private bool _holdsBackgroundBudget;

        // A scene loaded before any session exists (the lobby, from the menu) waits here with its roots switched off
        // until Fusion takes it over, so nothing of it shows, plays or reads input meanwhile.
        private static Scene _hiddenScene;
        private static readonly List<GameObject> _hiddenRoots = new List<GameObject>(64);

        /// <summary>True while a scene loaded ahead of a session is waiting, hidden, for Fusion to take it over.</summary>
        internal static bool HasHiddenScene => _hiddenScene.IsValid() && _hiddenScene.isLoaded;

        /// <summary>
        /// Switches off the roots of <paramref name="scene"/> until a runner takes it over (see <see cref="OnSceneLoaded"/>).
        /// Call it from <c>SceneManager.sceneLoaded</c>, so the roots go off in the frame they activate, before anything renders.
        /// </summary>
        internal static void HideUntilTakenOver(Scene scene)
        {
            // Only one scene waits at a time; an older copy that is still loaded would never be shown.
            if (HasHiddenScene && _hiddenScene != scene) SceneManager.UnloadSceneAsync(_hiddenScene);
            _hiddenScene = scene;
            scene.GetRootGameObjects(_hiddenRoots);
            for (var i = _hiddenRoots.Count - 1; i >= 0; i--)
            {
                // Roots the scene keeps inactive stay as they are when it is shown.
                if (_hiddenRoots[i].activeSelf) _hiddenRoots[i].SetActive(false);
                else _hiddenRoots.RemoveAt(i);
            }
        }

        private static bool RevealIfHidden(Scene scene)
        {
            if (!_hiddenScene.IsValid() || scene != _hiddenScene) return false;
            for (var i = 0; i < _hiddenRoots.Count; i++)
                if (_hiddenRoots[i] != null) _hiddenRoots[i].SetActive(true);
            _hiddenRoots.Clear();
            _hiddenScene = default;
            return true;
        }

        internal static void BeginLocalLoad()
        {
            if (_backgroundLoads++ != 0) return;
            _previousPriority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.Low;
        }

        internal static void EndLocalLoad()
        {
            if (--_backgroundLoads == 0) Application.backgroundLoadingPriority = _previousPriority;
        }

        protected override IEnumerator LoadSceneCoroutine(SceneRef sceneRef, NetworkLoadSceneParameters parameters)
        {
            var background = parameters.LoadSceneMode == LoadSceneMode.Additive;
            if (background)
            {
                BeginLocalLoad();
                _holdsBackgroundBudget = true;
            }
            try
            {
                yield return base.LoadSceneCoroutine(sceneRef, parameters);
            }
            finally
            {
                if (background) ReleaseBackgroundBudget();
            }
        }

        private void ReleaseBackgroundBudget()
        {
            if (!_holdsBackgroundBudget) return;
            _holdsBackgroundBudget = false;
            EndLocalLoad();
        }

        protected override IEnumerator OnSceneLoaded(SceneRef sceneRef, Scene scene, NetworkLoadSceneParameters parameters)
        {
            // A scene loaded from the menu and taken over by Fusion: shown again before Fusion registers its objects. As the
            // session's main scene it also becomes the active one, where Fusion spawns players, like a normal single load.
            if (RevealIfHidden(scene) && parameters.LoadSceneMode == LoadSceneMode.Single && scene.isLoaded)
                SceneManager.SetActiveScene(scene);
            if (LobbyFlow.Instance != null && scene != LobbyFlow.Instance.gameObject.scene)
                LobbyFlow.Instance.PrepareWorldPresentation(scene);
            else if (LobbyFlow.Instance == null)
            {
                // Standalone game and late joins without a lobby use the world's own cameras.
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.gameObject.SetActive(true);
                    foreach (var view in root.GetComponentsInChildren<BetterTogether.Player.FirstPersonCamera>(true)) view.gameObject.SetActive(true);
                    foreach (var events in root.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true)) events.gameObject.SetActive(true);
                }
            }
            yield return base.OnSceneLoaded(sceneRef, scene, parameters);
        }

        public override void Shutdown()
        {
            ReleaseBackgroundBudget();
            base.Shutdown();
        }

        public override SceneRef GetSceneRef(string sceneNameOrPath)
        {
            var buildIndex = FusionUnitySceneManagerUtils.GetSceneBuildIndex(sceneNameOrPath);
            return buildIndex >= 0
                ? SceneRef.FromPath(SceneUtility.GetScenePathByBuildIndex(buildIndex))
                : base.GetSceneRef(sceneNameOrPath);
        }
    }
}
#endif
