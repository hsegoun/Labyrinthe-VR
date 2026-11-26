
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class CylinderSnap : MonoBehaviour
{
    private XRGrabInteractable grab;
    private Rigidbody rb;

    private bool wasGrabbed = false;
    private Quaternion targetRotation;

    void Start()
    {
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();

        targetRotation = rb.rotation;
    }

    void FixedUpdate()
    {
        // Allow rotation while holding the cylinder.
        if (grab.isSelected)
        {
            wasGrabbed = true;
            return;
        }

        // Calculate the target only when released.
        if (wasGrabbed)
        {
            wasGrabbed = false;

            float angle = transform.localEulerAngles.y;
            float snapAngle = Mathf.Round(angle / 90f) * 90f;

            targetRotation = transform.parent.rotation *
                Quaternion.Euler(0, snapAngle, 0);
        }

        // Stop unwanted spinning.
        rb.angularVelocity = Vector3.zero;

        // Smoothly move towards the selected symbol.
        rb.MoveRotation(
            Quaternion.RotateTowards(
                rb.rotation,
                targetRotation,
                720f * Time.fixedDeltaTime
            )
        );
    }
}
