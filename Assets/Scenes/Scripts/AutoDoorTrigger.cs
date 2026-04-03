using UnityEngine;

public class AutoDoorTrigger : MonoBehaviour
{
    [Header("Assign the hinge objects (the parents you rotate)")]
    public Transform leftHinge;
    public Transform rightHinge;

    [Header("Angles (degrees)")]
    public float leftOpenAngle = -90f;
    public float rightOpenAngle = 90f;

    [Header("Speed")]
    public float speed = 3f;

    [Header("Who can trigger")]
    public string triggerTag = "Player";

    private Quaternion leftClosedRot;
    private Quaternion rightClosedRot;

    private Quaternion leftOpenRot;
    private Quaternion rightOpenRot;

    private bool isOpen;

    void Start()
    {
        if (leftHinge != null)
            leftClosedRot = leftHinge.localRotation;

        if (rightHinge != null)
            rightClosedRot = rightHinge.localRotation;

        leftOpenRot = leftClosedRot * Quaternion.Euler(0f, leftOpenAngle, 0f);
        rightOpenRot = rightClosedRot * Quaternion.Euler(0f, rightOpenAngle, 0f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(triggerTag))
            isOpen = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(triggerTag))
            isOpen = false;
    }

    void Update()
    {
        if (leftHinge != null)
        {
            var target = isOpen ? leftOpenRot : leftClosedRot;
            leftHinge.localRotation = Quaternion.Slerp(leftHinge.localRotation, target, Time.deltaTime * speed);
        }

        if (rightHinge != null)
        {
            var target = isOpen ? rightOpenRot : rightClosedRot;
            rightHinge.localRotation = Quaternion.Slerp(rightHinge.localRotation, target, Time.deltaTime * speed);
        }
    }
}
