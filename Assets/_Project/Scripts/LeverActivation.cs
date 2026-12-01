
using UnityEngine;

public class LeverActivation : MonoBehaviour
{
    public GameObject door;
    public GameObject indicator;
    public float activationAngle = 75f;

    private bool activated = false;

    void Update()
    {
        // Get the current rotation of the lever
        float angle = Mathf.DeltaAngle(
            0f, transform.localEulerAngles.x
        );

        // Check if the lever is pulled far enough
        if (angle <= -activationAngle && !activated)
        {
            activated = true;

            // Open the door
            if (door != null)
            {
                door.SetActive(false);
            }

            // Turn on the green indicator
            if (indicator != null)
            {
                indicator.SetActive(true);
            }

            Debug.Log("Lever activated!");
        }
    }
}
