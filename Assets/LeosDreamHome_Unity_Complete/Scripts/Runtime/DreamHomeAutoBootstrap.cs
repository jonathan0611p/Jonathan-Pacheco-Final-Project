using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LeosDreamHome
{
    public class DreamHomeAutoBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Launch;
            SceneManager.sceneLoaded += Launch;
        }

        static void Launch(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            bool menu = scene.name == "StartScene" || scene.name == "EndScene";
            if (!menu && FindAnyObjectByType<DreamHomeGameManager>() != null) return;
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.backgroundColor = new Color(0.55f, 0.82f, 0.96f);
            cam.transform.position = new Vector3(0f, -0.55f, -10f);

            EventSystem existingEs = FindAnyObjectByType<EventSystem>();
            if (existingEs == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
            else
            {
                var legacyModule = existingEs.GetComponent<StandaloneInputModule>();
                if (legacyModule != null) Destroy(legacyModule);
                if (existingEs.GetComponent<InputSystemUIInputModule>() == null)
                    existingEs.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            MovingMenu.EnsureMusic();
            if (menu)
            {
                MovingMenu.Show(scene.name == "EndScene");
                return;
            }
            new GameObject("LeosDreamHome_System").AddComponent<DreamHomeGameManager>();
            GameObject houseGo = new GameObject("HouseWorld");
            HouseWorldBuilder worldBuilder = houseGo.AddComponent<HouseWorldBuilder>();

            // Initialize UI first so DreamHomeUIController creates the Canvas, then attach GraphicRaycaster
            GameObject uiGo = new GameObject("DreamHomeCanvas");
            DreamHomeUIController uiCtrl = uiGo.AddComponent<DreamHomeUIController>();
            uiCtrl.Initialize(worldBuilder);
            if (uiGo.GetComponent<GraphicRaycaster>() == null)
                uiGo.AddComponent<GraphicRaycaster>();
            MovingMenu.AddFinish(uiGo.transform);
        }
    }
}