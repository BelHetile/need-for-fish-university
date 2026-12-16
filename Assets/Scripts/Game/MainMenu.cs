using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedForFish
{
    public class MainMenu : MonoBehaviour
    {
        public const string MenuScene = "MainMenu", GameScene = "Lake";
        const string MenuScenePath = "Assets/Scenes/MainMenu.unity";

        public static bool InBuild => SceneUtility.GetBuildIndexByScenePath(MenuScenePath) >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFlags() { FishingController.Demo = false; GameMenu.MainMenuMode = false; }

        IEnumerator Start()
        {
            FishingController.Demo = true; GameMenu.MainMenuMode = true; GameMenu.SkipOnStart = false;
            yield return SceneManager.LoadSceneAsync(GameScene, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(GameScene));
            var fc = FindFirstObjectByType<FishingController>();
            if (!fc) yield break;
            var pilot = gameObject.AddComponent<DemoPilot>(); pilot.fc = fc; pilot.boat = fc.boat;
            var guide = gameObject.AddComponent<StandGuide>(); guide.pilot = pilot; guide.anchor = fc.xrOrigin;
        }

        public static void Play()
        {
            FishingController.Demo = false; GameMenu.MainMenuMode = false; GameMenu.SkipOnStart = true; GameInput.OverrideActive = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameScene);
        }

        public static void Back()
        {
            Time.timeScale = 1f; GameInput.OverrideActive = false;
            SceneManager.LoadScene(MenuScene);
        }
    }
}
