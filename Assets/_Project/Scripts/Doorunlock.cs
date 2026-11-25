using UnityEngine;

public class DoorUnlock : MonoBehaviour
{
    public float openHeight = 2.5f;
    public float speed = 1f;
    bool opening;
    Vector3 target;

    void Start()
    {
        target = transform.position + Vector3.up * openHeight;
    }

    public void Open()
    {
        opening = true;
    }

    void Update()
    {
        if (opening)
            transform.position = Vector3.MoveTowards(
                transform.position, target, speed * Time.deltaTime);
    }
}