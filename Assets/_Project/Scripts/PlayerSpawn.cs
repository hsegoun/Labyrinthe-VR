using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

// ============================================================================
// LABYRINTHE D'ÉCHO - Le joueur VR apparaît sur la case bleue (Spawn_Pad), face à la flèche
//
// Au chargement de la scène (et après « Rejouer »), le XR Origin est déplacé pour que la tête du
// joueur soit au-dessus de la case de spawn, regard dans le sens de la flèche. Le rig n'est pas
// modifié : seul l'objet XR Origin est déplacé. Aucun réglage : le script se crée tout seul.
// ============================================================================
public class PlayerSpawn : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        GameObject go = new GameObject("PlayerSpawn");
        DontDestroyOnLoad(go);
        go.AddComponent<PlayerSpawn>();
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => StartCoroutine(PlaceWhenReady());

    private IEnumerator PlaceWhenReady()
    {
        // Laisse au suivi de la tête le temps de démarrer, puis place (et replace une fois, par sécurité)
        yield return null;
        Place();
        yield return new WaitForSecondsRealtime(0.5f);
        Place();
    }

    private static void Place()
    {
        GameObject pad = GameObject.Find("Spawn_Pad");
        Transform spawn = pad != null ? pad.transform.parent : null;
        if (spawn == null)
        {
            GameObject zone = GameObject.Find("Entry_Spawn_Zone");
            if (zone == null) return;
            spawn = zone.transform;
        }

        XROrigin origin = FindAnyObjectByType<XROrigin>();
        if (origin == null || origin.Camera == null) return;
        Transform rig = origin.transform;

        // Tourne le rig pour que le regard suive la flèche (+Z du point de spawn), puis aligne la tête sur la case
        Vector3 look = Vector3.ProjectOnPlane(spawn.forward, Vector3.up);
        Vector3 head = Vector3.ProjectOnPlane(origin.Camera.transform.forward, Vector3.up);
        if (look.sqrMagnitude > 0.001f && head.sqrMagnitude > 0.001f)
            rig.RotateAround(origin.Camera.transform.position, Vector3.up, Vector3.SignedAngle(head, look, Vector3.up));

        Vector3 camPos = origin.Camera.transform.position;
        Vector3 delta = new Vector3(spawn.position.x - camPos.x, spawn.position.y - rig.position.y, spawn.position.z - camPos.z);

        CharacterController cc = rig.GetComponentInChildren<CharacterController>();
        bool ccOn = cc != null && cc.enabled;
        if (ccOn) cc.enabled = false;
        rig.position += delta;
        if (ccOn) cc.enabled = true;
        Physics.SyncTransforms();
    }
}
