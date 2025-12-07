using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[CreateAssetMenu(fileName = "Input/InputReader", menuName = "Game/Input Reader")]
public class InputReader : ScriptableObject
{
    [SerializeField] private InputActionAsset inputActions;

    private InputActionReference moveActionRef;

    public event Action<Vector2> OnMoveEvent;
    public event UnityAction<Vector2> OnRotateEvent;

    private InputAction moveAction;
    private InputAction rotateAction;


    void OnEnable()
    {
        moveAction = inputActions.FindAction("Move");
        rotateAction = inputActions.FindAction("Rotate");

        moveActionRef = InputActionReference.Create(moveAction);

        moveActionRef.action.Enable();
        rotateAction.Enable();

        moveActionRef.action.performed += OnMove;

        rotateAction.started += OnRotate;
        rotateAction.performed += OnRotate;
        rotateAction.canceled += OnRotate;

        
    }

    void OnDisable()
    {
        moveActionRef.action.performed += OnMove;

        rotateAction.started -= OnRotate;
        rotateAction.performed -= OnRotate;
        rotateAction.canceled -= OnRotate;

        moveActionRef.action.Disable();
        rotateAction.Disable();
    }

    void OnMove(InputAction.CallbackContext context)
    {
        OnMoveEvent?.Invoke(context.ReadValue<Vector2>());
    }

    void OnRotate(InputAction.CallbackContext context)
    {
        OnRotateEvent?.Invoke(context.ReadValue<Vector2>());
    }
}
