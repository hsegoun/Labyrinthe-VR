using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;

// ============================================================================
// LABYRINTHE D'ÉCHO - Une seule caméra dans le casque
//
// La scène contient deux caméras actives à la même profondeur : celle du XR Origin (suit la tête)
// et celle du joueur PC (« player », pilotée par SimplePlayerController). En VR, SimplePlayerController
// se désactive mais sa caméra reste allumée ; si elle est rendue en dernier, elle recouvre l'image
// du casque (image figée qui ne suit pas la tête, manettes invisibles).
//
// Quand un casque est actif, ce script éteint toute caméra et tout AudioListener qui ne sont pas
// sous le XR Origin. Sur PC (pas de casque), il ne fait rien. Aucun réglage : il se crée tout seul.
// ============================================================================
public class XRCameraGuard : MonoBehaviour
{
    private float _nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<XRCameraGuard>() != null) return;
        GameObject go = new GameObject("XRCameraGuard");
        DontDestroyOnLoad(go); // reste actif après « Rejouer » (rechargement de la scène)
        go.AddComponent<XRCameraGuard>();
    }

    private void Update()
    {
        // Contrôle léger deux fois par seconde : couvre le démarrage du XR après la scène et « Rejouer »
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.5f;
        if (!XRSettings.isDeviceActive) return;

        XROrigin origin = FindAnyObjectByType<XROrigin>();
        if (origin == null || origin.Camera == null) return;
        Transform rig = origin.transform;

        foreach (Camera cam in FindObjectsByType<Camera>())
        {
            if (!cam.enabled || cam.transform.IsChildOf(rig)) continue;
            if (cam.targetTexture != null) continue; // caméras de rendu vers texture : laissées tranquilles
            cam.enabled = false;
            Debug.Log($"[XRCameraGuard] Caméra « {cam.name} » éteinte : le casque utilise celle du XR Origin.");
        }
        foreach (AudioListener l in FindObjectsByType<AudioListener>())
        {
            if (!l.enabled || l.transform.IsChildOf(rig)) continue;
            l.enabled = false;
        }
    }
}
