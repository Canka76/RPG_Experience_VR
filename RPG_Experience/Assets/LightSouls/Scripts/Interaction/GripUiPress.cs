using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// Menu buttons and other world UI are pressed with the grip (the side button), like everything else in the game:
    /// taking weapons, potions and pulling levers all use the grip, while the index trigger only casts with the staff.
    /// The toolkit's hand interactors press UI with the trigger by default; here their UI press reads the same input as
    /// their grab (select). Installed on every XR Origin at scene load (the main menu's too).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GripUiPress : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AttachToScene();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToScene();

        static void AttachToScene()
        {
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
                if (origin.GetComponent<GripUiPress>() == null)
                    origin.gameObject.AddComponent<GripUiPress>();
        }

        void Awake()
        {
            var changed = 0;
            foreach (var nearFar in GetComponentsInChildren<NearFarInteractor>(true))
            {
                nearFar.uiPressInput = nearFar.selectInput;
                changed++;
            }
            foreach (var ray in GetComponentsInChildren<XRRayInteractor>(true))
            {
                ray.uiPressInput = ray.selectInput;
                changed++;
            }
            if (changed == 0)
                Debug.Log("[GripUiPress] No hand ray interactor on the rig: nothing to change.", this);
        }
    }
}
