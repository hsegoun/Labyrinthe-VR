
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class CylinderActivation : MonoBehaviour
{
    public GameObject door;
    public GameObject indicator;

    public float correctAngle = 270f;

    private XRGrabInteractable grab;
    private bool wasGrabbed = false;
    private bool activated = false;

    void Start()
    {
        grab = GetComponent<XRGrabInteractable>();

        door.SetActive(true);
        indicator.SetActive(false);
    }

    void Update()
    {
        // Stop checking once the puzzle is solved.
        if (activated)
        {
            return;
        }

        // Detect when the player grabs the cylinder.
        if (grab.isSelected)
        {
            wasGrabbed = true;
            return;
        }

        // Check the symbol when the player releases.
        if (wasGrabbed)
        {
            wasGrabbed = false;

            float angle = transform.localEulerAngles.y;

            float snappedAngle =
                Mathf.Round(angle / 90f) * 90f;

            float difference = Mathf.Abs(
                Mathf.DeltaAngle(snappedAngle, correctAngle)
            );

            // Check whether the correct symbol is selected.
            if (difference < 1f)
            {
                activated = true;

                door.SetActive(false);
                indicator.SetActive(true);

                Debug.Log("Cylinder activated!");
            }
        }
    }
}
