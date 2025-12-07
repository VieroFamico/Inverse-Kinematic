using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.Windows;

public class SpiderMovement : MonoBehaviour
{
    public PlayerInput playerInput;
    public Camera mainCam;
    public Rigidbody rb;

    public float speed = 5f;
    public float rotationSpeed = 2f;
    public float moveMult = 0.5f;
    public float legRaycastMoveMult = 1f;

    Vector3 forward;
    Vector3 moveDir;

    public Vector3 MoveDir() { return moveDir; }
    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        Move(GetMoveInput());
        Rotate(GetRotateInput());
    }
    
    public Vector2 GetMoveInput()
    {
        return playerInput.actions["Move"].ReadValue<Vector2>();
        
    }

    public float GetRotateInput()
    {
        return playerInput.actions["Rotate"].ReadValue<Vector2>().x;
    }

    void Move(Vector2 velocity)
    {
        /*Vector3 localMoveDir = GetMoveDirection();
        Vector3 worldMoveDir = transform.TransformDirection(localMoveDir);

        Vector3 targetPosition = rb.position + (worldMoveDir * speed * Time.fixedDeltaTime);
        rb.MovePosition(targetPosition);*/


        moveDir = GetMoveDirection() * moveMult;

        transform.Translate(moveDir * Time.deltaTime * speed);
    }

    public Vector3 GetMoveDirection()
    {
        Vector2 input = GetMoveInput();
        Vector3 direction = new Vector3(input.x, 0, input.y);

        if (input.magnitude > 1f) direction.Normalize();
        return direction.normalized;
    }

    void Rotate(float zRotation)
    {
        transform.Rotate(0, zRotation * rotationSpeed, 0);
    }

    void OnDrawGizmos()
    {
        Vector3 pos = transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(pos, pos + transform.forward);
    }

}
