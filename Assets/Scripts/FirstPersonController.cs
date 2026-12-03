using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraPivot;
    public float moveSpeed = 4f;
    public float lookSensitivity = 0.12f;
    public float eyeHeight = 1.6f;
    public bool canMove = true;
    public bool canLook = true;
    [HideInInspector] public float shake;

    CharacterController cc;
    float yaw, pitch, vy;
    Vector3 pivotBase;

    public float Yaw => yaw;
    public CharacterController Controller => cc;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        yaw = transform.eulerAngles.y;
        pivotBase = new Vector3(0f, eyeHeight, 0f);
    }

    public void SetYaw(float y) { yaw = y; transform.rotation = Quaternion.Euler(0f, yaw, 0f); }
    public void SetPitch(float p) { pitch = p; }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            Cursor.lockState = CursorLockMode.Locked;

        if (canLook && mouse != null && Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
            yaw += d.x;
            pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
        }

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        pivotBase = Vector3.Lerp(pivotBase, new Vector3(0f, eyeHeight, 0f), Time.deltaTime * 3f);
        cameraPivot.localPosition = pivotBase + (shake > 0f ? Random.insideUnitSphere * shake : Vector3.zero);

        if (!cc.enabled) return;

        Vector2 input = Vector2.zero;
        bool run = false;
        if (canMove && kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
            run = kb.leftShiftKey.isPressed;
        }

        Vector3 move = transform.forward * input.y + transform.right * input.x;
        if (move.sqrMagnitude > 1f) move.Normalize();
        float speed = run ? moveSpeed * 1.7f : moveSpeed;
        vy = cc.isGrounded ? -1f : vy - 9.8f * Time.deltaTime;
        cc.Move((move * speed + Vector3.up * vy) * Time.deltaTime);
    }
}
