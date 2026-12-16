#if FUSION_WEAVER
using System.Collections;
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
