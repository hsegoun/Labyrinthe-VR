using UnityEngine;

/// <summary>
/// Assombrit l'écran quand la tête du joueur entre dans un mur
/// ou passe de l'autre côté. L'écran reste noir jusqu'à ce que
/// le joueur revienne du bon côté.
/// À mettre sur la Main Camera du XR Origin (XR Rig).
/// </summary>
[RequireComponent(typeof(Camera))]
public class HeadCollisionFade : MonoBehaviour
{
    [Tooltip("Layers considérés comme des murs (walls).")]
    [SerializeField] private LayerMask wallLayers;

    [Tooltip("Rayon approximatif de la tête, en mètres.")]
    [SerializeField] private float headRadius = 0.15f;

    [Tooltip("CanvasGroup de l'écran noir placé devant la caméra.")]
    [SerializeField] private CanvasGroup fadeCanvas;

    [Tooltip("Vitesse du fondu.")]
    [SerializeField] private float fadeSpeed = 6f;

    [Tooltip("Au-delà de cette distance en une image, on considère que c'est une téléportation ou un respawn.")]
    [SerializeField] private float teleportThreshold = 1f;

    private Vector3 lastValidHeadPosition;
    private bool initialized;

    private void Start()
    {
        if (fadeCanvas != null)
        {
            fadeCanvas.alpha = 0f;
            fadeCanvas.blocksRaycasts = false;
            fadeCanvas.interactable = false;
        }
    }

    private void Update()
    {
        if (fadeCanvas == null) return;

        Vector3 head = transform.position;

        if (!initialized)
        {
            lastValidHeadPosition = head;
            initialized = true;
        }

        // 1. La tête touche-t-elle un mur ?
        bool overlapping = Physics.CheckSphere(
            head, headRadius, wallLayers, QueryTriggerInteraction.Ignore);

        // 2. Un mur se trouve-t-il entre la dernière position valide et la tête ?
        bool crossedWall = Physics.Linecast(
            lastValidHeadPosition, head, wallLayers, QueryTriggerInteraction.Ignore);

        // 3. Téléportation ou respawn : grand saut en une image -> nouvelle position valide
        if (!overlapping && Vector3.Distance(lastValidHeadPosition, head) > teleportThreshold)
        {
            crossedWall = false;
        }

        bool headBlocked = overlapping || crossedWall;

        if (!headBlocked)
        {
            lastValidHeadPosition = head;
        }

        float target = headBlocked ? 1f : 0f;
        fadeCanvas.alpha = Mathf.MoveTowards(fadeCanvas.alpha, target, fadeSpeed * Time.deltaTime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, headRadius);

        if (initialized)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(lastValidHeadPosition, headRadius);
        }
    }
}